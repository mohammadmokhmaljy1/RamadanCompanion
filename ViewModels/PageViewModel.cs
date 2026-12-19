using CommunityToolkit.Mvvm.ComponentModel;

namespace RamadanCompanion.ViewModels
{
    // أساس كل شاشات النافذة الرئيسية: عنوان الصفحة في الرأس، ومتى تُفتح أو تُغادر
    public abstract partial class PageViewModel : ObservableObject
    {
        public abstract string Title { get; }

        public virtual string Subtitle => string.Empty;

        // عند فتح الشاشة (لتحديث البيانات أو تشغيل المؤقت)
        public virtual void OnActivated()
        {
        }

        // عند مغادرة الشاشة (لإيقاف المؤقت مثلاً)
        public virtual void OnDeactivated()
        {
        }

        public void RefreshTitles()
        {
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Subtitle));
        }
    }
}
