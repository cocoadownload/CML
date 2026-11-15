using CML.Models;
using CML.Services;
using CML.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Cryptography;

namespace CML.Controllers
{
    public class LoginController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IEmailService _emailService;
        private readonly ISmsService _smsService;
        private readonly IMemoryCache _memoryCache;
        private readonly ILogger<LoginController> _logger;

        public LoginController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IEmailService emailService,
            ISmsService smsService,
            IMemoryCache memoryCache,
            ILogger<LoginController> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _emailService = emailService;
            _smsService = smsService;
            _memoryCache = memoryCache;
            _logger = logger;
        }

        public IActionResult Index()
        {
            return View(new LoginVM { Username = "", Password = "" });
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginVM loginVM)
        {
            if (ModelState.IsValid)
            {
                var existUser = await _userManager.FindByNameAsync(loginVM.Username);
                if (existUser != null)
                {
                    var isAdmin = string.Equals(existUser.UserName, "admin", StringComparison.OrdinalIgnoreCase);
                    if (isAdmin && (!existUser.IsActive || existUser.IsDeleted))
                    {
                        existUser.IsActive = true;
                        existUser.IsDeleted = false;
                        await _userManager.UpdateAsync(existUser);
                    }

                    if (existUser.IsDeleted)
                    {
                        ModelState.AddModelError("Username", "حساب کاربری موجود نیست");
                        return View("Index", loginVM);
                    }

                    if (!existUser.IsActive)
                    {
                        ModelState.AddModelError("Username", "حساب کاربری شما غیرفعال شده است. لطفاً با مدیر سیستم تماس بگیرید.");
                        return View("Index", loginVM);
                    }

                    var check = await _userManager.CheckPasswordAsync(existUser, loginVM.Password);
                    if (check == true)
                    {
                        await _signInManager.SignInAsync(existUser, true);
                        return RedirectToAction("Assigned", "Home");
                    }
                    else
                    {
                        ModelState.AddModelError("Password", "رمز وارد شده اشتباه است");
                    }
                }
                else
                {
                    ModelState.AddModelError("Username", "حساب کاربری موجود نیست");
                }
            }
            return View("Index", loginVM);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Login");
        }

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            var model = new ForgotPasswordVM
            {
                IsEmailEnabled = _emailService.IsConfigured,
                IsSmsEnabled = _smsService.IsConfigured,
                RecoveryMethod = _emailService.IsConfigured ? "Email" : (_smsService.IsConfigured ? "Sms" : "Direct")
            };
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordVM model)
        {
            model.IsEmailEnabled = _emailService.IsConfigured;
            model.IsSmsEnabled = _smsService.IsConfigured;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.FindByNameAsync(model.Username);
            if (user == null)
            {
                ModelState.AddModelError("", "کاربری با این مشخصات (نام کاربری و کد ملی) یافت نشد.");
                return View(model);
            }

            var isAdmin = string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase);
            if (isAdmin && (!user.IsActive || user.IsDeleted))
            {
                user.IsActive = true;
                user.IsDeleted = false;
                await _userManager.UpdateAsync(user);
            }

            if (user.IsDeleted || !string.Equals(user.NationalCode, model.NationalCode, StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("", "کاربری با این مشخصات (نام کاربری و کد ملی) یافت نشد.");
                return View(model);
            }

            if (!user.IsActive)
            {
                ModelState.AddModelError("", "حساب کاربری شما غیرفعال شده است. لطفاً با مدیر سیستم تماس بگیرید.");
                return View(model);
            }

            if (model.RecoveryMethod == "Email")
            {
                if (!_emailService.IsConfigured)
                {
                    ModelState.AddModelError("", "سرویس ارسال ایمیل (SMTP) در حال حاضر غیرفعال است یا تنظیم نشده است.");
                    return View(model);
                }

                if (string.IsNullOrWhiteSpace(user.Email))
                {
                    ModelState.AddModelError("", "برای این کاربر آدرس ایمیل ثبت نشده است.");
                    return View(model);
                }

                if (!user.EmailConfirmed)
                {
                    ModelState.AddModelError("", "آدرس ایمیل این حساب کاربری تایید نشده است. برای استفاده از امکان بازیابی رمز از طریق ایمیل، باید ابتدا ایمیل حساب خود را تایید نمایید یا از مدیر سیستم بخواهید آن را تایید کند.");
                    return View(model);
                }

                var code = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
                _memoryCache.Set($"pwd_reset_code_{user.Id}", code, TimeSpan.FromMinutes(3));

                var emailBody = $@"
                    <div dir='rtl' style='font-family: Tahoma, Arial, sans-serif; padding: 20px; border: 1px solid #eee; border-radius: 8px;'>
                        <h2 style='color: #ff9b24;'>سامانه مدیریت نامه‌ها (CML)</h2>
                        <p>سلام {user.FirstName} {user.LastName} عزیز،</p>
                        <p>کد یک‌بار مصرف شما جهت بازیابی رمز عبور:</p>
                        <div style='font-size: 26px; font-weight: bold; letter-spacing: 5px; color: #ff9b24; padding: 10px 0;'>{code}</div>
                        <p style='color: #777; font-size: 13px;'>این کد به مدت ۳ دقیقه معتبر می‌باشد. اگر شما این درخواست را نداده‌اید، این پیام را نادیده بگیرید.</p>
                    </div>";

                var sent = await _emailService.SendEmailAsync(user.Email, "بازیابی رمز عبور سامانه CML", emailBody);
                if (!sent)
                {
                    ModelState.AddModelError("", "خطا در برقراری ارتباط با سرور SMTP یا ارسال ایمیل. لطفاً تنظیمات سرور ایمیل را بررسی کنید.");
                    return View(model);
                }

                return RedirectToAction("ResetPassword", new { userId = user.Id, method = "Email" });
            }
            else if (model.RecoveryMethod == "Sms")
            {
                if (!_smsService.IsConfigured)
                {
                    ModelState.AddModelError("", "پلاگین ارسال پیامک در حال حاضر غیرفعال است یا تنظیم نشده است.");
                    return View(model);
                }

                if (string.IsNullOrWhiteSpace(user.PhoneNumber))
                {
                    ModelState.AddModelError("", "برای این کاربر شماره تماسی ثبت نشده است.");
                    return View(model);
                }

                if (!user.PhoneNumberConfirmed)
                {
                    ModelState.AddModelError("", "شماره تماس این حساب کاربری تایید نشده است. برای استفاده از امکان بازیابی رمز از طریق پیامک، باید ابتدا شماره همراه خود را تایید نمایید یا از مدیر سیستم بخواهید آن را تایید کند.");
                    return View(model);
                }

                var code = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
                _memoryCache.Set($"pwd_reset_code_{user.Id}", code, TimeSpan.FromMinutes(3));

                var smsMessage = $"کد بازیابی رمز عبور سامانه CML:\n{code}\nاعتبار: ۳ دقیقه";
                var sent = await _smsService.SendSmsAsync(user.PhoneNumber, smsMessage);
                if (!sent)
                {
                    ModelState.AddModelError("", "خطا در ارسال پیامک از طریق پلاگین.");
                    return View(model);
                }

                return RedirectToAction("ResetPassword", new { userId = user.Id, method = "Sms" });
            }
            else if (model.RecoveryMethod == "Direct")
            {
                return RedirectToAction("ResetPassword", new { userId = user.Id, method = "Direct" });
            }
            else
            {
                ModelState.AddModelError("", "روش بازیابی انتخاب شده نامعتبر است.");
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> ResetPassword(string userId, string method)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || user.IsDeleted || !user.IsActive)
            {
                return RedirectToAction("ForgotPassword");
            }

            string? maskedDestination = null;
            if (method == "Email" && !string.IsNullOrEmpty(user.Email))
            {
                maskedDestination = MaskEmail(user.Email);
            }
            else if (method == "Sms" && !string.IsNullOrEmpty(user.PhoneNumber))
            {
                maskedDestination = MaskPhoneNumber(user.PhoneNumber);
            }

            var model = new ResetPasswordVM
            {
                UserId = user.Id,
                Username = user.UserName ?? "",
                RecoveryMethod = method ?? "Direct",
                MaskedDestination = maskedDestination
            };

            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(ResetPasswordVM model)
        {
            var user = await _userManager.FindByIdAsync(model.UserId);
            if (user == null || user.IsDeleted || !user.IsActive)
            {
                ModelState.AddModelError("", "کاربر مورد نظر یافت نشد یا حساب غیرفعال است.");
                return View(model);
            }

            if (model.RecoveryMethod == "Email" || model.RecoveryMethod == "Sms")
            {
                if (string.IsNullOrWhiteSpace(model.Code))
                {
                    ModelState.AddModelError("Code", "کد تایید الزامی است.");
                    return View(model);
                }

                if (!_memoryCache.TryGetValue($"pwd_reset_code_{user.Id}", out string? expectedCode) || expectedCode != model.Code.Trim())
                {
                    ModelState.AddModelError("Code", "کد تایید وارد شده نامعتبر یا منقضی شده است.");
                    return View(model);
                }
            }
            else if (model.RecoveryMethod == "Direct")
            {
                if (string.IsNullOrWhiteSpace(model.NationalCode) ||
                    !string.Equals(model.NationalCode.Trim(), user.NationalCode, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("NationalCode", "کد ملی با اطلاعات حساب کاربری مطابقت ندارد.");
                }

                if (string.IsNullOrWhiteSpace(model.Email) ||
                    !string.Equals(model.Email.Trim(), user.Email, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("Email", "ایمیل با اطلاعات حساب کاربری مطابقت ندارد.");
                }

                if (string.IsNullOrWhiteSpace(model.PhoneNumber) ||
                    !string.Equals(model.PhoneNumber.Trim(), user.PhoneNumber, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("PhoneNumber", "شماره تماس با اطلاعات حساب کاربری مطابقت ندارد.");
                }

                if (!ModelState.IsValid)
                {
                    return View(model);
                }
            }

            if (string.IsNullOrWhiteSpace(model.NewPassword) || model.NewPassword.Length < 6)
            {
                ModelState.AddModelError("NewPassword", "رمز عبور جدید باید حداقل ۶ کاراکتر باشد.");
                return View(model);
            }

            if (model.NewPassword != model.ConfirmPassword)
            {
                ModelState.AddModelError("ConfirmPassword", "رمز عبور جدید و تکرار آن یکسان نیستند.");
                return View(model);
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetResult = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);

            if (resetResult.Succeeded)
            {
                _memoryCache.Remove($"pwd_reset_code_{user.Id}");
                TempData["SuccessMessage"] = "رمز عبور با موفقیت تغییر یافت. لطفاً با رمز عبور جدید وارد شوید.";
                return RedirectToAction("Index");
            }
            else
            {
                foreach (var err in resetResult.Errors)
                {
                    ModelState.AddModelError("", err.Description);
                }
                return View(model);
            }
        }

        private static string MaskEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
                return email;
            var parts = email.Split('@');
            var name = parts[0];
            var maskedName = name.Length <= 2 ? name[0] + "***" : name[0] + new string('*', name.Length - 2) + name[^1];
            return $"{maskedName}@{parts[1]}";
        }

        private static string MaskPhoneNumber(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone) || phone.Length < 7)
                return phone;
            return $"{phone[..4]}****{phone[^3..]}";
        }
    }
}
