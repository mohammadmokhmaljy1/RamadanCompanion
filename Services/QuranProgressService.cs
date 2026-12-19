using RamadanCompanion.Data;
using RamadanCompanion.Models;

namespace RamadanCompanion.Services
{
    // ملخّص الختمة الآن (تستعمله شاشة القرآن وبطاقة الورد في الرئيسية)
    public record QuranProgress(QuranPlan Plan, int PagesRead, int ReadToday, int CurrentDay, int DaysCount)
    {
        public int RemainingDays => QuranPlanCalculator.RemainingDays(DaysCount, CurrentDay);
        public int TodayTarget => QuranPlanCalculator.TodayTarget(Plan.TargetKhatmas, PagesRead - ReadToday, RemainingDays);
        public int LeftToday => Math.Max(0, TodayTarget - ReadToday);
        public bool WirdDone => TodayTarget > 0 && ReadToday >= TodayTarget;
        public int CompletedKhatmas => QuranPlanCalculator.CompletedKhatmas(PagesRead);

        // الصفحة التالية المقترحة: بعد آخر صفحة، وبعد 604 نعود إلى 1
        public int NextPage => Plan.LastPage >= QuranPlanCalculator.PagesPerKhatma ? 1 : Plan.LastPage + 1;
    }

    public class QuranProgressService
    {
        private readonly QuranPlanRepository _plans = new();
        private readonly QuranReadingLogRepository _logs = new();

        // يوم الحساب: يوم رمضان الحالي، أو 1 قبل رمضان، أو آخر يوم بعده
        public static int CurrentDay(RamadanDayInfo info) => info.Phase switch
        {
            RamadanPhase.During => info.Day,
            RamadanPhase.After => info.DaysCount,
            _ => 1
        };

        public async Task<QuranProgress?> LoadAsync()
        {
            var state = AppState.Instance;
            if (SessionService.CurrentUser is null || state.Season is null)
            {
                return null;
            }

            var plan = await _plans.GetAsync(SessionService.CurrentUser.UserId, state.Season.SeasonId);
            if (plan is null)
            {
                return null;
            }

            var info = state.DayInfo;
            int day = CurrentDay(info);
            int total = await _logs.GetPagesSumAsync(plan.PlanId);
            int today = info.Phase == RamadanPhase.During ? await _logs.GetPagesSumAsync(plan.PlanId, day) : 0;

            return new QuranProgress(plan, total, today, day, state.Season.DaysCount);
        }
    }
}
