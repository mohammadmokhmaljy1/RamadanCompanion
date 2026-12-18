namespace RamadanCompanion.Models
{
    // مستخدم كما يراه المشرف: بيانات الحساب والموقع، بدون كلمة المرور
    public class AdminUser
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PreferredLanguage { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public string? Country { get; set; }
        public string? City { get; set; }
        public byte? CalculationMethod { get; set; }
        public short? HijriAdjustment { get; set; }
    }
}
