using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CML.Desktop.ViewModels;

namespace CML.Desktop.Views
{
    public partial class LettersListView : UserControl
    {
        public LettersListView()
        {
            InitializeComponent();
        }

        private async void OpenAdvancedFilter_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not LettersListViewModel vm) return;

            var win = new FilterWindow(vm.ActiveFilter, vm.LetterTypes, vm.UsersLookup)
            {
                Owner = Window.GetWindow(this)
            };
            if (win.ShowDialog() == true)
            {
                await vm.ApplyAdvancedFilterAsync(win.ResultFilter);
            }
        }

        private void QuickSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is LettersListViewModel vm && vm.ApplyQuickSearchCommand.CanExecute(null))
            {
                vm.ApplyQuickSearchCommand.Execute(null);
            }
        }

        private void LettersGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is LettersListViewModel vm && vm.SelectedLetter != null)
            {
                vm.EditLetterCommand.Execute(vm.SelectedLetter);
            }
        }
    }
}
