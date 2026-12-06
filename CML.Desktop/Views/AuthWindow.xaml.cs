using System.Windows;
using System.Windows.Input;
using CML.Desktop.ViewModels;
using Microsoft.Win32;

namespace CML.Desktop.Views
{
    public partial class AuthWindow : Window
    {
        private readonly AuthViewModel _vm;

        public AuthWindow(string? initialDbWarning = null)
        {
            InitializeComponent();
            _vm = new AuthViewModel(initialDbWarning);
            _vm.LoginSucceeded += () => App.TransitionToMainWindow();
            DataContext = _vm;
        }

        private void LoginPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            _vm.Password = LoginPasswordBox.Password;
        }

        private void ResetNewPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            _vm.NewPassword = ResetNewPasswordBox.Password;
        }

        private void ResetConfirmPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            _vm.ConfirmPassword = ResetConfirmPasswordBox.Password;
        }

        private void LoginInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && _vm.LoginCommand.CanExecute(null))
            {
                _vm.LoginCommand.Execute(null);
            }
        }

        private void BrowseStorageFolder_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog
            {
                Title = "انتخاب پوشه پایه ذخیره‌سازی فایل‌ها (پوشه CML یا مسیر مشترک)"
            };
            if (!string.IsNullOrWhiteSpace(_vm.StorageBasePath))
            {
                dlg.InitialDirectory = _vm.StorageBasePath;
            }
            if (dlg.ShowDialog(this) == true)
            {
                _vm.StorageBasePath = dlg.FolderName;
            }
        }
    }
}
