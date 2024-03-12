using System.ComponentModel.DataAnnotations;

namespace CML.ViewModels
{
    public class TypeOfLetterVM
    {
        [Key]
        public required int Type_Id { get; set; }
        public required string Type_Title { get; set; }
        public string? Type_Description { get; set; }
    }
}
