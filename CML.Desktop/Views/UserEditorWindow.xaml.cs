using System.Text.RegularExpressions;
using System.Windows;
using CML.Desktop.Services;
using CML.Desktop.ViewModels;
using CML.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Desktop.Views
{
    public partial class UserEditorWindow : Window
    {
        private readonly string? _editingUserId;
        private readonly List<SelectableRoleItem> _roleItems = new();
        private bool _canEditRole = true;
        private bool _isAdminTarget;
        private bool _isCurrentSelf;

        public string ResultMessage { get; private set; } = string.Empty;

        public UserEditorWindow(string? editingUserId = null)
        {
            InitializeComponent();
            _editingUserId = editingUserId;
            Loaded += UserEditorWindow_Loaded;
        }

        private async void UserEditorWindow_Loaded(object sender, RoutedEventArgs e)
        {
            using var scope = DesktopServiceHost.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();

            var assignable = await roleManager.Roles
                .Where(r => r.Name != null && r.Name != "مدیر کل")
                .OrderBy(r => r.Name)
                .Select(r => r.Name!)
                .ToListAsync();

            if (string.IsNullOrEmpty(_editingUserId))
            {
                TitleLabel.Text = "ایجاد کاربر جدید";
                foreach (var r in assignable)
                    _roleItems.Add(new SelectableRoleItem { Name = r, IsSelected = false });
                RolesList.ItemsSource = _roleItems;
                return;
            }

            TitleLabel.Text = "ویرایش مشخصات کاربر";
            PasswordLabel.Text = "رمز عبور جدید (اختیاری - در صورت خالی بودن تغییر نمی‌کند)";
            EditOptionsPanel.Visibility = Visibility.Visible;

            var user = await userManager.FindByIdAsync(_editingUserId);
            if (user == null || user.IsDeleted)
            {
                ShowError("کاربر مورد نظر یافت نشد.");
                SaveButton.IsEnabled = false;
                return;
            }

            _isCurrentSelf = session.CurrentUser != null && session.CurrentUser.Id == user.Id;
            _isAdminTarget = string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase);

            if (_isAdminTarget && !_isCurrentSelf)
            {
                ShowError("اطلاعات حساب مدیر کل (admin) تنها توسط خود مدیر کل قابل ویرایش است.");
                SaveButton.IsEnabled = false;
                return;
            }

            if (!session.IsSupremeAdmin && await userManager.IsInRoleAsync(user, "مدیر کل"))
            {
                ShowError("شما مجاز به ویرایش حساب دارای نقش «مدیر کل» نیستید.");
                SaveButton.IsEnabled = false;
                return;
            }

            _canEditRole = !_isCurrentSelf && !_isAdminTarget;
            RolesSection.IsEnabled = _canEditRole;
            UsernameBox.IsReadOnly = _isAdminTarget;
            IsActiveCheck.IsEnabled = !(_isCurrentSelf || _isAdminTarget);

            FirstNameBox.Text = user.FirstName;
            LastNameBox.Text = user.LastName;
            UsernameBox.Text = user.UserName ?? string.Empty;
            NationalCodeBox.Text = user.NationalCode ?? string.Empty;
            EmailBox.Text = user.Email ?? string.Empty;
            PhoneBox.Text = user.PhoneNumber ?? string.Empty;
            IsActiveCheck.IsChecked = _isAdminTarget || user.IsActive;
            EmailConfirmedCheck.IsChecked = user.EmailConfirmed;
            PhoneConfirmedCheck.IsChecked = user.PhoneNumberConfirmed;

            var currentRoles = (await userManager.GetRolesAsync(user)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var r in assignable)
                _roleItems.Add(new SelectableRoleItem { Name = r, IsSelected = currentRoles.Contains(r) });
            RolesList.ItemsSource = _roleItems;
        }

        private void ShowError(string msg)
        {
            ErrorText.Text = msg;
            ErrorBanner.Visibility = Visibility.Visible;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            ErrorBanner.Visibility = Visibility.Collapsed;

            string firstName = FirstNameBox.Text.Trim();
            string lastName = LastNameBox.Text.Trim();
            string username = UsernameBox.Text.Trim();
            string national = NationalCodeBox.Text.Trim();
            string email = EmailBox.Text.Trim();
            string phone = PhoneBox.Text.Trim();
            string password = PasswordInputBox.Password;

            if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) || string.IsNullOrWhiteSpace(username))
            {
                ShowError("نام، نام خانوادگی و نام کاربری الزامی است.");
                return;
            }

            var selectedRoles = _roleItems.Where(r => r.IsSelected).Select(r => r.Name).ToList();

            using var scope = DesktopServiceHost.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();

            if (string.IsNullOrEmpty(_editingUserId))
            {
                if (string.IsNullOrWhiteSpace(national) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(phone))
                {
                    ShowError("برای ایجاد کاربر جدید، کد ملی، ایمیل و شماره همراه الزامی است.");
                    return;
                }
                if (selectedRoles.Count == 0)
                {
                    ShowError("انتخاب حداقل یک نقش کاربری الزامی است.");
                    return;
                }
                if (string.IsNullOrWhiteSpace(password) || password.Length < 8 ||
                    !Regex.IsMatch(password, "[a-z]") || !Regex.IsMatch(password, "[0-9]"))
                {
                    ShowError("رمز عبور باید حداقل ۸ کاراکتر و شامل حروف کوچک انگلیسی و عدد باشد.");
                    return;
                }
                if (string.Equals(username, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    ShowError("استفاده از نام کاربری رزروشده admin مجاز نیست.");
                    return;
                }
                if (await userManager.FindByNameAsync(username) != null)
                {
                    ShowError("این نام کاربری از قبل ثبت شده است.");
                    return;
                }
                if (await userManager.Users.AnyAsync(u => u.NationalCode == national))
                {
                    ShowError("این کد ملی از قبل در سامانه ثبت شده است.");
                    return;
                }

                var newUser = new ApplicationUser
                {
                    UserName = username,
                    FirstName = firstName,
                    LastName = lastName,
                    Email = email,
                    PhoneNumber = phone,
                    NationalCode = national,
                    IsActive = true,
                    IsDeleted = false
                };

                var createRes = await userManager.CreateAsync(newUser, password);
                if (!createRes.Succeeded)
                {
                    ShowError(string.Join(" | ", createRes.Errors.Select(err => err.Description)));
                    return;
                }

                await userManager.AddToRolesAsync(newUser, selectedRoles);
                ResultMessage = $"کاربر «{newUser.FirstName} {newUser.LastName}» با موفقیت افزوده شد.";
                DialogResult = true;
            }
            else
            {
                var user = await userManager.FindByIdAsync(_editingUserId);
                if (user == null || user.IsDeleted)
                {
                    ShowError("کاربر یافت نشد.");
                    return;
                }

                if (_isAdminTarget && !string.Equals(username, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    ShowError("نام کاربری مدیر کل (admin) قابل تغییر نیست.");
                    return;
                }
                if (!_isAdminTarget && string.Equals(username, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    ShowError("استفاده از نام کاربری رزروشده admin مجاز نیست.");
                    return;
                }

                var dupUser = await userManager.FindByNameAsync(username);
                if (dupUser != null && dupUser.Id != user.Id)
                {
                    ShowError("این نام کاربری متعلق به کاربر دیگری است.");
                    return;
                }

                if (!string.IsNullOrWhiteSpace(national) &&
                    await userManager.Users.AnyAsync(u => u.Id != user.Id && u.NationalCode == national))
                {
                    ShowError("این کد ملی متعلق به کاربر دیگری است.");
                    return;
                }

                if (_canEditRole && selectedRoles.Count == 0)
                {
                    ShowError("انتخاب حداقل یک نقش کاربری الزامی است.");
                    return;
                }

                if (!string.IsNullOrWhiteSpace(password) &&
                    (password.Length < 8 || !Regex.IsMatch(password, "[a-z]") || !Regex.IsMatch(password, "[0-9]")))
                {
                    ShowError("رمز عبور جدید باید حداقل ۸ کاراکتر و شامل حروف کوچک انگلیسی و عدد باشد.");
                    return;
                }

                bool usernameChanged = !string.Equals(user.UserName, username, StringComparison.OrdinalIgnoreCase);
                user.UserName = username;
                user.FirstName = firstName;
                user.LastName = lastName;
                user.Email = string.IsNullOrWhiteSpace(email) ? null : email;
                user.PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone;
                user.NationalCode = string.IsNullOrWhiteSpace(national) ? null : national;
                user.EmailConfirmed = EmailConfirmedCheck.IsChecked == true;
                user.PhoneNumberConfirmed = PhoneConfirmedCheck.IsChecked == true;
                user.IsActive = (_isCurrentSelf || _isAdminTarget) ? true : (IsActiveCheck.IsChecked == true);

                var updateRes = await userManager.UpdateAsync(user);
                if (!updateRes.Succeeded)
                {
                    ShowError(string.Join(" | ", updateRes.Errors.Select(err => err.Description)));
                    return;
                }

                bool invalidate = usernameChanged || !user.IsActive;

                if (_canEditRole)
                {
                    var curRoles = await userManager.GetRolesAsync(user);
                    var toRemove = curRoles.Except(selectedRoles, StringComparer.OrdinalIgnoreCase).ToList();
                    var toAdd = selectedRoles.Except(curRoles, StringComparer.OrdinalIgnoreCase).ToList();
                    if (toRemove.Count > 0) { await userManager.RemoveFromRolesAsync(user, toRemove); invalidate = true; }
                    if (toAdd.Count > 0) { await userManager.AddToRolesAsync(user, toAdd); invalidate = true; }
                }

                if (!string.IsNullOrWhiteSpace(password))
                {
                    var resetTok = await userManager.GeneratePasswordResetTokenAsync(user);
                    var passRes = await userManager.ResetPasswordAsync(user, resetTok, password);
                    if (!passRes.Succeeded)
                    {
                        ShowError(string.Join(" | ", passRes.Errors.Select(err => err.Description)));
                        return;
                    }
                    invalidate = true;
                }

                if (invalidate && !_isCurrentSelf)
                {
                    await userManager.UpdateSecurityStampAsync(user);
                }
                if (_isCurrentSelf)
                {
                    await session.RefreshCurrentUserAsync();
                }

                ResultMessage = $"مشخصات کاربر «{user.FirstName} {user.LastName}» به‌روزرسانی شد.";
                DialogResult = true;
            }
        }
    }
}
