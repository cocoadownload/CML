using CML.Models;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CML.ViewModels
{
    public class LetterEditVM
    {
        public required int Letter_Id { get; set; }
        public string? Letter_Num { get; set; }
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy/MM/dd}", ApplyFormatInEditMode = true)]
        public DateTime? Letter_Date { get; set; }
        public string? Receiver { get; set; }
        [Required(ErrorMessage = "عنوان الزامی است")]
        public required string Letter_Title { get; set; }
        public string? Refrence { get; set; }
        public string? Description { get; set; }
        public string? Sender { get; set; }
        [Required(ErrorMessage = "باید حداقل یک نفر ارجاع داده شود")]
        public List<string> User { get; set; }

        public List<ResponsivesVM>? Responsives { get; set; }
        public List<string>? Responsive { get; set; }
        public string? Send_Receive { get; set; }
        public List<string>? AttachFileName { get; set; }
        public List<IFormFile>? AttachFiles { get; set; }
        [Required(ErrorMessage = "نوع نامه الزامی است")]
        public required int Type_Id { get; set; }
        public string? PersianDate { get; set; }
        public string? Desc_Assign { get; set; }


    }

    public class ResponsivesVM
    {
        public string User_Id { get; set; }
        public required string Res_Text { get; set; }
        public int Letter_Id { get; set; }
        public string Res_Date { get; set; }
    }
}
