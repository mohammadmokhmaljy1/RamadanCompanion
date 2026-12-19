using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class QuranViewModel : PageViewModel
    {
        public override string Title => LanguageService.Get("Menu_Quran");
    }
}
