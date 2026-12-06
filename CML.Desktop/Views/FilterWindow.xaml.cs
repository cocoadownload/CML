using System.Windows;
using CML.Desktop.ViewModels;
using CML.ViewModels;

namespace CML.Desktop.Views
{
    public partial class FilterWindow : Window
    {
        public FilterVM ResultFilter { get; private set; }

        public FilterWindow(
            FilterVM currentFilter,
            IEnumerable<SelectOptionItem<int?>> letterTypes,
            IEnumerable<SelectOptionItem<string?>> users)
        {
            InitializeComponent();
            ResultFilter = new FilterVM();

            TypeCombo.ItemsSource = letterTypes.ToList();
            TypeCombo.SelectedValue = currentFilter.Type_Id;

            SendReceiveCombo.ItemsSource = new[]
            {
                new SelectOptionItem<string?> { Value = null, Display = "همه" },
                new SelectOptionItem<string?> { Value = "Receiver", Display = "سند ارسال شده" },
                new SelectOptionItem<string?> { Value = "Sender", Display = "سند دریافت شده" }
            };
            SendReceiveCombo.SelectedValue = currentFilter.Send_Receive;

            var userList = users.ToList();
            CreatorCombo.ItemsSource = userList;
            CreatorCombo.SelectedValue = currentFilter.CreatorUser;

            MentionCombo.ItemsSource = userList;
            MentionCombo.SelectedValue = currentFilter.Mention_id;

            TitleBox.Text = currentFilter.Letter_Title ?? string.Empty;
            LetterNumBox.Text = currentFilter.Letter_Num ?? string.Empty;
            SenderBox.Text = currentFilter.Sender ?? string.Empty;
            ReceiverBox.Text = currentFilter.Receiver ?? string.Empty;
            DatePicker.SelectedPersianDate = currentFilter.PersianDate ?? string.Empty;
            ReferenceBox.Text = currentFilter.Refrence ?? string.Empty;
            OnlyUnreadCheck.IsChecked = currentFilter.OnlyUnread == true;
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            TypeCombo.SelectedValue = null;
            SendReceiveCombo.SelectedValue = null;
            CreatorCombo.SelectedValue = null;
            MentionCombo.SelectedValue = null;
            TitleBox.Text = string.Empty;
            LetterNumBox.Text = string.Empty;
            SenderBox.Text = string.Empty;
            ReceiverBox.Text = string.Empty;
            DatePicker.SelectedPersianDate = string.Empty;
            ReferenceBox.Text = string.Empty;
            OnlyUnreadCheck.IsChecked = false;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private void Apply_Click(object sender, RoutedEventArgs e)
        {
            ResultFilter = new FilterVM
            {
                Type_Id = TypeCombo.SelectedValue as int?,
                Send_Receive = SendReceiveCombo.SelectedValue as string,
                Letter_Title = string.IsNullOrWhiteSpace(TitleBox.Text) ? null : TitleBox.Text.Trim(),
                Letter_Num = string.IsNullOrWhiteSpace(LetterNumBox.Text) ? null : LetterNumBox.Text.Trim(),
                Sender = string.IsNullOrWhiteSpace(SenderBox.Text) ? null : SenderBox.Text.Trim(),
                Receiver = string.IsNullOrWhiteSpace(ReceiverBox.Text) ? null : ReceiverBox.Text.Trim(),
                PersianDate = string.IsNullOrWhiteSpace(DatePicker.SelectedPersianDate) ? null : DatePicker.SelectedPersianDate.Trim(),
                Refrence = string.IsNullOrWhiteSpace(ReferenceBox.Text) ? null : ReferenceBox.Text.Trim(),
                CreatorUser = CreatorCombo.SelectedValue as string,
                Mention_id = MentionCombo.SelectedValue as string,
                OnlyUnread = OnlyUnreadCheck.IsChecked == true ? true : null
            };
            DialogResult = true;
        }
    }
}
