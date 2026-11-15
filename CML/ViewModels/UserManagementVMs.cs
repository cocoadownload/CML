using System.ComponentModel.DataAnnotations;

namespace CML.ViewModels
{
    public class UserListVM
    {
        public string Id { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string? NationalCode { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public string? ProfilePicture { get; set; }
        public string RoleName { get; set; } = "کاربر";
        public bool IsActive { get; set; } = true;
        public bool IsCurrentLoggedInUser { get; set; } = false;
        public bool IsAdminUser { get; set; } = false;
    }

    public class UserEditVM
    {
        public string Id { get; set; } = string.Empty;

        [Required(ErrorMessage = "نام کاربری الزامی است")]
        public string UserName { get; set; } = string.Empty;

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

        [Required(ErrorMessage = "انتخاب نقش الزامی است")]
        public string SelectedRole { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public bool IsCurrentLoggedInUser { get; set; } = false;

        public bool IsAdminUser { get; set; } = false;

        public bool CanEditRole { get; set; } = true;

        [Display(Name = "ایمیل تایید شده است")]
        public bool EmailConfirmed { get; set; } = false;

        [Display(Name = "شماره تماس تایید شده است")]
        public bool PhoneNumberConfirmed { get; set; } = false;

        [RegularExpression(@".{6,}", ErrorMessage = "رمز عبور جدید باید حداقل ۶ کاراکتر باشد")]
        public string? NewPassword { get; set; }
    }

    public class RoleVM
    {
        public string Id { get; set; } = string.Empty;

        [Required(ErrorMessage = "نام نقش الزامی است")]
        public string Name { get; set; } = string.Empty;

        public int UsersCount { get; set; }

        public string? ParentRoleId { get; set; }
        public string? ParentRoleName { get; set; }
    }
}
