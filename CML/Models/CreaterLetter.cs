using CML.Models;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CML.Models
{
    [Table("CreaterLetter", Schema = "public")]
    public class CreaterLetter
    {
        [Key]
        public int Id { get; set; }
        [Required]  
        public string User_Id { get; set; }
        [Required]
        public int Letter_Id { get; set; }
    }
}
