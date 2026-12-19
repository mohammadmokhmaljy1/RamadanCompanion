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

        public async Task<UserSetting?> GetAsync(int userId)
        {
            const string sql = @"
                SELECT UserId, Country, City, CalculationMethod, HijriAdjustment, UpdatedAt
                FROM dbo.UserSettings
                WHERE UserId = @UserId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                return null;
            }

            return new UserSetting
            {
                UserId = reader.GetInt32(0),
                Country = reader.GetString(1),
                City = reader.GetString(2),
                CalculationMethod = reader.GetByte(3),
                HijriAdjustment = reader.GetInt16(4),
                UpdatedAt = reader.GetDateTime(5)
            };
        }

        // إضافة أو تعديل (سجل واحد لكل مستخدم)
        public async Task SaveAsync(UserSetting settings)
        {
            const string sql = @"
                IF EXISTS (SELECT 1 FROM dbo.UserSettings WHERE UserId = @UserId)
                    UPDATE dbo.UserSettings
                    SET Country = @Country, City = @City, CalculationMethod = @Method,
                        HijriAdjustment = @Adjustment, UpdatedAt = SYSDATETIME()
                    WHERE UserId = @UserId;
                ELSE
                    INSERT INTO dbo.UserSettings (UserId, Country, City, CalculationMethod, HijriAdjustment)
                    VALUES (@UserId, @Country, @City, @Method, @Adjustment);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = settings.UserId;
            cmd.Parameters.Add("@Country", SqlDbType.NVarChar, 60).Value = settings.Country;
            cmd.Parameters.Add("@City", SqlDbType.NVarChar, 60).Value = settings.City;
            cmd.Parameters.Add("@Method", SqlDbType.TinyInt).Value = settings.CalculationMethod;
            cmd.Parameters.Add("@Adjustment", SqlDbType.SmallInt).Value = settings.HijriAdjustment;

            await cmd.ExecuteNonQueryAsync();
        }
    }
}
