namespace RamadanCompanion.Data
{
    // قائمة البلدان والمدن المتاحة في الإعداد والإعدادات.
    // الاسم الإنكليزي هو ما نرسله إلى Aladhan، والعربي للعرض.
    public record City(string NameEn, string NameAr)
    {
        public string DisplayName => Services.LanguageService.Instance.IsArabic ? NameAr : NameEn;
        public override string ToString() => DisplayName;
    }

    public record Country(string NameEn, string NameAr, int DefaultMethod, IReadOnlyList<City> Cities)
    {
        public string DisplayName => Services.LanguageService.Instance.IsArabic ? NameAr : NameEn;
        public override string ToString() => DisplayName;
    }

    public record CalculationMethod(int Id, string NameAr, string NameEn)
    {
        public string DisplayName => Services.LanguageService.Instance.IsArabic ? NameAr : NameEn;
        public override string ToString() => DisplayName;
    }

    public static class Locations
    {
        private static City C(string en, string ar) => new(en, ar);

        public static IReadOnlyList<Country> Countries { get; } = new List<Country>
        {
            new("Syria", "سوريا", 3, new[] { C("Damascus", "دمشق"), C("Aleppo", "حلب"), C("Homs", "حمص"), C("Hama", "حماة"), C("Latakia", "اللاذقية"), C("Tartus", "طرطوس"), C("Idlib", "إدلب"), C("Deir ez-Zor", "دير الزور"), C("Raqqa", "الرقة"), C("Hasakah", "الحسكة"), C("Qamishli", "القامشلي"), C("Daraa", "درعا"), C("As-Suwayda", "السويداء") }),
            new("Turkey", "تركيا", 13, new[] { C("Istanbul", "إسطنبول"), C("Ankara", "أنقرة"), C("Gaziantep", "غازي عنتاب"), C("Bursa", "بورصة"), C("Izmir", "إزمير"), C("Mersin", "مرسين") }),
            new("Iraq", "العراق", 3, new[] { C("Baghdad", "بغداد"), C("Erbil", "أربيل"), C("Sulaymaniyah", "السليمانية"), C("Duhok", "دهوك"), C("Mosul", "الموصل"), C("Basra", "البصرة") }),
            new("Lebanon", "لبنان", 3, new[] { C("Beirut", "بيروت"), C("Tripoli", "طرابلس"), C("Sidon", "صيدا") }),
            new("Jordan", "الأردن", 23, new[] { C("Amman", "عمّان"), C("Irbid", "إربد"), C("Zarqa", "الزرقاء") }),
            new("Palestine", "فلسطين", 3, new[] { C("Jerusalem", "القدس"), C("Gaza", "غزة"), C("Nablus", "نابلس"), C("Hebron", "الخليل") }),
            new("Saudi Arabia", "السعودية", 4, new[] { C("Makkah", "مكة المكرمة"), C("Madinah", "المدينة المنورة"), C("Riyadh", "الرياض"), C("Jeddah", "جدة"), C("Dammam", "الدمام") }),
            new("United Arab Emirates", "الإمارات", 16, new[] { C("Dubai", "دبي"), C("Abu Dhabi", "أبو ظبي"), C("Sharjah", "الشارقة") }),
            new("Qatar", "قطر", 10, new[] { C("Doha", "الدوحة") }),
            new("Kuwait", "الكويت", 9, new[] { C("Kuwait City", "مدينة الكويت") }),
            new("Bahrain", "البحرين", 8, new[] { C("Manama", "المنامة") }),
            new("Oman", "عُمان", 8, new[] { C("Muscat", "مسقط") }),
            new("Egypt", "مصر", 5, new[] { C("Cairo", "القاهرة"), C("Alexandria", "الإسكندرية"), C("Giza", "الجيزة") }),
            new("Germany", "ألمانيا", 3, new[] { C("Berlin", "برلين"), C("Hamburg", "هامبورغ"), C("Munich", "ميونخ"), C("Cologne", "كولونيا") }),
            new("Sweden", "السويد", 3, new[] { C("Stockholm", "ستوكهولم"), C("Gothenburg", "غوتنبرغ"), C("Malmo", "مالمو") }),
            new("Netherlands", "هولندا", 3, new[] { C("Amsterdam", "أمستردام"), C("Rotterdam", "روتردام") }),
            new("United Kingdom", "بريطانيا", 3, new[] { C("London", "لندن"), C("Manchester", "مانشستر"), C("Birmingham", "برمنغهام") })
        };

        // طرق الحساب التي نعرضها (أرقامها من توثيق Aladhan، انظر Services/ALADHAN.md)
        public static IReadOnlyList<CalculationMethod> Methods { get; } = new List<CalculationMethod>
        {
            new(3, "رابطة العالم الإسلامي", "Muslim World League"),
            new(4, "جامعة أم القرى، مكة المكرمة", "Umm Al-Qura University, Makkah"),
            new(5, "الهيئة المصرية العامة للمساحة", "Egyptian General Authority of Survey"),
            new(1, "جامعة العلوم الإسلامية، كراتشي", "University of Islamic Sciences, Karachi"),
            new(2, "الجمعية الإسلامية لأمريكا الشمالية", "Islamic Society of North America"),
            new(8, "منطقة الخليج", "Gulf Region"),
            new(9, "الكويت", "Kuwait"),
            new(10, "قطر", "Qatar"),
            new(13, "رئاسة الشؤون الدينية التركية", "Diyanet, Turkey"),
            new(16, "دبي", "Dubai"),
            new(23, "وزارة الأوقاف الأردنية", "Jordan Ministry of Awqaf")
        };

        public static Country? FindCountry(string? nameEn) =>
            Countries.FirstOrDefault(c => string.Equals(c.NameEn, nameEn, StringComparison.OrdinalIgnoreCase));

        public static CalculationMethod FindMethod(int id) =>
            Methods.FirstOrDefault(m => m.Id == id) ?? Methods[0];
    }
}
