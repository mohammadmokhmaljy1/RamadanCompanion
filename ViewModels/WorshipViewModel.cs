using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Data;
using RamadanCompanion.Helpers;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // خانة يوم في شريط الأيام: هل سُجّل؟ وهل اكتملت عباداته؟
    public partial class WorshipDayItem : ObservableObject
    {
        public required int Day { get; init; }
        public required bool IsLogged { get; init; }
        public required bool IsComplete { get; init; }

        [ObservableProperty] private bool _isSelected;
    }

    public partial class WorshipViewModel : PageViewModel
    {
        private const int VisibleDays = 7;
        private const byte MaxRakats = 99;

        private readonly DailyWorshipLogRepository _logs = new();
        private readonly FastMissReasonRepository _reasons = new();
        private List<DailyWorshipLog> _seasonLogs = new();
        private DailyWorshipLog? _saved;
        private int _windowStart = 1;

        public override string Title => LanguageService.Get("Menu_Worship");
        public override string Subtitle => LanguageService.Get("Worship_Subtitle");

        // ---------- الحالة ----------

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowForm))]
        private bool _canLog;

        [ObservableProperty] private string _notAvailableText = string.Empty;
        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private string _savedMessage = string.Empty;
        [ObservableProperty] private string _lastSavedText = string.Empty;

        public bool ShowForm => CanLog;

        private int CurrentDay { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(TarawihNote))]
        private int _selectedDay;

        public ObservableCollection<WorshipDayItem> Days { get; } = new();
        public ObservableCollection<FastMissReason> Reasons { get; } = new();

        // ---------- الحقول ----------

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(FastingSubtitle), nameof(ShowReason))]
        private bool _fasted = true;

        [ObservableProperty] private FastMissReason? _selectedReason;
        [ObservableProperty] private string _reasonError = string.Empty;

        [ObservableProperty] private bool _congFajr;
        [ObservableProperty] private bool _congDhuhr;
        [ObservableProperty] private bool _congAsr;
        [ObservableProperty] private bool _congMaghrib;
        [ObservableProperty] private bool _congIsha;

        [ObservableProperty] private int _tarawih;
        [ObservableProperty] private int _qiyam;
        [ObservableProperty] private int _nawafil;

        [ObservableProperty] private bool _morningAdhkar;
        [ObservableProperty] private bool _eveningAdhkar;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SadaqahSubtitle))]
        private bool _sadaqah;

        public bool ShowReason => !Fasted;
        public string FastingSubtitle => LanguageService.Get(Fasted ? "Worship_Fasted" : "Worship_NotFasted");
        public string SadaqahSubtitle => LanguageService.Get(Sadaqah ? "Worship_SadaqahDone" : "Worship_SadaqahNone");
        public string TarawihNote => LanguageService.Format("Worship_TarawihNote", SelectedDay + 1);

        public int CongregationCount => (CongFajr ? 1 : 0) + (CongDhuhr ? 1 : 0) + (CongAsr ? 1 : 0) + (CongMaghrib ? 1 : 0) + (CongIsha ? 1 : 0);
        public string CongregationBadge => $"{CongregationCount} / 5";
        public string CongregationSubtitle => LanguageService.Format("Worship_CongOf", CongregationCount);

        public int DoneCount => WorshipSummary.DoneCount(ToLog());
        public string DoneText => LanguageService.Format("Worship_DoneOf", DoneCount, WorshipSummary.ItemsCount);
        public double DonePercent => DoneCount * 100.0 / WorshipSummary.ItemsCount;

        // أي تغيير في الحقول يحدّث العدّادات والملخّص
        protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            switch (e.PropertyName)
            {
                case nameof(CongFajr) or nameof(CongDhuhr) or nameof(CongAsr) or nameof(CongMaghrib) or nameof(CongIsha):
                    OnPropertyChanged(nameof(CongregationCount));
                    OnPropertyChanged(nameof(CongregationBadge));
                    OnPropertyChanged(nameof(CongregationSubtitle));
                    RefreshDone();
                    break;
                case nameof(Fasted) or nameof(Tarawih) or nameof(Qiyam) or nameof(Nawafil)
                    or nameof(MorningAdhkar) or nameof(EveningAdhkar) or nameof(Sadaqah):
                    RefreshDone();
                    break;
            }
        }

        private void RefreshDone()
        {
            OnPropertyChanged(nameof(DoneCount));
            OnPropertyChanged(nameof(DoneText));
            OnPropertyChanged(nameof(DonePercent));
        }

        partial void OnFastedChanged(bool value)
        {
            if (value)
            {
                SelectedReason = null;
                ReasonError = string.Empty;
            }
        }

        partial void OnSelectedReasonChanged(FastMissReason? value) => ReasonError = string.Empty;

        // ---------- العدّادات ----------

        [RelayCommand]
        private void Increase(string? field) => Change(field, +1);

        [RelayCommand]
        private void Decrease(string? field) => Change(field, -1);

        [RelayCommand]
        private void SetTarawih(string? value)
        {
            if (int.TryParse(value, out int rakats))
            {
                Tarawih = rakats;
            }
        }

        private void Change(string? field, int delta)
        {
            static int Clamp(int v) => Math.Clamp(v, 0, MaxRakats);
            switch (field)
            {
                case "Tarawih": Tarawih = Clamp(Tarawih + delta); break;
                case "Qiyam": Qiyam = Clamp(Qiyam + delta); break;
                case "Nawafil": Nawafil = Clamp(Nawafil + delta); break;
            }
        }

        // ---------- التحميل ----------

        public override void OnActivated()
        {
            RefreshTitles();
            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            ErrorMessage = string.Empty;
            SavedMessage = string.Empty;

            var state = AppState.Instance;
            var info = state.DayInfo;
            CanLog = SessionService.CurrentUser is not null && state.Season is not null
                     && info.Phase is RamadanPhase.During or RamadanPhase.After;
            NotAvailableText = state.Season is null
                ? LanguageService.Get("Quran_NoSeason")
                : LanguageService.Get("Worship_OnlyInRamadan");
            if (!CanLog)
            {
                return;
            }

            CurrentDay = info.Phase == RamadanPhase.During ? info.Day : info.DaysCount;

            try
            {
                if (Reasons.Count == 0)
                {
                    foreach (var reason in await _reasons.GetAllAsync())
                    {
                        Reasons.Add(reason);
                    }
                }

                _seasonLogs = await _logs.GetSeasonAsync(SessionService.CurrentUser!.UserId, state.Season!.SeasonId);
                _windowStart = Math.Max(1, CurrentDay - VisibleDays + 1);
                await SelectDayAsync(CurrentDay);
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        private void BuildDays()
        {
            Days.Clear();
            int end = Math.Min(CurrentDay, _windowStart + VisibleDays - 1);
            for (int d = _windowStart; d <= end; d++)
            {
                var log = _seasonLogs.FirstOrDefault(l => l.RamadanDay == d);
                Days.Add(new WorshipDayItem
                {
                    Day = d,
                    IsLogged = log is not null,
                    IsComplete = WorshipSummary.DoneCount(log) == WorshipSummary.ItemsCount,
                    IsSelected = d == SelectedDay
                });
            }

            PreviousDaysCommand.NotifyCanExecuteChanged();
            NextDaysCommand.NotifyCanExecuteChanged();
        }

        [RelayCommand]
        private Task SelectDay(WorshipDayItem? item) => item is null ? Task.CompletedTask : SelectDayAsync(item.Day);

        private async Task SelectDayAsync(int day)
        {
            SelectedDay = day;
            SavedMessage = string.Empty;
            _saved = await _logs.GetAsync(SessionService.CurrentUser!.UserId, AppState.Instance.Season!.SeasonId, day);
            Fill(_saved);
            BuildDays();
        }

        // أيام سابقة / لاحقة في الشريط
        [RelayCommand(CanExecute = nameof(CanGoPrevious))]
        private void PreviousDays()
        {
            _windowStart = Math.Max(1, _windowStart - VisibleDays);
            BuildDays();
        }

        private bool CanGoPrevious() => _windowStart > 1;

        [RelayCommand(CanExecute = nameof(CanGoNext))]
        private void NextDays()
        {
            _windowStart = Math.Min(_windowStart + VisibleDays, Math.Max(1, CurrentDay - VisibleDays + 1));
            BuildDays();
        }

        private bool CanGoNext() => _windowStart + VisibleDays - 1 < CurrentDay;

        private void Fill(DailyWorshipLog? log)
        {
            Fasted = log?.Fasted ?? true;
            SelectedReason = log?.FastMissReasonId is byte id ? Reasons.FirstOrDefault(r => r.FastMissReasonId == id) : null;
            CongFajr = log?.CongFajr ?? false;
            CongDhuhr = log?.CongDhuhr ?? false;
            CongAsr = log?.CongAsr ?? false;
            CongMaghrib = log?.CongMaghrib ?? false;
            CongIsha = log?.CongIsha ?? false;
            Tarawih = log?.TarawihRakats ?? 0;
            Qiyam = log?.QiyamRakats ?? 0;
            Nawafil = log?.NawafilRakats ?? 0;
            MorningAdhkar = log?.MorningAdhkar ?? false;
            EveningAdhkar = log?.EveningAdhkar ?? false;
            Sadaqah = log?.Sadaqah ?? false;
            ReasonError = string.Empty;

            LastSavedText = log is null
                ? LanguageService.Get("Worship_NotSavedYet")
                : LanguageService.Format("Worship_LastSaved", WhenText(log.UpdatedAt));
        }

        private static string WhenText(DateTime at)
        {
            string time = TimeFormat.WithPeriod(at.TimeOfDay);
            if (at.Date == DateTime.Today)
            {
                return LanguageService.Format("Quran_TodayAt", time);
            }

            return at.Date == DateTime.Today.AddDays(-1)
                ? LanguageService.Format("Quran_YesterdayAt", time)
                : LanguageService.LongDate(at);
        }

        private DailyWorshipLog ToLog() => new()
        {
            UserId = SessionService.CurrentUser?.UserId ?? 0,
            SeasonId = AppState.Instance.Season?.SeasonId ?? 0,
            RamadanDay = (byte)Math.Max(1, SelectedDay),
            Fasted = Fasted,
            FastMissReasonId = Fasted ? null : SelectedReason?.FastMissReasonId,
            CongFajr = CongFajr,
            CongDhuhr = CongDhuhr,
            CongAsr = CongAsr,
            CongMaghrib = CongMaghrib,
            CongIsha = CongIsha,
            TarawihRakats = (byte)Tarawih,
            QiyamRakats = (byte)Qiyam,
            NawafilRakats = (byte)Nawafil,
            MorningAdhkar = MorningAdhkar,
            EveningAdhkar = EveningAdhkar,
            Sadaqah = Sadaqah
        };

        // ---------- الحفظ ----------

        [RelayCommand]
        private async Task SaveAsync()
        {
            SavedMessage = string.Empty;
            ErrorMessage = string.Empty;

            // سبب عدم الصيام مطلوب
            if (!Fasted && SelectedReason is null)
            {
                ReasonError = LanguageService.Get("Worship_ReasonRequired");
                return;
            }

            try
            {
                var log = ToLog();
                await _logs.SaveAsync(log);
                _seasonLogs = await _logs.GetSeasonAsync(log.UserId, log.SeasonId);
                _saved = _seasonLogs.FirstOrDefault(l => l.RamadanDay == log.RamadanDay);
                Fill(_saved);
                BuildDays();
                SavedMessage = LanguageService.Format("Worship_Saved", SelectedDay, DoneCount, WorshipSummary.ItemsCount);
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        // «تراجع عن التغييرات»: نعيد آخر نسخة محفوظة
        [RelayCommand]
        private void Revert()
        {
            SavedMessage = string.Empty;
            Fill(_saved);
        }
    }
}
