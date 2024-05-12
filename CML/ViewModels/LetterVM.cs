using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CML.ViewModels
{
    public class LetterVM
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
        public required List<string> Mention_id { get; set; }
        public  string? Send_Receive { get; set; }
        public List<IFormFile>? AttachFiles { get; set; }
        [Required(ErrorMessage = "نوع نامه الزامی است")]
        public int Type_Id { get; set; }
        [Required(ErrorMessage = "تاریخ الزامی است")]
        public string? PersianDate { get; set; }
        public string? Desc_Assign { get; set; }
    }
}
