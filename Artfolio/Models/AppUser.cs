using Microsoft.AspNetCore.Identity;

namespace Artfolio.Models
{
    public class AppUser : IdentityUser
    {
        //public string? DisplayName { get; set; }    
        //public DateTime CreatedAt { get; set; } = DateTime.Now;
        //public string Role { get; set; } = "user";
        //public List<Picture>? Pictures { get; set; }
        //public List<Sketchbook>? Sketchbooks { get; set; }
        public UserSetting? UserSetting { get; set; }

    }
}
