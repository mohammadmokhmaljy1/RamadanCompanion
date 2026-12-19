using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class WorshipViewModel : PageViewModel
    {
        public override string Title => LanguageService.Get("Menu_Worship");
    }
}
