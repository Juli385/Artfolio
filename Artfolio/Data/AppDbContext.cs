using Artfolio.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Artfolio.Data
{
    public class AppDbContext : IdentityDbContext<AppUser>
    {
        public DbSet<Picture> Pictures { get; set; }
        public DbSet<Sketchbook> Sketchbooks { get; set; }
        public DbSet<SketchbookPage> SketchbookPages { get; set; }
        public DbSet<UserSetting> UserSettings { get; set; }
        public AppDbContext(DbContextOptions<AppDbContext> options)
            :base(options)
    {

    }
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
        }
    }
}
