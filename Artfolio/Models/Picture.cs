using System.ComponentModel.DataAnnotations;

namespace Artfolio.Models
{
    public class Picture
    {
        public int PictureId { get; set; }
        [Required]
        public int UserId { get; set; } 
        public AppUser? User { get; set; }
        [Required]
        public string Title { get; set; }
        public string? Description { get; set; }
        [Required]
        public string ImagePath {  get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;

    }
}
