using System.Windows;
using CML.Desktop.Services;
using CML.Desktop.ViewModels;
using CML.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Desktop.Views
{
    public partial class QuickRolesWindow : Window
    {
        private readonly string _userId;
        private readonly List<SelectableRoleItem> _roles = new();
        public string ResultMessage { get; private set; } = string.Empty;

        public QuickRolesWindow(string userId, string fullName)
        {
            InitializeComponent();
            _userId = userId;
            UserTitleLabel.Text = $"نقش‌های کاربر: {fullName}";
            Loaded += QuickRolesWindow_Loaded;
        }

        private async void QuickRolesWindow_Loaded(object sender, RoutedEventArgs e)
        {
            using var scope = DesktopServiceHost.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();

            var user = await userManager.FindByIdAsync(_userId);
            if (user == null || user.IsDeleted)
            {
                ShowError("کاربر یافت نشد.");
                SaveButton.IsEnabled = false;
                return;
            }
            if (session.CurrentUser?.Id == user.Id)
            {
                ShowError("شما نمی‌توانید نقش حساب جاری خود را تغییر دهید.");
                SaveButton.IsEnabled = false;
                return;
            }
            if (string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase))
            {
                ShowError("نقش حساب کاربری اصلی admin قابل تغییر نیست.");
                SaveButton.IsEnabled = false;
                return;
            }
            if (!session.IsSupremeAdmin && await userManager.IsInRoleAsync(user, "مدیر کل"))
            {
                ShowError("شما مجاز به تغییر نقش حساب دارای نقش «مدیر کل» نیستید.");
                SaveButton.IsEnabled = false;
                return;
            }

            var assignable = await roleManager.Roles
                .Where(r => r.Name != null && r.Name != "مدیر کل")
                .OrderBy(r => r.Name)
                .Select(r => r.Name!)
                .ToListAsync();

            var cur = (await userManager.GetRolesAsync(user)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var r in assignable)
                _roles.Add(new SelectableRoleItem { Name = r, IsSelected = cur.Contains(r) });

            RolesList.ItemsSource = _roles;
        }

        private void ShowError(string msg)
        {
            ErrorText.Text = msg;
            ErrorBanner.Visibility = Visibility.Visible;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            var selected = _roles.Where(r => r.IsSelected).Select(r => r.Name).ToList();
            if (selected.Count == 0)
            {
                ShowError("انتخاب حداقل یک نقش کاربری الزامی است.");
                return;
            }

            using var scope = DesktopServiceHost.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.FindByIdAsync(_userId);
            if (user == null || user.IsDeleted)
            {
                ShowError("کاربر یافت نشد.");
                return;
            }

            var currentRoles = await userManager.GetRolesAsync(user);
            var toRemove = currentRoles.Except(selected, StringComparer.OrdinalIgnoreCase).ToList();
            var toAdd = selected.Except(currentRoles, StringComparer.OrdinalIgnoreCase).ToList();

            if (toRemove.Count > 0) await userManager.RemoveFromRolesAsync(user, toRemove);
            if (toAdd.Count > 0) await userManager.AddToRolesAsync(user, toAdd);
            if (toRemove.Count > 0 || toAdd.Count > 0) await userManager.UpdateSecurityStampAsync(user);

            ResultMessage = $"نقش‌های کاربر «{user.FirstName} {user.LastName}» با موفقیت به‌روزرسانی شد.";
            DialogResult = true;
        }
    }
}
