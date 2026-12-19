using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class AdminUsersViewModel : PageViewModel
    {
        public override string Title => LanguageService.Get("Admin_Users");
    }
}
