using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Data;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // سطر نوع تذكير في جدول المشرف: الاسمان + القيم الافتراضية (التفعيل والتوقيت والصوت)
    public partial class AdminReminderRow : ObservableObject
    {
        public AdminReminderRow(ReminderType type)
        {
            Type = type;
            Item = new ReminderItemViewModel(type);
            _nameAr = type.NameAr;
            _nameEn = type.NameEn ?? string.Empty;
        }

        public ReminderType Type { get; }

        // نفس عنصر التذكير المستخدم في الإعداد الأولي والإعدادات (خيارات التوقيت نفسها)
        public ReminderItemViewModel Item { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DisplayName))]
        private string _nameAr;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DisplayName))]
        private string _nameEn;

        public string DisplayName => string.IsNullOrWhiteSpace(NameEn) ? NameAr : $"{NameAr} ({NameEn})";

        public string Code => Type.Code;

        public ReminderType ToDefaults()
        {
            ReminderTimingOption option = Item.SelectedOption;
            return new ReminderType
            {
                ReminderTypeId = Type.ReminderTypeId,
                Code = Type.Code,
                NameAr = NameAr.Trim(),
                NameEn = string.IsNullOrWhiteSpace(NameEn) ? null : NameEn.Trim(),
                DefaultEnabled = Item.IsEnabled,
                DefaultOffsetMinutes = option.FixedTime is null ? option.OffsetMinutes : null,
                DefaultFixedTime = option.FixedTime,
                DefaultPlaySound = Item.PlaySound
            };
        }
    }

    // التذكيرات الافتراضية: القيم التي يبدأ بها كل مستخدم جديد
    public partial class AdminRemindersViewModel : PageViewModel
    {
        public const int NameMaxLength = 50;

        private readonly ReminderTypeRepository _types = new();

        public override string Title => LanguageService.Get("Admin_Reminders");

        public override string Subtitle => LanguageService.Get("Admin_RemindersSubtitle");

        public ObservableCollection<AdminReminderRow> Rows { get; } = new();

        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private bool _loadFailed;
        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private string _successMessage = string.Empty;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
        [NotifyCanExecuteChangedFor(nameof(RevertCommand))]
        private bool _hasChanges;

        // ===== نافذة تعديل الاسم =====
        [ObservableProperty] private AdminReminderRow? _editingRow;
        [ObservableProperty] private string _editNameAr = string.Empty;
        [ObservableProperty] private string _editNameEn = string.Empty;
        [ObservableProperty] private string _nameError = string.Empty;

        public string EditorTitle => EditingRow is null ? string.Empty : LanguageService.Format("Admin_ReminderEditTitle", EditingRow.NameAr);

        public override void OnActivated()
        {
            RefreshTitles();
            SuccessMessage = string.Empty;
            _ = LoadAsync();
        }

        [RelayCommand]
        private async Task LoadAsync()
        {
            IsBusy = true;
            LoadFailed = false;
            ErrorMessage = string.Empty;
            try
            {
                var types = await _types.GetAllAsync();
                foreach (var row in Rows)
                {
                    row.Item.PropertyChanged -= Row_Changed;
                    row.PropertyChanged -= Row_Changed;
                }

                Rows.Clear();
                foreach (var type in types)
                {
                    var row = new AdminReminderRow(type);
                    row.Item.PropertyChanged += Row_Changed;
                    row.PropertyChanged += Row_Changed;
                    Rows.Add(row);
                }

                HasChanges = false;
            }
            catch (Exception)
            {
                LoadFailed = true;
                ErrorMessage = LanguageService.Get("Admin_RemindersLoadFailed");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void Row_Changed(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(ReminderItemViewModel.IsEnabled) or nameof(ReminderItemViewModel.SelectedOption)
                or nameof(ReminderItemViewModel.PlaySound) or nameof(AdminReminderRow.NameAr) or nameof(AdminReminderRow.NameEn))
            {
                HasChanges = true;
                SuccessMessage = string.Empty;
            }
        }

        // ---------- الحفظ والتراجع ----------
        [RelayCommand(CanExecute = nameof(HasChanges))]
        private async Task SaveAsync()
        {
            ErrorMessage = string.Empty;
            try
            {
                await _types.UpdateDefaultsAsync(Rows.Select(r => r.ToDefaults()).ToList());
                HasChanges = false;
                SuccessMessage = LanguageService.Get("Admin_RemindersSaved");
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        [RelayCommand(CanExecute = nameof(HasChanges))]
        private Task RevertAsync() => LoadAsync();

        // ---------- تعديل الاسم ----------
        [RelayCommand]
        private void OpenEdit(AdminReminderRow? row)
        {
            if (row is null)
            {
                return;
            }

            EditingRow = row;
            EditNameAr = row.NameAr;
            EditNameEn = row.NameEn;
            NameError = string.Empty;
            OnPropertyChanged(nameof(EditorTitle));
        }

        [RelayCommand]
        private void CloseEditor() => EditingRow = null;

        [RelayCommand]
        private void ApplyName()
        {
            if (EditingRow is not AdminReminderRow row)
            {
                return;
            }

            NameError = EditNameAr.Trim().Length == 0 ? LanguageService.Get("Admin_ReminderNameRequired") : string.Empty;
            if (NameError.Length > 0)
            {
                return;
            }

            // يُحفظ في القاعدة مع «حفظ الافتراضيات»
            row.NameAr = EditNameAr.Trim();
            row.NameEn = EditNameEn.Trim();
            EditingRow = null;
        }
    }
}

namespace RamadanCompanion.ViewModels
{
    // صفوف هيكل التحميل (Skeleton) في حالة فشل التحميل
    public static class AdminRemindersSkeleton
    {
        public static int[] Rows { get; } = Enumerable.Range(0, 8).ToArray();
    }
}
