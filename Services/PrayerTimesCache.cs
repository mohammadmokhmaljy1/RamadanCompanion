using System.IO;
using System.Text.Json;
using RamadanCompanion.Models;

namespace RamadanCompanion.Services
{
    // نسخة محفوظة من مواقيت الشهر في %AppData%\RamadanCompanion\prayer-times.json للعمل بدون اتصال
    public static class PrayerTimesCache
    {
        private sealed class CacheFile
        {
            public string City { get; set; } = string.Empty;
            public string Country { get; set; } = string.Empty;
            public int Method { get; set; }
            public int HijriAdjustment { get; set; }
            public DateTime UpdatedAt { get; set; }
            public List<DayPrayerTimes> Days { get; set; } = new();
        }

        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

        private static string FilePath => Path.Combine(SessionService.AppDataFolder, "prayer-times.json");

        public static DateTime? LastUpdated => Load()?.UpdatedAt;

        private static CacheFile? Load()
        {
            try
            {
                return File.Exists(FilePath)
                    ? JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(FilePath))
                    : null;
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                return null;
            }
        }

        // نضيف أيام الشهر الجديد إلى المحفوظ (للموقع نفسه)، ونحذف الأيام الأقدم من شهرين
        public static void Save(PrayerLocation location, IEnumerable<DayPrayerTimes> days)
        {
            CacheFile? current = Load();
            bool sameLocation = current is not null
                && location.SameAs(new PrayerLocation(current.City, current.Country, current.Method, current.HijriAdjustment));

            var merged = (sameLocation ? current!.Days : new List<DayPrayerTimes>())
                .Where(d => d.Date >= DateTime.Today.AddMonths(-2))
                .ToDictionary(d => d.Date.Date);

            foreach (var day in days)
            {
                merged[day.Date.Date] = day;
            }

            var file = new CacheFile
            {
                City = location.City,
                Country = location.Country,
                Method = location.Method,
                HijriAdjustment = location.HijriAdjustment,
                UpdatedAt = DateTime.Now,
                Days = merged.Values.OrderBy(d => d.Date).ToList()
            };

            File.WriteAllText(FilePath, JsonSerializer.Serialize(file, Options));
        }

        public static (DayPrayerTimes Day, DateTime UpdatedAt)? Find(PrayerLocation location, DateTime date)
        {
            CacheFile? file = Load();
            if (file is null
                || !location.SameAs(new PrayerLocation(file.City, file.Country, file.Method, file.HijriAdjustment)))
            {
                return null;
            }

            DayPrayerTimes? day = file.Days.FirstOrDefault(d => d.Date.Date == date.Date);
            return day is null ? null : (day, file.UpdatedAt);
        }

        // أيام فترة كاملة (مثل أيام رمضان) من الملف المحفوظ، مع وقت آخر تحديث
        public static (List<DayPrayerTimes> Days, DateTime UpdatedAt)? FindRange(PrayerLocation location, DateTime from, DateTime to)
        {
            CacheFile? file = Load();
            if (file is null
                || !location.SameAs(new PrayerLocation(file.City, file.Country, file.Method, file.HijriAdjustment)))
            {
                return null;
            }

            var days = file.Days.Where(d => d.Date.Date >= from.Date && d.Date.Date <= to.Date).OrderBy(d => d.Date).ToList();
            return (days, file.UpdatedAt);
        }

        // للإعدادات: أول وآخر يوم محفوظ للموقع الحالي ووقت آخر جلب
        public static (DateTime First, DateTime Last, DateTime UpdatedAt)? Summary(PrayerLocation location)
        {
            CacheFile? file = Load();
            if (file is null || file.Days.Count == 0
                || !location.SameAs(new PrayerLocation(file.City, file.Country, file.Method, file.HijriAdjustment)))
            {
                return null;
            }

            return (file.Days.Min(d => d.Date), file.Days.Max(d => d.Date), file.UpdatedAt);
        }

        // عند تغيير المدينة في الإعدادات نمسح المحفوظ القديم
        public static void Clear()
        {
            if (File.Exists(FilePath))
            {
                File.Delete(FilePath);
            }
        }
    }
}
