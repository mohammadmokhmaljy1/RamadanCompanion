using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using RamadanCompanion.Data;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // بطاقة هدف: الأرقام والنصوص محسوبة من الهدف وسجلات تقدّمه
    public partial class GoalItemViewModel : ObservableObject
    {
        private static readonly string[] Icons = { "IconBook", "IconStar", "IconHands", "IconClockSmall", "IconGift", "IconUsers", "IconHeart", "IconSun" };

        public Goal Goal { get; }
        public IReadOnlyList<GoalProgress> Progress { get; }
        private readonly int _currentDay;
        private readonly int _daysCount;

        public GoalItemViewModel(Goal goal, IEnumerable<GoalProgress> progress, int currentDay, int daysCount)
        {
            Goal = goal;
            Progress = progress.OrderBy(p => p.RamadanDay).ToList();
            _currentDay = currentDay;
            _daysCount = daysCount;
        }

        public bool IsDaily => Goal.GoalType == GoalRepository.DailyType;
        public string Title => Goal.Title;
        public string? Description => Goal.Description;
        public string TypeText => LanguageService.Get(IsDaily ? "Goals_TypeDaily" : "Goals_TypeCumulative");

        public Geometry Icon => (Geometry)Application.Current.FindResource(Icons[Goal.GoalId % Icons.Length]);

        // اليومي: قيمة اليوم من الهدف. التراكمي: المجموع من الهدف
        public decimal TodayValue => Progress.FirstOrDefault(p => p.RamadanDay == _currentDay)?.Value ?? 0;
        public decimal Total => Progress.Sum(p => p.Value);
        public decimal Current => IsDaily ? TodayValue : Total;

        public double Percent => Goal.TargetValue <= 0 ? 0 : Math.Min(100, (double)(Current / Goal.TargetValue) * 100);
        public string PercentText => $"{Math.Round(Percent)}%";
        public bool IsComplete => Current >= Goal.TargetValue;

        public string ValueText => IsDaily
            ? LanguageService.Format("Goals_ValueToday", Num(Current), Num(Goal.TargetValue), Goal.Unit)
            : LanguageService.Format("Goals_Value", Num(Current), Num(Goal.TargetValue), Goal.Unit);

        public string HintText
        {
            get
            {
                if (IsComplete)
                {
                    return LanguageService.Get(IsDaily ? "Goals_DoneToday" : "Goals_Done");
                }

                if (IsDaily)
                {
                    int streak = Streak();
                    return streak > 1
                        ? LanguageService.Format("Goals_Streak", LanguageService.Count(streak, "Count_Days"))
                        : LastLogText();
                }

                // التراكمي: كم بقي وكم يلزم يومياً حتى نهاية الشهر
                decimal left = Goal.TargetValue - Total;
                int days = QuranPlanCalculator.RemainingDays(_daysCount, _currentDay);
                decimal perDay = Math.Ceiling(left / days);
                return LanguageService.Format("Goals_LeftPerDay", Num(left), Goal.Unit, Num(perDay));
            }
        }

        // عدد الأيام المتتالية التي وصل فيها للهدف اليومي (حتى اليوم أو أمس)
        private int Streak()
        {
            int day = TodayValue >= Goal.TargetValue ? _currentDay : _currentDay - 1;
            int streak = 0;
            while (day >= 1 && Progress.FirstOrDefault(p => p.RamadanDay == day)?.Value >= Goal.TargetValue)
            {
                streak++;
                day--;
            }

            return streak;
        }

        private string LastLogText()
        {
            var last = Progress.OrderByDescending(p => p.UpdatedAt).FirstOrDefault();
            if (last is null)
            {
                return LanguageService.Get("Goals_NoProgress");
            }

            string when = last.UpdatedAt.Date == DateTime.Today ? LanguageService.Get("Goals_Today")
                : last.UpdatedAt.Date == DateTime.Today.AddDays(-1) ? LanguageService.Get("Goals_Yesterday")
                : LanguageService.Format("Quran_RamadanDay", last.RamadanDay);
            return LanguageService.Format("Goals_LastLog", when);
        }

        // 18 بدل 18.00، و 2.5 تبقى كما هي
        public static string Num(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
