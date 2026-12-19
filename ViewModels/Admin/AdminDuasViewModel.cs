using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class AdminDuasViewModel : PageViewModel
    {
        public override string Title => LanguageService.Get("Admin_Duas");
    }
}
