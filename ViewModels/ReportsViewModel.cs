using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class ReportsViewModel : PageViewModel
    {
        public override string Title => LanguageService.Get("Menu_Reports");
    }
}
