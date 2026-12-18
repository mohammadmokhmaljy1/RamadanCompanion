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
                var today = await _prayerTimes.GetTodayAsync("Damascus", "Syria", 4);
                FajrMessage = LanguageService.Format("Home_TempFajr", today.Fajr.ToString(@"hh\:mm"));
            }
            catch (PrayerTimesException ex)
            {
                FajrMessage = ex.Message;
            }
        }
    }
}
