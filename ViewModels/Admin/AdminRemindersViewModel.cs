using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class AdminRemindersViewModel : PageViewModel
    {
        public override string Title => LanguageService.Get("Admin_Reminders");
    }
}
