using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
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
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly IEmailService _emailService;
        private readonly ISmsService _smsService;
        private readonly IMemoryCache _cache;
        private readonly AppDbContext _context;

        private record ProfileVerificationOtp(string Code, DateTime CreatedAt, string Target, int FailedAttempts = 0);

        public ProfileController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IWebHostEnvironment webHostEnvironment,
            IEmailService emailService,
            ISmsService smsService,
            IMemoryCache cache,
            AppDbContext context)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _webHostEnvironment = webHostEnvironment;
            _emailService = emailService;
            _smsService = smsService;
            _cache = cache;
            _context = context;
        }

        private static async Task<bool> IsValidImageSignatureAsync(IFormFile file, string ext)
        {
            byte[] header = new byte[8];
            using var stream = file.OpenReadStream();
            var read = await stream.ReadAsync(header.AsMemory(0, header.Length));

            return ext switch
            {
                ".jpg" or ".jpeg" => read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                ".png" => read >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                                    && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
                _ => false
            };
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? activeTab = "info")
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var roles = await _userManager.GetRolesAsync(user);
            var model = new ProfileVM
            {
                Id = user.Id,
                Username = user.UserName ?? "",
                FirstName = user.FirstName,
                LastName = user.LastName,
                NationalCode = user.NationalCode,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                EmailConfirmed = user.EmailConfirmed,
                PhoneNumberConfirmed = user.PhoneNumberConfirmed,
                RoleName = roles.Any() ? string.Join("، ", roles) : "بدون نقش",
                ProfilePictureUrl = user.ProfilePicture
            };

            ViewBag.ActiveTab = activeTab;
            ViewBag.ChangePasswordModel = new ChangePasswordVM();
            return View(model);
        }

        [HttpGet]
        public IActionResult ChangePassword()
        {
            return RedirectToAction("Index", new { activeTab = "password" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(ProfileVM model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var roles = await _userManager.GetRolesAsync(user);
            model.RoleName = roles.Any() ? string.Join("، ", roles) : "بدون نقش";
            model.ProfilePictureUrl = user.ProfilePicture;
            ViewBag.ActiveTab = "info";
            ViewBag.ChangePasswordModel = new ChangePasswordVM();

            if (!ModelState.IsValid)
            {
                return View("Index", model);
            }

            var trimmedUsername = model.Username.Trim();

            // Prevent renaming the built-in admin account or claiming its reserved username
            if (string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(trimmedUsername, "admin", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("Username", "نام کاربری مدیر کل (admin) قابل تغییر نیست.");
                return View("Index", model);
            }

            if (!string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(trimmedUsername, "admin", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("Username", "استفاده از نام کاربری رزروشده admin مجاز نیست.");
                return View("Index", model);
            }

            // Check if username changed and is taken by another user
            if (!string.Equals(user.UserName, trimmedUsername, StringComparison.OrdinalIgnoreCase))
            {
                var existingUser = await _userManager.FindByNameAsync(trimmedUsername);
                if (existingUser != null && existingUser.Id != user.Id)
                {
                    ModelState.AddModelError("Username", "این نام کاربری توسط کاربر دیگری ثبت شده است.");
                    return View("Index", model);
                }
            }

            // Check if NationalCode is taken by another user
            if (!string.IsNullOrEmpty(model.NationalCode) && !string.Equals(user.NationalCode, model.NationalCode, StringComparison.OrdinalIgnoreCase))
            {
                var existingNational = await _userManager.Users.AnyAsync(u => u.Id != user.Id && u.NationalCode == model.NationalCode);
                if (existingNational)
                {
                    ModelState.AddModelError("NationalCode", "این کد ملی توسط کاربر دیگری ثبت شده است.");
                    return View("Index", model);
                }
            }

            // Handle Profile Picture Upload
            if (model.NewProfilePicture != null && model.NewProfilePicture.Length > 0)
            {
                var ext = Path.GetExtension(model.NewProfilePicture.FileName).ToLowerInvariant();
                var allowedExts = new[] { ".jpg", ".jpeg", ".png" };
                if (!allowedExts.Contains(ext))
                {
                    ModelState.AddModelError("NewProfilePicture", "فرمت فایل تصویر مجاز نیست. فرمت‌های مجاز: jpg, jpeg, png");
                    return View("Index", model);
                }

                if (model.NewProfilePicture.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError("NewProfilePicture", "حجم تصویر نباید بیشتر از 5 مگابایت باشد.");
                    return View("Index", model);
                }

                if (!await IsValidImageSignatureAsync(model.NewProfilePicture, ext))
                {
                    ModelState.AddModelError("NewProfilePicture", "محتوای فایل تصویر معتبر نیست یا با پسوند آن مطابقت ندارد.");
                    return View("Index", model);
                }

                var profilesFolder = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "profiles");
                if (!Directory.Exists(profilesFolder))
                {
                    Directory.CreateDirectory(profilesFolder);
                }

                var fileName = $"{Guid.NewGuid():N}{ext}";
                var filePath = Path.Combine(profilesFolder, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await model.NewProfilePicture.CopyToAsync(stream);
                }

                // Delete old profile picture if exists safely inside profilesFolder
                if (!string.IsNullOrEmpty(user.ProfilePicture))
                {
                    var profilesRoot = Path.GetFullPath(profilesFolder);
                    var oldPath = Path.GetFullPath(Path.Combine(_webHostEnvironment.WebRootPath, user.ProfilePicture.TrimStart('/')));
                    if (oldPath.StartsWith(profilesRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(oldPath))
                    {
                        try { System.IO.File.Delete(oldPath); } catch { }
                    }
                }

                user.ProfilePicture = $"/uploads/profiles/{fileName}";
            }

            if (!string.Equals(user.Email, model.Email, StringComparison.OrdinalIgnoreCase))
            {
                user.EmailConfirmed = false;
                _cache.Remove($"Profile_Email_OTP_{user.Id}");
            }
            if (!string.Equals(user.PhoneNumber, model.PhoneNumber, StringComparison.OrdinalIgnoreCase))
            {
                user.PhoneNumberConfirmed = false;
                _cache.Remove($"Profile_Phone_OTP_{user.Id}");
            }

            user.FirstName = model.FirstName;
            user.LastName = model.LastName;
            user.NationalCode = model.NationalCode;
            user.Email = model.Email;
            user.NormalizedEmail = model.Email?.ToUpperInvariant();
            user.PhoneNumber = model.PhoneNumber;
            user.UserName = trimmedUsername;
            user.NormalizedUserName = trimmedUsername.ToUpperInvariant();

            var updateResult = await _userManager.UpdateAsync(user);
            if (updateResult.Succeeded)
            {
                await _signInManager.RefreshSignInAsync(user);
                TempData["ProfileSuccess"] = "مشخصات کاربری با موفقیت به‌روزرسانی شد.";
                return RedirectToAction("Index");
            }

            foreach (var err in updateResult.Errors)
            {
                ModelState.AddModelError("", err.Description);
            }

            return View("Index", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordVM changePasswordModel)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Index", "Login");
            }

            ViewBag.ActiveTab = "password";
            ViewBag.ChangePasswordModel = changePasswordModel;

            var roles = await _userManager.GetRolesAsync(user);
            var profileVM = new ProfileVM
            {
                Id = user.Id,
                Username = user.UserName ?? "",
                FirstName = user.FirstName,
                LastName = user.LastName,
                NationalCode = user.NationalCode,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                EmailConfirmed = user.EmailConfirmed,
                PhoneNumberConfirmed = user.PhoneNumberConfirmed,
                RoleName = roles.Any() ? string.Join("، ", roles) : "بدون نقش",
                ProfilePictureUrl = user.ProfilePicture
            };

            if (!ModelState.IsValid)
            {
                return View("Index", profileVM);
            }

            var result = await _userManager.ChangePasswordAsync(user, changePasswordModel.CurrentPassword, changePasswordModel.NewPassword);
            if (result.Succeeded)
            {
                await _userManager.UpdateSecurityStampAsync(user);
                await _signInManager.RefreshSignInAsync(user);
                TempData["PasswordSuccess"] = "رمز عبور با موفقیت تغییر یافت.";
                return RedirectToAction("Index", new { activeTab = "password" });
            }

            foreach (var err in result.Errors)
            {
                if (err.Code == "PasswordMismatch")
                {
                    ModelState.AddModelError("CurrentPassword", "رمز عبور فعلی اشتباه است.");
                }
                else
                {
                    ModelState.AddModelError("", err.Description);
                }
            }

            return View("Index", profileVM);
        }

        // ======================= اعتبارسنجی ایمیل و شماره کاربر (OTP ۳ دقیقه‌ای) =======================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendEmailOtp()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            if (string.IsNullOrWhiteSpace(user.Email))
            {
                return Json(new { success = false, message = "آدرس ایمیل برای شما ثبت نشده است." });
            }

            var cooldownKey = $"Profile_Email_OTP_Cooldown_{user.Id}";
            if (_cache.TryGetValue(cooldownKey, out _))
            {
                return Json(new { success = false, message = "لطفاً حداقل ۶۰ ثانیه پیش از درخواست مجدد کد تایید صبر کنید." });
            }

            var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            var cacheKey = $"Profile_Email_OTP_{user.Id}";
            var safeFullName = HtmlEncoder.Default.Encode($"{user.FirstName} {user.LastName}".Trim());

            var subject = "کد تایید ایمیل در سامانه CML";
            var body = $"<div dir='rtl' style='font-family:Tahoma,sans-serif;padding:20px;border:1px solid #e0e0e0;border-radius:8px;'>" +
                       $"<h3>تایید آدرس ایمیل در سامانه CML</h3>" +
                       $"<p>کاربر گرامی {safeFullName}،</p>" +
                       $"<p>کد تایید شما: <b style='font-size:22px;color:#0d6efd;letter-spacing:4px;'>{code}</b></p>" +
                       $"<p style='color:#6c757d;font-size:13px;'>این کد به مدت ۳ دقیقه دارای اعتبار است.</p>" +
                       $"</div>";

            var sendResult = await _emailService.SendEmailAsync(user.Email, subject, body);
            if (sendResult)
            {
                _cache.Set(cacheKey, new ProfileVerificationOtp(code, DateTime.UtcNow, user.Email, 0), TimeSpan.FromMinutes(3));
                _cache.Set(cooldownKey, true, TimeSpan.FromSeconds(60));
                return Json(new { success = true, message = $"کد تایید ۶ رقمی به ایمیل {user.Email} ارسال شد. مهلت اعتبار کد ۳ دقیقه است." });
            }

            return Json(new { success = false, message = "خطا در ارسال ایمیل. لطفاً از فعال بودن میل‌سرور در تنظیمات سامانه مطمئن شوید." });
        }

        public class ProfileOtpVerifyModel
        {
            public string Code { get; set; } = string.Empty;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyEmailOtp([FromBody] ProfileOtpVerifyModel? model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            if (model == null || string.IsNullOrWhiteSpace(model.Code))
            {
                return Json(new { success = false, message = "لطفاً کد تایید را وارد نمایید." });
            }

            var cacheKey = $"Profile_Email_OTP_{user.Id}";
            if (!_cache.TryGetValue(cacheKey, out ProfileVerificationOtp? cachedOtp) || cachedOtp == null)
            {
                return Json(new { success = false, message = "کد تایید منقضی شده یا درخواستی ثبت نشده است (مهلت اعتبار کد ۳ دقیقه است)." });
            }

            if (!string.Equals(cachedOtp.Target, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                _cache.Remove(cacheKey);
                return Json(new { success = false, message = "آدرس ایمیل تغییر کرده است. لطفاً کد تایید جدید درخواست نمایید." });
            }

            var elapsed = DateTime.UtcNow - cachedOtp.CreatedAt;
            if (elapsed > TimeSpan.FromMinutes(3))
            {
                _cache.Remove(cacheKey);
                return Json(new { success = false, message = "مهلت ۳ دقیقه‌ای کد به پایان رسیده است. لطفاً مجدداً درخواست ارسال کد نمایید." });
            }

            if (cachedOtp.FailedAttempts >= 5)
            {
                _cache.Remove(cacheKey);
                return Json(new { success = false, message = "تعداد تلاش‌های ناموفق بیش از حد مجاز است. لطفاً کد جدید درخواست نمایید." });
            }

            if (!string.Equals(cachedOtp.Code, model.Code.Trim(), StringComparison.Ordinal))
            {
                var nextAttempts = cachedOtp.FailedAttempts + 1;
                if (nextAttempts >= 5)
                {
                    _cache.Remove(cacheKey);
                    return Json(new { success = false, message = "تعداد تلاش‌های ناموفق بیش از حد مجاز است. لطفاً کد جدید درخواست نمایید." });
                }

                var remainingTtl = TimeSpan.FromMinutes(3) - elapsed;
                _cache.Set(cacheKey, cachedOtp with { FailedAttempts = nextAttempts }, remainingTtl > TimeSpan.Zero ? remainingTtl : TimeSpan.FromSeconds(1));
                return Json(new { success = false, message = $"کد تایید وارد شده نادرست است ({5 - nextAttempts} تلاش باقی‌مانده)." });
            }

            _cache.Remove(cacheKey);
            user.EmailConfirmed = true;
            await _userManager.UpdateAsync(user);

            return Json(new { success = true, message = "ایمیل شما با موفقیت تایید شد." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendPhoneOtp()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            if (string.IsNullOrWhiteSpace(user.PhoneNumber))
            {
                return Json(new { success = false, message = "شماره موبایل برای شما ثبت نشده است." });
            }

            var cooldownKey = $"Profile_Phone_OTP_Cooldown_{user.Id}";
            if (_cache.TryGetValue(cooldownKey, out _))
            {
                return Json(new { success = false, message = "لطفاً حداقل ۶۰ ثانیه پیش از درخواست مجدد کد تایید صبر کنید." });
            }

            var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            var cacheKey = $"Profile_Phone_OTP_{user.Id}";
            var message = $"کد تایید شماره موبایل در سامانه CML:\n{code}\nاعتبار: ۳ دقیقه";
            var sendResult = await _smsService.SendSmsAsync(user.PhoneNumber, message);

            if (sendResult)
            {
                _cache.Set(cacheKey, new ProfileVerificationOtp(code, DateTime.UtcNow, user.PhoneNumber, 0), TimeSpan.FromMinutes(3));
                _cache.Set(cooldownKey, true, TimeSpan.FromSeconds(60));
                return Json(new { success = true, message = $"کد تایید ۶ رقمی به شماره {user.PhoneNumber} ارسال شد. مهلت اعتبار کد ۳ دقیقه است." });
            }

            return Json(new { success = false, message = "خطا در ارسال پیامک. لطفاً از فعال بودن پنل پیامک در تنظیمات سامانه مطمئن شوید." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyPhoneOtp([FromBody] ProfileOtpVerifyModel? model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            if (model == null || string.IsNullOrWhiteSpace(model.Code))
            {
                return Json(new { success = false, message = "لطفاً کد تایید را وارد نمایید." });
            }

            var cacheKey = $"Profile_Phone_OTP_{user.Id}";
            if (!_cache.TryGetValue(cacheKey, out ProfileVerificationOtp? cachedOtp) || cachedOtp == null)
            {
                return Json(new { success = false, message = "کد تایید منقضی شده یا درخواستی ثبت نشده است (مهلت اعتبار کد ۳ دقیقه است)." });
            }

            if (!string.Equals(cachedOtp.Target, user.PhoneNumber, StringComparison.OrdinalIgnoreCase))
            {
                _cache.Remove(cacheKey);
                return Json(new { success = false, message = "شماره موبایل تغییر کرده است. لطفاً کد تایید جدید درخواست نمایید." });
            }

            var elapsed = DateTime.UtcNow - cachedOtp.CreatedAt;
            if (elapsed > TimeSpan.FromMinutes(3))
            {
                _cache.Remove(cacheKey);
                return Json(new { success = false, message = "مهلت ۳ دقیقه‌ای کد به پایان رسیده است. لطفاً مجدداً درخواست ارسال کد نمایید." });
            }

            if (cachedOtp.FailedAttempts >= 5)
            {
                _cache.Remove(cacheKey);
                return Json(new { success = false, message = "تعداد تلاش‌های ناموفق بیش از حد مجاز است. لطفاً کد جدید درخواست نمایید." });
            }

            if (!string.Equals(cachedOtp.Code, model.Code.Trim(), StringComparison.Ordinal))
            {
                var nextAttempts = cachedOtp.FailedAttempts + 1;
                if (nextAttempts >= 5)
                {
                    _cache.Remove(cacheKey);
                    return Json(new { success = false, message = "تعداد تلاش‌های ناموفق بیش از حد مجاز است. لطفاً کد جدید درخواست نمایید." });
                }

                var remainingTtl = TimeSpan.FromMinutes(3) - elapsed;
                _cache.Set(cacheKey, cachedOtp with { FailedAttempts = nextAttempts }, remainingTtl > TimeSpan.Zero ? remainingTtl : TimeSpan.FromSeconds(1));
                return Json(new { success = false, message = $"کد تایید وارد شده نادرست است ({5 - nextAttempts} تلاش باقی‌مانده)." });
            }

            _cache.Remove(cacheKey);
            user.PhoneNumberConfirmed = true;
            await _userManager.UpdateAsync(user);

            return Json(new { success = true, message = "شماره موبایل شما با موفقیت تایید شد." });
        }

        public class ThemePreferenceDto
        {
            public string? Mode { get; set; }
            public string? Preset { get; set; }
            public string? Accent { get; set; }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveThemePreference([FromBody] ThemePreferenceDto? model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var mode = string.Equals(model?.Mode, "dark", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";
            var accent = (model?.Accent ?? "#ff9b24").Trim();
            if (!Regex.IsMatch(accent, "^#[0-9A-Fa-f]{6}$"))
            {
                return BadRequest(new { success = false, message = "کد رنگ نامعتبر است." });
            }

            var preset = (model?.Preset ?? "amber").Trim();
            if (!Regex.IsMatch(preset, "^[a-zA-Z0-9_-]{1,30}$"))
            {
                preset = "custom";
            }

            var key = $"UserTheme_{user.Id}";
            var payload = JsonSerializer.Serialize(new
            {
                mode,
                preset,
                accent = accent.ToLowerInvariant()
            });

            var setting = await _context.AppSettings.FirstOrDefaultAsync(s => s.Key == key);
            if (setting == null)
            {
                _context.AppSettings.Add(new AppSetting
                {
                    Key = key,
                    Value = payload,
                    Description = $"تنظیمات تم شخصی کاربر {user.UserName}",
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                setting.Value = payload;
                setting.UpdatedAt = DateTime.UtcNow;
                _context.AppSettings.Update(setting);
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true, mode, preset, accent = accent.ToLowerInvariant() });
        }
    }
}
