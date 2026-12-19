using RamadanCompanion.Models;

namespace RamadanCompanion.Services
{
    public enum RamadanPhase
    {
        NoSeason,
        BeforeRamadan,
        During,
        After
    }

    // نتيجة حساب يوم رمضان
    public record RamadanDayInfo(RamadanPhase Phase, int Day, int DaysCount, DateTime FirstFastingDay, DateTime StartsAt)
    {
        public int DaysLeft => Phase == RamadanPhase.During ? DaysCount - Day : Phase == RamadanPhase.BeforeRamadan ? DaysCount : 0;

        // الوقت الباقي على بداية رمضان (بعد أذان العشاء ليلة أول يوم)
        public TimeSpan TimeUntilStart(DateTime now) => StartsAt > now ? StartsAt - now : TimeSpan.Zero;
    }

    // منطق يوم رمضان: اليوم الجديد يبدأ بعد أذان العشاء وليس بعد منتصف الليل،
    // أي أن العشاء تبقى في نفس اليوم، والتراويح تُحسب لليوم التالي.
    public static class RamadanCalendarService
    {
        // ترجع 0 قبل رمضان، ورقماً من 1 إلى عدد أيام الموسم خلاله، و DaysCount + 1 بعد انتهائه
        public static int GetCurrentRamadanDay(DateTime now, TimeSpan ishaTime, RamadanSeason season, int hijriAdjustment = 0)
        {
            DateTime firstDay = FirstFastingDay(season, hijriAdjustment);

            // بعد العشاء نحسب اليوم التالي
            DateTime effectiveDate = now.TimeOfDay >= ishaTime ? now.Date.AddDays(1) : now.Date;
            int day = (effectiveDate - firstDay).Days + 1;

            if (day < 1)
            {
                return 0;
            }

            return Math.Min(day, season.DaysCount + 1);
        }

        public static RamadanDayInfo Calculate(DateTime now, TimeSpan? ishaTime, RamadanSeason? season, int hijriAdjustment = 0)
        {
            if (season is null)
            {
                return new RamadanDayInfo(RamadanPhase.NoSeason, 0, 30, DateTime.MinValue, DateTime.MinValue);
            }

            // بدون مواقيت نفترض العشاء 8 مساءً
            TimeSpan isha = ishaTime ?? new TimeSpan(20, 0, 0);
            DateTime firstDay = FirstFastingDay(season, hijriAdjustment);
            DateTime startsAt = firstDay.AddDays(-1).Add(isha);
            int day = GetCurrentRamadanDay(now, isha, season, hijriAdjustment);

            RamadanPhase phase = day == 0 ? RamadanPhase.BeforeRamadan
                : day > season.DaysCount ? RamadanPhase.After
                : RamadanPhase.During;

            return new RamadanDayInfo(phase, Math.Min(day, season.DaysCount), season.DaysCount, firstDay, startsAt);
        }

        // تعديل التاريخ الهجري +1 يعني أن الشهر يبدأ قبل التقويم بيوم، و -1 بعده بيوم
        public static DateTime FirstFastingDay(RamadanSeason season, int hijriAdjustment) =>
            season.StartDate.Date.AddDays(-hijriAdjustment);
    }
}
