using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Data.SqlClient;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace RamadanCompanion.Data
{
   public static    class DbHelper
    {
        private static readonly IConfiguration _configuration;

        static DbHelper()
        {
            _configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
                .Build();
        }

        public static string GetConnectionString()
        {
            return _configuration.GetConnectionString("Default")
                   ?? throw new InvalidOperationException("Connection string 'Default' was not found.");
        }

        public static SqlConnection GetConnection()
        {
            return new SqlConnection(GetConnectionString());
        }

        // مفتاح رسالة واضحة لسبب فشل الاتصال عند بدء التطبيق (تُترجم في App.xaml.cs)
        public static string StartupErrorKey(Exception ex)
        {
            if (ex is SqlException sql)
            {
                return sql.Number switch
                {
                    4060 => "Db_Error_NoDatabase",      // القاعدة RamadanCompanionDb غير موجودة
                    208 => "Db_Error_NoTables",         // الجداول غير موجودة
                    -1 or 2 or 53 or -2146232060 => "Db_Error_NoServer", // LocalDB غير مثبّت أو متوقف
                    _ => "Db_ErrorStartup"
                };
            }

            return ex is DatabaseNotSeededException ? "Db_Error_NoSeed" : "Db_ErrorStartup";
        }

        public static async Task<int> TestReminderTypesCountAsync()
        {
            const string sql = "SELECT COUNT(*) FROM ReminderTypes;";

            await using SqlConnection connection = GetConnection();
            await connection.OpenAsync();

            await using SqlCommand command = new(sql, connection);
            object? result = await command.ExecuteScalarAsync();

            return result is null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
        }
    }

    // الجداول موجودة لكن سكربت البيانات الأولية (02_SeedData.sql) لم يُشغَّل
    public class DatabaseNotSeededException : Exception
    {
    }
}
