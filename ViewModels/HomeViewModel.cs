using CommunityToolkit.Mvvm.ComponentModel;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class HomeViewModel : ObservableObject
    {
        private readonly PrayerTimesService _prayerTimes = new();

        // تجربة مؤقتة لخدمة المواقيت (ستُستبدل بالصفحة الرئيسية الكاملة في المهمة 25)
        [ObservableProperty]
        private string _fajrMessage = string.Empty;

        public HomeViewModel()
        {
            _ = LoadFajrAsync();
        }

        private async Task LoadFajrAsync()
        {
            try
            {
                var today = await _prayerTimes.GetTodayAsync(new Models.PrayerLocation("Damascus", "Syria", 4));
                FajrMessage = LanguageService.Format("Home_TempFajr", today.Day.Fajr.ToString(@"hh\:mm"))
                    + (today.IsFromCache ? " (" + LanguageService.Get("Prayer_FromCache") + ")" : string.Empty);
            }
            catch (PrayerTimesException ex)
            {
                FajrMessage = ex.Message;
            }
        }
    }
}
