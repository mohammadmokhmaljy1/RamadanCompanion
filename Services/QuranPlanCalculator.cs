namespace RamadanCompanion.Services
{
    // حسابات خطة الختمة (بدون واجهة أو قاعدة بيانات حتى يسهل اختبارها)
    public static class QuranPlanCalculator
    {
        public const int PagesPerKhatma = 604;

        // بداية كل جزء في مصحف المدينة (604 صفحات)
        private static readonly int[] JuzStartPages =
        {
            1, 22, 42, 62, 82, 102, 122, 142, 162, 182,
            201, 222, 242, 262, 282, 302, 322, 342, 362, 382,
            402, 422, 442, 462, 482, 502, 522, 542, 562, 582
        };

        public static int TotalPages(int khatmas) => PagesPerKhatma * khatmas;

        // الورد اليومي عند إنشاء الخطة: 604 × عدد الختمات ÷ عدد الأيام، مقرّباً للأعلى
        public static int DailyPages(int khatmas, int days) =>
            days <= 0 ? TotalPages(khatmas) : (int)Math.Ceiling(TotalPages(khatmas) / (double)days);

        // ورد اليوم بعد كل تسجيل: (كل الصفحات - المقروء قبل اليوم) ÷ الأيام المتبقية مع اليوم
        public static int TodayTarget(int khatmas, int readBeforeToday, int remainingDays)
        {
            int left = Math.Max(0, TotalPages(khatmas) - readBeforeToday);
            return remainingDays <= 0 ? left : (int)Math.Ceiling(left / (double)remainingDays);
        }

        // الأيام المتبقية من رمضان مع احتساب اليوم الحالي
        public static int RemainingDays(int daysCount, int currentDay) => Math.Max(1, daysCount - currentDay + 1);

        // رقم الجزء الذي فيه الصفحة
        public static int JuzOf(int page)
        {
            page = Math.Clamp(page, 1, PagesPerKhatma);
            int index = Array.FindLastIndex(JuzStartPages, start => start <= page);
            return index + 1;
        }

        // آخر صفحة في الجزء
        public static int JuzEndPage(int juz) =>
            juz >= 30 ? PagesPerKhatma : JuzStartPages[juz] - 1;

        // الختمة الحالية (تبدأ من 1) وعدد صفحاتها المقروءة
        public static (int Khatma, int PagesInKhatma) CurrentKhatma(int pagesRead)
        {
            if (pagesRead <= 0)
            {
                return (1, 0);
            }

            int completed = pagesRead / PagesPerKhatma;
            int rest = pagesRead % PagesPerKhatma;

            // عند إكمال ختمة تماماً نبقى عليها (604 / 604) حتى يبدأ بالتالية
            if (rest == 0)
            {
                return (completed, PagesPerKhatma);
            }

            return (completed + 1, rest);
        }

        public static int CompletedKhatmas(int pagesRead) => Math.Max(0, pagesRead) / PagesPerKhatma;
    }
}
