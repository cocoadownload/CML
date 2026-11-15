using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CML.ViewModels
{
    public class FilterVM : PageFilter
    {
        public int? Type_Id { get; set; }
        public string? Send_Receive { get; set; }
        public string? Letter_Title { get; set; }
        public string? Receiver { get; set; }
        public string? Sender { get; set; }
        public string? Letter_Num { get; set; }
        public string? PersianDate { get; set; }
        public string? Refrence { get; set; }
        public string? Mention_id { get; set; }
        public string? CreatorUser { get; set; }
        public bool? OnlyUnread { get; set; }
    }

}

