using System.Windows;
using CML.Desktop.Services;
using CML.Desktop.ViewModels;
using CML.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Desktop.Views
{
    public partial class RoleEditorWindow : Window
    {
        private static readonly string[] ProtectedRoles = ["مدیر کل", "مدیر سایت"];
        private readonly string? _editingRoleId;
        public string ResultMessage { get; private set; } = string.Empty;

        public RoleEditorWindow(string? editingRoleId = null, string? currentName = null, string? currentParentId = null)
        {
            InitializeComponent();
            _editingRoleId = editingRoleId;
            if (!string.IsNullOrEmpty(editingRoleId))
            {
                TitleLabel.Text = "ویرایش نقش";
                RoleNameBox.Text = currentName ?? string.Empty;
            }
            Loaded += async (_, _) => await LoadParentOptionsAsync(currentParentId);
        }

        private async Task LoadParentOptionsAsync(string? currentParentId)
        {
            using var scope = DesktopServiceHost.Services.CreateScope();
            var hierarchy = scope.ServiceProvider.GetRequiredService<IUserHierarchyService>();
            var potential = await hierarchy.GetPotentialParentRolesAsync(_editingRoleId);

            var options = new List<SelectOptionItem<string?>>
            {
                new SelectOptionItem<string?> { Value = null, Display = "-- مدیر کل (پیش‌فرض) --" }
            };
            foreach (var r in potential.OrderBy(x => x.Name))
            {
                if (r.Name == "مدیر کل") continue;
                options.Add(new SelectOptionItem<string?> { Value = r.Id, Display = r.Name ?? "" });
            }

            ParentRoleCombo.ItemsSource = options;
            ParentRoleCombo.SelectedValue = currentParentId;
            if (ParentRoleCombo.SelectedItem == null)
                ParentRoleCombo.SelectedIndex = 0;
        }

        private void ShowError(string msg)
        {
            ErrorText.Text = msg;
            ErrorBanner.Visibility = Visibility.Visible;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            ErrorBanner.Visibility = Visibility.Collapsed;
            var name = RoleNameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                ShowError("نام نقش نمی‌تواند خالی باشد.");
                return;
            }

            var parentId = ParentRoleCombo.SelectedValue as string;

            using var scope = DesktopServiceHost.Services.CreateScope();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var hierarchy = scope.ServiceProvider.GetRequiredService<IUserHierarchyService>();

            if (string.IsNullOrEmpty(_editingRoleId))
            {
                if (await roleManager.RoleExistsAsync(name))
                {
                    ShowError("این نقش از قبل در سیستم وجود دارد.");
                    return;
                }

                var newRole = new IdentityRole(name);
                var createRes = await roleManager.CreateAsync(newRole);
                if (!createRes.Succeeded)
                {
                    ShowError(string.Join(" | ", createRes.Errors.Select(x => x.Description)));
                    return;
                }

                if (!string.IsNullOrEmpty(parentId))
                {
                    var (ok, err) = await hierarchy.SetRoleParentAsync(newRole.Id, parentId);
                    if (!ok)
                    {
                        ShowError(err ?? "خطا در تعیین نقش بالادست.");
                        return;
                    }
                }

                ResultMessage = $"نقش «{name}» با موفقیت افزوده شد.";
                DialogResult = true;
            }
            else
            {
                var role = await roleManager.FindByIdAsync(_editingRoleId);
                if (role == null)
                {
                    ShowError("نقش یافت نشد.");
                    return;
                }

                if (ProtectedRoles.Contains(role.Name, StringComparer.OrdinalIgnoreCase))
                {
                    ShowError($"نقش سیستمی «{role.Name}» ثابت بوده و قابل ویرایش نیست.");
                    return;
                }
                if (ProtectedRoles.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    ShowError($"نام «{name}» به عنوان نقش اختصاصی سامانه محفوظ است.");
                    return;
                }

                var dup = await roleManager.FindByNameAsync(name);
                if (dup != null && dup.Id != role.Id)
                {
                    ShowError("نقشی با این نام قبلاً ثبت شده است.");
                    return;
                }

                role.Name = name;
                var upRes = await roleManager.UpdateAsync(role);
                if (!upRes.Succeeded)
                {
                    ShowError(string.Join(" | ", upRes.Errors.Select(x => x.Description)));
                    return;
                }

                var (ok, err) = await hierarchy.SetRoleParentAsync(role.Id, parentId);
                if (!ok)
                {
                    ShowError(err ?? "خطا در به‌روزرسانی سلسله‌مراتب.");
                    return;
                }

                ResultMessage = $"نقش «{name}» با موفقیت ویرایش شد.";
                DialogResult = true;
            }
        }
    }
}
