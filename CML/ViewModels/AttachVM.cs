using System.ComponentModel.DataAnnotations;

namespace CML.ViewModels
{
    public class AttachVM
    {
        public int Attach_Id { get; set; }
        public required string Attach_Name { get; set; }
        public required string Attach_Type { get; set; }
    }
}
