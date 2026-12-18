using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using RamadanCompanion.Data;
using RamadanCompanion.Helpers;
using RamadanCompanion.Models;

namespace RamadanCompanion.Services
{
    // تذكير واحد محسوب لوقت محدد (مثلاً: الإفطار قبل المغرب بـ 15 دقيقة يوم 19 فبراير)
    public record ScheduledReminder(string Key, DateTime DueAt, string Title, string Message, string? Page, bool PlaySound);

    // يفحص كل دقيقة: هل حان وقت تذكير؟ المواعيد من مواقيت اليوم والغد ناقص/زائد الدقائق في NotificationSettings
    public static class ReminderScheduler
    {
        // إذا تأخر المؤقت (الجهاز كان نائماً مثلاً) نرسل التذكير إن لم يمضِ عليه أكثر من هذا
        private static readonly TimeSpan LateWindow = TimeSpan.FromMinutes(5);

        // التذكيرات الخاصة برمضان (الأذان والأذكار تعمل طوال السنة)
        private static readonly HashSet<string> RamadanOnly = new() { "SAHUR", "IMSAK", "IFTAR", "TARAWIH", "QIYAM", "QURAN_WIRD" };

        private static DispatcherTimer? _timer;
        private static List<(ReminderType Type, NotificationSetting Setting)>? _settings;
        private static readonly List<ScheduledReminder> _snoozed = new();
        private static HashSet<string> _sent = new();
        private static DateTime _sentDate;
        private static bool _isChecking;

        private static string SentFile => Path.Combine(SessionService.AppDataFolder, "sent-reminders.json");

        private sealed record SentState(DateTime Date, List<string> Keys);

        public static void Start()
        {
            NotificationService.Initialize();
            NotificationService.SnoozeRequested -= OnSnooze;
            NotificationService.SnoozeRequested += OnSnooze;
            LoadSent();

            _timer ??= new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _timer.Tick -= Timer_Tick;
            _timer.Tick += Timer_Tick;
            _timer.Start();
            _ = CheckAsync();
        }

        public static void Stop()
        {
            _timer?.Stop();
            _settings = null;
            _snoozed.Clear();
        }

        // بعد حفظ الإعدادات: نعيد قراءة NotificationSettings في الفحص القادم
        public static void Invalidate() => _settings = null;

        private static void Timer_Tick(object? sender, EventArgs e) => _ = CheckAsync();

        private static void OnSnooze(string title, string message, string? page, bool sound)
        {
            DateTime due = DateTime.Now.AddMinutes(NotificationService.SnoozeMinutes);
            _snoozed.Add(new ScheduledReminder($"SNOOZE:{due:HHmmss}", due, title, message, page, sound));
        }

        private static async Task CheckAsync()
        {
            if (_isChecking || SessionService.CurrentUser is not User user || SessionService.IsAdmin)
            {
                return;
            }

            _isChecking = true;
            try
            {
                DateTime now = DateTime.Now;
                ResetSentIfNewDay(now);

                // بعد منتصف الليل: مواقيت «اليوم» المحفوظة صارت مواقيت الأمس
                AppState state = AppState.Instance;
                if (state.Today is not null && state.Today.Date.Date != now.Date && !state.IsLoading)
                {
                    await state.LoadAsync();
                }

                _settings ??= await LoadSettingsAsync(user.UserId);

                foreach (var reminder in _snoozed.Where(r => r.DueAt <= now).ToList())
                {
                    _snoozed.Remove(reminder);
                    NotificationService.Show(reminder.Title, reminder.Message, reminder.Page, reminder.PlaySound);
                }

                foreach (var reminder in await BuildAsync(state, _settings))
                {
                    if (reminder.DueAt <= now && now - reminder.DueAt < LateWindow && _sent.Add(reminder.Key))
                    {
                        SaveSent();
                        NotificationService.Show(reminder.Title, reminder.Message, reminder.Page, reminder.PlaySound);
                    }
                }
            }
            catch (Exception)
            {
                // انقطاع القاعدة أو المواقيت: نحاول في الدقيقة التالية
                _settings = null;
            }
            finally
            {
                _isChecking = false;
            }
        }

