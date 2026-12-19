namespace RamadanCompanion.Models
{
    // مواقيت يوم واحد بعد تحويلها من نص إلى وقت، وهي ما تستعمله الشاشات والتذكيرات
    public class DayPrayerTimes
    {
        public DateTime Date { get; set; }

        public TimeSpan Imsak { get; set; }
        public TimeSpan Fajr { get; set; }
        public TimeSpan Sunrise { get; set; }
        public TimeSpan Dhuhr { get; set; }
        public TimeSpan Asr { get; set; }
        public TimeSpan Maghrib { get; set; }
        public TimeSpan Isha { get; set; }

        public int HijriDay { get; set; }
        public int HijriMonth { get; set; }
        public int HijriYear { get; set; }
        public string HijriMonthAr { get; set; } = string.Empty;
        public string HijriMonthEn { get; set; } = string.Empty;

        public DateTime At(TimeSpan time) => Date.Date + time;

        // الصلوات الخمس بالترتيب
        public IReadOnlyList<(string Key, TimeSpan Time)> FivePrayers => new[]
        {
            ("Fajr", Fajr),
            ("Dhuhr", Dhuhr),
            ("Asr", Asr),
            ("Maghrib", Maghrib),
            ("Isha", Isha)
        };
    }
}
