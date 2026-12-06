using System.Windows;
using System.Windows.Controls;
using CML.Desktop.ViewModels;

namespace CML.Desktop.Views
{
    public partial class ProfileView : UserControl
    {
        public ProfileView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is ProfileViewModel oldVm)
                oldVm.ClearPasswordInputsRequested -= ClearBoxes;
            if (e.NewValue is ProfileViewModel newVm)
                newVm.ClearPasswordInputsRequested += ClearBoxes;
        }

        private void ClearBoxes()
        {
            CurrentPassBox.Password = string.Empty;
            NewPassBox.Password = string.Empty;
            ConfirmPassBox.Password = string.Empty;
        }

        private void CurrentPassBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is ProfileViewModel vm) vm.CurrentPassword = CurrentPassBox.Password;
        }

        private void NewPassBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is ProfileViewModel vm) vm.NewPassword = NewPassBox.Password;
        }

        private void ConfirmPassBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is ProfileViewModel vm) vm.ConfirmPassword = ConfirmPassBox.Password;
        }
    }
}
