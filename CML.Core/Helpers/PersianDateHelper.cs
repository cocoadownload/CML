using System.Globalization;

namespace CML.Helpers
{
    public static class PersianDateHelper
    {
        private static readonly PersianCalendar Pc = new();

        public static readonly string[] PersianMonthNames =
        {
            "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
            "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
        };

        public static string ToEnglishDigits(string? input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            string[] persian = { "۰", "۱", "۲", "۳", "۴", "۵", "۶", "۷", "۸", "۹" };
            string[] arabic = { "٠", "١", "٢", "٣", "٤", "٥", "٦", "٧", "٨", "٩" };

            var result = input;
            for (int i = 0; i < 10; i++)
            {
                result = result.Replace(persian[i], i.ToString(), StringComparison.Ordinal)
                               .Replace(arabic[i], i.ToString(), StringComparison.Ordinal);
            }
            return result;
        }

        public static string ToPersianDigits(string? input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            char[] persian = { '۰', '۱', '۲', '۳', '۴', '۵', '۶', '۷', '۸', '۹' };
            var chars = input.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] >= '0' && chars[i] <= '9')
                {
                    chars[i] = persian[chars[i] - '0'];
                }
            }
            return new string(chars);
        }

        public static string ToPersianDate(DateTime dateTime)
        {
            return $"{Pc.GetYear(dateTime):0000}/{Pc.GetMonth(dateTime):00}/{Pc.GetDayOfMonth(dateTime):00}";
        }

        public static string ToPersianDayHeader(DateTime dateTime)
        {
            var dayName = Pc.GetDayOfWeek(dateTime) switch
            {
                DayOfWeek.Saturday => "شنبه",
                DayOfWeek.Sunday => "یکشنبه",
                DayOfWeek.Monday => "دوشنبه",
                DayOfWeek.Tuesday => "سه‌شنبه",
                DayOfWeek.Wednesday => "چهارشنبه",
                DayOfWeek.Thursday => "پنج‌شنبه",
                DayOfWeek.Friday => "جمعه",
                _ => ""
            };
            var year = Pc.GetYear(dateTime);
            var monthName = PersianMonthNames[Pc.GetMonth(dateTime) - 1];
            var day = Pc.GetDayOfMonth(dateTime);
            return ToPersianDigits($"{dayName} {day} {monthName} {year} - {dateTime:HH:mm:ss}");
        }

        public static bool TryParsePersianDate(string? persianDate, out DateTime result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(persianDate))
                return false;

            var clean = ToEnglishDigits(persianDate.Trim());
            var parts = clean.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3)
                return false;

            if (!int.TryParse(parts[0], out int year) ||
                !int.TryParse(parts[1], out int month) ||
                !int.TryParse(parts[2], out int day))
            {
                return false;
            }

            try
            {
                result = Pc.ToDateTime(year, month, day, 0, 0, 0, 0);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
