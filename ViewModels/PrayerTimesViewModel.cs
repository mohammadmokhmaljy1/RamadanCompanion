using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class PrayerTimesViewModel : PageViewModel
    {
        public override string Title => LanguageService.Get("Menu_PrayerTimes");
    }
}
