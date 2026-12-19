using System.IO;
using System.Text.Json;
using RamadanCompanion.Data;
using RamadanCompanion.Models;

namespace RamadanCompanion.Services
{
    // يحفظ المستخدم الحالي طوال فترة عمل التطبيق، ويتذكّره على هذا الجهاز إذا اختار «تذكّرني»
    public static class SessionService
    {
        private sealed record RememberedSession(int UserId);

        public static User? CurrentUser { get; private set; }

        public static bool IsLoggedIn => CurrentUser is not null;

        public static bool IsAdmin => CurrentUser?.Role == "Admin";

        public static event EventHandler? CurrentUserChanged;

        public static string AppDataFolder
        {
            get
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RamadanCompanion");
                Directory.CreateDirectory(folder);
                return folder;
            }
        }

        private static string SessionFile => Path.Combine(AppDataFolder, "session.json");

        public static void Start(User user, bool remember)
        {
            CurrentUser = user;
            ApplyLanguage(user);

            if (remember)
            {
                File.WriteAllText(SessionFile, JsonSerializer.Serialize(new RememberedSession(user.UserId)));
            }
            else if (File.Exists(SessionFile))
            {
                File.Delete(SessionFile);
            }

            CurrentUserChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void UpdateCurrentUser(User user)
        {
            CurrentUser = user;
            CurrentUserChanged?.Invoke(null, EventArgs.Empty);
        }

        // عند بدء التطبيق: استرجاع المستخدم المحفوظ (إذا كان حسابه ما زال مفعّلاً)
        public static async Task<bool> TryRestoreAsync()
        {
            if (!File.Exists(SessionFile))
            {
                return false;
            }

            try
            {
                var saved = JsonSerializer.Deserialize<RememberedSession>(File.ReadAllText(SessionFile));
                if (saved is null)
                {
                    return false;
                }

                User? user = await new UserRepository().GetByIdAsync(saved.UserId);
                if (user is null || !user.IsActive)
                {
                    File.Delete(SessionFile);
                    return false;
                }

                await new UserRepository().UpdateLastLoginAsync(user.UserId);
                CurrentUser = user;
                ApplyLanguage(user);
                CurrentUserChanged?.Invoke(null, EventArgs.Empty);
                return true;
            }
            catch (JsonException)
            {
                File.Delete(SessionFile);
                return false;
            }
        }

        // لغة الواجهة المحفوظة في حساب المستخدم (Users.PreferredLanguage)
        private static void ApplyLanguage(User user)
        {
            if (!string.IsNullOrWhiteSpace(user.PreferredLanguage))
            {
                LanguageService.Instance.SetLanguage(user.PreferredLanguage.Trim());
            }
        }

        public static void End()
        {
            CurrentUser = null;

            if (File.Exists(SessionFile))
            {
                File.Delete(SessionFile);
            }

            CurrentUserChanged?.Invoke(null, EventArgs.Empty);
        }
    }
}
