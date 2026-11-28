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

        private record ProfileVerificationOtp(string Code, DateTime CreatedAt, string Target);

        public ProfileController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IWebHostEnvironment webHostEnvironment,
            IEmailService emailService,
            ISmsService smsService,
            IMemoryCache cache)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _webHostEnvironment = webHostEnvironment;
            _emailService = emailService;
            _smsService = smsService;
            _cache = cache;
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

            // Check if username changed and is taken by another user
            if (!string.Equals(user.UserName, model.Username, StringComparison.OrdinalIgnoreCase))
            {
                var existingUser = await _userManager.FindByNameAsync(model.Username);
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

                // Delete old profile picture if exists
                if (!string.IsNullOrEmpty(user.ProfilePicture))
                {
                    var oldPath = Path.Combine(_webHostEnvironment.WebRootPath, user.ProfilePicture.TrimStart('/'));
                    if (System.IO.File.Exists(oldPath))
                    {
                        try { System.IO.File.Delete(oldPath); } catch { }
                    }
                }

                user.ProfilePicture = $"/uploads/profiles/{fileName}";
            }

            if (!string.Equals(user.Email, model.Email, StringComparison.OrdinalIgnoreCase))
            {
                user.EmailConfirmed = false;
            }
            if (!string.Equals(user.PhoneNumber, model.PhoneNumber, StringComparison.OrdinalIgnoreCase))
            {
                user.PhoneNumberConfirmed = false;
            }

            user.FirstName = model.FirstName;
            user.LastName = model.LastName;
            user.NationalCode = model.NationalCode;
            user.Email = model.Email;
            user.NormalizedEmail = model.Email?.ToUpperInvariant();
            user.PhoneNumber = model.PhoneNumber;
            user.UserName = model.Username;
            user.NormalizedUserName = model.Username.ToUpperInvariant();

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

            var code = Random.Shared.Next(100000, 999999).ToString();
            var cacheKey = $"Profile_Email_OTP_{user.Id}";
            _cache.Set(cacheKey, new ProfileVerificationOtp(code, DateTime.UtcNow, user.Email), TimeSpan.FromMinutes(3));

            var subject = "کد تایید ایمیل در سامانه CML";
            var body = $"<div dir='rtl' style='font-family:Tahoma,sans-serif;padding:20px;border:1px solid #e0e0e0;border-radius:8px;'>" +
                       $"<h3>تایید آدرس ایمیل در سامانه CML</h3>" +
                       $"<p>کاربر گرامی {user.FirstName} {user.LastName}،</p>" +
                       $"<p>کد تایید شما: <b style='font-size:22px;color:#0d6efd;letter-spacing:4px;'>{code}</b></p>" +
                       $"<p style='color:#6c757d;font-size:13px;'>این کد به مدت ۳ دقیقه دارای اعتبار است.</p>" +
                       $"</div>";

            var sendResult = await _emailService.SendEmailAsync(user.Email, subject, body);
            if (sendResult)
            {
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
        public async Task<IActionResult> VerifyEmailOtp([FromBody] ProfileOtpVerifyModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var cacheKey = $"Profile_Email_OTP_{user.Id}";
            if (!_cache.TryGetValue(cacheKey, out ProfileVerificationOtp? cachedOtp) || cachedOtp == null)
            {
                return Json(new { success = false, message = "کد تایید منقضی شده یا درخواستی ثبت نشده است (مهلت اعتبار کد ۳ دقیقه است)." });
            }

            if (DateTime.UtcNow - cachedOtp.CreatedAt > TimeSpan.FromMinutes(3))
            {
                _cache.Remove(cacheKey);
                return Json(new { success = false, message = "مهلت ۳ دقیقه‌ای کد به پایان رسیده است. لطفاً مجدداً درخواست ارسال کد نمایید." });
            }

            if (cachedOtp.Code != model.Code?.Trim())
            {
                return Json(new { success = false, message = "کد تایید وارد شده نادرست است." });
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

            var code = Random.Shared.Next(100000, 999999).ToString();
            var cacheKey = $"Profile_Phone_OTP_{user.Id}";
            _cache.Set(cacheKey, new ProfileVerificationOtp(code, DateTime.UtcNow, user.PhoneNumber), TimeSpan.FromMinutes(3));

            var message = $"کد تایید شماره موبایل در سامانه CML:\n{code}\nاعتبار: ۳ دقیقه";
            var sendResult = await _smsService.SendSmsAsync(user.PhoneNumber, message);

            if (sendResult)
            {
                return Json(new { success = true, message = $"کد تایید ۶ رقمی به شماره {user.PhoneNumber} ارسال شد. مهلت اعتبار کد ۳ دقیقه است." });
            }

            return Json(new { success = false, message = "خطا در ارسال پیامک. لطفاً از فعال بودن پنل پیامک در تنظیمات سامانه مطمئن شوید." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyPhoneOtp([FromBody] ProfileOtpVerifyModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var cacheKey = $"Profile_Phone_OTP_{user.Id}";
            if (!_cache.TryGetValue(cacheKey, out ProfileVerificationOtp? cachedOtp) || cachedOtp == null)
            {
                return Json(new { success = false, message = "کد تایید منقضی شده یا درخواستی ثبت نشده است (مهلت اعتبار کد ۳ دقیقه است)." });
            }

            if (DateTime.UtcNow - cachedOtp.CreatedAt > TimeSpan.FromMinutes(3))
            {
                _cache.Remove(cacheKey);
                return Json(new { success = false, message = "مهلت ۳ دقیقه‌ای کد به پایان رسیده است. لطفاً مجدداً درخواست ارسال کد نمایید." });
            }

            if (cachedOtp.Code != model.Code?.Trim())
            {
                return Json(new { success = false, message = "کد تایید وارد شده نادرست است." });
            }

            _cache.Remove(cacheKey);
            user.PhoneNumberConfirmed = true;
            await _userManager.UpdateAsync(user);

            return Json(new { success = true, message = "شماره موبایل شما با موفقیت تایید شد." });
        }
    }
}
