using System.ComponentModel.DataAnnotations;

namespace CML.ViewModels
{
    public class RegisterVM
    {
        [Required(ErrorMessage = "نام کاربری الزامی است")]
        public required string Username { get; set; }

        [RegularExpression(@"^(?=.*[a-z])(?=.*\d).{8,}$", ErrorMessage = "رمز عبور باید حداقل ۸ کاراکتر و شامل حروف کوچک انگلیسی و عدد باشد")]
        [Required(ErrorMessage = "رمز عبور الزامی است")]
        public required string Password { get; set; }

        [Required(ErrorMessage = "نام الزامی است")]
        public required string FirstName { get; set; }

        [Required(ErrorMessage = "نام خانوادگی الزامی است")]
        public required string LastName { get; set; }

        [Required(ErrorMessage = "کد ملی الزامی است")]
        [RegularExpression(@"^[0-9]{10}$", ErrorMessage = "کد ملی باید ۱۰ رقم باشد")]
        public required string NationalCode { get; set; }

        [Required(ErrorMessage = "ایمیل الزامی است")]
        [EmailAddress(ErrorMessage = "فرمت ایمیل نامعتبر است")]
        public required string Email { get; set; }

        [Required(ErrorMessage = "شماره تماس الزامی است")]
        [RegularExpression(@"^09\d{9}$", ErrorMessage = "شماره تماس باید با 09 شروع شده و ۱۱ رقم باشد")]
        public required string PhoneNumber { get; set; }

        [Required(ErrorMessage = "انتخاب حداقل یک نقش الزامی است")]
        [MinLength(1, ErrorMessage = "انتخاب حداقل یک نقش الزامی است")]
        public List<string> SelectedRoles { get; set; } = new();
    }
}
