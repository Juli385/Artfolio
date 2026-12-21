using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace Artfolio.Models
{
    public class SketchbookPage
    {

        public int Id { get; set; }
        
        public int SketchbookId { get; set; }
        public Sketchbook? Sketchbook { get; set; }
        //[Required]
        //public int PictureID { get; set; }
        //public Picture? Picture { get; set; }
        public List<Picture> Pictures { get; set; } = new();
        [Required]
        public int PageNumber { get; set; }
    }
}
