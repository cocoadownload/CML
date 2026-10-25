using System.ComponentModel.DataAnnotations;

namespace CML.ViewModels
{
    public class ResetPasswordVM
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;

        public string RecoveryMethod { get; set; } = string.Empty; // "Email", "Sms", "Direct"

        public string? MaskedDestination { get; set; }

        // Required if RecoveryMethod is Email or Sms
        public string? Code { get; set; }

        // Required if RecoveryMethod is Direct
        public string? NationalCode { get; set; }

        public string? Email { get; set; }

        public string? PhoneNumber { get; set; }

        [Required(ErrorMessage = "رمز عبور جدید الزامی است")]
        [RegularExpression(".{6,}", ErrorMessage = "رمز عبور جدید باید حداقل 6 کاراکتر باشد")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "تکرار رمز عبور جدید الزامی است")]
        [Compare("NewPassword", ErrorMessage = "رمز عبور جدید و تکرار آن یکسان نیستند")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
