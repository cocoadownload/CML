using System.Security.Cryptography;
using CML.Context;
using CML.Models;
using CML.Services;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CML.Controllers
{
    [Authorize(Roles = "مدیر کل,مدیر سایت")]
    public class SettingsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ISystemSettingsService _settingsService;
        private readonly IUserHierarchyService _hierarchyService;
        private readonly IEmailService _emailService;
        private readonly ISmsService _smsService;
        private readonly IMemoryCache _cache;
        private readonly ILogger<SettingsController> _logger;

        private record VerificationOtp(string Code, DateTime CreatedAt, string Signature, int FailedAttempts = 0);

        public SettingsController(
            AppDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ISystemSettingsService settingsService,
            IUserHierarchyService hierarchyService,
            IEmailService emailService,
            ISmsService smsService,
            IMemoryCache cache,
            ILogger<SettingsController> logger)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _settingsService = settingsService;
            _hierarchyService = hierarchyService;
            _emailService = emailService;
            _smsService = smsService;
            _cache = cache;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? tab = "users", string? search = null, string? roleFilter = null, string? statusFilter = null)
        {
            ViewBag.Active = "active_settings";

            var model = new SettingsIndexVM
            {
                ActiveTab = string.IsNullOrWhiteSpace(tab) ? "users" : tab.ToLowerInvariant()
            };

            // 1. اطلاعات کاربران
            var query = _context.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();
                query = query.Where(u =>
                    (u.UserName != null && u.UserName.Contains(search)) ||
                    u.FirstName.Contains(search) ||
                    u.LastName.Contains(search) ||
                    (u.NationalCode != null && u.NationalCode.Contains(search)) ||
                    (u.PhoneNumber != null && u.PhoneNumber.Contains(search)));
            }

            if (!string.IsNullOrWhiteSpace(statusFilter))
            {
                if (statusFilter == "active")
                    query = query.Where(u => u.IsActive);
                else if (statusFilter == "inactive")
                    query = query.Where(u => !u.IsActive);
            }

            var users = await query
                .OrderBy(u => u.UserName == "admin" ? 0 : 1)
                .ThenBy(u => u.LastName)
                .ThenBy(u => u.FirstName)
                .ToListAsync();

            var userItems = new List<UserHierarchyItemVM>();
            foreach (var u in users)
            {
                var userRoles = await _userManager.GetRolesAsync(u);

                if (!string.IsNullOrWhiteSpace(roleFilter) && !userRoles.Contains(roleFilter))
                {
                    continue;
                }

                var subIds = await _hierarchyService.GetAllSubordinateUserIdsAsync(u.Id);
                var isAdmin = string.Equals(u.UserName, "admin", StringComparison.OrdinalIgnoreCase);
                if (isAdmin && (!u.IsActive || u.IsDeleted))
                {
                    u.IsActive = true;
                    u.IsDeleted = false;
                    await _userManager.UpdateAsync(u);
                }

                userItems.Add(new UserHierarchyItemVM
                {
                    Id = u.Id,
                    UserName = u.UserName ?? string.Empty,
                    FullName = $"{u.FirstName} {u.LastName}".Trim(),
                    NationalCode = u.NationalCode,
                    PhoneNumber = u.PhoneNumber,
                    Roles = userRoles.ToList(),
                    SubordinatesCount = subIds.Count,
                    IsActive = isAdmin ? true : u.IsActive
                });
            }
            model.Users = userItems;

            // چارت درختی بر اساس نقش‌ها
            model.RoleHierarchyTree = await _hierarchyService.GetRoleHierarchyTreeAsync();

            // 2. اطلاعات نقش‌ها و روابط بالادست
            var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            var adminRole = roles.FirstOrDefault(r => r.Name == "مدیر کل");
            var roleHierarchies = await _context.RoleHierarchies.ToListAsync();
            var rhDict = roleHierarchies.ToDictionary(rh => rh.RoleId, rh => rh.ParentRoleId);
            var rolesDict = roles.ToDictionary(r => r.Id, r => r.Name ?? "");

            var roleList = new List<RoleVM>();
            foreach (var r in roles)
            {
                var usersInRole = await _userManager.GetUsersInRoleAsync(r.Name ?? "");
                string? parentId = null;
                string? parentName = null;

                if (r.Name != "مدیر کل")
                {
                    if (rhDict.TryGetValue(r.Id, out var pId) && !string.IsNullOrEmpty(pId))
                    {
                        parentId = pId;
                        parentName = rolesDict.GetValueOrDefault(pId) ?? "مدیر کل";
                    }
                    else
                    {
                        parentId = adminRole?.Id;
                        parentName = "مدیر کل (پیش‌فرض)";
                    }
                }

                roleList.Add(new RoleVM
                {
                    Id = r.Id,
                    Name = r.Name ?? "",
                    UsersCount = usersInRole.Count,
                    ParentRoleId = parentId,
                    ParentRoleName = parentName
                });
            }
            model.Roles = roleList;

            // 3. تنظیمات ایمیل (عدم بازگشت رمز عبور ذخیره‌شده به HTML)
            var emailConfig = await _settingsService.GetEmailSettingsAsync();
            model.EmailSettings = new EmailSettingsVM
            {
                IsEnabled = emailConfig.IsEnabled,
                Host = emailConfig.Host,
                Port = emailConfig.Port,
                EnableSsl = emailConfig.EnableSsl,
                UserName = emailConfig.UserName,
                Password = null,
                HasSavedPassword = !string.IsNullOrWhiteSpace(emailConfig.Password),
                SenderEmail = emailConfig.SenderEmail,
                SenderName = emailConfig.SenderName,
                IsVerified = emailConfig.IsVerified,
                VerifiedAt = emailConfig.VerifiedAt
            };

            // 4. تنظیمات پیامک (عدم بازگشت API Key ذخیره‌شده به HTML)
            var smsConfig = await _settingsService.GetSmsSettingsAsync();
            model.SmsSettings = new SmsSettingsVM
            {
                IsEnabled = smsConfig.IsEnabled,
                Provider = string.IsNullOrWhiteSpace(smsConfig.Provider) || smsConfig.Provider == "Plugin" ? "RayganSms" : smsConfig.Provider,
                ApiKey = null,
                HasSavedApiKey = !string.IsNullOrWhiteSpace(smsConfig.ApiKey),
                SenderNumber = smsConfig.SenderNumber,
                IsVerified = smsConfig.IsVerified,
                VerifiedAt = smsConfig.VerifiedAt
            };

            ViewBag.Search = search;
            ViewBag.RoleFilter = roleFilter;
            ViewBag.StatusFilter = statusFilter;

            var currentLoggedIn = await _userManager.GetUserAsync(User);
            ViewBag.CurrentUserEmail = currentLoggedIn?.Email ?? "admin@cml.local";
            ViewBag.CurrentUserPhone = currentLoggedIn?.PhoneNumber ?? "ثبت نشده";

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> GetPotentialParentRoles(string? roleId)
        {
            var potentialRoles = await _hierarchyService.GetPotentialParentRolesAsync(roleId);
            var result = potentialRoles.Select(r => new
            {
                id = r.Id,
                name = r.Name
            });
            return Json(result);
        }

        // ======================= اعتبارسنجی و تست ایمیل =======================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TestEmailConnection(SendEmailVerificationCodeVM model)
        {
            var effectivePassword = !string.IsNullOrEmpty(model.Password)
                ? model.Password
                : (await _settingsService.GetEmailSettingsAsync()).Password;

            var settings = new EmailSettings
            {
                Host = model.Host.Trim(),
                Port = model.Port,
                EnableSsl = model.EnableSsl,
                UserName = model.UserName?.Trim() ?? string.Empty,
                Password = effectivePassword,
                SenderEmail = model.SenderEmail.Trim(),
                SenderName = model.SenderName?.Trim() ?? "سامانه CML"
            };

            var (success, errorMessage) = await _emailService.ValidateSettingsAsync(settings);
            if (success)
            {
                return Json(new { success = true, message = "ارتباط با سرور SMTP با موفقیت برقرار شد. اکنون می‌توانید درخواست کد تایید نمایید." });
            }
            else
            {
                return Json(new { success = false, message = $"خطا در برقراری ارتباط با سرور SMTP: {errorMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendEmailVerificationCode(SendEmailVerificationCodeVM model)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var cooldownKey = $"Email_OTP_Cooldown_{currentUser.Id}";
            if (_cache.TryGetValue(cooldownKey, out _))
            {
                return Json(new { success = false, message = "لطفاً حداقل ۶۰ ثانیه پیش از درخواست مجدد کد تایید صبر کنید." });
            }

            var effectivePassword = !string.IsNullOrEmpty(model.Password)
                ? model.Password
                : (await _settingsService.GetEmailSettingsAsync()).Password;

            var settings = new EmailSettings
            {
                Host = model.Host.Trim(),
                Port = model.Port,
                EnableSsl = model.EnableSsl,
                UserName = model.UserName?.Trim() ?? string.Empty,
                Password = effectivePassword,
                SenderEmail = model.SenderEmail.Trim(),
                SenderName = model.SenderName?.Trim() ?? "سامانه CML"
            };

            var connectionTest = await _emailService.ValidateSettingsAsync(settings);
            if (!connectionTest.Success)
            {
                return Json(new { success = false, message = $"خطا در تست ارتباط با سرور ایمیل: {connectionTest.ErrorMessage}" });
            }

            var destinationEmail = !string.IsNullOrWhiteSpace(currentUser.Email) ? currentUser.Email : settings.SenderEmail;
            var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            var signature = $"{settings.Host}:{settings.Port}:{settings.SenderEmail}";

            var subject = "کد تایید ۶ رقمی اعتبارسنجی سرویس ایمیل - سامانه CML";
            var body = $@"
                <div style='font-family: Tahoma, Arial; direction: rtl; text-align: right; padding: 25px; border: 1px solid #dee2e6; border-radius: 10px; max-width: 500px; margin: auto;'>
                    <h3 style='color: #0d6efd; margin-top: 0;'>اعتبارسنجی سرویس میل‌سرور</h3>
                    <p style='color: #495057;'>کد ۶ رقمی جهت تایید سرویس ایمیل سامانه:</p>
                    <div style='text-align: center; margin: 20px 0;'>
                        <span style='font-size: 32px; font-weight: bold; letter-spacing: 6px; color: #198754; background: #e8f5e9; padding: 12px 24px; border-radius: 8px; display: inline-block; border: 1px dashed #4caf50;'>{code}</span>
                    </div>
                    <p style='color: #dc3545; font-size: 13px;'>⚠️ این کد دقیقاً به مدت <strong>۳ دقیقه</strong> دارای اعتبار است و پس از آن منقضی خواهد شد.</p>
                    <hr style='border: none; border-top: 1px solid #eee; margin: 20px 0;'>
                    <p style='color: #6c757d; font-size: 12px; margin-bottom: 0;'>سامانه مدیریت نامه‌ها و مکاتبات اداری (CML)</p>
                </div>";

            var sendResult = await _emailService.SendWithSettingsAsync(settings, destinationEmail, subject, body);
            if (sendResult)
            {
                var otpKey = $"Email_OTP_{currentUser.Id}";
                _cache.Set(otpKey, new VerificationOtp(code, DateTime.UtcNow, signature, 0), TimeSpan.FromMinutes(3));
                _cache.Set(cooldownKey, true, TimeSpan.FromSeconds(60));
                return Json(new
                {
                    success = true,
                    message = $"کد تایید ۶ رقمی به آدرس {destinationEmail} ارسال شد. اعتبار کد ۳ دقیقه است.",
                    destination = destinationEmail
                });
            }
            else
            {
                return Json(new { success = false, message = "خطا در ارسال ایمیل حاوی کد تایید. لطفاً مشخصات کاربری و رمز سرور SMTP را بررسی نمایید." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyEmailCode([FromBody] VerifyEmailCodeVM? model)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            if (model == null || string.IsNullOrWhiteSpace(model.Code))
            {
                return Json(new { success = false, message = "لطفاً کد تایید ۶ رقمی را وارد نمایید." });
            }

            var otpKey = $"Email_OTP_{currentUser.Id}";
            if (!_cache.TryGetValue(otpKey, out VerificationOtp? cachedOtp) || cachedOtp == null)
            {
                return Json(new { success = false, message = "کد تایید منقضی شده است یا درخواستی ثبت نشده است (مهلت اعتبار کد ۳ دقیقه است). لطفاً مجدداً درخواست کد تایید نمایید." });
            }

            var elapsed = DateTime.UtcNow - cachedOtp.CreatedAt;
            if (elapsed > TimeSpan.FromMinutes(3))
            {
                _cache.Remove(otpKey);
                return Json(new { success = false, message = "مهلت ۳ دقیقه‌ای این کد به پایان رسیده است. لطفاً کد جدید دریافت نمایید." });
            }

            if (cachedOtp.FailedAttempts >= 5)
            {
                _cache.Remove(otpKey);
                return Json(new { success = false, message = "تعداد تلاش‌های ناموفق بیش از حد مجاز است. لطفاً کد جدید درخواست نمایید." });
            }

            if (!string.Equals(cachedOtp.Code, model.Code.Trim(), StringComparison.Ordinal))
            {
                var nextAttempts = cachedOtp.FailedAttempts + 1;
                if (nextAttempts >= 5)
                {
                    _cache.Remove(otpKey);
                    return Json(new { success = false, message = "تعداد تلاش‌های ناموفق بیش از حد مجاز است. لطفاً کد جدید درخواست نمایید." });
                }

                var remainingTtl = TimeSpan.FromMinutes(3) - elapsed;
                _cache.Set(otpKey, cachedOtp with { FailedAttempts = nextAttempts }, remainingTtl > TimeSpan.Zero ? remainingTtl : TimeSpan.FromSeconds(1));
                return Json(new { success = false, message = $"کد تایید وارد شده نادرست است ({5 - nextAttempts} تلاش باقی‌مانده)." });
            }

            // تایید موفقیت‌آمیز
            _cache.Remove(otpKey);
            _cache.Set($"Email_Verified_{currentUser.Id}", true, TimeSpan.FromMinutes(30));

            return Json(new { success = true, message = "سرویس میل‌سرور با موفقیت تایید شد. اکنون می‌توانید تنظیمات را ذخیره فرمایید." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEmailSettings(EmailSettingsVM model)
        {
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "لطفاً مقادیر فرم تنظیمات ایمیل را به درستی وارد کنید.";
                return RedirectToAction(nameof(Index), new { tab = "email" });
            }

            var currentUser = await _userManager.GetUserAsync(User);
            var isVerifiedInCache = currentUser != null && _cache.TryGetValue($"Email_Verified_{currentUser.Id}", out bool verified) && verified;

            var existing = await _settingsService.GetEmailSettingsAsync();
            bool configChanged = existing.Host != model.Host.Trim() ||
                                 existing.Port != model.Port ||
                                 existing.EnableSsl != model.EnableSsl ||
                                 existing.SenderEmail != model.SenderEmail.Trim() ||
                                 existing.UserName != (model.UserName?.Trim() ?? string.Empty) ||
                                 (!string.IsNullOrEmpty(model.Password) && existing.Password != model.Password);

            // اگر قبلاً تایید بوده و سرویس فعال بوده و تنظیمات تغییری نکرده، نیاز به تایید مجدد ندارد
            bool enablingFromDisabled = !existing.IsEnabled && model.IsEnabled;
            bool canSkipVerification = existing.IsVerified && !enablingFromDisabled && !configChanged;

            // اگر سرویس فعال می‌شود، حتماً باید تایید شده باشد
            if (model.IsEnabled && !isVerifiedInCache && !canSkipVerification)
            {
                TempData["ErrorMessage"] = "خطا در ذخیره‌سازی: سرویس میل‌سرور تغییر یافته یا پس از غیرفعال‌سازی مجدداً فعال شده است. لطفاً تست ارتباط را انجام داده و با کد تایید ۶ رقمی، سرویس را تایید نمایید.";
                return RedirectToAction(nameof(Index), new { tab = "email" });
            }

            var settings = new EmailSettings
            {
                IsEnabled = model.IsEnabled,
                Host = model.Host.Trim(),
                Port = model.Port,
                EnableSsl = model.EnableSsl,
                UserName = model.UserName?.Trim() ?? string.Empty,
                Password = !string.IsNullOrEmpty(model.Password) ? model.Password : existing.Password,
                SenderEmail = model.SenderEmail.Trim(),
                SenderName = string.IsNullOrWhiteSpace(model.SenderName) ? "سامانه CML" : model.SenderName.Trim(),
                IsVerified = model.IsEnabled ? (isVerifiedInCache || canSkipVerification) : false,
                VerifiedAt = model.IsEnabled ? DateTime.UtcNow : null
            };

            await _settingsService.SaveEmailSettingsAsync(settings);
            if (currentUser != null) _cache.Remove($"Email_Verified_{currentUser.Id}");

            TempData["SuccessMessage"] = model.IsEnabled
                ? "تنظیمات میل‌سرور با موفقیت ذخیره و تایید شد."
                : "تنظیمات ذخیره شد و سرویس میل‌سرور غیرفعال گردید.";
            return RedirectToAction(nameof(Index), new { tab = "email" });
        }

        // ======================= اعتبارسنجی و تست پیامک =======================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TestSmsConnection(SendSmsVerificationCodeVM model)
        {
            var effectiveApiKey = !string.IsNullOrWhiteSpace(model.ApiKey)
                ? model.ApiKey.Trim()
                : (await _settingsService.GetSmsSettingsAsync()).ApiKey;

            if (string.IsNullOrWhiteSpace(effectiveApiKey))
            {
                return Json(new { success = false, message = "کلید وب‌سرویس (API Key) وارد نشده است." });
            }

            var settings = new SmsSettings
            {
                Provider = model.Provider.Trim(),
                ApiKey = effectiveApiKey,
                SenderNumber = model.SenderNumber.Trim()
            };

            var (success, errorMessage) = await _smsService.ValidateSettingsAsync(settings);
            if (success)
            {
                return Json(new { success = true, message = $"ارتباط با درگاه پیامک {model.Provider} با موفقیت برقرار شد. اکنون می‌توانید درخواست کد تایید نمایید." });
            }
            else
            {
                return Json(new { success = false, message = $"خطا در اتصال به درگاه پیامک: {errorMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendSmsVerificationCode(SendSmsVerificationCodeVM model)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var cooldownKey = $"Sms_OTP_Cooldown_{currentUser.Id}";
            if (_cache.TryGetValue(cooldownKey, out _))
            {
                return Json(new { success = false, message = "لطفاً حداقل ۶۰ ثانیه پیش از درخواست مجدد کد تایید صبر کنید." });
            }

            var effectiveApiKey = !string.IsNullOrWhiteSpace(model.ApiKey)
                ? model.ApiKey.Trim()
                : (await _settingsService.GetSmsSettingsAsync()).ApiKey;

            if (string.IsNullOrWhiteSpace(effectiveApiKey))
            {
                return Json(new { success = false, message = "کلید وب‌سرویس (API Key) وارد نشده است." });
            }

            var settings = new SmsSettings
            {
                Provider = model.Provider.Trim(),
                ApiKey = effectiveApiKey,
                SenderNumber = model.SenderNumber.Trim()
            };

            var validation = await _smsService.ValidateSettingsAsync(settings);
            if (!validation.Success)
            {
                return Json(new { success = false, message = $"خطا در تست اتصال پیامک: {validation.ErrorMessage}" });
            }

            var destinationPhone = !string.IsNullOrWhiteSpace(currentUser.PhoneNumber) ? currentUser.PhoneNumber : model.SenderNumber;
            var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            var signature = $"{settings.Provider}:{settings.SenderNumber}";

            var message = $"کد تایید سرویس پیامک سامانه CML:\n{code}\nاعتبار: ۳ دقیقه";
            var sendResult = await _smsService.SendWithSettingsAsync(settings, destinationPhone, message);

            if (sendResult)
            {
                var otpKey = $"Sms_OTP_{currentUser.Id}";
                _cache.Set(otpKey, new VerificationOtp(code, DateTime.UtcNow, signature, 0), TimeSpan.FromMinutes(3));
                _cache.Set(cooldownKey, true, TimeSpan.FromSeconds(60));
                return Json(new
                {
                    success = true,
                    message = $"کد تایید ۶ رقمی به شماره {destinationPhone} ارسال شد. اعتبار کد ۳ دقیقه است.",
                    destination = destinationPhone
                });
            }
            else
            {
                return Json(new { success = false, message = "خطا در ارسال پیامک حاوی کد تایید. لطفاً کلید وب‌سرویس و شماره خط را بررسی فرمایید." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifySmsCode([FromBody] VerifySmsCodeVM? model)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            if (model == null || string.IsNullOrWhiteSpace(model.Code))
            {
                return Json(new { success = false, message = "لطفاً کد تایید ۶ رقمی را وارد نمایید." });
            }

            var otpKey = $"Sms_OTP_{currentUser.Id}";
            if (!_cache.TryGetValue(otpKey, out VerificationOtp? cachedOtp) || cachedOtp == null)
            {
                return Json(new { success = false, message = "کد تایید منقضی شده است یا درخواستی ثبت نشده است (مهلت اعتبار کد ۳ دقیقه است). لطفاً مجدداً درخواست کد تایید نمایید." });
            }

            var elapsed = DateTime.UtcNow - cachedOtp.CreatedAt;
            if (elapsed > TimeSpan.FromMinutes(3))
            {
                _cache.Remove(otpKey);
                return Json(new { success = false, message = "مهلت ۳ دقیقه‌ای این کد به پایان رسیده است. لطفاً کد جدید دریافت نمایید." });
            }

            if (cachedOtp.FailedAttempts >= 5)
            {
                _cache.Remove(otpKey);
                return Json(new { success = false, message = "تعداد تلاش‌های ناموفق بیش از حد مجاز است. لطفاً کد جدید درخواست نمایید." });
            }

            if (!string.Equals(cachedOtp.Code, model.Code.Trim(), StringComparison.Ordinal))
            {
                var nextAttempts = cachedOtp.FailedAttempts + 1;
                if (nextAttempts >= 5)
                {
                    _cache.Remove(otpKey);
                    return Json(new { success = false, message = "تعداد تلاش‌های ناموفق بیش از حد مجاز است. لطفاً کد جدید درخواست نمایید." });
                }

                var remainingTtl = TimeSpan.FromMinutes(3) - elapsed;
                _cache.Set(otpKey, cachedOtp with { FailedAttempts = nextAttempts }, remainingTtl > TimeSpan.Zero ? remainingTtl : TimeSpan.FromSeconds(1));
                return Json(new { success = false, message = $"کد تایید وارد شده نادرست است ({5 - nextAttempts} تلاش باقی‌مانده)." });
            }

            _cache.Remove(otpKey);
            _cache.Set($"Sms_Verified_{currentUser.Id}", true, TimeSpan.FromMinutes(30));

            return Json(new { success = true, message = "درگاه پیامک با موفقیت تایید شد. اکنون می‌توانید تنظیمات را ذخیره فرمایید." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveSmsSettings(SmsSettingsVM model)
        {
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "لطفاً مقادیر فرم تنظیمات سامانه پیامکی را به درستی وارد کنید.";
                return RedirectToAction(nameof(Index), new { tab = "sms" });
            }

            var currentUser = await _userManager.GetUserAsync(User);
            var isVerifiedInCache = currentUser != null && _cache.TryGetValue($"Sms_Verified_{currentUser.Id}", out bool verified) && verified;

            var existing = await _settingsService.GetSmsSettingsAsync();
            var submittedApiKey = model.ApiKey?.Trim();
            var effectiveApiKey = !string.IsNullOrEmpty(submittedApiKey) ? submittedApiKey : existing.ApiKey;

            if (model.IsEnabled && string.IsNullOrWhiteSpace(effectiveApiKey))
            {
                TempData["ErrorMessage"] = "کلید وب‌سرویس (API Key) وارد نشده است.";
                return RedirectToAction(nameof(Index), new { tab = "sms" });
            }

            bool configChanged = existing.Provider != model.Provider.Trim() ||
                                 (!string.IsNullOrEmpty(submittedApiKey) && existing.ApiKey != submittedApiKey) ||
                                 existing.SenderNumber != (model.SenderNumber ?? "").Trim();

            // اگر قبلاً تایید بوده و سرویس فعال بوده و تنظیمات تغییری نکرده، نیاز به تایید مجدد ندارد
            bool enablingFromDisabled = !existing.IsEnabled && model.IsEnabled;
            bool canSkipVerification = existing.IsVerified && !enablingFromDisabled && !configChanged;

            if (model.IsEnabled && !isVerifiedInCache && !canSkipVerification)
            {
                TempData["ErrorMessage"] = "خطا در ذخیره‌سازی: درگاه پیامک تغییر یافته یا پس از غیرفعال‌سازی مجدداً فعال شده است. لطفاً تست ارتباط را انجام داده و با کد تایید ۶ رقمی، درگاه را تایید نمایید.";
                return RedirectToAction(nameof(Index), new { tab = "sms" });
            }

            var settings = new SmsSettings
            {
                IsEnabled = model.IsEnabled,
                Provider = model.Provider.Trim(),
                ApiKey = effectiveApiKey,
                SenderNumber = model.SenderNumber?.Trim() ?? string.Empty,
                IsVerified = model.IsEnabled ? (isVerifiedInCache || canSkipVerification) : false,
                VerifiedAt = model.IsEnabled ? DateTime.UtcNow : null
            };

            await _settingsService.SaveSmsSettingsAsync(settings);
            if (currentUser != null) _cache.Remove($"Sms_Verified_{currentUser.Id}");

            TempData["SuccessMessage"] = model.IsEnabled
                ? "تنظیمات درگاه پیامک با موفقیت ذخیره و تایید شد."
                : "تنظیمات ذخیره شد و درگاه پیامک غیرفعال گردید.";
            return RedirectToAction(nameof(Index), new { tab = "sms" });
        }

        // ======================= عملیات نقش‌ها =======================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateRole(string roleName, string? parentRoleId)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                TempData["ErrorMessage"] = "نام نقش نمی‌تواند خالی باشد.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            roleName = roleName.Trim();
            if (await _roleManager.RoleExistsAsync(roleName))
            {
                TempData["ErrorMessage"] = "این نقش از قبل در سیستم وجود دارد.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            var newRole = new IdentityRole(roleName);
            var result = await _roleManager.CreateAsync(newRole);
            if (result.Succeeded)
            {
                if (!string.IsNullOrEmpty(parentRoleId))
                {
                    await _hierarchyService.SetRoleParentAsync(newRole.Id, parentRoleId);
                }
                TempData["SuccessMessage"] = $"نقش «{roleName}» با موفقیت افزوده شد.";
            }
            else
            {
                TempData["ErrorMessage"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction(nameof(Index), new { tab = "roles" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditRole(string id, string roleName, string? parentRoleId)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(roleName))
            {
                TempData["ErrorMessage"] = "اطلاعات ارسالی نامعتبر است.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["ErrorMessage"] = "نقش مورد نظر یافت نشد.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            string[] protectedRoles = ["مدیر کل", "مدیر سایت"];
            if (protectedRoles.Contains(role.Name, StringComparer.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = $"نقش سیستمی «{role.Name}» ثابت بوده و توسط هیچ‌کس قابل ویرایش نمی‌باشد.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            roleName = roleName.Trim();
            if (protectedRoles.Contains(roleName, StringComparer.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = $"نام «{roleName}» به عنوان نقش اختصاصی سامانه محفوظ است.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            var existingWithSameName = await _roleManager.FindByNameAsync(roleName);
            if (existingWithSameName != null && existingWithSameName.Id != id)
            {
                TempData["ErrorMessage"] = "نقشی با این نام قبلاً ثبت شده است.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            role.Name = roleName;
            var result = await _roleManager.UpdateAsync(role);
            if (result.Succeeded)
            {
                await _hierarchyService.SetRoleParentAsync(role.Id, parentRoleId);
                TempData["SuccessMessage"] = "نقش با موفقیت ویرایش شد.";
            }
            else
            {
                TempData["ErrorMessage"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction(nameof(Index), new { tab = "roles" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteRole(string id)
        {
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["ErrorMessage"] = "نقش مورد نظر یافت نشد.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            string[] protectedRoles = ["مدیر کل", "مدیر سایت"];
            if (protectedRoles.Contains(role.Name, StringComparer.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = $"حذف نقش پیش‌فرض سیستم («{role.Name}») مجاز نیست.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            var usersInRole = await _userManager.GetUsersInRoleAsync(role.Name ?? "");
            if (usersInRole.Count > 0)
            {
                TempData["ErrorMessage"] = $"نمی‌توان این نقش را حذف کرد چون {usersInRole.Count} کاربر به آن منتسب هستند.";
                return RedirectToAction(nameof(Index), new { tab = "roles" });
            }

            // پاک‌سازی روابط سلسله‌مراتبی
            var rh = await _context.RoleHierarchies.FirstOrDefaultAsync(r => r.RoleId == id);
            if (rh != null) _context.RoleHierarchies.Remove(rh);

            var childHierarchies = await _context.RoleHierarchies.Where(r => r.ParentRoleId == id).ToListAsync();
            foreach (var ch in childHierarchies)
            {
                ch.ParentRoleId = null;
            }
            await _context.SaveChangesAsync();

            var result = await _roleManager.DeleteAsync(role);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "نقش مورد نظر با موفقیت حذف شد.";
            }
            else
            {
                TempData["ErrorMessage"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction(nameof(Index), new { tab = "roles" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserStatus(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["ErrorMessage"] = "شناسه کاربر نامعتبر است.";
                return RedirectToAction(nameof(Index), new { tab = "users" });
            }

            var currentLoggedInUser = await _userManager.GetUserAsync(User);
            if (currentLoggedInUser != null && currentLoggedInUser.Id == id)
            {
                TempData["ErrorMessage"] = "شما نمی‌توانید وضعیت حساب کاربری جاری خود را تغییر دهید.";
                return RedirectToAction(nameof(Index), new { tab = "users" });
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null || user.IsDeleted)
            {
                TempData["ErrorMessage"] = "کاربر یافت نشد.";
                return RedirectToAction(nameof(Index), new { tab = "users" });
            }

            if (string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "امکان غیرفعال‌سازی اکانت اصلی admin وجود ندارد.";
                return RedirectToAction(nameof(Index), new { tab = "users" });
            }

            if (!User.IsInRole("مدیر کل") && await _userManager.IsInRoleAsync(user, "مدیر کل"))
            {
                TempData["ErrorMessage"] = "شما مجاز به تغییر وضعیت حساب دارای نقش «مدیر کل» نیستید.";
                return RedirectToAction(nameof(Index), new { tab = "users" });
            }

            user.IsActive = !user.IsActive;
            var result = await _userManager.UpdateAsync(user);
            if (result.Succeeded && !user.IsActive)
            {
                await _userManager.UpdateSecurityStampAsync(user);
            }

            TempData["SuccessMessage"] = $"وضعیت کاربر به «{(user.IsActive ? "فعال" : "غیرفعال")}» تغییر یافت.";
            return RedirectToAction(nameof(Index), new { tab = "users" });
        }
    }
}
