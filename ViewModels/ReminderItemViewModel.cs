using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using RamadanCompanion.Helpers;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // خيار توقيت في القائمة المنسدلة: إزاحة بالدقائق (سالب = قبل) أو وقت ثابت
    public record ReminderTimingOption(short? OffsetMinutes, TimeSpan? FixedTime)
    {
        public string Label
        {
            get
            {
                if (FixedTime is TimeSpan fixedTime)
                {
                    return TimeFormat.WithPeriod(fixedTime);
                }

                short offset = OffsetMinutes ?? 0;
                if (offset == 0)
                {
                    return LanguageService.Get("Reminder_AtTime");
                }

                return LanguageService.Format(offset < 0 ? "Reminder_Before" : "Reminder_After", Math.Abs(offset));
            }
        }

        public override string ToString() => Label;
    }

    // عنصر تذكير واحد في الإعداد والإعدادات ولوحة المشرف
    public partial class ReminderItemViewModel : ObservableObject
    {
        private static readonly short[] Offsets = { 5, 10, 15, 20, 30, 45, 60, 90, 120 };

        public ReminderType Type { get; }

        public string Name => LanguageService.Instance.IsArabic || string.IsNullOrEmpty(Type.NameEn) ? Type.NameAr : Type.NameEn;

        public string Description => LanguageService.Get($"Reminder_{Type.Code}_Desc");

        public ObservableCollection<ReminderTimingOption> Options { get; }

        [ObservableProperty] private bool _isEnabled;
        [ObservableProperty] private ReminderTimingOption _selectedOption;
        [ObservableProperty] private bool _playSound;

        public ReminderItemViewModel(ReminderType type, NotificationSetting? setting = null)
        {
            Type = type;
            Options = new ObservableCollection<ReminderTimingOption>(BuildOptions(type));

            _isEnabled = setting?.IsEnabled ?? type.DefaultEnabled;
            _playSound = setting?.PlaySound ?? type.DefaultPlaySound;

            short? offset = setting is null ? type.DefaultOffsetMinutes : setting.OffsetMinutes;
            TimeSpan? fixedTime = setting is null ? type.DefaultFixedTime : setting.FixedTime;
            _selectedOption = FindOrAdd(offset, fixedTime);
        }

        private static IEnumerable<ReminderTimingOption> BuildOptions(ReminderType type)
        {
            if (type.DefaultFixedTime is not null)
            {
                // وقت ثابت: كل نصف ساعة من 4:00 ص إلى 11:30 م
                for (int minutes = 4 * 60; minutes < 24 * 60; minutes += 30)
                {
                    yield return new ReminderTimingOption(null, TimeSpan.FromMinutes(minutes));
                }

                yield break;
            }

            // قبل الموعد أو بعده حسب إشارة القيمة الافتراضية
            int sign = (type.DefaultOffsetMinutes ?? 0) > 0 ? 1 : -1;
            if (type.DefaultOffsetMinutes is null or 0 || type.Code is "ADHAN" or "IFTAR")
            {
                yield return new ReminderTimingOption(0, null);
            }

            foreach (short o in Offsets)
            {
                yield return new ReminderTimingOption((short)(sign * o), null);
            }
        }

        private ReminderTimingOption FindOrAdd(short? offset, TimeSpan? fixedTime)
        {
            var match = Options.FirstOrDefault(o => o.OffsetMinutes == offset && o.FixedTime == fixedTime);
            if (match is not null)
            {
                return match;
            }

            var option = new ReminderTimingOption(offset, fixedTime);
            Options.Insert(0, option);
            return option;
        }

        public NotificationSetting ToSetting(int userId) => new()
        {
            UserId = userId,
            ReminderTypeId = Type.ReminderTypeId,
            IsEnabled = IsEnabled,
            OffsetMinutes = SelectedOption.FixedTime is null ? SelectedOption.OffsetMinutes : null,
            FixedTime = SelectedOption.FixedTime,
            PlaySound = PlaySound
        };
    }
}
