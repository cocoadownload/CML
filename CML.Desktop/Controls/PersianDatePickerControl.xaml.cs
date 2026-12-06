using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CML.Helpers;

namespace CML.Desktop.Controls
{
    public partial class PersianDatePickerControl : UserControl
    {
        private static readonly PersianCalendar Pc = new();

        private int _viewYear;
        private int _viewMonth;

        public static readonly DependencyProperty SelectedPersianDateProperty =
            DependencyProperty.Register(
                nameof(SelectedPersianDate),
                typeof(string),
                typeof(PersianDatePickerControl),
                new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public string? SelectedPersianDate
        {
            get => (string?)GetValue(SelectedPersianDateProperty);
            set => SetValue(SelectedPersianDateProperty, value);
        }

        public PersianDatePickerControl()
        {
            InitializeComponent();
            var now = DateTime.Now;
            _viewYear = Pc.GetYear(now);
            _viewMonth = Pc.GetMonth(now);
        }

        private void CalendarButton_Click(object sender, RoutedEventArgs e)
        {
            if (PersianDateHelper.TryParsePersianDate(SelectedPersianDate, out var parsed))
            {
                _viewYear = Pc.GetYear(parsed);
                _viewMonth = Pc.GetMonth(parsed);
            }
            else
            {
                var now = DateTime.Now;
                _viewYear = Pc.GetYear(now);
                _viewMonth = Pc.GetMonth(now);
            }

            RenderCalendar();
            CalendarPopup.IsOpen = !CalendarPopup.IsOpen;
        }

        private void PrevMonth_Click(object sender, RoutedEventArgs e)
        {
            _viewMonth--;
            if (_viewMonth < 1)
            {
                _viewMonth = 12;
                _viewYear--;
            }
            RenderCalendar();
        }

        private void NextMonth_Click(object sender, RoutedEventArgs e)
        {
            _viewMonth++;
            if (_viewMonth > 12)
            {
                _viewMonth = 1;
                _viewYear++;
            }
            RenderCalendar();
        }

        private void PrevYear_Click(object sender, RoutedEventArgs e)
        {
            _viewYear--;
            RenderCalendar();
        }

        private void NextYear_Click(object sender, RoutedEventArgs e)
        {
            _viewYear++;
            RenderCalendar();
        }

        private void Today_Click(object sender, RoutedEventArgs e)
        {
            SelectedPersianDate = PersianDateHelper.ToPersianDate(DateTime.Now);
            CalendarPopup.IsOpen = false;
        }

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            SelectedPersianDate = string.Empty;
            CalendarPopup.IsOpen = false;
        }

        private void RenderCalendar()
        {
            DaysGrid.Children.Clear();
            var monthName = PersianDateHelper.PersianMonthNames[_viewMonth - 1];
            MonthYearLabel.Text = $"{monthName} {PersianDateHelper.ToPersianDigits(_viewYear.ToString())}";

            int daysInMonth = Pc.GetDaysInMonth(_viewYear, _viewMonth);
            var firstDay = Pc.ToDateTime(_viewYear, _viewMonth, 1, 0, 0, 0, 0);
            int startOffset = Pc.GetDayOfWeek(firstDay) switch
            {
                DayOfWeek.Saturday => 0,
                DayOfWeek.Sunday => 1,
                DayOfWeek.Monday => 2,
                DayOfWeek.Tuesday => 3,
                DayOfWeek.Wednesday => 4,
                DayOfWeek.Thursday => 5,
                DayOfWeek.Friday => 6,
                _ => 0
            };

            string? selectedNorm = PersianDateHelper.TryParsePersianDate(SelectedPersianDate, out var selDt)
                ? PersianDateHelper.ToPersianDate(selDt)
                : null;
            string todayNorm = PersianDateHelper.ToPersianDate(DateTime.Now);

            for (int i = 0; i < startOffset; i++)
            {
                DaysGrid.Children.Add(new Border());
            }

            for (int day = 1; day <= daysInMonth; day++)
            {
                string formatted = $"{_viewYear:0000}/{_viewMonth:00}/{day:00}";
                bool isSelected = formatted == selectedNorm;
                bool isToday = formatted == todayNorm;

                var btn = new Button
                {
                    Content = PersianDateHelper.ToPersianDigits(day.ToString()),
                    Margin = new Thickness(1.5),
                    Height = 31,
                    FontSize = 12,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = formatted,
                    BorderThickness = new Thickness(isToday && !isSelected ? 1 : 0)
                };

                if (isSelected)
                {
                    btn.SetResourceReference(Control.BackgroundProperty, "PrimaryBrush");
                    btn.SetResourceReference(Control.ForegroundProperty, "PrimaryContrastBrush");
                    btn.FontWeight = FontWeights.Bold;
                }
                else
                {
                    btn.Background = Brushes.Transparent;
                    btn.SetResourceReference(Control.ForegroundProperty, "TextPrimaryBrush");
                    if (isToday)
                    {
                        btn.SetResourceReference(Control.BorderBrushProperty, "PrimaryBrush");
                        btn.FontWeight = FontWeights.Bold;
                    }
                }

                btn.Click += (s, _) =>
                {
                    if (s is Button b && b.Tag is string dateVal)
                    {
                        SelectedPersianDate = dateVal;
                        CalendarPopup.IsOpen = false;
                    }
                };

                DaysGrid.Children.Add(btn);
            }
        }
    }
}
