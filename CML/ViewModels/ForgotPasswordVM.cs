using System.ComponentModel.DataAnnotations;

namespace CML.ViewModels
{
    public class ForgotPasswordVM
    {
        [Required(ErrorMessage = "نام کاربری الزامی است")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "کد ملی الزامی است")]
        [RegularExpression(@"^[0-9]{10}$", ErrorMessage = "کد ملی باید ۱۰ رقم باشد")]
        public string NationalCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "روش بازیابی را انتخاب کنید")]
        public string RecoveryMethod { get; set; } = "Email"; // "Email", "Sms", "Direct"

        public bool IsEmailEnabled { get; set; }
        public bool IsSmsEnabled { get; set; }
    }
}
