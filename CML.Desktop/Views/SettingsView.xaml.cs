using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CML.Desktop.ViewModels;
using CML.ViewModels;

namespace CML.Desktop.Views
{
    public partial class SettingsView : UserControl
    {
        public SettingsView()
        {
            InitializeComponent();
        }

        private void UserSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is SettingsViewModel vm && vm.RefreshCommand.CanExecute(null))
            {
                vm.RefreshCommand.Execute(null);
            }
        }

        private async void CreateUser_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not SettingsViewModel vm) return;
            var dlg = new UserEditorWindow { Owner = Window.GetWindow(this) };
            if (dlg.ShowDialog() == true)
            {
                vm.NotifyExternalSuccess(dlg.ResultMessage);
                await vm.LoadAllAsync();
            }
        }

        private async void EditUser_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not SettingsViewModel vm) return;
            if (sender is not FrameworkElement { Tag: SettingsUserRowVM userRow }) return;

            var dlg = new UserEditorWindow(userRow.Id) { Owner = Window.GetWindow(this) };
            if (dlg.ShowDialog() == true)
            {
                vm.NotifyExternalSuccess(dlg.ResultMessage);
                await vm.LoadAllAsync();
            }
        }

        private async void QuickRoles_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not SettingsViewModel vm) return;
            if (sender is not FrameworkElement { Tag: SettingsUserRowVM userRow }) return;

            var dlg = new QuickRolesWindow(userRow.Id, userRow.FullName) { Owner = Window.GetWindow(this) };
            if (dlg.ShowDialog() == true)
            {
                vm.NotifyExternalSuccess(dlg.ResultMessage);
                await vm.LoadAllAsync();
            }
        }

        private async void CreateRole_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not SettingsViewModel vm) return;
            var dlg = new RoleEditorWindow { Owner = Window.GetWindow(this) };
            if (dlg.ShowDialog() == true)
            {
                vm.NotifyExternalSuccess(dlg.ResultMessage);
                await vm.LoadAllAsync();
            }
        }

        private async void EditRole_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not SettingsViewModel vm) return;
            if (sender is not FrameworkElement { Tag: RoleVM role }) return;

            var dlg = new RoleEditorWindow(role.Id, role.Name, role.ParentRoleId) { Owner = Window.GetWindow(this) };
            if (dlg.ShowDialog() == true)
            {
                vm.NotifyExternalSuccess(dlg.ResultMessage);
                await vm.LoadAllAsync();
            }
        }

        private void EmailPassBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is SettingsViewModel vm) vm.EmailPassword = EmailPassBox.Password;
        }

        private void SmsApiKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is SettingsViewModel vm) vm.SmsApiKey = SmsApiKeyBox.Password;
        }
    }
}
