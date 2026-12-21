using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Artfolio.Models
{
    public class UserSetting
    {
        public int Id { get; set; }
        
        public string Theme { get; set; }
    }
}

