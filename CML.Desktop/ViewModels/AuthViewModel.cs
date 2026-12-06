using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Windows.Threading;
using CML.Context;
using CML.Data;
using CML.Desktop.Infrastructure;
using CML.Desktop.Services;
using CML.Models;
using CML.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Desktop.ViewModels
{
    public enum AuthScreenMode
    {
        Login,
        ForgotPassword,
        ResetPassword,
        ConnectionSettings
    }

    public sealed class AuthViewModel : ObservableObject
    {
        private readonly DispatcherTimer _otpTimer;
        private DateTime? _otpExpiresAtUtc;
        private string? _activeOtpCode;
        private string? _resetUserId;
        private string _activeRecoveryMethod = "Direct";
        private int _failedResetAttempts;

        private AuthScreenMode _currentScreen = AuthScreenMode.Login;
        private bool _isBusy;
        private string? _errorMessage;
        private string? _successMessage;

        // Login fields
        private string _username = string.Empty;
        private string _password = string.Empty;
        private bool _showPassword;

        // Connection settings fields
        private string _connectionString = string.Empty;
        private string _storageBasePath = string.Empty;
        private string? _connectionTestStatus;
        private bool _connectionTestSuccess;

        // Forgot / Reset Password fields
        private string _forgotUsername = string.Empty;
        private string _forgotNationalCode = string.Empty;
        private bool _isEmailEnabled;
        private bool _isSmsEnabled;
        private string _selectedRecoveryMethod = "Direct";

        private string _resetCode = string.Empty;
        private string _verifyNationalCode = string.Empty;
        private string _verifyEmail = string.Empty;
        private string _verifyPhone = string.Empty;
        private string _newPassword = string.Empty;
        private string _confirmPassword = string.Empty;
        private string _maskedDestination = string.Empty;
        private string _otpCountdownText = string.Empty;

        public event Action? LoginSucceeded;

        public AuthScreenMode CurrentScreen
        {
            get => _currentScreen;
            set
            {
                if (SetProperty(ref _currentScreen, value))
                {
                    OnPropertyChanged(nameof(IsLoginScreen));
                    OnPropertyChanged(nameof(IsForgotScreen));
                    OnPropertyChanged(nameof(IsResetScreen));
                    OnPropertyChanged(nameof(IsConnectionScreen));
                }
            }
        }

        public bool IsLoginScreen => CurrentScreen == AuthScreenMode.Login;
        public bool IsForgotScreen => CurrentScreen == AuthScreenMode.ForgotPassword;
        public bool IsResetScreen => CurrentScreen == AuthScreenMode.ResetPassword;
        public bool IsConnectionScreen => CurrentScreen == AuthScreenMode.ConnectionSettings;

        public bool IsBusy
        {
            get => _isBusy;
            set => SetProperty(ref _isBusy, value);
        }

        public string? ErrorMessage
        {
            get => _errorMessage;
            set => SetProperty(ref _errorMessage, value);
        }

        public string? SuccessMessage
        {
            get => _successMessage;
            set => SetProperty(ref _successMessage, value);
        }

        public string Username
        {
            get => _username;
            set => SetProperty(ref _username, value);
        }

        public string Password
        {
            get => _password;
            set => SetProperty(ref _password, value);
        }

        public bool ShowPassword
        {
            get => _showPassword;
            set => SetProperty(ref _showPassword, value);
        }

        public string ConnectionString
        {
            get => _connectionString;
            set => SetProperty(ref _connectionString, value);
        }

        public string StorageBasePath
        {
            get => _storageBasePath;
            set => SetProperty(ref _storageBasePath, value);
        }

        public string? ConnectionTestStatus
        {
            get => _connectionTestStatus;
            set => SetProperty(ref _connectionTestStatus, value);
        }

        public bool ConnectionTestSuccess
        {
            get => _connectionTestSuccess;
            set => SetProperty(ref _connectionTestSuccess, value);
        }

        public string ForgotUsername
        {
            get => _forgotUsername;
            set => SetProperty(ref _forgotUsername, value);
        }

        public string ForgotNationalCode
        {
            get => _forgotNationalCode;
            set => SetProperty(ref _forgotNationalCode, value);
        }

        public bool IsEmailEnabled
        {
            get => _isEmailEnabled;
            private set
            {
                if (SetProperty(ref _isEmailEnabled, value))
                    OnPropertyChanged(nameof(IsDirectAllowed));
            }
        }

        public bool IsSmsEnabled
        {
            get => _isSmsEnabled;
            private set
            {
                if (SetProperty(ref _isSmsEnabled, value))
                    OnPropertyChanged(nameof(IsDirectAllowed));
            }
        }

        public bool IsDirectAllowed => !IsEmailEnabled && !IsSmsEnabled;

        public string SelectedRecoveryMethod
        {
            get => _selectedRecoveryMethod;
            set
            {
                if (SetProperty(ref _selectedRecoveryMethod, value))
                {
                    OnPropertyChanged(nameof(IsEmailMethodSelected));
                    OnPropertyChanged(nameof(IsSmsMethodSelected));
                    OnPropertyChanged(nameof(IsDirectMethodSelected));
                }
            }
        }

        public bool IsEmailMethodSelected
        {
            get => SelectedRecoveryMethod == "Email";
            set { if (value) SelectedRecoveryMethod = "Email"; }
        }

        public bool IsSmsMethodSelected
        {
            get => SelectedRecoveryMethod == "Sms";
            set { if (value) SelectedRecoveryMethod = "Sms"; }
        }

        public bool IsDirectMethodSelected
        {
            get => SelectedRecoveryMethod == "Direct";
            set { if (value) SelectedRecoveryMethod = "Direct"; }
        }

        public bool IsOtpResetMethod => _activeRecoveryMethod is "Email" or "Sms";
        public bool IsDirectResetMethod => _activeRecoveryMethod == "Direct";

        public string ResetCode
        {
            get => _resetCode;
            set => SetProperty(ref _resetCode, value);
        }

        public string VerifyNationalCode
        {
            get => _verifyNationalCode;
            set => SetProperty(ref _verifyNationalCode, value);
        }

        public string VerifyEmail
        {
            get => _verifyEmail;
            set => SetProperty(ref _verifyEmail, value);
        }

        public string VerifyPhone
        {
            get => _verifyPhone;
            set => SetProperty(ref _verifyPhone, value);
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

        public string MaskedDestination
        {
            get => _maskedDestination;
            set => SetProperty(ref _maskedDestination, value);
        }

        public string OtpCountdownText
        {
            get => _otpCountdownText;
            set => SetProperty(ref _otpCountdownText, value);
        }

        public AsyncRelayCommand LoginCommand { get; }
        public AsyncRelayCommand OpenForgotCommand { get; }
        public RelayCommand OpenConnectionCommand { get; }
        public RelayCommand BackToLoginCommand { get; }
        public AsyncRelayCommand TestConnectionCommand { get; }
        public AsyncRelayCommand SaveConnectionCommand { get; }
        public AsyncRelayCommand SubmitForgotCommand { get; }
        public AsyncRelayCommand SubmitResetCommand { get; }

        public AuthViewModel(string? initialDbWarning = null)
        {
            var localCfg = DesktopConfigStore.Load();
            Username = localCfg.LastUsername ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(initialDbWarning))
            {
                ErrorMessage = $"خطا در اتصال اولیه به پایگاه داده PostgreSQL. لطفاً تنظیمات اتصال را بررسی کنید.\n({initialDbWarning})";
            }

            LoadConnectionFields();

            _otpTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _otpTimer.Tick += (_, _) => UpdateOtpCountdown();

            LoginCommand = new AsyncRelayCommand(LoginAsync, () => !IsBusy);
            OpenForgotCommand = new AsyncRelayCommand(OpenForgotAsync, () => !IsBusy);
            OpenConnectionCommand = new RelayCommand(OpenConnection);
            BackToLoginCommand = new RelayCommand(() =>
            {
                ClearMessages();
                _otpTimer.Stop();
                CurrentScreen = AuthScreenMode.Login;
            });
            TestConnectionCommand = new AsyncRelayCommand(TestConnectionAsync, () => !IsBusy);
            SaveConnectionCommand = new AsyncRelayCommand(SaveConnectionAsync, () => !IsBusy);
            SubmitForgotCommand = new AsyncRelayCommand(SubmitForgotAsync, () => !IsBusy);
            SubmitResetCommand = new AsyncRelayCommand(SubmitResetAsync, () => !IsBusy);
        }

        private void ClearMessages()
        {
            ErrorMessage = null;
            SuccessMessage = null;
            ConnectionTestStatus = null;
        }

        private void LoadConnectionFields()
        {
            var localCfg = DesktopConfigStore.Load();
            var appCfg = DesktopServiceHost.Services.GetRequiredService<IConfiguration>();
            var storage = DesktopServiceHost.Services.GetRequiredService<DesktopStorageService>();

            ConnectionString = !string.IsNullOrWhiteSpace(localCfg.ConnectionString)
                ? localCfg.ConnectionString
                : (appCfg.GetConnectionString("CMLDBConnection") ?? string.Empty);

            StorageBasePath = !string.IsNullOrWhiteSpace(localCfg.StorageBasePath)
                ? localCfg.StorageBasePath
                : storage.GetStorageRoot();
        }

        private async Task LoginAsync()
        {
            ClearMessages();
            if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
            {
                ErrorMessage = "لطفاً نام کاربری و رمز عبور را وارد نمایید.";
                return;
            }

            IsBusy = true;
            try
            {
                var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
                var themeManager = DesktopServiceHost.Services.GetRequiredService<DesktopThemeManager>();

                var (success, error) = await session.LoginAsync(Username, Password);
                if (!success)
                {
                    ErrorMessage = error ?? "خطا در ورود به سیستم.";
                    return;
                }

                if (session.CurrentUser != null)
                {
                    await themeManager.LoadForUserAsync(session.CurrentUser.Id);
                }

                Password = string.Empty;
                LoginSucceeded?.Invoke();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"خطا در ارتباط با پایگاه داده: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void OpenConnection()
        {
            ClearMessages();
            LoadConnectionFields();
            CurrentScreen = AuthScreenMode.ConnectionSettings;
        }

        private async Task TestConnectionAsync()
        {
            ClearMessages();
            if (string.IsNullOrWhiteSpace(ConnectionString))
            {
                ConnectionTestStatus = "رشته اتصال (Connection String) نباید خالی باشد.";
                ConnectionTestSuccess = false;
                return;
            }

            IsBusy = true;
            try
            {
                var options = new DbContextOptionsBuilder<AppDbContext>()
                    .UseNpgsql(ConnectionString.Trim())
                    .Options;

                await using var db = new AppDbContext(options);
                var canConnect = await db.Database.CanConnectAsync();
                ConnectionTestSuccess = canConnect;
                ConnectionTestStatus = canConnect
                    ? "ارتباط با پایگاه داده PostgreSQL با موفقیت برقرار شد."
                    : "امکان برقراری ارتباط با پایگاه داده وجود ندارد.";
            }
            catch (Exception ex)
            {
                ConnectionTestSuccess = false;
                ConnectionTestStatus = $"خطای اتصال: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task SaveConnectionAsync()
        {
            ClearMessages();
            if (string.IsNullOrWhiteSpace(ConnectionString))
            {
                ErrorMessage = "لطفاً رشته اتصال PostgreSQL را وارد کنید.";
                return;
            }

            IsBusy = true;
            try
            {
                var cfg = DesktopConfigStore.Load();
                cfg.ConnectionString = ConnectionString.Trim();
                cfg.StorageBasePath = string.IsNullOrWhiteSpace(StorageBasePath) ? null : StorageBasePath.Trim();
                DesktopConfigStore.Save(cfg);

                DesktopServiceHost.Build();
                var themeManager = DesktopServiceHost.Services.GetRequiredService<DesktopThemeManager>();
                themeManager.LoadCachedTheme();

                await DbInitializer.InitializeAsync(DesktopServiceHost.Services);
                SuccessMessage = "تنظیمات اتصال با موفقیت ذخیره و پایگاه داده بررسی شد.";
                CurrentScreen = AuthScreenMode.Login;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"تنظیمات ذخیره شد اما اتصال به پایگاه داده با خطا مواجه شد: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task OpenForgotAsync()
        {
            ClearMessages();
            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                var smsService = scope.ServiceProvider.GetRequiredService<ISmsService>();
                IsEmailEnabled = emailService.IsConfigured;
                IsSmsEnabled = smsService.IsConfigured;
                SelectedRecoveryMethod = IsEmailEnabled ? "Email" : (IsSmsEnabled ? "Sms" : "Direct");
                ForgotUsername = Username;
                ForgotNationalCode = string.Empty;
                CurrentScreen = AuthScreenMode.ForgotPassword;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"خطا در بررسی تنظیمات بازیابی رمز: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
            await Task.CompletedTask;
        }

        private async Task SubmitForgotAsync()
        {
            ClearMessages();
            if (string.IsNullOrWhiteSpace(ForgotUsername) || string.IsNullOrWhiteSpace(ForgotNationalCode))
            {
                ErrorMessage = "نام کاربری و کد ملی الزامی است.";
                return;
            }

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                var smsService = scope.ServiceProvider.GetRequiredService<ISmsService>();

                IsEmailEnabled = emailService.IsConfigured;
                IsSmsEnabled = smsService.IsConfigured;

                if (SelectedRecoveryMethod == "Direct" && (IsEmailEnabled || IsSmsEnabled))
                {
                    ErrorMessage = "با توجه به فعال بودن سرویس ایمیل یا پیامک، بازیابی مستقیم غیرفعال است.";
                    return;
                }

                var user = await userManager.FindByNameAsync(ForgotUsername.Trim());
                if (user == null)
                {
                    ErrorMessage = "کاربری با این مشخصات (نام کاربری و کد ملی) یافت نشد.";
                    return;
                }

                var isAdmin = string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase);
                if (isAdmin && (!user.IsActive || user.IsDeleted))
                {
                    user.IsActive = true;
                    user.IsDeleted = false;
                    await userManager.UpdateAsync(user);
                }

                if (user.IsDeleted || !string.Equals(user.NationalCode, ForgotNationalCode.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    ErrorMessage = "کاربری با این مشخصات (نام کاربری و کد ملی) یافت نشد.";
                    return;
                }

                if (!user.IsActive)
                {
                    ErrorMessage = "حساب کاربری شما غیرفعال شده است. لطفاً با مدیر سیستم تماس بگیرید.";
                    return;
                }

                _resetUserId = user.Id;
                _failedResetAttempts = 0;
                _activeRecoveryMethod = SelectedRecoveryMethod;
                ResetCode = string.Empty;
                VerifyNationalCode = string.Empty;
                VerifyEmail = string.Empty;
                VerifyPhone = string.Empty;
                NewPassword = string.Empty;
                ConfirmPassword = string.Empty;

                if (SelectedRecoveryMethod == "Email")
                {
                    if (!emailService.IsConfigured)
                    {
                        ErrorMessage = "سرویس ارسال ایمیل (SMTP) غیرفعال یا تنظیم نشده است.";
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(user.Email) || !user.EmailConfirmed)
                    {
                        ErrorMessage = "آدرس ایمیل این حساب ثبت یا تایید نشده است.";
                        return;
                    }

                    var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                    var safeName = HtmlEncoder.Default.Encode($"{user.FirstName} {user.LastName}".Trim());
                    var body = $@"<div dir='rtl' style='font-family:Tahoma,Arial,sans-serif;padding:20px;border:1px solid #eee;border-radius:8px;'>
                        <h2 style='color:#ff9b24;'>سامانه مدیریت نامه‌ها (CML)</h2>
                        <p>سلام {safeName} عزیز،</p>
                        <p>کد یک‌بار مصرف بازیابی رمز عبور:</p>
                        <div style='font-size:26px;font-weight:bold;letter-spacing:5px;color:#ff9b24;padding:10px 0;'>{code}</div>
                        <p style='color:#777;font-size:13px;'>این کد به مدت ۳ دقیقه معتبر است.</p></div>";

                    if (!await emailService.SendEmailAsync(user.Email, "بازیابی رمز عبور سامانه CML", body))
                    {
                        ErrorMessage = "خطا در ارسال ایمیل بازیابی.";
                        return;
                    }

                    _activeOtpCode = code;
                    _otpExpiresAtUtc = DateTime.UtcNow.AddMinutes(3);
                    MaskedDestination = MaskEmail(user.Email);
                    _otpTimer.Start();
                    UpdateOtpCountdown();
                }
                else if (SelectedRecoveryMethod == "Sms")
                {
                    if (!smsService.IsConfigured)
                    {
                        ErrorMessage = "درگاه پیامک غیرفعال یا تنظیم نشده است.";
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(user.PhoneNumber) || !user.PhoneNumberConfirmed)
                    {
                        ErrorMessage = "شماره تماس این حساب ثبت یا تایید نشده است.";
                        return;
                    }

                    var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                    var sms = $"کد بازیابی رمز عبور سامانه CML:\n{code}\nاعتبار: ۳ دقیقه";
                    if (!await smsService.SendSmsAsync(user.PhoneNumber, sms))
                    {
                        ErrorMessage = "خطا در ارسال پیامک بازیابی.";
                        return;
                    }

                    _activeOtpCode = code;
                    _otpExpiresAtUtc = DateTime.UtcNow.AddMinutes(3);
                    MaskedDestination = MaskPhone(user.PhoneNumber);
                    _otpTimer.Start();
                    UpdateOtpCountdown();
                }
                else
                {
                    _activeOtpCode = null;
                    _otpExpiresAtUtc = null;
                    MaskedDestination = string.Empty;
                    OtpCountdownText = string.Empty;
                    _otpTimer.Stop();
                }

                OnPropertyChanged(nameof(IsOtpResetMethod));
                OnPropertyChanged(nameof(IsDirectResetMethod));
                CurrentScreen = AuthScreenMode.ResetPassword;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"خطا در فرآیند بازیابی: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task SubmitResetAsync()
        {
            ClearMessages();
            if (string.IsNullOrWhiteSpace(_resetUserId))
            {
                ErrorMessage = "نشست بازیابی منقضی شده است.";
                CurrentScreen = AuthScreenMode.ForgotPassword;
                return;
            }

            if (string.IsNullOrWhiteSpace(NewPassword) || NewPassword.Length < 8 ||
                !Regex.IsMatch(NewPassword, "[a-z]") || !Regex.IsMatch(NewPassword, "[0-9]"))
            {
                ErrorMessage = "رمز عبور جدید باید حداقل ۸ کاراکتر و شامل حروف کوچک انگلیسی و عدد باشد.";
                return;
            }

            if (NewPassword != ConfirmPassword)
            {
                ErrorMessage = "رمز عبور جدید و تکرار آن یکسان نیستند.";
                return;
            }

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(_resetUserId);
                if (user == null || user.IsDeleted || !user.IsActive)
                {
                    ErrorMessage = "کاربر یافت نشد یا حساب غیرفعال است.";
                    return;
                }

                if (_activeRecoveryMethod is "Email" or "Sms")
                {
                    if (_otpExpiresAtUtc == null || DateTime.UtcNow > _otpExpiresAtUtc.Value)
                    {
                        ErrorMessage = "مهلت ۳ دقیقه‌ای کد تایید به پایان رسیده است.";
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(ResetCode) || ResetCode.Trim() != _activeOtpCode)
                    {
                        _failedResetAttempts++;
                        if (_failedResetAttempts >= 5)
                        {
                            _resetUserId = null;
                            _otpTimer.Stop();
                            ErrorMessage = "تعداد تلاش‌های ناموفق بیش از حد مجاز بوده است. لطفاً درخواست جدید ثبت کنید.";
                            CurrentScreen = AuthScreenMode.ForgotPassword;
                            return;
                        }
                        ErrorMessage = $"کد تایید نادرست است ({5 - _failedResetAttempts} تلاش باقی‌مانده).";
                        return;
                    }
                }
                else
                {
                    bool mismatch =
                        !string.Equals(VerifyNationalCode.Trim(), user.NationalCode, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(VerifyEmail.Trim(), user.Email, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(VerifyPhone.Trim(), user.PhoneNumber, StringComparison.OrdinalIgnoreCase);

                    if (mismatch)
                    {
                        _failedResetAttempts++;
                        if (_failedResetAttempts >= 5)
                        {
                            _resetUserId = null;
                            ErrorMessage = "اطلاعات هویتی بیش از حد مجاز اشتباه وارد شده است.";
                            CurrentScreen = AuthScreenMode.ForgotPassword;
                            return;
                        }
                        ErrorMessage = "کد ملی، ایمیل یا شماره تماس با اطلاعات حساب کاربری مطابقت ندارد.";
                        return;
                    }
                }

                var resetToken = await userManager.GeneratePasswordResetTokenAsync(user);
                var result = await userManager.ResetPasswordAsync(user, resetToken, NewPassword);
                if (!result.Succeeded)
                {
                    ErrorMessage = string.Join(" | ", result.Errors.Select(e => e.Description));
                    return;
                }

                await userManager.UpdateSecurityStampAsync(user);
                await userManager.ResetAccessFailedCountAsync(user);

                _otpTimer.Stop();
                _resetUserId = null;
                Username = user.UserName ?? Username;
                SuccessMessage = "رمز عبور با موفقیت تغییر یافت. اکنون با رمز عبور جدید وارد شوید.";
                CurrentScreen = AuthScreenMode.Login;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"خطا در تغییر رمز عبور: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void UpdateOtpCountdown()
        {
            if (_otpExpiresAtUtc == null)
            {
                OtpCountdownText = string.Empty;
                return;
            }
            var rem = _otpExpiresAtUtc.Value - DateTime.UtcNow;
            if (rem <= TimeSpan.Zero)
            {
                OtpCountdownText = "کد منقضی شد";
                _otpTimer.Stop();
                return;
            }
            OtpCountdownText = $"اعتبار باقی‌مانده: {rem.Minutes:00}:{rem.Seconds:00}";
        }

        private static string MaskEmail(string email)
        {
            var parts = email.Split('@');
            if (parts.Length != 2) return email;
            var name = parts[0];
            var masked = name.Length <= 2 ? name[0] + "***" : name[0] + new string('*', name.Length - 2) + name[^1];
            return $"{masked}@{parts[1]}";
        }

        private static string MaskPhone(string phone)
            => phone.Length < 7 ? phone : $"{phone[..4]}****{phone[^3..]}";
    }
}
