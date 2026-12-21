using Artfolio.Data;
using Artfolio.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace Artfolio
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddAuthorization();
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

            builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
            {
                options.User.AllowedUserNameCharacters = null;
            })
                .AddEntityFrameworkStores<AppDbContext>()
                .AddDefaultTokenProviders();

            var cfg = builder.Configuration;

            builder.Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(opt =>
            {
                opt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = cfg["Jwt:Issuer"],
                    ValidAudience = cfg["Jwt:Issuer"],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!))
                };
            });

            builder.Services.AddCors(p => p.AddDefaultPolicy(b =>
                b.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

            var app = builder.Build();

            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseCors();
            app.UseAuthentication();
            app.UseAuthorization();

            app.MapPost("/register", async (RegisterDto dto, UserManager<AppUser> um) =>
            {
                if (await um.FindByEmailAsync(dto.Email) is not null)
                    return Results.BadRequest(new[] { "Пользователь с таким email уже существует" });

                var user = new AppUser { UserName = dto.Name, Email = dto.Email, NormalizedUserName = dto.Name };
                var result = await um.CreateAsync(user, dto.Password);

                return result.Succeeded
                    ? Results.Ok(new { user.Id })
                    : Results.BadRequest(result.Errors.Select(e => e.Description));
            });

            app.MapPost("/login", async (LoginDto dto, UserManager<AppUser> um, SignInManager<AppUser> sim) =>
            {
                var user = await um.FindByEmailAsync(dto.Email);
                if (user is null || !(await sim.CheckPasswordSignInAsync(user, dto.Password, false)).Succeeded)
                    return Results.Unauthorized();

                var claims = new List<Claim>
                    {
                        new(ClaimTypes.NameIdentifier, user.Id),
                        new(ClaimTypes.Email, user.Email!),
                        new(ClaimTypes.Name, user.UserName!)
                    };

                if (user.Email.ToLower() == "admin@artfolio.ru")
                {
                    claims.Add(new Claim(ClaimTypes.Role, "Admin"));
                    claims.Add(new Claim("role", "Admin"));
                }
                
                var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!));
                var token = new JwtSecurityToken(
                    issuer: cfg["Jwt:Issuer"],
                    audience: cfg["Jwt:Issuer"],
                    claims: claims,
                    expires: DateTime.Now.AddDays(8),
                    signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
                );

                return Results.Ok(new
                {
                    token = new JwtSecurityTokenHandler().WriteToken(token)
                });
            });

            app.MapGet("/api/auth/profile", async (ClaimsPrincipal user, UserManager<AppUser> um) =>
            {
                var currentUser = await um.GetUserAsync(user);
                if (currentUser == null) return Results.Unauthorized();

                return Results.Ok(new
                {
                    Email = currentUser.Email,
                    Pictures = 0,
                    Sketchbooks = 0
                });
            })
            .RequireAuthorization();

            app.MapPost("/api/auth/change-login", async (ChangeLoginDto dto, UserManager<AppUser> um) =>
            {
                var user = await um.FindByEmailAsync(dto.Email);
                if (user == null) return Results.NotFound("Пользователь не найден");

                var existingUser = await um.FindByNameAsync(dto.NewLogin);
                if (existingUser != null && existingUser.Id != user.Id)
                    return Results.BadRequest("Этот логин уже занят");

                user.UserName = dto.NewLogin;
                var result = await um.UpdateAsync(user);

                return result.Succeeded
                    ? Results.Ok(new { message = "Логин успешно обновлен!" })
                    : Results.BadRequest("Не удалось обновить логин");
            });


            app.MapPost("/api/auth/change-email", async (ChangeEmailDto dto, UserManager<AppUser> um) =>
            {
                var user = await um.FindByEmailAsync(dto.OldEmail);
                if (user == null) return Results.NotFound("Пользователь не найден");

                if (await um.FindByEmailAsync(dto.NewEmail) != null)
                    return Results.BadRequest("Эта почта уже занята другим пользователем");

                user.Email = dto.NewEmail;
                user.UserName = dto.NewEmail;
                var result = await um.UpdateAsync(user);

                return result.Succeeded
                    ? Results.Ok(new { message = "Почта успешно обновлена!" })
                    : Results.BadRequest("Не удалось обновить почту");
            });
            
            
            
            
            
            app.MapGet("/api/pictures", async (string email, AppDbContext db) =>
            {
                int userIntId = GetStableUserId(email);

                var pics = await db.Pictures
                    .Where(p => p.UserId == userIntId)
                    .OrderByDescending(p => p.CreatedAt)
                    .Select(p => new
                    {
                        p.PictureId,
                        p.Title,
                        p.Description,
                        p.ImagePath,
                        CreatedAt = p.CreatedAt.ToString("dd.MM.yyyy")
                    })
                    .ToListAsync();

                return Results.Ok(pics);
            });

            app.MapPost("/api/pictures", async (CreatePictureDto dto, AppDbContext db, IWebHostEnvironment env) =>
            {
                try
                {
                    var uploadsFolder = Path.Combine(env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), "uploads");
                    if (!Directory.Exists(uploadsFolder))
                        Directory.CreateDirectory(uploadsFolder);

                    var fileName = $"{Guid.NewGuid()}_{dto.FileName}";
                    var filePath = Path.Combine(uploadsFolder, fileName);
                    var fileBytes = Convert.FromBase64String(dto.FileBase64);
                    await File.WriteAllBytesAsync(filePath, fileBytes);

                    var imageUrl = $"https://localhost:7197/uploads/{fileName}";

                    var newPicture = new Picture
                    {
                        UserId = GetStableUserId(dto.UserEmail),
                        Title = dto.Title,
                        Description = dto.Description,
                        ImagePath = imageUrl,
                        CreatedAt = dto.CreatedAt
                    };

                    db.Pictures.Add(newPicture);
                    await db.SaveChangesAsync();

                    return Results.Ok(new { message = "Рисунок успешно сохранен!" });
                }
                catch (Exception ex)
                {
                    return Results.BadRequest(ex.InnerException?.Message ?? ex.Message);
                }
            });
            app.MapDelete("/api/pictures/{id}", async (int id, AppDbContext db, IWebHostEnvironment env) =>
            {
                var pic = await db.Pictures.FindAsync(id);
                if (pic == null) 
                    return Results.NotFound("Рисунок не найден");
                if (!string.IsNullOrEmpty(pic.ImagePath))
                {
                    var fileName = Path.GetFileName(new Uri(pic.ImagePath).LocalPath);
                    var filePath = Path.Combine(env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), "uploads", fileName);
                    if (File.Exists(filePath))
                    {
                        File.Delete(filePath);
                    }
                }

                db.Pictures.Remove(pic);
                await db.SaveChangesAsync();

                return Results.Ok(new { message = "Рисунок удален!" });
            });




            app.MapGet("/api/sketchbooks", async (string email, AppDbContext db) =>
            {
                int userIntId = GetStableUserId(email);

                var books = await db.Sketchbooks
                    .Where(s => s.UserId == userIntId)
                    .OrderByDescending(s => s.CreatedAt)
                    .Select(s => new
                    {
                        s.SketchbookID,
                        s.Title,
                        s.Description,
                        s.CoverPath,
                        CreatedAt = s.CreatedAt.ToString("dd.MM.yyyy")
                    })
                    .ToListAsync();

                return Results.Ok(books);
            });

            app.MapPost("/api/sketchbooks", async (CreateSketchbookDto dto, AppDbContext db, IWebHostEnvironment env) =>
            {
                try
                {
                    var uploadsFolder = Path.Combine(env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), "uploads");
                    if (!Directory.Exists(uploadsFolder))
                        Directory.CreateDirectory(uploadsFolder);

                    var fileName = $"{Guid.NewGuid()}_{dto.FileName}";
                    var filePath = Path.Combine(uploadsFolder, fileName);
                    var fileBytes = Convert.FromBase64String(dto.FileBase64);
                    await File.WriteAllBytesAsync(filePath, fileBytes);

                    var coverUrl = $"https://localhost:7197/uploads/{fileName}";

                    var newBook = new Sketchbook
                    {
                        UserId = GetStableUserId(dto.UserEmail),
                        Title = dto.Title,
                        Description = dto.Description,
                        CoverPath = coverUrl,
                        CreatedAt = dto.CreatedAt
                    };

                    db.Sketchbooks.Add(newBook);
                    await db.SaveChangesAsync();

                    return Results.Ok(new { message = "Скетчбук успешно создан!" });
                }
                catch (Exception ex)
                {
                    return Results.BadRequest(ex.InnerException?.Message ?? ex.Message);
                }
            });

            app.MapDelete("/api/sketchbooks/{id}", async (int id, AppDbContext db, IWebHostEnvironment env) =>
            {
                var book = await db.Sketchbooks.FindAsync(id);
                if (book == null) return Results.NotFound("Скетчбук не найден");

                if (!string.IsNullOrEmpty(book.CoverPath))
                {
                    var fileName = Path.GetFileName(new Uri(book.CoverPath).LocalPath);
                    var filePath = Path.Combine(env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), "uploads", fileName);
                    if (File.Exists(filePath))
                    {
                        File.Delete(filePath);
                    }
                }

                db.Sketchbooks.Remove(book);
                await db.SaveChangesAsync();

                return Results.Ok(new { message = "Скетчбук удален!" });
            });





            app.MapGet("/api/sketchbooks/{id}/pages", async (int id, AppDbContext db) =>
            {
                var pages = await db.SketchbookPages
                    .Where(p => p.SketchbookId == id)
                    .Include(p => p.Pictures)
                    .OrderBy(p => p.PageNumber)
                    .Select(p => new
                    {
                        p.Id,
                        p.PageNumber,
                        Picture = p.Pictures.Select(pic => new
                        {
                            pic.PictureId,
                            pic.Title,
                            pic.Description,
                            pic.ImagePath,
                            CreatedAt = pic.CreatedAt.ToString("dd.MM.yyyy")
                        }).FirstOrDefault()
                    })
                    .ToListAsync();

                return Results.Ok(pages);
            });

            app.MapPost("/api/sketchbooks/{id}/pages", async (int id, AddPageDto dto, AppDbContext db, IWebHostEnvironment env) =>
            {
                var book = await db.Sketchbooks
                    .Include(s => s.Pages)
                    .FirstOrDefaultAsync(s => s.SketchbookID == id);

                if (book == null) return Results.NotFound("Скетчбук не найден");

                var uploadsFolder = Path.Combine(env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), "uploads");
                if (!Directory.Exists(uploadsFolder))
                    Directory.CreateDirectory(uploadsFolder);

                var fileName = $"{Guid.NewGuid()}_{dto.FileName}";
                var filePath = Path.Combine(uploadsFolder, fileName);
                var fileBytes = Convert.FromBase64String(dto.FileBase64);
                await File.WriteAllBytesAsync(filePath, fileBytes);

                var imageUrl = $"https://localhost:7197/uploads/{fileName}";

                var newPic = new Picture
                {
                    UserId = book.UserId,
                    Title = dto.Title,
                    Description = dto.Description,
                    ImagePath = imageUrl,
                    CreatedAt = DateTime.Now
                };

                int nextPageNumber = (book.Pages?.Count ?? 0) + 1;

                var newPage = new SketchbookPage
                {
                    SketchbookId = id,
                    PageNumber = nextPageNumber,
                    Pictures = new List<Picture> { newPic }
                };

                db.SketchbookPages.Add(newPage);
                await db.SaveChangesAsync();

                return Results.Ok(new { message = "Страница добавлена!" });
            });







            app.MapGet("/api/admin/users", async (UserManager<AppUser> um) =>
            {
                var allUsers = await um.Users
                    .Select(u => new { u.Id, u.Email, u.UserName })
                    .ToListAsync();
                return Results.Ok(allUsers);
            });

            app.MapDelete("/api/admin/users/{id}", async (string id, UserManager<AppUser> um) =>
            {
                var userToDelete = await um.FindByIdAsync(id);
                if (userToDelete == null) return Results.NotFound("Пользователь не найден");

                var result = await um.DeleteAsync(userToDelete);
                return result.Succeeded
                    ? Results.Ok(new { message = "Пользователь успешно удален из системы!" })
                    : Results.BadRequest("Не удалось удалить пользователя");
            });

            app.Run();
        }

        record RegisterDto(string Email, string Password, string Name);
        record LoginDto(string Email, string Password);
        record ChangeLoginDto(string Email, string NewLogin);
        record ChangeEmailDto(string OldEmail, string NewEmail);
        record CreatePictureDto(string UserEmail, string Title, string? Description, DateTime CreatedAt, string FileName, string FileBase64);
        static int GetStableUserId(string email)
        {
            int hash = 0;
            foreach (char c in email.ToLower().Trim())
            {
                hash = (hash * 31) + c;
            }
            return Math.Abs(hash);
        }
        record CreateSketchbookDto(string UserEmail, string Title, string? Description, DateTime CreatedAt, string FileName, string FileBase64);
        record AddPageDto(string Title, string? Description, string FileName, string FileBase64);


    }
}
