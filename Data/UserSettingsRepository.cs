using System.Data;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;

namespace RamadanCompanion.Data
{
    public class UserSettingsRepository
    {
        // هل أكمل المستخدم الإعداد الأولي؟ (يوجد سجل في UserSettings)
        public async Task<bool> ExistsAsync(int userId)
        {
            const string sql = "SELECT COUNT(1) FROM dbo.UserSettings WHERE UserId = @UserId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;

            object? result = await cmd.ExecuteScalarAsync();
            return result is not null and not DBNull && Convert.ToInt32(result) > 0;
        }
    }
}
