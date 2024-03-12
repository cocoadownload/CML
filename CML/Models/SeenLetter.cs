using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CML.Models
{
    [Table("SeenLetter", Schema = "public")]
    public class SeenLetter
    {
        [Key]
        public int Seen_Id { get; set; }
        public string User_Id { get; set; }
        public required int Letter_Id { get; set; }
    }
}
