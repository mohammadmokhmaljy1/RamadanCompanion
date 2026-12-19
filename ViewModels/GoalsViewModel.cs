using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class GoalsViewModel : PageViewModel
    {
        public override string Title => LanguageService.Get("Menu_Goals");
    }
}
