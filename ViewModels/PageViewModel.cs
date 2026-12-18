using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Services;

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

        // فشل تحميل الشاشة (قاعدة البيانات لا تستجيب): تظهر شاشة الخطأ بدل المحتوى
        [ObservableProperty] private bool _pageLoadFailed;
        [ObservableProperty] private string _loadFailureCode = string.Empty;

        protected void ReportLoadFailure(Exception ex)
        {
            ErrorLog.Write(ex, GetType().Name);
            LoadFailureCode = ErrorLog.CodeOf(ex);
            PageLoadFailed = true;
        }

        [RelayCommand]
        private void RetryLoad()
        {
            PageLoadFailed = false;
            OnActivated();
        }

        // «عرض البيانات المحفوظة»: إخفاء شاشة الخطأ وعرض ما تم تحميله
        [RelayCommand]
        private void DismissFailure() => PageLoadFailed = false;

        public void RefreshTitles()
        {
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Subtitle));
        }
    }
}
