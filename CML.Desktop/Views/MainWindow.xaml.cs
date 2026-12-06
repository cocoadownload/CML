using System.Windows;
using CML.Desktop.ViewModels;

namespace CML.Desktop.Views
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _vm;

        public MainWindow()
        {
            InitializeComponent();
            _vm = new MainViewModel();
            DataContext = _vm;
            Loaded += async (_, _) => await _vm.InitializeAsync();
        }

        private void ThemeCustomizerButton_Click(object sender, RoutedEventArgs e)
        {
            ThemeCustomizerPopup.IsOpen = !ThemeCustomizerPopup.IsOpen;
        }

        private void UserMenuButton_Click(object sender, RoutedEventArgs e)
        {
            UserMenuPopup.IsOpen = !UserMenuPopup.IsOpen;
        }

        private void MenuOpenProfile_Click(object sender, RoutedEventArgs e)
        {
            UserMenuPopup.IsOpen = false;
            _vm.OpenProfileTabCommand.Execute(0);
        }

        private void MenuOpenPassword_Click(object sender, RoutedEventArgs e)
        {
            UserMenuPopup.IsOpen = false;
            _vm.OpenProfileTabCommand.Execute(1);
        }
    }
}
