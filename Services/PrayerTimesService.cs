using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using RamadanCompanion.Models;
using RamadanCompanion.Models.Api;

namespace RamadanCompanion.Services
{
    // خطأ مفهوم للمستخدم: لا يوجد اتصال، أو المدينة غير صحيحة
    public class PrayerTimesException : Exception
    {
        public bool IsConnectionError { get; }

        public PrayerTimesException(string message, bool isConnectionError, Exception? inner = null)
            : base(message, inner)
        {
            IsConnectionError = isConnectionError;
        }
    }

    // يجلب المواقيت من Aladhan ويحوّل الـ JSON إلى DayPrayerTimes
    public class PrayerTimesService
    {
        // HttpClient واحد فقط لكل التطبيق (إنشاء واحد لكل طلب يستهلك الاتصالات)
        private static readonly HttpClient Http = new()
        {
            BaseAddress = new Uri("https://api.aladhan.com/v1/"),
            Timeout = TimeSpan.FromSeconds(15)
        };

        public async Task<DayPrayerTimes> GetTodayAsync(string city, string country, int method, int hijriAdjustment = 0)
        {
            string date = DateTime.Today.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
            string url = $"timingsByCity/{date}?{Query(city, country, method, hijriAdjustment)}";

            JsonElement data = await SendAsync(url);
            var day = data.Deserialize<AladhanData>() ?? throw InvalidResponse();
            return ToDay(day);
        }

        public async Task<List<DayPrayerTimes>> GetMonthAsync(string city, string country, int method, int month, int year, int hijriAdjustment = 0)
        {
            string url = $"calendarByCity/{year}/{month}?{Query(city, country, method, hijriAdjustment)}";

            JsonElement data = await SendAsync(url);
            var days = data.Deserialize<List<AladhanData>>() ?? throw InvalidResponse();
            return days.Select(ToDay).ToList();
        }

        // تحاول من الإنترنت (وتحفظ الشهر كاملاً)، وإذا فشلت تقرأ من الملف المحفوظ مع IsFromCache = true
        public async Task<PrayerTimesResult> GetTimingsForDateAsync(DateTime date, PrayerLocation location)
        {
            // إذا جلبنا هذا الشهر اليوم فلا حاجة لطلب جديد
            var cached = PrayerTimesCache.Find(location, date);
            if (cached is not null && cached.Value.UpdatedAt.Date == DateTime.Today)
            {
                return new PrayerTimesResult { Day = cached.Value.Day, IsFromCache = false, UpdatedAt = cached.Value.UpdatedAt };
            }

            try
            {
                var month = await GetMonthAsync(location.City, location.Country, location.Method,
                    date.Month, date.Year, location.HijriAdjustment);
                PrayerTimesCache.Save(location, month);

                DayPrayerTimes day = month.FirstOrDefault(d => d.Date.Date == date.Date) ?? throw InvalidResponse();
                return new PrayerTimesResult { Day = day, IsFromCache = false, UpdatedAt = DateTime.Now };
            }
            catch (PrayerTimesException ex) when (ex.IsConnectionError && cached is not null)
            {
                return new PrayerTimesResult { Day = cached.Value.Day, IsFromCache = true, UpdatedAt = cached.Value.UpdatedAt };
            }
        }

