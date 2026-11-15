using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace CML.ViewModels
{
    public class ProfileVM
    {
        public string Id { get; set; } = string.Empty;

        [Required(ErrorMessage = "نام کاربری الزامی است")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "نام الزامی است")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "نام خانوادگی الزامی است")]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "کد ملی الزامی است")]
        [RegularExpression(@"^[0-9]{10}$", ErrorMessage = "کد ملی باید ۱۰ رقم باشد")]
        public string? NationalCode { get; set; }

        [Required(ErrorMessage = "ایمیل الزامی است")]
        [EmailAddress(ErrorMessage = "فرمت ایمیل نامعتبر است")]
        public string? Email { get; set; }

        [Required(ErrorMessage = "شماره تماس الزامی است")]
        [RegularExpression(@"^09\d{9}$", ErrorMessage = "شماره تماس باید با 09 شروع شده و ۱۱ رقم باشد")]
        public string? PhoneNumber { get; set; }

        public string RoleName { get; set; } = string.Empty;

        public string? ProfilePictureUrl { get; set; }

        public bool EmailConfirmed { get; set; } = false;

        public bool PhoneNumberConfirmed { get; set; } = false;

        public IFormFile? NewProfilePicture { get; set; }
    }
}
