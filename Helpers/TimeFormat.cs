using System.Globalization;
using RamadanCompanion.Services;

namespace RamadanCompanion.Helpers
{
    public static class TimeFormat
    {
        // 4:52 (بدون ص/م) للبطاقات الصغيرة
        public static string Short(TimeSpan time) =>
            DateTime.Today.Add(time).ToString("h:mm", CultureInfo.InvariantCulture);

        // 4:52 ص / 4:52 AM
        public static string WithPeriod(TimeSpan time)
        {
            DateTime t = DateTime.Today.Add(time);
            string period = t.Hour < 12 ? LanguageService.Get("Time_AM") : LanguageService.Get("Time_PM");
            return $"{t.ToString("h:mm", CultureInfo.InvariantCulture)} {period}";
        }

        // 02:52:52 للعدّ التنازلي
        public static string Countdown(TimeSpan span)
        {
            if (span < TimeSpan.Zero)
            {
                span = TimeSpan.Zero;
            }

            return $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
        }
    }

    // خانة وقت صغيرة: اسم الصلاة + الوقت
    public record TimeCell(string Label, string Time);
}
