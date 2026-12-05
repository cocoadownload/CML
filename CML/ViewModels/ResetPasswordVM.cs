using System.ComponentModel.DataAnnotations;

namespace CML.ViewModels
{
    public class ResetPasswordVM
    {
        [Required]
        public string Token { get; set; } = string.Empty;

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
        [RegularExpression(@"^(?=.*[a-z])(?=.*\d).{8,}$", ErrorMessage = "رمز عبور جدید باید حداقل ۸ کاراکتر و شامل حروف کوچک انگلیسی و عدد باشد")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "تکرار رمز عبور جدید الزامی است")]
        [Compare("NewPassword", ErrorMessage = "رمز عبور جدید و تکرار آن یکسان نیستند")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
