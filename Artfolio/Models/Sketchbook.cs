using System.ComponentModel.DataAnnotations;
namespace Artfolio.Models
{
    public class Sketchbook
    {
        public int SketchbookID { get; set; }
        [Required]
        public int UserId { get; set; }
        public AppUser? User { get; set; }
        [Required]
        public string Title { get; set; }
        public string? Description { get; set; }
        public string CoverPath { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public List<SketchbookPage>?Pages { get; set; }

    }
}
