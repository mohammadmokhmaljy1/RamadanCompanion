using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class SettingsViewModel : PageViewModel
    {
        public override string Title => LanguageService.Get("Menu_Settings");
    }
}
