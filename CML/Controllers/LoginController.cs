using System.Security.Cryptography;
using System.Text.Encodings.Web;
using CML.Models;
using CML.Services;
using CML.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace CML.Controllers
{
    public class LoginController : Controller
    {
        private sealed record ResetFlowState(string UserId, string Method, string? Code, DateTime CreatedAt, int FailedAttempts);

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
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginVM loginVM)
        {
            if (ModelState.IsValid)
            {
                var existUser = await _userManager.FindByNameAsync(loginVM.Username.Trim());
                if (existUser == null || existUser.IsDeleted)
                {
                    ModelState.AddModelError("", "نام کاربری یا رمز عبور اشتباه است.");
                    return View("Index", loginVM);
                }

                var isAdmin = string.Equals(existUser.UserName, "admin", StringComparison.OrdinalIgnoreCase);
                if (isAdmin && (!existUser.IsActive || existUser.IsDeleted))
                {
                    existUser.IsActive = true;
                    existUser.IsDeleted = false;
                    await _userManager.UpdateAsync(existUser);
                }

                var signInResult = await _signInManager.CheckPasswordSignInAsync(existUser, loginVM.Password, lockoutOnFailure: true);
                if (signInResult.IsLockedOut)
                {
                    ModelState.AddModelError("", "حساب کاربری شما به دلیل تلاش‌های ناموفق متعدد موقتاً قفل شده است. لطفاً ۱۵ دقیقه دیگر مجدداً تلاش کنید.");
                    return View("Index", loginVM);
                }

                if (!signInResult.Succeeded)
                {
                    ModelState.AddModelError("", "نام کاربری یا رمز عبور اشتباه است.");
                    return View("Index", loginVM);
                }

                if (!existUser.IsActive)
                {
                    ModelState.AddModelError("", "حساب کاربری شما غیرفعال شده است. لطفاً با مدیر سیستم تماس بگیرید.");
                    return View("Index", loginVM);
                }

                await _signInManager.SignInAsync(existUser, isPersistent: false);
                return RedirectToAction("Assigned", "Home");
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
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordVM model)
        {
            model.IsEmailEnabled = _emailService.IsConfigured;
            model.IsSmsEnabled = _smsService.IsConfigured;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var ipKey = $"pwd_reset_ip_{HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
            var ipCount = _memoryCache.GetOrCreate(ipKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                return 0;
            });
            if (ipCount >= 10)
            {
                ModelState.AddModelError("", "تعداد درخواست‌های بازیابی رمز عبور از آدرس شما بیش از حد مجاز است. لطفاً چند دقیقه بعد تلاش کنید.");
                return View(model);
            }
            _memoryCache.Set(ipKey, ipCount + 1, TimeSpan.FromMinutes(10));

            if (model.RecoveryMethod == "Direct" && (model.IsEmailEnabled || model.IsSmsEnabled))
            {
                ModelState.AddModelError("", "با توجه به فعال بودن سرویس ایمیل یا پیامک، بازیابی مستقیم غیرفعال است. لطفاً از طریق ایمیل یا پیامک اقدام فرمایید.");
                return View(model);
            }

            var user = await _userManager.FindByNameAsync(model.Username.Trim());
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

            if (user.IsDeleted || !string.Equals(user.NationalCode, model.NationalCode.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("", "کاربری با این مشخصات (نام کاربری و کد ملی) یافت نشد.");
                return View(model);
            }

            if (!user.IsActive)
            {
                ModelState.AddModelError("", "حساب کاربری شما غیرفعال شده است. لطفاً با مدیر سیستم تماس بگیرید.");
                return View(model);
            }

            var userCooldownKey = $"pwd_reset_cd_{user.Id}";
            if (_memoryCache.TryGetValue(userCooldownKey, out _))
            {
                ModelState.AddModelError("", "درخواست قبلی به تازگی ثبت شده است. لطفاً ۶۰ ثانیه صبر کرده و مجدداً تلاش کنید.");
                return View(model);
            }

            var flowToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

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

                var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                var safeFullName = HtmlEncoder.Default.Encode($"{user.FirstName} {user.LastName}".Trim());

                var emailBody = $@"
                    <div dir='rtl' style='font-family: Tahoma, Arial, sans-serif; padding: 20px; border: 1px solid #eee; border-radius: 8px;'>
                        <h2 style='color: #ff9b24;'>سامانه مدیریت نامه‌ها (CML)</h2>
                        <p>سلام {safeFullName} عزیز،</p>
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

                _memoryCache.Set($"pwd_reset_flow_{flowToken}", new ResetFlowState(user.Id, "Email", code, DateTime.UtcNow, 0), TimeSpan.FromMinutes(5));
                _memoryCache.Set(userCooldownKey, true, TimeSpan.FromSeconds(60));
                return RedirectToAction("ResetPassword", new { token = flowToken });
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

                var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                var smsMessage = $"کد بازیابی رمز عبور سامانه CML:\n{code}\nاعتبار: ۳ دقیقه";
                var sent = await _smsService.SendSmsAsync(user.PhoneNumber, smsMessage);
                if (!sent)
                {
                    ModelState.AddModelError("", "خطا در ارسال پیامک از طریق پلاگین.");
                    return View(model);
                }

                _memoryCache.Set($"pwd_reset_flow_{flowToken}", new ResetFlowState(user.Id, "Sms", code, DateTime.UtcNow, 0), TimeSpan.FromMinutes(5));
                _memoryCache.Set(userCooldownKey, true, TimeSpan.FromSeconds(60));
                return RedirectToAction("ResetPassword", new { token = flowToken });
            }
            else if (model.RecoveryMethod == "Direct")
            {
                _memoryCache.Set($"pwd_reset_flow_{flowToken}", new ResetFlowState(user.Id, "Direct", null, DateTime.UtcNow, 0), TimeSpan.FromMinutes(5));
                _memoryCache.Set(userCooldownKey, true, TimeSpan.FromSeconds(30));
                return RedirectToAction("ResetPassword", new { token = flowToken });
            }
            else
            {
                ModelState.AddModelError("", "روش بازیابی انتخاب شده نامعتبر است.");
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> ResetPassword(string? token)
        {
            if (string.IsNullOrWhiteSpace(token) ||
                !_memoryCache.TryGetValue($"pwd_reset_flow_{token}", out ResetFlowState? flow) ||
                flow == null)
            {
                return RedirectToAction("ForgotPassword");
            }

            var user = await _userManager.FindByIdAsync(flow.UserId);
            if (user == null || user.IsDeleted || !user.IsActive)
            {
                _memoryCache.Remove($"pwd_reset_flow_{token}");
                return RedirectToAction("ForgotPassword");
            }

            string? maskedDestination = null;
            if (flow.Method == "Email" && !string.IsNullOrEmpty(user.Email))
            {
                maskedDestination = MaskEmail(user.Email);
            }
            else if (flow.Method == "Sms" && !string.IsNullOrEmpty(user.PhoneNumber))
            {
                maskedDestination = MaskPhoneNumber(user.PhoneNumber);
            }

            var model = new ResetPasswordVM
            {
                Token = token,
                Username = user.UserName ?? "",
                RecoveryMethod = flow.Method,
                MaskedDestination = maskedDestination
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordVM model)
        {
            if (string.IsNullOrWhiteSpace(model.Token) ||
                !_memoryCache.TryGetValue($"pwd_reset_flow_{model.Token}", out ResetFlowState? flow) ||
                flow == null)
            {
                ModelState.AddModelError("", "نشست بازیابی رمز عبور منقضی شده یا نامعتبر است. لطفاً مجدداً از صفحه فراموشی رمز عبور اقدام کنید.");
                return View(model);
            }

            model.RecoveryMethod = flow.Method;

            if (flow.FailedAttempts >= 5)
            {
                _memoryCache.Remove($"pwd_reset_flow_{model.Token}");
                ModelState.AddModelError("", "تعداد تلاش‌های ناموفق بیش از حد مجاز بوده است. لطفاً درخواست جدید ثبت کنید.");
                return View(model);
            }

            var user = await _userManager.FindByIdAsync(flow.UserId);
            if (user == null || user.IsDeleted || !user.IsActive)
            {
                _memoryCache.Remove($"pwd_reset_flow_{model.Token}");
                ModelState.AddModelError("", "کاربر مورد نظر یافت نشد یا حساب غیرفعال است.");
                return View(model);
            }

            model.Username = user.UserName ?? "";

            if (flow.Method == "Email" || flow.Method == "Sms")
            {
                if (DateTime.UtcNow - flow.CreatedAt > TimeSpan.FromMinutes(3))
                {
                    _memoryCache.Remove($"pwd_reset_flow_{model.Token}");
                    ModelState.AddModelError("Code", "مهلت ۳ دقیقه‌ای کد تایید به پایان رسیده است. لطفاً مجدداً درخواست دهید.");
                    return View(model);
                }

                if (string.IsNullOrWhiteSpace(model.Code) || flow.Code != model.Code.Trim())
                {
                    var nextAttempts = flow.FailedAttempts + 1;
                    if (nextAttempts >= 5)
                    {
                        _memoryCache.Remove($"pwd_reset_flow_{model.Token}");
                    }
                    else
                    {
                        _memoryCache.Set($"pwd_reset_flow_{model.Token}", flow with { FailedAttempts = nextAttempts }, TimeSpan.FromMinutes(5));
                    }
                    ModelState.AddModelError("Code", "کد تایید وارد شده نامعتبر یا منقضی شده است.");
                    return View(model);
                }
            }
            else if (flow.Method == "Direct")
            {
                if (_emailService.IsConfigured || _smsService.IsConfigured)
                {
                    _memoryCache.Remove($"pwd_reset_flow_{model.Token}");
                    ModelState.AddModelError("", "بازیابی مستقیم در زمان فعال بودن سرویس ایمیل یا پیامک مجاز نیست.");
                    return View(model);
                }

                bool mismatch = false;
                if (string.IsNullOrWhiteSpace(model.NationalCode) ||
                    !string.Equals(model.NationalCode.Trim(), user.NationalCode, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("NationalCode", "کد ملی با اطلاعات حساب کاربری مطابقت ندارد.");
                    mismatch = true;
                }

                if (string.IsNullOrWhiteSpace(model.Email) ||
                    !string.Equals(model.Email.Trim(), user.Email, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("Email", "ایمیل با اطلاعات حساب کاربری مطابقت ندارد.");
                    mismatch = true;
                }

                if (string.IsNullOrWhiteSpace(model.PhoneNumber) ||
                    !string.Equals(model.PhoneNumber.Trim(), user.PhoneNumber, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("PhoneNumber", "شماره تماس با اطلاعات حساب کاربری مطابقت ندارد.");
                    mismatch = true;
                }

                if (mismatch)
                {
                    var nextAttempts = flow.FailedAttempts + 1;
                    if (nextAttempts >= 5)
                    {
                        _memoryCache.Remove($"pwd_reset_flow_{model.Token}");
                    }
                    else
                    {
                        _memoryCache.Set($"pwd_reset_flow_{model.Token}", flow with { FailedAttempts = nextAttempts }, TimeSpan.FromMinutes(5));
                    }
                    return View(model);
                }
            }
            else
            {
                _memoryCache.Remove($"pwd_reset_flow_{model.Token}");
                ModelState.AddModelError("", "روش بازیابی نامعتبر است.");
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (model.NewPassword != model.ConfirmPassword)
            {
                ModelState.AddModelError("ConfirmPassword", "رمز عبور جدید و تکرار آن یکسان نیستند.");
                return View(model);
            }

            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetResult = await _userManager.ResetPasswordAsync(user, resetToken, model.NewPassword);

            if (resetResult.Succeeded)
            {
                _memoryCache.Remove($"pwd_reset_flow_{model.Token}");
                await _userManager.UpdateSecurityStampAsync(user);
                await _userManager.ResetAccessFailedCountAsync(user);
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
