using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class AdminSeasonsViewModel : PageViewModel
    {
        public override string Title => LanguageService.Get("Admin_Seasons");
    }
}
