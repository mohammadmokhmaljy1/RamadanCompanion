namespace RamadanCompanion.Models
{
    // بيانات الموقع اللازمة لجلب المواقيت (من UserSettings)
    public record PrayerLocation(string City, string Country, int Method, int HijriAdjustment = 0)
    {
        public static PrayerLocation From(UserSetting settings) =>
            new(settings.City, settings.Country, settings.CalculationMethod, settings.HijriAdjustment);

        public bool SameAs(PrayerLocation other) =>
            string.Equals(City.Trim(), other.City.Trim(), StringComparison.OrdinalIgnoreCase)
            && string.Equals(Country.Trim(), other.Country.Trim(), StringComparison.OrdinalIgnoreCase)
            && Method == other.Method
            && HijriAdjustment == other.HijriAdjustment;
    }

    // نتيجة جلب مواقيت يوم: هل جاءت من الإنترنت أم من النسخة المحفوظة؟
    public class PrayerTimesResult
    {
        public required DayPrayerTimes Day { get; init; }
        public bool IsFromCache { get; init; }
        public DateTime UpdatedAt { get; init; }
    }

    // نتيجة جلب مواقيت عدة أيام (الإمساكية)
    public class PrayerRangeResult
    {
        public required List<DayPrayerTimes> Days { get; init; }
        public bool IsFromCache { get; init; }
        public DateTime UpdatedAt { get; init; }
    }
}
