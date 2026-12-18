using Microsoft.Data.SqlClient;
using RamadanCompanion.Data;
using RamadanCompanion.Models;

namespace RamadanCompanion.Services
{
    public enum SignUpResult
    {
        Success,
        EmailExists
    }

    public enum LoginResult
    {
        Success,
        InvalidCredentials,
        Disabled
    }

    // خدمة الحسابات: تشفير كلمة المرور بـ BCrypt وإنشاء الحساب
    public class AuthService
    {
        private readonly UserRepository _users = new();

        public static string HashPassword(string password) => BCrypt.Net.BCrypt.HashPassword(password);

        public static bool VerifyPassword(string password, string hash)
        {
            try
            {
                return BCrypt.Net.BCrypt.Verify(password, hash);
            }
            catch (BCrypt.Net.SaltParseException)
            {
                // Hash غير صالح (مثلاً قيمة مؤقتة قديمة في القاعدة)
                return false;
            }
        }

        public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

        public async Task<(LoginResult Result, User? User)> LoginAsync(string email, string password)
        {
            User? user = await _users.GetByEmailAsync(NormalizeEmail(email));

            // رسالة واحدة للبريد الخاطئ أو كلمة المرور الخاطئة (لا نكشف أيهما الخاطئ)
            if (user is null || !VerifyPassword(password, user.PasswordHash))
            {
                return (LoginResult.InvalidCredentials, null);
            }

            if (!user.IsActive)
            {
                return (LoginResult.Disabled, null);
            }

            await _users.UpdateLastLoginAsync(user.UserId);
            user.LastLoginAt = DateTime.Now;
            return (LoginResult.Success, user);
        }

        public async Task<(SignUpResult Result, User? User)> SignUpAsync(string fullName, string email, string password)
        {
            string normalizedEmail = NormalizeEmail(email);

            if (await _users.GetByEmailAsync(normalizedEmail) is not null)
            {
                return (SignUpResult.EmailExists, null);
            }

            var user = new User
            {
                FullName = fullName.Trim(),
                Email = normalizedEmail,
                PasswordHash = HashPassword(password),
                Role = "User",
                PreferredLanguage = LanguageService.Instance.CurrentLanguage,
                IsActive = true
            };

            try
            {
                user.UserId = await _users.AddAsync(user);
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)
            {
                // قيد UNIQUE على البريد (في حال سجّل شخص آخر بنفس البريد في نفس اللحظة)
                return (SignUpResult.EmailExists, null);
            }

            // التذكيرات الافتراضية (يحدّدها المشرف) تصبح إعدادات المستخدم الأولى
            await new NotificationSettingsRepository().CopyDefaultsAsync(user.UserId);

            user.CreatedAt = DateTime.Now;
            return (SignUpResult.Success, user);
        }
    }
}
