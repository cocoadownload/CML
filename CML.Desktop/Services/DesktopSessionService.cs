using System.Windows.Media.Imaging;
using CML.Context;
using CML.Desktop.Infrastructure;
using CML.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Desktop.Services
{
    public sealed class DesktopSessionService : ObservableObject
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly DesktopStorageService _storage;

        private ApplicationUser? _currentUser;
        private IReadOnlyList<string> _roles = Array.Empty<string>();
        private int _unreadInboxCount;
        private BitmapImage? _profileBitmap;

        public ApplicationUser? CurrentUser
        {
            get => _currentUser;
            private set
            {
                if (SetProperty(ref _currentUser, value))
                {
                    OnPropertyChanged(nameof(IsAuthenticated));
                    OnPropertyChanged(nameof(FullName));
                    OnPropertyChanged(nameof(UserName));
                    OnPropertyChanged(nameof(RoleDisplay));
                    OnPropertyChanged(nameof(MissingProfileSummary));
                    OnPropertyChanged(nameof(HasIncompleteProfile));
                }
            }
        }

        public IReadOnlyList<string> Roles
        {
            get => _roles;
            private set
            {
                if (SetProperty(ref _roles, value))
                {
                    OnPropertyChanged(nameof(IsSupremeAdmin));
                    OnPropertyChanged(nameof(IsSiteAdmin));
                    OnPropertyChanged(nameof(CanManageSettings));
                    OnPropertyChanged(nameof(RoleDisplay));
                }
            }
        }

        public int UnreadInboxCount
        {
            get => _unreadInboxCount;
            private set => SetProperty(ref _unreadInboxCount, value);
        }

        public BitmapImage? ProfileBitmap
        {
            get => _profileBitmap;
            private set => SetProperty(ref _profileBitmap, value);
        }

        public bool IsAuthenticated => CurrentUser != null;
        public string FullName => CurrentUser == null ? "" : $"{CurrentUser.FirstName} {CurrentUser.LastName}".Trim();
        public string UserName => CurrentUser?.UserName ?? "";
        public bool IsSupremeAdmin => Roles.Contains("مدیر کل");
        public bool IsSiteAdmin => Roles.Contains("مدیر سایت");
        public bool CanManageSettings => IsSupremeAdmin || IsSiteAdmin;
        public string RoleDisplay => Roles.Count > 0 ? string.Join("، ", Roles) : "بدون نقش";

        public string MissingProfileSummary => string.Join("، ", GetMissingProfileItems());
        public bool HasIncompleteProfile => GetMissingProfileItems().Count > 0;

        public DesktopSessionService(IServiceScopeFactory scopeFactory, DesktopStorageService storage)
        {
            _scopeFactory = scopeFactory;
            _storage = storage;
        }

        public List<string> GetMissingProfileItems()
        {
            var items = new List<string>();
            if (CurrentUser == null) return items;

            if (string.IsNullOrWhiteSpace(CurrentUser.FirstName) || string.IsNullOrWhiteSpace(CurrentUser.LastName))
                items.Add("نام و نام خانوادگی");
            if (string.IsNullOrWhiteSpace(CurrentUser.NationalCode))
                items.Add("کد ملی");
            if (string.IsNullOrWhiteSpace(CurrentUser.Email))
                items.Add("ایمیل");
            else if (!CurrentUser.EmailConfirmed)
                items.Add("تایید ایمیل");
            if (string.IsNullOrWhiteSpace(CurrentUser.PhoneNumber))
                items.Add("شماره همراه");
            else if (!CurrentUser.PhoneNumberConfirmed)
                items.Add("تایید شماره همراه");

            return items;
        }

        public async Task<(bool Success, string? ErrorMessage)> LoginAsync(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
                return (false, "لطفاً نام کاربری و رمز عبور را وارد نمایید.");

            using var scope = _scopeFactory.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            var user = await userManager.FindByNameAsync(username.Trim());
            if (user == null || user.IsDeleted)
            {
                return (false, "نام کاربری یا رمز عبور اشتباه است.");
            }

            var isAdmin = string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase);
            if (isAdmin && (!user.IsActive || user.IsDeleted))
            {
                user.IsActive = true;
                user.IsDeleted = false;
                await userManager.UpdateAsync(user);
            }

            if (await userManager.IsLockedOutAsync(user))
            {
                return (false, "حساب کاربری شما به دلیل تلاش‌های ناموفق متعدد موقتاً قفل شده است. لطفاً ۱۵ دقیقه دیگر مجدداً تلاش کنید.");
            }

            var passwordOk = await userManager.CheckPasswordAsync(user, password);
            if (!passwordOk)
            {
                await userManager.AccessFailedAsync(user);
                if (await userManager.IsLockedOutAsync(user))
                {
                    return (false, "حساب کاربری شما به دلیل تلاش‌های ناموفق متعدد موقتاً قفل شده است. لطفاً ۱۵ دقیقه دیگر مجدداً تلاش کنید.");
                }
                return (false, "نام کاربری یا رمز عبور اشتباه است.");
            }

            await userManager.ResetAccessFailedCountAsync(user);

            if (!user.IsActive)
            {
                return (false, "حساب کاربری شما غیرفعال شده است. لطفاً با مدیر سیستم تماس بگیرید.");
            }

            var roles = await userManager.GetRolesAsync(user);
            CurrentUser = user;
            Roles = roles.ToList();
            ProfileBitmap = _storage.LoadProfileBitmap(user.ProfilePicture);

            await RefreshUnreadCountAsync();

            var cfg = DesktopConfigStore.Load();
            cfg.LastUsername = user.UserName;
            DesktopConfigStore.Save(cfg);

            return (true, null);
        }

        public async Task RefreshCurrentUserAsync()
        {
            if (CurrentUser == null) return;

            using var scope = _scopeFactory.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var fresh = await userManager.FindByIdAsync(CurrentUser.Id);
            if (fresh != null)
            {
                var roles = await userManager.GetRolesAsync(fresh);
                CurrentUser = fresh;
                Roles = roles.ToList();
                ProfileBitmap = _storage.LoadProfileBitmap(fresh.ProfilePicture);
            }
            await RefreshUnreadCountAsync();
        }

        public async Task RefreshUnreadCountAsync()
        {
            if (CurrentUser == null)
            {
                UnreadInboxCount = 0;
                return;
            }

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var uid = CurrentUser.Id;
                UnreadInboxCount = await db.letter
                    .Where(l => l.Users.Any(u => u.Id == uid) &&
                                !db.seenLetter.Any(sl => sl.Letter_Id == l.Letter_Id && sl.User_Id == uid))
                    .CountAsync();
            }
            catch
            {
                // Ignore transient count failure
            }
        }

        public void Logout()
        {
            CurrentUser = null;
            Roles = Array.Empty<string>();
            UnreadInboxCount = 0;
            ProfileBitmap = null;
        }
    }
}
