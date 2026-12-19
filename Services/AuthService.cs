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

            user.CreatedAt = DateTime.Now;
            return (SignUpResult.Success, user);
        }
    }
}
