using System.ComponentModel.DataAnnotations;
using CML.Services;

namespace CML.ViewModels
{
    public class SettingsIndexVM
    {
        public string ActiveTab { get; set; } = "users";

        // Tab 1: Users & Hierarchy
        public List<UserHierarchyItemVM> Users { get; set; } = new();
        public List<UserHierarchyNodeVM> HierarchyTree { get; set; } = new();
        public List<RoleHierarchyNodeVM> RoleHierarchyTree { get; set; } = new();

        // Tab 2: Roles
        public List<RoleVM> Roles { get; set; } = new();

        // Tab 3: Email Settings
        public EmailSettingsVM EmailSettings { get; set; } = new();

        // Tab 4: SMS Settings
        public SmsSettingsVM SmsSettings { get; set; } = new();
    }

    public class RoleHierarchyNodeVM
    {
        public string RoleId { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public string? ParentRoleId { get; set; }
        public string? ParentRoleName { get; set; }
        public List<RoleMemberUserVM> Users { get; set; } = new();
        public List<RoleHierarchyNodeVM> Children { get; set; } = new();
    }

    public class RoleMemberUserVM
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string? ProfilePicture { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
    }

    public class UserHierarchyItemVM
    {
        public string Id { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? NationalCode { get; set; }
        public string? PhoneNumber { get; set; }
        public string? JobTitle { get; set; }
        public string? ManagerId { get; set; }
        public string? ManagerFullName { get; set; }
        public List<string> Roles { get; set; } = new();
        public int SubordinatesCount { get; set; }
        public bool IsActive { get; set; }
    }

    public class UserHierarchyNodeVM
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? JobTitle { get; set; }
        public string? Roles { get; set; }
        public string? ProfilePicture { get; set; }
        public List<UserHierarchyNodeVM> Children { get; set; } = new();
    }

    public class UpdateUserHierarchyVM
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        public string? ManagerId { get; set; }

        [MaxLength(150, ErrorMessage = "عنوان شغلی حداکثر می‌تواند ۱۵۰ کاراکتر باشد.")]
        public string? JobTitle { get; set; }
    }

    public class EmailSettingsVM
    {
        [Display(Name = "فعال‌سازی سرویس ایمیل")]
        public bool IsEnabled { get; set; }

        [Display(Name = "آدرس سرور SMTP (Host)")]
        [Required(ErrorMessage = "آدرس سرور SMTP الزامی است.")]
        public string Host { get; set; } = string.Empty;

        [Display(Name = "پورت سرور (Port)")]
        [Range(1, 65535, ErrorMessage = "شماره پورت معتبر نیست.")]
        public int Port { get; set; } = 587;

        [Display(Name = "پروتکل امنیتی SSL/TLS")]
        public bool EnableSsl { get; set; } = true;

        [Display(Name = "نام کاربری (UserName)")]
        public string? UserName { get; set; }

        [Display(Name = "کلمه عبور (Password)")]
        [DataType(DataType.Password)]
        public string? Password { get; set; }

        [Display(Name = "ایمیل ارسال‌کننده (Sender Email)")]
        [Required(ErrorMessage = "ایمیل فرستنده الزامی است.")]
        [EmailAddress(ErrorMessage = "فرمت ایمیل نامعتبر است.")]
        public string SenderEmail { get; set; } = string.Empty;

        [Display(Name = "نام نمایشی ارسال‌کننده")]
        public string SenderName { get; set; } = "سامانه مدیریت نامه‌ها";

        public bool IsVerified { get; set; } = false;
        public DateTime? VerifiedAt { get; set; }
        public bool HasSavedPassword { get; set; } = false;
    }

    public class SmsSettingsVM
    {
        [Display(Name = "فعال‌سازی سرویس پیامک")]
        public bool IsEnabled { get; set; }

        [Display(Name = "ارائه‌دهنده سرویس (Provider)")]
        [Required(ErrorMessage = "انتخاب ارائه‌دهنده الزامی است.")]
        public string Provider { get; set; } = "RayganSms";

        [Display(Name = "کلید وب‌سرویس (API Key)")]
        public string? ApiKey { get; set; }

        [Display(Name = "شماره خط اختصاصی ارسال‌کننده")]
        public string? SenderNumber { get; set; }

        public bool IsVerified { get; set; } = false;
        public DateTime? VerifiedAt { get; set; }
        public bool HasSavedApiKey { get; set; } = false;
    }

    public class SendEmailVerificationCodeVM
    {
        [Required(ErrorMessage = "آدرس سرور SMTP الزامی است.")]
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;
        public bool EnableSsl { get; set; } = true;
        public string? UserName { get; set; }
        public string? Password { get; set; }
        [Required(ErrorMessage = "ایمیل فرستنده الزامی است.")]
        public string SenderEmail { get; set; } = string.Empty;
        public string? SenderName { get; set; }
    }

    public class VerifyEmailCodeVM
    {
        [Required(ErrorMessage = "کد تایید ۶ رقمی الزامی است.")]
        [StringLength(6, MinimumLength = 6, ErrorMessage = "کد تایید باید دقیقاً ۶ رقم باشد.")]
        public string Code { get; set; } = string.Empty;
    }

    public class SendSmsVerificationCodeVM
    {
        [Required(ErrorMessage = "انتخاب ارائه‌دهنده الزامی است.")]
        public string Provider { get; set; } = "RayganSms";
        public string? ApiKey { get; set; }
        [Required(ErrorMessage = "شماره خط ارسال‌کننده الزامی است.")]
        public string SenderNumber { get; set; } = string.Empty;
    }

    public class VerifySmsCodeVM
    {
        [Required(ErrorMessage = "کد تایید ۶ رقمی الزامی است.")]
        [StringLength(6, MinimumLength = 6, ErrorMessage = "کد تایید باید دقیقاً ۶ رقم باشد.")]
        public string Code { get; set; } = string.Empty;
    }
}
