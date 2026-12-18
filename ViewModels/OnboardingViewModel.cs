using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Data;
using RamadanCompanion.Helpers;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // الإعداد الأولي (Wizard من 3 خطوات): 1 الموقع والمواقيت، 2 التذكيرات، 3 جاهز
    public partial class OnboardingViewModel : ObservableObject
    {
        private readonly PrayerTimesService _prayerTimes = new();
        private readonly UserSettingsRepository _settingsRepository = new();
        private readonly ReminderTypeRepository _reminderTypes = new();
        private readonly NotificationSettingsRepository _notificationSettings = new();
        private readonly RamadanSeasonRepository _seasons = new();
        private CancellationTokenSource? _previewCts;

        public const int StepsCount = 3;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(StepText))]
        [NotifyPropertyChangedFor(nameof(NextText))]
        private int _currentStep = 1;

        public string NextText => LanguageService.Get(CurrentStep == StepsCount ? "Onboarding_Start" : "Common_Next");

        public string StepText => LanguageService.Format("Onboarding_StepOf", CurrentStep, StepsCount);

        // ===== الخطوة 1 =====
        public IReadOnlyList<Country> Countries => Locations.Countries;
        public IReadOnlyList<CalculationMethod> Methods => Locations.Methods;

        [ObservableProperty] private Country _selectedCountry;
        [ObservableProperty] private ObservableCollection<City> _cities = new();
        [ObservableProperty] private City? _selectedCity;
        [ObservableProperty] private CalculationMethod _selectedMethod;
        [ObservableProperty] private int _hijriAdjustment;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(NextCommand))]
        private bool _isBusy;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(NextCommand))]
        private bool _previewLoaded;

        [ObservableProperty] private bool _previewFailed;
        [ObservableProperty] private string _previewError = string.Empty;
        [ObservableProperty] private string _previewTitle = string.Empty;
        [ObservableProperty] private string _saveError = string.Empty;

        public ObservableCollection<TimeCell> PreviewTimes { get; } = new();

        // ===== الخطوة 2: التذكيرات =====
        public ObservableCollection<ReminderItemViewModel> Reminders { get; } = new();

        [ObservableProperty] private bool _playSound = true;

        // ===== الخطوة 3: جاهز =====
        [ObservableProperty] private string _readyTitle = string.Empty;
        [ObservableProperty] private string _summaryCity = string.Empty;
        [ObservableProperty] private string _summaryMethod = string.Empty;
        [ObservableProperty] private string _summaryReminders = string.Empty;
        [ObservableProperty] private string _summaryRamadanLabel = string.Empty;
        [ObservableProperty] private string _summaryRamadanStart = string.Empty;

        public OnboardingViewModel()
        {
            _selectedCountry = Locations.Countries[0];
            _selectedMethod = Locations.FindMethod(_selectedCountry.DefaultMethod);
            FillCities();
            _ = LoadPreviewAsync();
        }

        private void FillCities()
        {
            Cities = new ObservableCollection<City>(SelectedCountry.Cities);
            SelectedCity = Cities.FirstOrDefault();
        }

        partial void OnSelectedCountryChanged(Country value)
        {
            SelectedMethod = Locations.FindMethod(value.DefaultMethod);
            FillCities();
        }

        partial void OnSelectedCityChanged(City? value) => _ = LoadPreviewAsync();
        partial void OnSelectedMethodChanged(CalculationMethod value) => _ = LoadPreviewAsync();
        partial void OnHijriAdjustmentChanged(int value) => _ = LoadPreviewAsync();

        private PrayerLocation? CurrentLocation =>
            SelectedCity is null ? null
                : new PrayerLocation(SelectedCity.NameEn, SelectedCountry.NameEn, SelectedMethod.Id, HijriAdjustment);

        [RelayCommand]
        private void IncreaseAdjustment()
        {
            if (HijriAdjustment < 1)
            {
                HijriAdjustment++;
            }
        }

        [RelayCommand]
        private void DecreaseAdjustment()
        {
            if (HijriAdjustment > -1)
            {
                HijriAdjustment--;
            }
        }

        // جلب مواقيت الشهر للتأكد من أن المدينة صحيحة (وحفظها على الجهاز)
        [RelayCommand]
        private async Task LoadPreviewAsync()
        {
            PrayerLocation? location = CurrentLocation;
            if (location is null)
            {
                return;
            }

            _previewCts?.Cancel();
            var cts = _previewCts = new CancellationTokenSource();

            IsBusy = true;
            PreviewLoaded = false;
            PreviewFailed = false;
            PreviewTitle = LanguageService.Format("Onboarding_Fetching", LanguageService.MonthName(DateTime.Today));

            try
            {
                // ننتظر قليلاً حتى ينتهي المستخدم من التغيير (Debounce)
                await Task.Delay(400, cts.Token);
                PrayerTimesResult result = await _prayerTimes.GetTimingsForDateAsync(DateTime.Today, location);
                if (cts.IsCancellationRequested)
                {
                    return;
                }

                DayPrayerTimes day = result.Day;
                PreviewTimes.Clear();
                PreviewTimes.Add(new TimeCell(LanguageService.Get("Prayer_Imsak"), TimeFormat.Short(day.Imsak)));
                foreach (var (key, time) in day.FivePrayers)
                {
                    PreviewTimes.Add(new TimeCell(LanguageService.Get("Prayer_" + key), TimeFormat.Short(time)));
                }

                PreviewTitle = LanguageService.Format("Onboarding_TodayIn", SelectedCity!.DisplayName);
                PreviewLoaded = true;
            }
            catch (TaskCanceledException)
            {
            }
            catch (PrayerTimesException ex)
            {
                if (!cts.IsCancellationRequested)
                {
                    PreviewTitle = LanguageService.Format("Onboarding_TodayIn", SelectedCity!.DisplayName);
                    PreviewError = ex.IsConnectionError ? LanguageService.Get("Onboarding_FetchFailed") : ex.Message;
                    PreviewFailed = true;
                }
            }
            finally
            {
                if (!cts.IsCancellationRequested)
                {
                    IsBusy = false;
                }
            }
        }

        private bool CanGoNext() => CurrentStep != 1 || (PreviewLoaded && !IsBusy);

        [RelayCommand(CanExecute = nameof(CanGoNext))]
        private async Task NextAsync()
        {
            SaveError = string.Empty;

            if (CurrentStep == 1)
            {
                if (!await SaveLocationAsync())
                {
                    return;
                }

                if (await LoadRemindersAsync())
                {
                    CurrentStep = 2;
                }

                return;
            }

            if (CurrentStep == 2)
            {
                if (await SaveRemindersAsync())
                {
                    await BuildSummaryAsync();
                    CurrentStep = 3;
                }

                return;
            }

            // الخطوة 3: «ابدأ رحلتك»
            WindowService.ShowMain();
        }

        private async Task<bool> LoadRemindersAsync()
        {
            if (Reminders.Count > 0)
            {
                return true;
            }

            try
            {
                IsBusy = true;
                var types = await _reminderTypes.GetAllAsync();
                var saved = await _notificationSettings.GetForUserAsync(SessionService.CurrentUser!.UserId);

                foreach (var type in types)
                {
                    Reminders.Add(new ReminderItemViewModel(type, saved.FirstOrDefault(s => s.ReminderTypeId == type.ReminderTypeId)));
                }

                PlaySound = Reminders.Count == 0 || Reminders.Any(r => r.PlaySound);
                return true;
            }
            catch (Exception)
            {
                SaveError = LanguageService.Get("Error_Database");
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task<bool> SaveRemindersAsync()
        {
            try
            {
                IsBusy = true;
                int userId = SessionService.CurrentUser!.UserId;
                foreach (var reminder in Reminders)
                {
                    reminder.PlaySound = PlaySound;
                }

                await _notificationSettings.SaveAllAsync(userId, Reminders.Select(r => r.ToSetting(userId)));
                return true;
            }
            catch (Exception)
            {
                SaveError = LanguageService.Get("Error_Database");
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task BuildSummaryAsync()
        {
            string firstName = SessionService.CurrentUser!.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
            ReadyTitle = LanguageService.Format("Onboarding_ReadyTitle", firstName);
            SummaryCity = $"{SelectedCity?.DisplayName}، {SelectedCountry.DisplayName}";
            SummaryMethod = SelectedMethod.DisplayName;
            SummaryReminders = LanguageService.Format("Onboarding_RemindersEnabled", Reminders.Count(r => r.IsEnabled));

            try
            {
                var season = await _seasons.GetCurrentOrNextAsync(DateTime.Today);
                if (season is not null)
                {
                    SummaryRamadanLabel = LanguageService.Format("Onboarding_RamadanStart", season.HijriYear);
                    SummaryRamadanStart = LanguageService.LongDate(season.StartDate);
                }
            }
            catch (Exception)
            {
                // الملخص يبقى بدون تاريخ البداية
            }
        }

        [RelayCommand]
        private void Back()
        {
            if (CurrentStep > 1)
            {
                CurrentStep--;
            }
        }

        partial void OnCurrentStepChanged(int value) => NextCommand.NotifyCanExecuteChanged();

        private async Task<bool> SaveLocationAsync()
        {
            try
            {
                IsBusy = true;
                await _settingsRepository.SaveAsync(new UserSetting
                {
                    UserId = SessionService.CurrentUser!.UserId,
                    Country = SelectedCountry.NameEn,
                    City = SelectedCity!.NameEn,
                    CalculationMethod = (byte)SelectedMethod.Id,
                    HijriAdjustment = (short)HijriAdjustment
                });
                return true;
            }
            catch (Exception)
            {
                SaveError = LanguageService.Get("Error_Database");
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
