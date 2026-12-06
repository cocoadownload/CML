using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Threading;
using CML.Context;
using CML.Desktop.Infrastructure;
using CML.Desktop.Services;
using CML.Helpers;
using CML.Models;
using CML.Services;
using CML.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Desktop.ViewModels
{
    public sealed class SelectableRoleItem : ObservableObject
    {
        private bool _isSelected;
        public string Name { get; set; } = string.Empty;

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }
    }

    public sealed class SettingsUserRowVM : ObservableObject
    {
        private bool _isSelected;

        public string Id { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string NationalCode { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();
        public string RolesDisplay => Roles.Count > 0 ? string.Join("، ", Roles) : "بدون نقش";
        public int SubordinatesCount { get; set; }
        public string SubordinatesCountPersian => PersianDateHelper.ToPersianDigits(SubordinatesCount.ToString());
        public bool IsActive { get; set; }
        public string StatusText => IsActive ? "فعال" : "غیرفعال";
        public bool IsAdminUser => string.Equals(UserName, "admin", StringComparison.OrdinalIgnoreCase);

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }
    }

    public sealed class SettingsViewModel : ObservableObject
    {
        private readonly Action<string> _notifySuccess;
        private readonly Action<string> _notifyError;

        private readonly DispatcherTimer _emailOtpTimer;
        private readonly DispatcherTimer _smsOtpTimer;

        private int _selectedTabIndex;
        private bool _isBusy;

        // Tab 1: Users
        private string _userSearch = string.Empty;
        private string? _userRoleFilter;
        private string _userStatusFilter = string.Empty;
        private string _userBulkAction = string.Empty;
        private bool _allUsersSelected;

        // Tab 4: Email
        private bool _emailEnabled;
        private string _emailHost = string.Empty;
        private int _emailPort = 587;
        private bool _emailEnableSsl = true;
        private string _emailUserName = string.Empty;
        private string _emailPassword = string.Empty;
        private bool _emailHasSavedPassword;
        private string _emailSenderEmail = string.Empty;
        private string _emailSenderName = "سامانه CML";
        private bool _emailIsVerified;
        private bool _emailVerifiedInSession;
        private bool _isEmailOtpPending;
        private string _emailOtpInput = string.Empty;
        private string _emailOtpCountdown = string.Empty;
        private string? _activeEmailOtp;
        private DateTime? _emailOtpExpiresAtUtc;
        private DateTime? _emailCooldownUntilUtc;
        private int _emailOtpFailedAttempts;

        // Tab 5: SMS
        private bool _smsEnabled;
        private string _smsProvider = "RayganSms";
        private string _smsApiKey = string.Empty;
        private bool _smsHasSavedApiKey;
        private string _smsSenderNumber = string.Empty;
        private bool _smsIsVerified;
        private bool _smsVerifiedInSession;
        private bool _isSmsOtpPending;
        private string _smsOtpInput = string.Empty;
        private string _smsOtpCountdown = string.Empty;
        private string? _activeSmsOtp;
        private DateTime? _smsOtpExpiresAtUtc;
        private DateTime? _smsCooldownUntilUtc;
        private int _smsOtpFailedAttempts;

        public ObservableCollection<SettingsUserRowVM> Users { get; } = new();
        public ObservableCollection<RoleHierarchyNodeVM> OrgTree { get; } = new();
        public ObservableCollection<RoleVM> Roles { get; } = new();
        public ObservableCollection<SelectOptionItem<string?>> RoleFilterOptions { get; } = new();

        public ObservableCollection<SelectOptionItem<string>> StatusFilterOptions { get; } = new()
        {
            new SelectOptionItem<string> { Value = "", Display = "همه وضعیت‌ها" },
            new SelectOptionItem<string> { Value = "active", Display = "فقط فعال" },
            new SelectOptionItem<string> { Value = "inactive", Display = "فقط غیرفعال" }
        };

        public ObservableCollection<SelectOptionItem<string>> UserBulkActions { get; } = new()
        {
            new SelectOptionItem<string> { Value = "", Display = "عملیات گروهی کاربران..." },
            new SelectOptionItem<string> { Value = "activate", Display = "فعال‌سازی انتخاب‌شده‌ها" },
            new SelectOptionItem<string> { Value = "deactivate", Display = "غیرفعال‌سازی انتخاب‌شده‌ها" },
            new SelectOptionItem<string> { Value = "delete", Display = "حذف انتخاب‌شده‌ها" }
        };

        public ObservableCollection<SelectOptionItem<string>> SmsProviders { get; } = new()
        {
            new SelectOptionItem<string> { Value = "RayganSms", Display = "رایگان اس‌ام‌اس (RayganSms.com)" },
            new SelectOptionItem<string> { Value = "SmsIr", Display = "سامانه پیامک (sms.ir)" },
            new SelectOptionItem<string> { Value = "Kavenegar", Display = "کاوه‌نگار (Kavenegar)" },
            new SelectOptionItem<string> { Value = "FarazSMS", Display = "فراز اس‌ام‌اس (FarazSMS / IPPanel)" },
            new SelectOptionItem<string> { Value = "Ghasedak", Display = "قاصدک (Ghasedak)" },
            new SelectOptionItem<string> { Value = "MelliPayamak", Display = "ملی پیامک (MelliPayamak)" }
        };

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

        public string UserSearch
        {
            get => _userSearch;
            set => SetProperty(ref _userSearch, value);
        }

        public string? UserRoleFilter
        {
            get => _userRoleFilter;
            set
            {
                if (SetProperty(ref _userRoleFilter, value))
                    _ = LoadAllAsync();
            }
        }

        public string UserStatusFilter
        {
            get => _userStatusFilter;
            set
            {
                if (SetProperty(ref _userStatusFilter, value))
                    _ = LoadAllAsync();
            }
        }

        public string UserBulkAction
        {
            get => _userBulkAction;
            set => SetProperty(ref _userBulkAction, value);
        }

        public bool AllUsersSelected
        {
            get => _allUsersSelected;
            set
            {
                if (SetProperty(ref _allUsersSelected, value))
                {
                    foreach (var u in Users) u.IsSelected = value;
                    OnPropertyChanged(nameof(SelectedUsersCount));
                }
            }
        }

        public int SelectedUsersCount => Users.Count(u => u.IsSelected);

        // Email Props
        public bool EmailEnabled { get => _emailEnabled; set => SetProperty(ref _emailEnabled, value); }
        public string EmailHost { get => _emailHost; set => SetProperty(ref _emailHost, value); }
        public int EmailPort { get => _emailPort; set => SetProperty(ref _emailPort, value); }
        public bool EmailEnableSsl { get => _emailEnableSsl; set => SetProperty(ref _emailEnableSsl, value); }
        public string EmailUserName { get => _emailUserName; set => SetProperty(ref _emailUserName, value); }
        public string EmailPassword { get => _emailPassword; set => SetProperty(ref _emailPassword, value); }
        public bool EmailHasSavedPassword { get => _emailHasSavedPassword; set => SetProperty(ref _emailHasSavedPassword, value); }
        public string EmailSenderEmail { get => _emailSenderEmail; set => SetProperty(ref _emailSenderEmail, value); }
        public string EmailSenderName { get => _emailSenderName; set => SetProperty(ref _emailSenderName, value); }
        public bool EmailIsVerified { get => _emailIsVerified; set => SetProperty(ref _emailIsVerified, value); }
        public bool IsEmailOtpPending { get => _isEmailOtpPending; set => SetProperty(ref _isEmailOtpPending, value); }
        public string EmailOtpInput { get => _emailOtpInput; set => SetProperty(ref _emailOtpInput, value); }
        public string EmailOtpCountdown { get => _emailOtpCountdown; set => SetProperty(ref _emailOtpCountdown, value); }

        // SMS Props
        public bool SmsEnabled { get => _smsEnabled; set => SetProperty(ref _smsEnabled, value); }
        public string SmsProvider { get => _smsProvider; set => SetProperty(ref _smsProvider, value); }
        public string SmsApiKey { get => _smsApiKey; set => SetProperty(ref _smsApiKey, value); }
        public bool SmsHasSavedApiKey { get => _smsHasSavedApiKey; set => SetProperty(ref _smsHasSavedApiKey, value); }
        public string SmsSenderNumber { get => _smsSenderNumber; set => SetProperty(ref _smsSenderNumber, value); }
        public bool SmsIsVerified { get => _smsIsVerified; set => SetProperty(ref _smsIsVerified, value); }
        public bool IsSmsOtpPending { get => _isSmsOtpPending; set => SetProperty(ref _isSmsOtpPending, value); }
        public string SmsOtpInput { get => _smsOtpInput; set => SetProperty(ref _smsOtpInput, value); }
        public string SmsOtpCountdown { get => _smsOtpCountdown; set => SetProperty(ref _smsOtpCountdown, value); }

        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand ExecuteUserBulkCommand { get; }
        public AsyncRelayCommand<SettingsUserRowVM?> ToggleUserStatusCommand { get; }
        public AsyncRelayCommand<SettingsUserRowVM?> DeleteUserCommand { get; }
        public AsyncRelayCommand<RoleVM?> DeleteRoleCommand { get; }
        public AsyncRelayCommand TestEmailCommand { get; }
        public AsyncRelayCommand SendEmailOtpCommand { get; }
        public RelayCommand VerifyEmailOtpCommand { get; }
        public AsyncRelayCommand SaveEmailSettingsCommand { get; }
        public AsyncRelayCommand TestSmsCommand { get; }
        public AsyncRelayCommand SendSmsOtpCommand { get; }
        public RelayCommand VerifySmsOtpCommand { get; }
        public AsyncRelayCommand SaveSmsSettingsCommand { get; }

        public SettingsViewModel(Action<string> notifySuccess, Action<string> notifyError)
        {
            _notifySuccess = notifySuccess;
            _notifyError = notifyError;

            _emailOtpTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _emailOtpTimer.Tick += (_, _) =>
            {
                if (_emailOtpExpiresAtUtc == null) return;
                var rem = _emailOtpExpiresAtUtc.Value - DateTime.UtcNow;
                if (rem <= TimeSpan.Zero) { EmailOtpCountdown = "منقضی شد"; _emailOtpTimer.Stop(); }
                else EmailOtpCountdown = $"{rem.Minutes:00}:{rem.Seconds:00}";
            };

            _smsOtpTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _smsOtpTimer.Tick += (_, _) =>
            {
                if (_smsOtpExpiresAtUtc == null) return;
                var rem = _smsOtpExpiresAtUtc.Value - DateTime.UtcNow;
                if (rem <= TimeSpan.Zero) { SmsOtpCountdown = "منقضی شد"; _smsOtpTimer.Stop(); }
                else SmsOtpCountdown = $"{rem.Minutes:00}:{rem.Seconds:00}";
            };

            RefreshCommand = new AsyncRelayCommand(LoadAllAsync, () => !IsBusy);
            ExecuteUserBulkCommand = new AsyncRelayCommand(ExecuteUserBulkAsync, () => !IsBusy);
            ToggleUserStatusCommand = new AsyncRelayCommand<SettingsUserRowVM?>(ToggleUserStatusAsync);
            DeleteUserCommand = new AsyncRelayCommand<SettingsUserRowVM?>(DeleteUserAsync);
            DeleteRoleCommand = new AsyncRelayCommand<RoleVM?>(DeleteRoleAsync);

            TestEmailCommand = new AsyncRelayCommand(TestEmailAsync, () => !IsBusy);
            SendEmailOtpCommand = new AsyncRelayCommand(SendEmailOtpAsync, () => !IsBusy);
            VerifyEmailOtpCommand = new RelayCommand(VerifyEmailOtp);
            SaveEmailSettingsCommand = new AsyncRelayCommand(SaveEmailSettingsAsync, () => !IsBusy);

            TestSmsCommand = new AsyncRelayCommand(TestSmsAsync, () => !IsBusy);
            SendSmsOtpCommand = new AsyncRelayCommand(SendSmsOtpAsync, () => !IsBusy);
            VerifySmsOtpCommand = new RelayCommand(VerifySmsOtp);
            SaveSmsSettingsCommand = new AsyncRelayCommand(SaveSmsSettingsAsync, () => !IsBusy);
        }

        public void NotifyExternalSuccess(string msg)
        {
            if (!string.IsNullOrWhiteSpace(msg))
                _notifySuccess(msg);
        }

        public async Task LoadAllAsync()
        {
            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
                var hierarchy = scope.ServiceProvider.GetRequiredService<IUserHierarchyService>();
                var settingsService = scope.ServiceProvider.GetRequiredService<ISystemSettingsService>();

                // 1. Users
                var userQuery = db.Users.AsQueryable();
                if (!string.IsNullOrWhiteSpace(UserSearch))
                {
                    var s = UserSearch.Trim();
                    userQuery = userQuery.Where(u =>
                        (u.UserName != null && u.UserName.Contains(s)) ||
                        u.FirstName.Contains(s) ||
                        u.LastName.Contains(s) ||
                        (u.NationalCode != null && u.NationalCode.Contains(s)) ||
                        (u.PhoneNumber != null && u.PhoneNumber.Contains(s)));
                }
                if (UserStatusFilter == "active")
                    userQuery = userQuery.Where(u => u.IsActive);
                else if (UserStatusFilter == "inactive")
                    userQuery = userQuery.Where(u => !u.IsActive);

                var dbUsers = await userQuery
                    .OrderBy(u => u.UserName == "admin" ? 0 : 1)
                    .ThenBy(u => u.LastName)
                    .ThenBy(u => u.FirstName)
                    .ToListAsync();

                Users.Clear();
                foreach (var u in dbUsers)
                {
                    var uRoles = await userManager.GetRolesAsync(u);
                    if (!string.IsNullOrWhiteSpace(UserRoleFilter) && !uRoles.Contains(UserRoleFilter))
                        continue;

                    var subIds = await hierarchy.GetAllSubordinateUserIdsAsync(u.Id);
                    bool isAdmin = string.Equals(u.UserName, "admin", StringComparison.OrdinalIgnoreCase);

                    var item = new SettingsUserRowVM
                    {
                        Id = u.Id,
                        UserName = u.UserName ?? string.Empty,
                        FullName = $"{u.FirstName} {u.LastName}".Trim(),
                        NationalCode = u.NationalCode ?? "—",
                        PhoneNumber = u.PhoneNumber ?? "—",
                        Roles = uRoles.ToList(),
                        SubordinatesCount = subIds.Count,
                        IsActive = isAdmin || u.IsActive
                    };
                    item.PropertyChanged += (_, args) =>
                    {
                        if (args.PropertyName == nameof(SettingsUserRowVM.IsSelected))
                            OnPropertyChanged(nameof(SelectedUsersCount));
                    };
                    Users.Add(item);
                }
                _allUsersSelected = false;
                OnPropertyChanged(nameof(AllUsersSelected));
                OnPropertyChanged(nameof(SelectedUsersCount));

                // 2. Org Chart
                OrgTree.Clear();
                var tree = await hierarchy.GetRoleHierarchyTreeAsync();
                foreach (var node in tree) OrgTree.Add(node);

                // 3. Roles
                var roles = await roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
                var adminRole = roles.FirstOrDefault(r => r.Name == "مدیر کل");
                var roleHierarchies = await db.RoleHierarchies.AsNoTracking().ToListAsync();
                var rhDict = roleHierarchies.ToDictionary(x => x.RoleId, x => x.ParentRoleId);
                var rolesDict = roles.ToDictionary(r => r.Id, r => r.Name ?? string.Empty);

                RoleFilterOptions.Clear();
                RoleFilterOptions.Add(new SelectOptionItem<string?> { Value = null, Display = "همه نقش‌ها" });

                Roles.Clear();
                foreach (var r in roles)
                {
                    RoleFilterOptions.Add(new SelectOptionItem<string?> { Value = r.Name, Display = r.Name ?? "" });
                    var usersInRole = await userManager.GetUsersInRoleAsync(r.Name ?? "");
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

                    Roles.Add(new RoleVM
                    {
                        Id = r.Id,
                        Name = r.Name ?? string.Empty,
                        UsersCount = usersInRole.Count,
                        ParentRoleId = parentId,
                        ParentRoleName = parentName
                    });
                }

                // 4. Email & SMS Settings
                var emailCfg = await settingsService.GetEmailSettingsAsync();
                EmailEnabled = emailCfg.IsEnabled;
                EmailHost = emailCfg.Host;
                EmailPort = emailCfg.Port <= 0 ? 587 : emailCfg.Port;
                EmailEnableSsl = emailCfg.EnableSsl;
                EmailUserName = emailCfg.UserName;
                EmailPassword = string.Empty;
                EmailHasSavedPassword = !string.IsNullOrWhiteSpace(emailCfg.Password);
                EmailSenderEmail = emailCfg.SenderEmail;
                EmailSenderName = string.IsNullOrWhiteSpace(emailCfg.SenderName) ? "سامانه CML" : emailCfg.SenderName;
                EmailIsVerified = emailCfg.IsVerified;

                var smsCfg = await settingsService.GetSmsSettingsAsync();
                SmsEnabled = smsCfg.IsEnabled;
                SmsProvider = string.IsNullOrWhiteSpace(smsCfg.Provider) || smsCfg.Provider == "Plugin" ? "RayganSms" : smsCfg.Provider;
                SmsApiKey = string.Empty;
                SmsHasSavedApiKey = !string.IsNullOrWhiteSpace(smsCfg.ApiKey);
                SmsSenderNumber = smsCfg.SenderNumber;
                SmsIsVerified = smsCfg.IsVerified;
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در بارگذاری تنظیمات: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ToggleUserStatusAsync(SettingsUserRowVM? row)
        {
            if (row == null) return;
            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            if (currentUser.Id == row.Id)
            {
                _notifyError("شما نمی‌توانید وضعیت حساب کاربری جاری خود را تغییر دهید.");
                return;
            }
            if (row.IsAdminUser)
            {
                _notifyError("امکان غیرفعال‌سازی اکانت اصلی admin وجود ندارد.");
                return;
            }

            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(row.Id);
                if (user == null || user.IsDeleted)
                {
                    _notifyError("کاربر یافت نشد.");
                    return;
                }

                if (!session.IsSupremeAdmin && await userManager.IsInRoleAsync(user, "مدیر کل"))
                {
                    _notifyError("شما مجاز به تغییر وضعیت حساب دارای نقش «مدیر کل» نیستید.");
                    return;
                }

                user.IsActive = !user.IsActive;
                var res = await userManager.UpdateAsync(user);
                if (!res.Succeeded)
                {
                    _notifyError(string.Join(" | ", res.Errors.Select(e => e.Description)));
                    return;
                }
                if (!user.IsActive) await userManager.UpdateSecurityStampAsync(user);

                _notifySuccess($"وضعیت کاربر «{row.FullName}» به «{(user.IsActive ? "فعال" : "غیرفعال")}» تغییر یافت.");
                await LoadAllAsync();
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در تغییر وضعیت کاربر: {ex.Message}");
            }
        }

        private async Task DeleteUserAsync(SettingsUserRowVM? row)
        {
            if (row == null) return;
            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            if (currentUser.Id == row.Id)
            {
                _notifyError("شما نمی‌توانید حساب کاربری جاری خود را حذف کنید.");
                return;
            }
            if (row.IsAdminUser)
            {
                _notifyError("امکان حذف حساب کاربری اصلی admin وجود ندارد.");
                return;
            }

            var confirm = MessageBox.Show(
                $"آیا از حذف کاربر «{row.FullName}» مطمئن هستید؟ (سوابق اسناد بایگانی خواهند ماند)",
                "تایید حذف کاربر",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No,
                MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(row.Id);
                if (user == null || user.IsDeleted)
                {
                    _notifyError("کاربر یافت نشد.");
                    return;
                }
                if (!session.IsSupremeAdmin && await userManager.IsInRoleAsync(user, "مدیر کل"))
                {
                    _notifyError("شما مجاز به حذف حساب دارای نقش «مدیر کل» نیستید.");
                    return;
                }

                user.IsDeleted = true;
                user.IsActive = false;
                var res = await userManager.UpdateAsync(user);
                if (res.Succeeded)
                {
                    await userManager.UpdateSecurityStampAsync(user);
                    _notifySuccess($"کاربر «{row.FullName}» حذف و سوابق وی بایگانی شد.");
                    await LoadAllAsync();
                }
                else
                {
                    _notifyError(string.Join(" | ", res.Errors.Select(e => e.Description)));
                }
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در حذف کاربر: {ex.Message}");
            }
        }

        private async Task ExecuteUserBulkAsync()
        {
            var selectedIds = Users.Where(u => u.IsSelected).Select(u => u.Id).ToList();
            if (selectedIds.Count == 0 || string.IsNullOrWhiteSpace(UserBulkAction))
            {
                _notifyError("حداقل یک کاربر و یک عملیات گروهی را انتخاب کنید.");
                return;
            }

            if (UserBulkAction == "delete")
            {
                var confirm = MessageBox.Show(
                    $"آیا از حذف {selectedIds.Count} کاربر انتخاب‌شده مطمئن هستید؟",
                    "تایید حذف گروهی کاربران",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    MessageBoxResult.No,
                    MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
                if (confirm != MessageBoxResult.Yes) return;
            }

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUserId = session.CurrentUser?.Id;

            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var adminUser = await userManager.FindByNameAsync("admin");
                var superAdminIds = !session.IsSupremeAdmin
                    ? (await userManager.GetUsersInRoleAsync("مدیر کل")).Select(x => x.Id).ToHashSet()
                    : new HashSet<string>();

                var eligible = selectedIds
                    .Where(id => id != currentUserId && (adminUser == null || id != adminUser.Id) && !superAdminIds.Contains(id))
                    .ToList();

                var users = await userManager.Users.Where(u => eligible.Contains(u.Id)).ToListAsync();
                int count = 0;
                foreach (var u in users)
                {
                    if (UserBulkAction == "activate" && !u.IsActive)
                    {
                        u.IsActive = true;
                        await userManager.UpdateAsync(u);
                        count++;
                    }
                    else if (UserBulkAction == "deactivate" && u.IsActive)
                    {
                        u.IsActive = false;
                        await userManager.UpdateAsync(u);
                        await userManager.UpdateSecurityStampAsync(u);
                        count++;
                    }
                    else if (UserBulkAction == "delete")
                    {
                        u.IsDeleted = true;
                        u.IsActive = false;
                        await userManager.UpdateAsync(u);
                        await userManager.UpdateSecurityStampAsync(u);
                        count++;
                    }
                }

                _notifySuccess($"عملیات گروهی روی {count} کاربر با موفقیت انجام شد.");
                UserBulkAction = string.Empty;
                await LoadAllAsync();
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در عملیات گروهی کاربران: {ex.Message}");
            }
        }

        private async Task DeleteRoleAsync(RoleVM? role)
        {
            if (role == null) return;
            string[] protectedRoles = ["مدیر کل", "مدیر سایت"];
            if (protectedRoles.Contains(role.Name, StringComparer.OrdinalIgnoreCase))
            {
                _notifyError($"حذف نقش سیستمی «{role.Name}» مجاز نیست.");
                return;
            }
            if (role.UsersCount > 0)
            {
                _notifyError($"نمی‌توان نقش «{role.Name}» را حذف کرد چون {role.UsersCount} کاربر به آن منتسب هستند.");
                return;
            }

            var confirm = MessageBox.Show(
                $"آیا از حذف نقش «{role.Name}» مطمئن هستید؟",
                "تایید حذف نقش",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No,
                MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

                var entity = await roleManager.FindByIdAsync(role.Id);
                if (entity == null)
                {
                    _notifyError("نقش یافت نشد.");
                    return;
                }

                var rh = await db.RoleHierarchies.FirstOrDefaultAsync(r => r.RoleId == role.Id);
                if (rh != null) db.RoleHierarchies.Remove(rh);
                var children = await db.RoleHierarchies.Where(r => r.ParentRoleId == role.Id).ToListAsync();
                foreach (var c in children) c.ParentRoleId = null;
                await db.SaveChangesAsync();

                var res = await roleManager.DeleteAsync(entity);
                if (res.Succeeded)
                {
                    _notifySuccess($"نقش «{role.Name}» با موفقیت حذف شد.");
                    await LoadAllAsync();
                }
                else
                {
                    _notifyError(string.Join(" | ", res.Errors.Select(e => e.Description)));
                }
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در حذف نقش: {ex.Message}");
            }
        }

        // ======================= Email Tab =======================
        private async Task<EmailSettings> BuildEmailSettingsCandidateAsync(ISystemSettingsService settingsService)
        {
            var existing = await settingsService.GetEmailSettingsAsync();
            var effectivePass = !string.IsNullOrEmpty(EmailPassword) ? EmailPassword : existing.Password;
            return new EmailSettings
            {
                IsEnabled = EmailEnabled,
                Host = EmailHost.Trim(),
                Port = EmailPort,
                EnableSsl = EmailEnableSsl,
                UserName = EmailUserName.Trim(),
                Password = effectivePass,
                SenderEmail = EmailSenderEmail.Trim(),
                SenderName = string.IsNullOrWhiteSpace(EmailSenderName) ? "سامانه CML" : EmailSenderName.Trim()
            };
        }

        private async Task TestEmailAsync()
        {
            if (string.IsNullOrWhiteSpace(EmailHost) || string.IsNullOrWhiteSpace(EmailSenderEmail))
            {
                _notifyError("آدرس سرور SMTP و ایمیل فرستنده الزامی است.");
                return;
            }
            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var settingsService = scope.ServiceProvider.GetRequiredService<ISystemSettingsService>();
                var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                var candidate = await BuildEmailSettingsCandidateAsync(settingsService);

                var (ok, err) = await emailService.ValidateSettingsAsync(candidate);
                if (ok) _notifySuccess("ارتباط با سرور SMTP با موفقیت برقرار شد.");
                else _notifyError($"خطا در ارتباط با SMTP: {err}");
            }
            finally { IsBusy = false; }
        }

        private async Task SendEmailOtpAsync()
        {
            if (string.IsNullOrWhiteSpace(EmailHost) || string.IsNullOrWhiteSpace(EmailSenderEmail))
            {
                _notifyError("آدرس سرور SMTP و ایمیل فرستنده الزامی است.");
                return;
            }
            if (_emailCooldownUntilUtc.HasValue && DateTime.UtcNow < _emailCooldownUntilUtc.Value)
            {
                _notifyError("لطفاً حداقل ۶۰ ثانیه پیش از درخواست مجدد صبر کنید.");
                return;
            }

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var settingsService = scope.ServiceProvider.GetRequiredService<ISystemSettingsService>();
                var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                var candidate = await BuildEmailSettingsCandidateAsync(settingsService);

                var check = await emailService.ValidateSettingsAsync(candidate);
                if (!check.Success)
                {
                    _notifyError($"خطا در تست ارتباط SMTP: {check.ErrorMessage}");
                    return;
                }

                var dest = !string.IsNullOrWhiteSpace(currentUser?.Email) ? currentUser!.Email : candidate.SenderEmail;
                var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                var body = $"<div dir='rtl' style='font-family:Tahoma,Arial;padding:20px;'><h3>تایید سرویس ایمیل سامانه CML</h3><p>کد تایید ۶ رقمی شما: <b>{code}</b></p><p>اعتبار: ۳ دقیقه</p></div>";

                if (!await emailService.SendWithSettingsAsync(candidate, dest, "کد تایید ۶ رقمی سرویس ایمیل - CML", body))
                {
                    _notifyError("خطا در ارسال ایمیل حاوی کد تایید.");
                    return;
                }

                _activeEmailOtp = code;
                _emailOtpExpiresAtUtc = DateTime.UtcNow.AddMinutes(3);
                _emailCooldownUntilUtc = DateTime.UtcNow.AddSeconds(60);
                _emailOtpFailedAttempts = 0;
                EmailOtpInput = string.Empty;
                IsEmailOtpPending = true;
                _emailOtpTimer.Start();
                _notifySuccess($"کد تایید ۶ رقمی به {dest} ارسال شد.");
            }
            finally { IsBusy = false; }
        }

        private void VerifyEmailOtp()
        {
            if (_emailOtpExpiresAtUtc == null || DateTime.UtcNow > _emailOtpExpiresAtUtc.Value || string.IsNullOrEmpty(_activeEmailOtp))
            {
                IsEmailOtpPending = false;
                _emailOtpTimer.Stop();
                _notifyError("کد تایید منقضی شده است.");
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

            _emailVerifiedInSession = true;
            IsEmailOtpPending = false;
            _activeEmailOtp = null;
            _emailOtpTimer.Stop();
            EmailIsVerified = true;
            _notifySuccess("سرویس میل‌سرور تایید شد. اکنون روی ذخیره تنظیمات کلیک کنید.");
        }

        private async Task SaveEmailSettingsAsync()
        {
            if (string.IsNullOrWhiteSpace(EmailHost) || string.IsNullOrWhiteSpace(EmailSenderEmail) || EmailPort is < 1 or > 65535)
            {
                _notifyError("آدرس سرور، پورت معتبر و ایمیل فرستنده الزامی است.");
                return;
            }

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var settingsService = scope.ServiceProvider.GetRequiredService<ISystemSettingsService>();
                var existing = await settingsService.GetEmailSettingsAsync();

                bool configChanged = existing.Host != EmailHost.Trim() ||
                                     existing.Port != EmailPort ||
                                     existing.EnableSsl != EmailEnableSsl ||
                                     existing.SenderEmail != EmailSenderEmail.Trim() ||
                                     existing.UserName != EmailUserName.Trim() ||
                                     (!string.IsNullOrEmpty(EmailPassword) && existing.Password != EmailPassword);

                bool enablingFromDisabled = !existing.IsEnabled && EmailEnabled;
                bool canSkipVerification = existing.IsVerified && !enablingFromDisabled && !configChanged;

                if (EmailEnabled && !_emailVerifiedInSession && !canSkipVerification)
                {
                    _notifyError("برای فعال‌سازی یا ذخیره تغییرات میل‌سرور، لطفاً ابتدا تست ارتباط و تایید کد ۶ رقمی را انجام دهید.");
                    return;
                }

                var toSave = await BuildEmailSettingsCandidateAsync(settingsService);
                toSave.IsVerified = EmailEnabled && (_emailVerifiedInSession || canSkipVerification);
                toSave.VerifiedAt = EmailEnabled ? DateTime.UtcNow : null;

                await settingsService.SaveEmailSettingsAsync(toSave);
                _emailVerifiedInSession = false;
                EmailPassword = string.Empty;
                EmailHasSavedPassword = !string.IsNullOrWhiteSpace(toSave.Password);
                EmailIsVerified = toSave.IsVerified;
                _notifySuccess(EmailEnabled ? "تنظیمات میل‌سرور با موفقیت ذخیره و تایید شد." : "تنظیمات ذخیره شد و سرویس ایمیل غیرفعال گردید.");
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در ذخیره تنظیمات ایمیل: {ex.Message}");
            }
            finally { IsBusy = false; }
        }

        // ======================= SMS Tab =======================
        private async Task<SmsSettings> BuildSmsSettingsCandidateAsync(ISystemSettingsService settingsService)
        {
            var existing = await settingsService.GetSmsSettingsAsync();
            var effectiveKey = !string.IsNullOrWhiteSpace(SmsApiKey) ? SmsApiKey.Trim() : existing.ApiKey;
            return new SmsSettings
            {
                IsEnabled = SmsEnabled,
                Provider = SmsProvider.Trim(),
                ApiKey = effectiveKey,
                SenderNumber = SmsSenderNumber.Trim()
            };
        }

        private async Task TestSmsAsync()
        {
            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var settingsService = scope.ServiceProvider.GetRequiredService<ISystemSettingsService>();
                var smsService = scope.ServiceProvider.GetRequiredService<ISmsService>();
                var candidate = await BuildSmsSettingsCandidateAsync(settingsService);

                if (string.IsNullOrWhiteSpace(candidate.ApiKey))
                {
                    _notifyError("کلید وب‌سرویس (API Key) وارد نشده است.");
                    return;
                }

                var (ok, err) = await smsService.ValidateSettingsAsync(candidate);
                if (ok) _notifySuccess($"ارتباط با درگاه پیامک {candidate.Provider} برقرار شد.");
                else _notifyError($"خطا در اتصال به درگاه پیامک: {err}");
            }
            finally { IsBusy = false; }
        }

        private async Task SendSmsOtpAsync()
        {
            if (_smsCooldownUntilUtc.HasValue && DateTime.UtcNow < _smsCooldownUntilUtc.Value)
            {
                _notifyError("لطفاً حداقل ۶۰ ثانیه پیش از درخواست مجدد صبر کنید.");
                return;
            }

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var settingsService = scope.ServiceProvider.GetRequiredService<ISystemSettingsService>();
                var smsService = scope.ServiceProvider.GetRequiredService<ISmsService>();
                var candidate = await BuildSmsSettingsCandidateAsync(settingsService);

                if (string.IsNullOrWhiteSpace(candidate.ApiKey))
                {
                    _notifyError("کلید وب‌سرویس (API Key) وارد نشده است.");
                    return;
                }

                var check = await smsService.ValidateSettingsAsync(candidate);
                if (!check.Success)
                {
                    _notifyError($"خطا در تست اتصال پیامک: {check.ErrorMessage}");
                    return;
                }

                var dest = !string.IsNullOrWhiteSpace(currentUser?.PhoneNumber) ? currentUser!.PhoneNumber : candidate.SenderNumber;
                var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                var msg = $"کد تایید سرویس پیامک سامانه CML:\n{code}\nاعتبار: ۳ دقیقه";

                if (!await smsService.SendWithSettingsAsync(candidate, dest, msg))
                {
                    _notifyError("خطا در ارسال پیامک حاوی کد تایید.");
                    return;
                }

                _activeSmsOtp = code;
                _smsOtpExpiresAtUtc = DateTime.UtcNow.AddMinutes(3);
                _smsCooldownUntilUtc = DateTime.UtcNow.AddSeconds(60);
                _smsOtpFailedAttempts = 0;
                SmsOtpInput = string.Empty;
                IsSmsOtpPending = true;
                _smsOtpTimer.Start();
                _notifySuccess($"کد تایید ۶ رقمی به شماره {dest} ارسال شد.");
            }
            finally { IsBusy = false; }
        }

        private void VerifySmsOtp()
        {
            if (_smsOtpExpiresAtUtc == null || DateTime.UtcNow > _smsOtpExpiresAtUtc.Value || string.IsNullOrEmpty(_activeSmsOtp))
            {
                IsSmsOtpPending = false;
                _smsOtpTimer.Stop();
                _notifyError("کد تایید منقضی شده است.");
                return;
            }
            if (SmsOtpInput.Trim() != _activeSmsOtp)
            {
                _smsOtpFailedAttempts++;
                if (_smsOtpFailedAttempts >= 5)
                {
                    IsSmsOtpPending = false;
                    _activeSmsOtp = null;
                    _smsOtpTimer.Stop();
                    _notifyError("تعداد تلاش‌های ناموفق بیش از حد مجاز است.");
                    return;
                }
                _notifyError($"کد تایید نادرست است ({5 - _smsOtpFailedAttempts} تلاش باقی‌مانده).");
                return;
            }

            _smsVerifiedInSession = true;
            IsSmsOtpPending = false;
            _activeSmsOtp = null;
            _smsOtpTimer.Stop();
            SmsIsVerified = true;
            _notifySuccess("درگاه پیامک تایید شد. اکنون تنظیمات را ذخیره نمایید.");
        }

        private async Task SaveSmsSettingsAsync()
        {
            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var settingsService = scope.ServiceProvider.GetRequiredService<ISystemSettingsService>();
                var existing = await settingsService.GetSmsSettingsAsync();

                var candidate = await BuildSmsSettingsCandidateAsync(settingsService);
                if (SmsEnabled && string.IsNullOrWhiteSpace(candidate.ApiKey))
                {
                    _notifyError("کلید وب‌سرویس (API Key) وارد نشده است.");
                    return;
                }

                bool configChanged = existing.Provider != candidate.Provider ||
                                     (!string.IsNullOrWhiteSpace(SmsApiKey) && existing.ApiKey != SmsApiKey.Trim()) ||
                                     existing.SenderNumber != candidate.SenderNumber;

                bool enablingFromDisabled = !existing.IsEnabled && SmsEnabled;
                bool canSkipVerification = existing.IsVerified && !enablingFromDisabled && !configChanged;

                if (SmsEnabled && !_smsVerifiedInSession && !canSkipVerification)
                {
                    _notifyError("برای فعال‌سازی یا ذخیره تغییرات درگاه پیامک، لطفاً تست ارتباط و تایید کد ۶ رقمی را انجام دهید.");
                    return;
                }

                candidate.IsVerified = SmsEnabled && (_smsVerifiedInSession || canSkipVerification);
                candidate.VerifiedAt = SmsEnabled ? DateTime.UtcNow : null;

                await settingsService.SaveSmsSettingsAsync(candidate);
                _smsVerifiedInSession = false;
                SmsApiKey = string.Empty;
                SmsHasSavedApiKey = !string.IsNullOrWhiteSpace(candidate.ApiKey);
                SmsIsVerified = candidate.IsVerified;
                _notifySuccess(SmsEnabled ? "تنظیمات درگاه پیامک با موفقیت ذخیره و تایید شد." : "تنظیمات ذخیره شد و درگاه پیامک غیرفعال گردید.");
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در ذخیره تنظیمات پیامک: {ex.Message}");
            }
            finally { IsBusy = false; }
        }
    }
}