        // مواقيت فترة كاملة (الإمساكية): نجلب كل شهر ميلادي تمرّ به الفترة مرة واحدة ونحفظه.
        // forceRefresh = زر «تحديث المواقيت»، وبدونه نستعمل المحفوظ إن كان كاملاً وجُلب اليوم.
        public async Task<PrayerRangeResult> GetRangeAsync(DateTime from, int daysCount, PrayerLocation location, bool forceRefresh = false)
        {
            DateTime to = from.Date.AddDays(daysCount - 1);
            var cached = PrayerTimesCache.FindRange(location, from, to);
            if (!forceRefresh && cached is not null && cached.Value.Days.Count == daysCount
                && cached.Value.UpdatedAt.Date == DateTime.Today)
            {
                return new PrayerRangeResult { Days = cached.Value.Days, IsFromCache = false, UpdatedAt = cached.Value.UpdatedAt };
            }

            try
            {
                var days = new List<DayPrayerTimes>();
                for (var month = new DateTime(from.Year, from.Month, 1); month <= to; month = month.AddMonths(1))
                {
                    var monthDays = await GetMonthAsync(location.City, location.Country, location.Method,
                        month.Month, month.Year, location.HijriAdjustment);
                    PrayerTimesCache.Save(location, monthDays);
                    days.AddRange(monthDays.Where(d => d.Date.Date >= from.Date && d.Date.Date <= to));
                }

                return new PrayerRangeResult { Days = days.OrderBy(d => d.Date).ToList(), IsFromCache = false, UpdatedAt = DateTime.Now };
            }
            catch (PrayerTimesException ex) when (ex.IsConnectionError && cached is not null && cached.Value.Days.Count > 0)
            {
                return new PrayerRangeResult { Days = cached.Value.Days, IsFromCache = true, UpdatedAt = cached.Value.UpdatedAt };
            }
        }

        public Task<PrayerTimesResult> GetTodayAsync(PrayerLocation location) =>
            GetTimingsForDateAsync(DateTime.Today, location);

        private static string Query(string city, string country, int method, int hijriAdjustment)
        {
            return $"city={Uri.EscapeDataString(city.Trim())}&country={Uri.EscapeDataString(country.Trim())}" +
                   $"&method={method}&adjustment={hijriAdjustment}";
        }

        private static async Task<JsonElement> SendAsync(string url)
        {
            HttpResponseMessage response;
            try
            {
                response = await Http.GetAsync(url);
            }
            catch (HttpRequestException ex)
            {
                throw new PrayerTimesException(LanguageService.Get("Prayer_NoConnection"), true, ex);
            }
            catch (TaskCanceledException ex)
            {
                throw new PrayerTimesException(LanguageService.Get("Prayer_NoConnection"), true, ex);
            }

            AladhanResponse<JsonElement>? body;
            try
            {
                body = await response.Content.ReadFromJsonAsync<AladhanResponse<JsonElement>>();
            }
            catch (JsonException ex)
            {
                throw new PrayerTimesException(LanguageService.Get("Prayer_InvalidCity"), false, ex);
            }

            // مدينة خاطئة: Status Code 400 و data نص وليس كائناً
            if (!response.IsSuccessStatusCode || body is null || body.Code != 200
                || body.Data.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array))
            {
                throw new PrayerTimesException(LanguageService.Get("Prayer_InvalidCity"), false);
            }

            return body.Data;
        }

        private static PrayerTimesException InvalidResponse() =>
            new(LanguageService.Get("Prayer_InvalidCity"), false);

        internal static DayPrayerTimes ToDay(AladhanData data)
        {
            var hijri = data.Date.Hijri;

            return new DayPrayerTimes
            {
                Date = DateTime.ParseExact(data.Date.Gregorian.Date, "dd-MM-yyyy", CultureInfo.InvariantCulture),
                Imsak = ParseTime(data.Timings.Imsak),
                Fajr = ParseTime(data.Timings.Fajr),
                Sunrise = ParseTime(data.Timings.Sunrise),
                Dhuhr = ParseTime(data.Timings.Dhuhr),
                Asr = ParseTime(data.Timings.Asr),
                Maghrib = ParseTime(data.Timings.Maghrib),
                Isha = ParseTime(data.Timings.Isha),
                HijriDay = int.TryParse(hijri.Day, out int d) ? d : 0,
                HijriMonth = hijri.Month.Number,
                HijriYear = int.TryParse(hijri.Year, out int y) ? y : 0,
                HijriMonthAr = hijri.Month.Ar,
                HijriMonthEn = hijri.Month.En
            };
        }

        // في calendarByCity يأتي الوقت هكذا "05:12 (+03)" فنأخذ أول 5 أحرف فقط
        internal static TimeSpan ParseTime(string value)
        {
            string hhmm = value.Length >= 5 ? value[..5] : value;
            return TimeSpan.ParseExact(hhmm, @"hh\:mm", CultureInfo.InvariantCulture);
        }
    }
}
