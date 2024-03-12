using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CML.Models
{
    [Table("TypeOfLetter", Schema = "public")]
    public class TypeOfLetter
    {
        [Key]
        public required int Type_Id { get; set; }
        public required string Type_Title { get; set;}
        public string? Type_Description { get; set; }
    }
}
