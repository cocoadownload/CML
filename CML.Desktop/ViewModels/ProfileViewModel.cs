using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CML.Desktop.Infrastructure;
using CML.Desktop.Services;
using CML.Helpers;
using CML.Models;
using CML.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace CML.Desktop.ViewModels
{
    public sealed class ProfileViewModel : ObservableObject
    {
        private readonly Action<string> _notifySuccess;
        private readonly Action<string> _notifyError;

        private readonly DispatcherTimer _emailOtpTimer;
        private readonly DispatcherTimer _phoneOtpTimer;

        private string? _pendingProfileImagePath;
        private BitmapImage? _previewBitmap;

        private string? _activeEmailOtp;
        private string? _activeEmailTarget;
        private DateTime? _emailOtpExpiresAtUtc;
        private DateTime? _emailCooldownUntilUtc;
        private int _emailOtpFailedAttempts;

        private string? _activePhoneOtp;
        private string? _activePhoneTarget;
        private DateTime? _phoneOtpExpiresAtUtc;
        private DateTime? _phoneCooldownUntilUtc;
        private int _phoneOtpFailedAttempts;

        private int _selectedTabIndex;
        private bool _isBusy;
        private string _username = string.Empty;
        private string _firstName = string.Empty;
        private string _lastName = string.Empty;
        private string _nationalCode = string.Empty;
        private string _email = string.Empty;
        private string _phoneNumber = string.Empty;
        private string _roleName = string.Empty;
        private bool _emailConfirmed;
        private bool _phoneNumberConfirmed;
        private bool _isAdminAccount;

        private string _emailOtpInput = string.Empty;
        private bool _isEmailOtpPending;
        private string _emailOtpCountdownText = string.Empty;

        private string _phoneOtpInput = string.Empty;
        private bool _isPhoneOtpPending;
        private string _phoneOtpCountdownText = string.Empty;

        private string _currentPassword = string.Empty;
        private string _newPassword = string.Empty;
        private string _confirmPassword = string.Empty;

        public event Action? ClearPasswordInputsRequested;

        public int SelectedTabIndex
        {
            get => _selectedTabIndex;
            set => SetProperty(ref _selectedTabIndex, value);
        }

        public bool IsBusy
        {
            get => _isBusy;
            set => SetProperty(ref _isBusy, value);
        }

        public BitmapImage? PreviewBitmap
        {
            get => _previewBitmap;
            set => SetProperty(ref _previewBitmap, value);
        }

        public string Username
        {
            get => _username;
            set => SetProperty(ref _username, value);
        }

        public string FirstName
        {
            get => _firstName;
            set => SetProperty(ref _firstName, value);
        }

        public string LastName
        {
            get => _lastName;
            set => SetProperty(ref _lastName, value);
        }

        public string NationalCode
        {
            get => _nationalCode;
            set => SetProperty(ref _nationalCode, value);
        }

        public string Email
        {
            get => _email;
            set => SetProperty(ref _email, value);
        }

        public string PhoneNumber
        {
            get => _phoneNumber;
            set => SetProperty(ref _phoneNumber, value);
        }

        public string RoleName
        {
            get => _roleName;
            set => SetProperty(ref _roleName, value);
        }

        public bool EmailConfirmed
        {
            get => _emailConfirmed;
            set => SetProperty(ref _emailConfirmed, value);
        }

        public bool PhoneNumberConfirmed
        {
            get => _phoneNumberConfirmed;
            set => SetProperty(ref _phoneNumberConfirmed, value);
        }

        public bool IsAdminAccount
        {
            get => _isAdminAccount;
            set => SetProperty(ref _isAdminAccount, value);
        }

        public string EmailOtpInput
        {
            get => _emailOtpInput;
            set => SetProperty(ref _emailOtpInput, value);
        }

        public bool IsEmailOtpPending
        {
            get => _isEmailOtpPending;
            set => SetProperty(ref _isEmailOtpPending, value);
        }

        public string EmailOtpCountdownText
        {
            get => _emailOtpCountdownText;
            set => SetProperty(ref _emailOtpCountdownText, value);
        }

        public string PhoneOtpInput
        {
            get => _phoneOtpInput;
            set => SetProperty(ref _phoneOtpInput, value);
        }

        public bool IsPhoneOtpPending
        {
            get => _isPhoneOtpPending;
            set => SetProperty(ref _isPhoneOtpPending, value);
        }

        public string PhoneOtpCountdownText
        {
            get => _phoneOtpCountdownText;
            set => SetProperty(ref _phoneOtpCountdownText, value);
        }

        public string CurrentPassword
        {
            get => _currentPassword;
            set => SetProperty(ref _currentPassword, value);
        }

        public string NewPassword
        {
            get => _newPassword;
            set => SetProperty(ref _newPassword, value);
        }

        public string ConfirmPassword
        {
            get => _confirmPassword;
            set => SetProperty(ref _confirmPassword, value);
        }

        public RelayCommand PickProfilePictureCommand { get; }
        public AsyncRelayCommand SaveProfileCommand { get; }
        public AsyncRelayCommand SendEmailOtpCommand { get; }
        public AsyncRelayCommand VerifyEmailOtpCommand { get; }
        public AsyncRelayCommand SendPhoneOtpCommand { get; }
        public AsyncRelayCommand VerifyPhoneOtpCommand { get; }
        public AsyncRelayCommand ChangePasswordCommand { get; }

        public ProfileViewModel(Action<string> notifySuccess, Action<string> notifyError)
        {
            _notifySuccess = notifySuccess;
            _notifyError = notifyError;

            _emailOtpTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _emailOtpTimer.Tick += (_, _) => UpdateEmailOtpCountdown();

            _phoneOtpTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _phoneOtpTimer.Tick += (_, _) => UpdatePhoneOtpCountdown();

            PickProfilePictureCommand = new RelayCommand(PickProfilePicture);
            SaveProfileCommand = new AsyncRelayCommand(SaveProfileAsync, () => !IsBusy);
            SendEmailOtpCommand = new AsyncRelayCommand(SendEmailOtpAsync, () => !IsBusy);
            VerifyEmailOtpCommand = new AsyncRelayCommand(VerifyEmailOtpAsync, () => !IsBusy);
            SendPhoneOtpCommand = new AsyncRelayCommand(SendPhoneOtpAsync, () => !IsBusy);
            VerifyPhoneOtpCommand = new AsyncRelayCommand(VerifyPhoneOtpAsync, () => !IsBusy);
            ChangePasswordCommand = new AsyncRelayCommand(ChangePasswordAsync, () => !IsBusy);
        }

        public async Task LoadAsync(int initialTabIndex = 0)
        {
            SelectedTabIndex = initialTabIndex;
            _pendingProfileImagePath = null;
            IsEmailOtpPending = false;
            IsPhoneOtpPending = false;
            _emailOtpTimer.Stop();
            _phoneOtpTimer.Stop();

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            await session.RefreshCurrentUserAsync();
            var user = session.CurrentUser;
            if (user == null) return;

            Username = user.UserName ?? string.Empty;
            FirstName = user.FirstName;
            LastName = user.LastName;
            NationalCode = user.NationalCode ?? string.Empty;
            Email = user.Email ?? string.Empty;
            PhoneNumber = user.PhoneNumber ?? string.Empty;
            EmailConfirmed = user.EmailConfirmed;
            PhoneNumberConfirmed = user.PhoneNumberConfirmed;
            RoleName = session.RoleDisplay;
            IsAdminAccount = string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase);
            PreviewBitmap = session.ProfileBitmap;
        }

        private void PickProfilePicture()
        {
            var dlg = new OpenFileDialog
            {
                Title = "انتخاب تصویر پروفایل",
                Filter = "تصاویر (JPG, PNG)|*.jpg;*.jpeg;*.png"
            };
            if (dlg.ShowDialog() != true) return;

            var check = AttachmentSecurityHelper.ValidateProfileImageFile(dlg.FileName);
            if (!check.IsValid)
            {
                _notifyError(check.ErrorMessage ?? "تصویر نامعتبر است.");
                return;
            }

            _pendingProfileImagePath = dlg.FileName;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(dlg.FileName, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                PreviewBitmap = bmp;
            }
            catch
            {
                _notifyError("امکان پیش‌نمایش تصویر انتخاب‌شده وجود ندارد.");
            }
        }

        private async Task SaveProfileAsync()
        {
            if (string.IsNullOrWhiteSpace(FirstName) || string.IsNullOrWhiteSpace(LastName) || string.IsNullOrWhiteSpace(Username))
            {
                _notifyError("نام، نام خانوادگی و نام کاربری الزامی است.");
                return;
            }

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var storage = DesktopServiceHost.Services.GetRequiredService<DesktopStorageService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(currentUser.Id);
                if (user == null)
                {
                    _notifyError("حساب کاربری یافت نشد.");
                    return;
                }

                var trimmedUsername = Username.Trim();
                if (string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(trimmedUsername, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    _notifyError("نام کاربری مدیر کل (admin) قابل تغییر نیست.");
                    return;
                }
                if (!string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(trimmedUsername, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    _notifyError("استفاده از نام کاربری رزروشده admin مجاز نیست.");
                    return;
                }

                if (!string.Equals(user.UserName, trimmedUsername, StringComparison.OrdinalIgnoreCase))
                {
                    var dupUser = await userManager.FindByNameAsync(trimmedUsername);
                    if (dupUser != null && dupUser.Id != user.Id)
                    {
                        _notifyError("این نام کاربری توسط کاربر دیگری ثبت شده است.");
                        return;
                    }
                }

                var trimmedNational = string.IsNullOrWhiteSpace(NationalCode) ? null : NationalCode.Trim();
                if (!string.IsNullOrEmpty(trimmedNational) &&
                    !string.Equals(user.NationalCode, trimmedNational, StringComparison.OrdinalIgnoreCase))
                {
                    bool dupNat = await userManager.Users.AnyAsync(u => u.Id != user.Id && u.NationalCode == trimmedNational);
                    if (dupNat)
                    {
                        _notifyError("این کد ملی توسط کاربر دیگری ثبت شده است.");
                        return;
                    }
                }

                if (!string.IsNullOrWhiteSpace(_pendingProfileImagePath))
                {
                    user.ProfilePicture = await storage.SaveProfileImageAsync(_pendingProfileImagePath, user.ProfilePicture);
                    _pendingProfileImagePath = null;
                }

                var trimmedEmail = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim();
                var trimmedPhone = string.IsNullOrWhiteSpace(PhoneNumber) ? null : PhoneNumber.Trim();

                if (!string.Equals(user.Email, trimmedEmail, StringComparison.OrdinalIgnoreCase))
                {
                    user.EmailConfirmed = false;
                    IsEmailOtpPending = false;
                    _activeEmailOtp = null;
                }
                if (!string.Equals(user.PhoneNumber, trimmedPhone, StringComparison.OrdinalIgnoreCase))
                {
                    user.PhoneNumberConfirmed = false;
                    IsPhoneOtpPending = false;
                    _activePhoneOtp = null;
                }

                user.FirstName = FirstName.Trim();
                user.LastName = LastName.Trim();
                user.NationalCode = trimmedNational;
                user.Email = trimmedEmail;
                user.NormalizedEmail = trimmedEmail?.ToUpperInvariant();
                user.PhoneNumber = trimmedPhone;
                user.UserName = trimmedUsername;
                user.NormalizedUserName = trimmedUsername.ToUpperInvariant();

                var result = await userManager.UpdateAsync(user);
                if (!result.Succeeded)
                {
                    _notifyError(string.Join(" | ", result.Errors.Select(e => e.Description)));
                    return;
                }

                await session.RefreshCurrentUserAsync();
                EmailConfirmed = user.EmailConfirmed;
                PhoneNumberConfirmed = user.PhoneNumberConfirmed;
                PreviewBitmap = session.ProfileBitmap;
                _notifySuccess("مشخصات کاربری با موفقیت به‌روزرسانی شد.");
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در ذخیره پروفایل: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task SendEmailOtpAsync()
        {
            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var user = session.CurrentUser;
            if (user == null) return;

            if (string.IsNullOrWhiteSpace(user.Email))
            {
                _notifyError("لطفاً ابتدا ایمیل خود را وارد کرده و مشخصات را ذخیره نمایید.");
                return;
            }
            if (_emailCooldownUntilUtc.HasValue && DateTime.UtcNow < _emailCooldownUntilUtc.Value)
            {
                _notifyError("لطفاً حداقل ۶۰ ثانیه پیش از درخواست مجدد صبر کنید.");
                return;
            }

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();

                var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                var safeName = HtmlEncoder.Default.Encode($"{user.FirstName} {user.LastName}".Trim());
                var body = $"<div dir='rtl' style='font-family:Tahoma,sans-serif;padding:20px;border:1px solid #e0e0e0;border-radius:8px;'>" +
                           $"<h3>تایید آدرس ایمیل در سامانه CML</h3>" +
                           $"<p>کاربر گرامی {safeName}،</p>" +
                           $"<p>کد تایید شما: <b style='font-size:22px;color:#0d6efd;letter-spacing:4px;'>{code}</b></p>" +
                           $"<p style='color:#6c757d;font-size:13px;'>این کد به مدت ۳ دقیقه دارای اعتبار است.</p></div>";

                if (!await emailService.SendEmailAsync(user.Email, "کد تایید ایمیل در سامانه CML", body))
                {
                    _notifyError("خطا در ارسال ایمیل. لطفاً از فعال بودن میل‌سرور در تنظیمات سامانه مطمئن شوید.");
                    return;
                }

                _activeEmailOtp = code;
                _activeEmailTarget = user.Email;
                _emailOtpExpiresAtUtc = DateTime.UtcNow.AddMinutes(3);
                _emailCooldownUntilUtc = DateTime.UtcNow.AddSeconds(60);
                _emailOtpFailedAttempts = 0;
                EmailOtpInput = string.Empty;
                IsEmailOtpPending = true;
                _emailOtpTimer.Start();
                UpdateEmailOtpCountdown();
                _notifySuccess($"کد تایید ۶ رقمی به ایمیل {user.Email} ارسال شد.");
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در ارسال کد تایید ایمیل: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task VerifyEmailOtpAsync()
        {
            if (string.IsNullOrWhiteSpace(EmailOtpInput))
            {
                _notifyError("لطفاً کد تایید را وارد نمایید.");
                return;
            }

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            if (_emailOtpExpiresAtUtc == null || DateTime.UtcNow > _emailOtpExpiresAtUtc.Value || string.IsNullOrEmpty(_activeEmailOtp))
            {
                IsEmailOtpPending = false;
                _emailOtpTimer.Stop();
                _notifyError("کد تایید منقضی شده است. لطفاً مجدداً درخواست کنید.");
                return;
            }

            if (!string.Equals(_activeEmailTarget, currentUser.Email, StringComparison.OrdinalIgnoreCase))
            {
                IsEmailOtpPending = false;
                _emailOtpTimer.Stop();
                _notifyError("آدرس ایمیل تغییر کرده است. لطفاً کد جدید درخواست نمایید.");
                return;
            }

            if (EmailOtpInput.Trim() != _activeEmailOtp)
            {
                _emailOtpFailedAttempts++;
                if (_emailOtpFailedAttempts >= 5)
                {
                    IsEmailOtpPending = false;
                    _activeEmailOtp = null;
                    _emailOtpTimer.Stop();
                    _notifyError("تعداد تلاش‌های ناموفق بیش از حد مجاز است.");
                    return;
                }
                _notifyError($"کد تایید نادرست است ({5 - _emailOtpFailedAttempts} تلاش باقی‌مانده).");
                return;
            }

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(currentUser.Id);
                if (user != null)
                {
                    user.EmailConfirmed = true;
                    await userManager.UpdateAsync(user);
                }

                await session.RefreshCurrentUserAsync();
                EmailConfirmed = true;
                IsEmailOtpPending = false;
                _activeEmailOtp = null;
                _emailOtpTimer.Stop();
                _notifySuccess("ایمیل شما با موفقیت تایید شد.");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task SendPhoneOtpAsync()
        {
            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var user = session.CurrentUser;
            if (user == null) return;

            if (string.IsNullOrWhiteSpace(user.PhoneNumber))
            {
                _notifyError("لطفاً ابتدا شماره موبایل خود را وارد کرده و مشخصات را ذخیره نمایید.");
                return;
            }
            if (_phoneCooldownUntilUtc.HasValue && DateTime.UtcNow < _phoneCooldownUntilUtc.Value)
            {
                _notifyError("لطفاً حداقل ۶۰ ثانیه پیش از درخواست مجدد صبر کنید.");
                return;
            }

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var smsService = scope.ServiceProvider.GetRequiredService<ISmsService>();
                var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                var message = $"کد تایید شماره موبایل در سامانه CML:\n{code}\nاعتبار: ۳ دقیقه";

                if (!await smsService.SendSmsAsync(user.PhoneNumber, message))
                {
                    _notifyError("خطا در ارسال پیامک. لطفاً از فعال بودن پنل پیامک در تنظیمات سامانه مطمئن شوید.");
                    return;
                }

                _activePhoneOtp = code;
                _activePhoneTarget = user.PhoneNumber;
                _phoneOtpExpiresAtUtc = DateTime.UtcNow.AddMinutes(3);
                _phoneCooldownUntilUtc = DateTime.UtcNow.AddSeconds(60);
                _phoneOtpFailedAttempts = 0;
                PhoneOtpInput = string.Empty;
                IsPhoneOtpPending = true;
                _phoneOtpTimer.Start();
                UpdatePhoneOtpCountdown();
                _notifySuccess($"کد تایید ۶ رقمی به شماره {user.PhoneNumber} ارسال شد.");
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در ارسال پیامک تایید: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task VerifyPhoneOtpAsync()
        {
            if (string.IsNullOrWhiteSpace(PhoneOtpInput))
            {
                _notifyError("لطفاً کد تایید را وارد نمایید.");
                return;
            }

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            if (_phoneOtpExpiresAtUtc == null || DateTime.UtcNow > _phoneOtpExpiresAtUtc.Value || string.IsNullOrEmpty(_activePhoneOtp))
            {
                IsPhoneOtpPending = false;
                _phoneOtpTimer.Stop();
                _notifyError("کد تایید منقضی شده است.");
                return;
            }

            if (!string.Equals(_activePhoneTarget, currentUser.PhoneNumber, StringComparison.OrdinalIgnoreCase))
            {
                IsPhoneOtpPending = false;
                _phoneOtpTimer.Stop();
                _notifyError("شماره موبایل تغییر کرده است. لطفاً کد جدید درخواست نمایید.");
                return;
            }

            if (PhoneOtpInput.Trim() != _activePhoneOtp)
            {
                _phoneOtpFailedAttempts++;
                if (_phoneOtpFailedAttempts >= 5)
                {
                    IsPhoneOtpPending = false;
                    _activePhoneOtp = null;
                    _phoneOtpTimer.Stop();
                    _notifyError("تعداد تلاش‌های ناموفق بیش از حد مجاز است.");
                    return;
                }
                _notifyError($"کد تایید نادرست است ({5 - _phoneOtpFailedAttempts} تلاش باقی‌مانده).");
                return;
            }

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(currentUser.Id);
                if (user != null)
                {
                    user.PhoneNumberConfirmed = true;
                    await userManager.UpdateAsync(user);
                }

                await session.RefreshCurrentUserAsync();
                PhoneNumberConfirmed = true;
                IsPhoneOtpPending = false;
                _activePhoneOtp = null;
                _phoneOtpTimer.Stop();
                _notifySuccess("شماره موبایل شما با موفقیت تایید شد.");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ChangePasswordAsync()
        {
            if (string.IsNullOrWhiteSpace(CurrentPassword) || string.IsNullOrWhiteSpace(NewPassword))
            {
                _notifyError("لطفاً رمز عبور فعلی و رمز عبور جدید را وارد کنید.");
                return;
            }

            if (NewPassword.Length < 8 || !Regex.IsMatch(NewPassword, "[a-z]") || !Regex.IsMatch(NewPassword, "[0-9]"))
            {
                _notifyError("رمز عبور جدید باید حداقل ۸ کاراکتر و شامل حروف کوچک انگلیسی و عدد باشد.");
                return;
            }

            if (NewPassword != ConfirmPassword)
            {
                _notifyError("رمز عبور جدید و تکرار آن یکسان نیستند.");
                return;
            }

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(currentUser.Id);
                if (user == null)
                {
                    _notifyError("کاربر یافت نشد.");
                    return;
                }

                var result = await userManager.ChangePasswordAsync(user, CurrentPassword, NewPassword);
                if (!result.Succeeded)
                {
                    var errText = result.Errors.Any(e => e.Code == "PasswordMismatch")
                        ? "رمز عبور فعلی اشتباه است."
                        : string.Join(" | ", result.Errors.Select(e => e.Description));
                    _notifyError(errText);
                    return;
                }

                await userManager.UpdateSecurityStampAsync(user);
                CurrentPassword = string.Empty;
                NewPassword = string.Empty;
                ConfirmPassword = string.Empty;
                ClearPasswordInputsRequested?.Invoke();
                _notifySuccess("رمز عبور با موفقیت تغییر یافت.");
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در تغییر رمز عبور: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void UpdateEmailOtpCountdown()
        {
            if (_emailOtpExpiresAtUtc == null) return;
            var rem = _emailOtpExpiresAtUtc.Value - DateTime.UtcNow;
            if (rem <= TimeSpan.Zero)
            {
                EmailOtpCountdownText = "منقضی شد";
                _emailOtpTimer.Stop();
                return;
            }
            EmailOtpCountdownText = $"{rem.Minutes:00}:{rem.Seconds:00}";
        }

        private void UpdatePhoneOtpCountdown()
        {
            if (_phoneOtpExpiresAtUtc == null) return;
            var rem = _phoneOtpExpiresAtUtc.Value - DateTime.UtcNow;
            if (rem <= TimeSpan.Zero)
            {
                PhoneOtpCountdownText = "منقضی شد";
                _phoneOtpTimer.Stop();
                return;
            }
            PhoneOtpCountdownText = $"{rem.Minutes:00}:{rem.Seconds:00}";
        }
    }
}
