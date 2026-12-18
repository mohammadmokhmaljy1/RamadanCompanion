using System.IO;
using System.Text;

namespace RamadanCompanion.Services
{
    // سجل الأخطاء في %AppData%\RamadanCompanion\logs\errors.log (لمعرفة سبب أي خطأ لاحقاً)
    public static class ErrorLog
    {
        private static readonly object Lock = new();

        public static string FilePath => Path.Combine(SessionService.AppDataFolder, "logs", "errors.log");

        public static void Write(Exception ex, string? context = null)
        {
            try
            {
                lock (Lock)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                    var text = new StringBuilder()
                        .Append('[').Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("] ")
                        .AppendLine(context ?? string.Empty)
                        .AppendLine(ex.ToString())
                        .AppendLine();
                    File.AppendAllText(FilePath, text.ToString());
                }
            }
            catch (IOException)
            {
                // لا نريد خطأً جديداً أثناء تسجيل خطأ
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        // رمز قصير يظهر أسفل شاشة الخطأ: «SQL 53» أو اسم نوع الخطأ
        public static string CodeOf(Exception ex) => ex switch
        {
            Microsoft.Data.SqlClient.SqlException sql => $"SQL {sql.Number}",
            _ => ex.GetType().Name
        };
    }
}
