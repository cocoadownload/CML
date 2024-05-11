using System.Globalization;

namespace CML
{
    public static class CMLExtension
    {
        public static string GetPersianDate(this DateTime dateTime)
        {
            PersianCalendar pc = new PersianCalendar();
            return pc.GetYear(dateTime) + "/" + pc.GetMonth(dateTime).ToString("00") + "/" + pc.GetDayOfMonth(dateTime).ToString("00");
        }
    }
}