        private static async Task<List<(ReminderType, NotificationSetting)>> LoadSettingsAsync(int userId)
        {
            var types = await new ReminderTypeRepository().GetAllAsync();
            var saved = await new NotificationSettingsRepository().GetForUserAsync(userId);
            var result = new List<(ReminderType, NotificationSetting)>();

            foreach (var type in types)
            {
                // مستخدم بدون سجل لهذا النوع: نستعمل القيم الافتراضية
                NotificationSetting setting = saved.FirstOrDefault(s => s.ReminderTypeId == type.ReminderTypeId) ?? new NotificationSetting
                {
                    UserId = userId,
                    ReminderTypeId = type.ReminderTypeId,
                    IsEnabled = type.DefaultEnabled,
                    OffsetMinutes = type.DefaultOffsetMinutes,
                    FixedTime = type.DefaultFixedTime,
                    PlaySound = type.DefaultPlaySound
                };

                result.Add((type, setting));
            }

            return result;
        }

        // كل التذكيرات المفعّلة لليوم والغد
        private static async Task<List<ScheduledReminder>> BuildAsync(AppState state, List<(ReminderType Type, NotificationSetting Setting)> settings)
        {
            var list = new List<ScheduledReminder>();
            foreach (DayPrayerTimes? day in new[] { state.Today, state.Tomorrow })
            {
                if (day is null)
                {
                    continue;
                }

                foreach (var (type, setting) in settings.Where(s => s.Setting.IsEnabled))
                {
                    foreach (var reminder in ForDay(type, setting, day, state))
                    {
                        if (!RamadanOnly.Contains(type.Code) || IsDuringRamadan(reminder.DueAt, day, state))
                        {
                            list.Add(reminder);
                        }
                    }
                }
            }

            // ورد القرآن: لا نذكّر من أنهى ورد اليوم
            DateTime now = DateTime.Now;
            if (list.Any(r => r.Key.StartsWith("QURAN_WIRD", StringComparison.Ordinal)
                && r.DueAt <= now && now - r.DueAt < LateWindow && !_sent.Contains(r.Key)))
            {
                QuranProgress? progress = await new QuranProgressService().LoadAsync();
                if (progress is null || progress.WirdDone)
                {
                    list.RemoveAll(r => r.Key.StartsWith("QURAN_WIRD", StringComparison.Ordinal));
                }
                else
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i].Key.StartsWith("QURAN_WIRD", StringComparison.Ordinal))
                        {
                            list[i] = list[i] with { Message = LanguageService.Format("Notify_WirdText", LanguageService.Count(progress.LeftToday, "Count_Pages")) };
                        }
                    }
                }
            }

            return list;
        }

        private static bool IsDuringRamadan(DateTime at, DayPrayerTimes day, AppState state) =>
            RamadanCalendarService.Calculate(at, day.Isha, state.Season, state.SettingsRecord?.HijriAdjustment ?? 0).Phase == RamadanPhase.During;

        private static IEnumerable<ScheduledReminder> ForDay(ReminderType type, NotificationSetting setting, DayPrayerTimes day, AppState state)
        {
            int offset = setting.OffsetMinutes ?? 0;
            string city = state.CityDisplay;

            ScheduledReminder Make(string anchor, TimeSpan anchorTime, string title, string message, string? page)
            {
                DateTime due = day.At(anchorTime).AddMinutes(offset);
                return new ScheduledReminder($"{type.Code}:{anchor}:{day.Date:yyyyMMdd}", due, title, message, page, setting.PlaySound);
            }

            string Time(TimeSpan t) => TimeFormat.WithPeriod(t);

            switch (type.Code)
            {
                case "ADHAN":
                    foreach (var (key, time) in day.FivePrayers)
                    {
                        string prayer = LanguageService.Get("Prayer_" + key);
                        yield return offset == 0
                            ? Make(key, time, LanguageService.Format("Notify_AdhanNow", prayer), LanguageService.Format("Notify_AdhanNowText", prayer, city, Time(time)), "PrayerTimes")
                            : Make(key, time, LanguageService.Format("Notify_AdhanSoon", prayer), LanguageService.Format("Notify_AdhanSoonText", prayer, city, Math.Abs(offset), Time(time)), "PrayerTimes");
                    }

                    break;
                case "SAHUR":
                    yield return Make("Fajr", day.Fajr, LanguageService.Get("Notify_Sahur"), LanguageService.Format("Notify_SahurText", city, Time(day.Fajr)), "Home");
                    break;
                case "IMSAK":
                    yield return Make("Fajr", day.Fajr, LanguageService.Get("Notify_Imsak"), LanguageService.Format("Notify_ImsakText", Math.Abs(offset), Time(day.Fajr)), "Home");
                    break;
                case "IFTAR":
                    yield return offset == 0
                        ? Make("Maghrib", day.Maghrib, LanguageService.Get("Notify_IftarNow"), LanguageService.Get("Notify_IftarNowText"), "Worship")
                        : Make("Maghrib", day.Maghrib, LanguageService.Get("Notify_IftarSoon"), LanguageService.Format("Notify_IftarSoonText", city, Math.Abs(offset), Time(day.Maghrib)), "Worship");
                    break;
                case "TARAWIH":
                    yield return Make("Isha", day.Isha, LanguageService.Get("Notify_Tarawih"), LanguageService.Get("Notify_TarawihText"), "Worship");
                    break;
                case "QIYAM":
                    yield return Make("Fajr", day.Fajr, LanguageService.Get("Notify_Qiyam"), LanguageService.Format("Notify_QiyamText", Math.Abs(offset)), "Worship");
                    break;
                case "ADHKAR":
                    yield return Make("Fajr", day.Fajr, LanguageService.Get("Notify_AdhkarMorning"), LanguageService.Get("Notify_AdhkarText"), "Worship");
                    yield return Make("Asr", day.Asr, LanguageService.Get("Notify_AdhkarEvening"), LanguageService.Get("Notify_AdhkarText"), "Worship");
                    break;
                case "QURAN_WIRD" when setting.FixedTime is TimeSpan fixedTime:
                    yield return new ScheduledReminder($"QURAN_WIRD:{day.Date:yyyyMMdd}", day.At(fixedTime), LanguageService.Get("Notify_Wird"),
                        string.Empty, "Quran", setting.PlaySound);
                    break;
            }
        }

        // ---------- ما أُرسل اليوم (حتى لا يتكرر بعد إعادة فتح التطبيق) ----------
        private static void ResetSentIfNewDay(DateTime now)
        {
            // نحتفظ بمفاتيح الأمس أيضاً لأن تذكيرات الليل (التراويح، القيام) قد تعبر منتصف الليل
            if (_sentDate != now.Date)
            {
                _sent = _sent.Where(k => k.EndsWith(now.Date.ToString("yyyyMMdd"), StringComparison.Ordinal)
                    || k.EndsWith(now.Date.AddDays(1).ToString("yyyyMMdd"), StringComparison.Ordinal)
                    || k.EndsWith(now.Date.AddDays(-1).ToString("yyyyMMdd"), StringComparison.Ordinal)).ToHashSet();
                _sentDate = now.Date;
                SaveSent();
            }
        }

        private static void LoadSent()
        {
            try
            {
                if (File.Exists(SentFile) && JsonSerializer.Deserialize<SentState>(File.ReadAllText(SentFile)) is SentState state)
                {
                    _sent = state.Keys.ToHashSet();
                    _sentDate = state.Date;
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                _sent = new HashSet<string>();
            }
        }

        private static void SaveSent()
        {
            try
            {
                File.WriteAllText(SentFile, JsonSerializer.Serialize(new SentState(_sentDate, _sent.ToList())));
            }
            catch (IOException)
            {
                // ليس خطأ مهماً: أسوأ الاحتمالات تكرار إشعار بعد إعادة التشغيل
            }
        }
    }
}
