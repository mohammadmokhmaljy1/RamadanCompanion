using CommunityToolkit.Mvvm.ComponentModel;
using RamadanCompanion.Data;
using RamadanCompanion.Models;

namespace RamadanCompanion.Services
{
    // حالة التطبيق المشتركة بين الشاشات: إعدادات المستخدم، الموسم، مواقيت اليوم والغد، وحالة الاتصال
    public partial class AppState : ObservableObject
    {
        public static AppState Instance { get; } = new();

        private readonly UserSettingsRepository _settings = new();
        private readonly RamadanSeasonRepository _seasons = new();
        private readonly PrayerTimesService _prayerTimes = new();

        [ObservableProperty] private UserSetting? _settingsRecord;
        [ObservableProperty] private RamadanSeason? _season;
        [ObservableProperty] private DayPrayerTimes? _today;
        [ObservableProperty] private DayPrayerTimes? _tomorrow;
        [ObservableProperty] private bool _isOffline;
        [ObservableProperty] private DateTime? _timesUpdatedAt;
        [ObservableProperty] private bool _isLoading;
        [ObservableProperty] private string _loadError = string.Empty;

        // قاعدة البيانات لم تستجب أثناء التحميل: تظهر شاشة الخطأ فوق المحتوى
        [ObservableProperty] private bool _isDatabaseError;
        [ObservableProperty] private string _databaseErrorCode = string.Empty;

        public event EventHandler? Loaded;

        private AppState()
        {
        }

        // يوم رمضان الآن (يتغيّر بعد أذان العشاء)
        public RamadanDayInfo DayInfo =>
            RamadanCalendarService.Calculate(DateTime.Now, Today?.Isha, Season, SettingsRecord?.HijriAdjustment ?? 0);

        public PrayerLocation? Location => SettingsRecord is null ? null : PrayerLocation.From(SettingsRecord);

        public string CityDisplay
        {
            get
            {
                var country = Locations.FindCountry(SettingsRecord?.Country);
                var city = country?.Cities.FirstOrDefault(c => c.NameEn == SettingsRecord?.City);
                return city?.DisplayName ?? SettingsRecord?.City ?? string.Empty;
            }
        }

        public string MethodDisplay => SettingsRecord is null ? string.Empty : Locations.FindMethod(SettingsRecord.CalculationMethod).DisplayName;

        public async Task LoadAsync()
        {
            if (SessionService.CurrentUser is null)
            {
                return;
            }

            IsLoading = true;
            LoadError = string.Empty;
            IsDatabaseError = false;

            try
            {
                SettingsRecord = await _settings.GetAsync(SessionService.CurrentUser.UserId);
                Season = await _seasons.GetCurrentOrNextAsync(DateTime.Today);
                OnPropertyChanged(nameof(CityDisplay));
                OnPropertyChanged(nameof(MethodDisplay));

                if (Location is PrayerLocation location)
                {
                    var today = await _prayerTimes.GetTimingsForDateAsync(DateTime.Today, location);
                    Today = today.Day;
                    IsOffline = today.IsFromCache;
                    TimesUpdatedAt = today.UpdatedAt;

                    try
                    {
                        var tomorrow = await _prayerTimes.GetTimingsForDateAsync(DateTime.Today.AddDays(1), location);
                        Tomorrow = tomorrow.Day;
                    }
                    catch (PrayerTimesException)
                    {
                        // بدون مواقيت الغد نقدّر الفجر بفجر اليوم
                        Tomorrow = null;
                    }
                }
            }
            catch (PrayerTimesException ex)
            {
                IsOffline = ex.IsConnectionError;
                LoadError = ex.Message;
            }
            catch (Exception ex)
            {
                ErrorLog.Write(ex, nameof(AppState));
                LoadError = LanguageService.Get("Error_Database");
                DatabaseErrorCode = ErrorLog.CodeOf(ex);
                IsDatabaseError = true;
            }
            finally
            {
                IsLoading = false;
                Loaded?.Invoke(this, EventArgs.Empty);
            }
        }

        // كل الصلوات من الآن حتى فجر الغد (لإيجاد الصلاة القادمة)
        public IEnumerable<(string Key, DateTime At)> UpcomingPrayers()
        {
            if (Today is null)
            {
                yield break;
            }

            foreach (var (key, time) in Today.FivePrayers)
            {
                yield return (key, Today.At(time));
            }

            TimeSpan fajr = Tomorrow?.Fajr ?? Today.Fajr;
            yield return ("Fajr", DateTime.Today.AddDays(1).Add(fajr));
        }
    }
}
