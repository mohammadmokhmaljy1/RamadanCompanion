using System.Data;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;

namespace RamadanCompanion.Data
{
    public class NotificationSettingsRepository
    {
        public async Task<List<NotificationSetting>> GetForUserAsync(int userId)
        {
            const string sql = @"
                SELECT NotificationSettingId, UserId, ReminderTypeId, IsEnabled, OffsetMinutes, FixedTime, PlaySound
                FROM dbo.NotificationSettings
                WHERE UserId = @UserId;";

            var items = new List<NotificationSetting>();

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                items.Add(new NotificationSetting
                {
                    NotificationSettingId = reader.GetInt32(0),
                    UserId = reader.GetInt32(1),
                    ReminderTypeId = reader.GetByte(2),
                    IsEnabled = reader.GetBoolean(3),
                    OffsetMinutes = reader.IsDBNull(4) ? null : reader.GetInt16(4),
                    FixedTime = reader.IsDBNull(5) ? null : reader.GetTimeSpan(5),
                    PlaySound = reader.GetBoolean(6)
                });
            }

            return items;
        }

        // يحفظ سجلاً لكل نوع تذكير (إضافة أو تعديل) داخل Transaction واحدة
        public async Task SaveAllAsync(int userId, IEnumerable<NotificationSetting> settings)
        {
            const string sql = @"
                IF EXISTS (SELECT 1 FROM dbo.NotificationSettings WHERE UserId = @UserId AND ReminderTypeId = @TypeId)
                    UPDATE dbo.NotificationSettings
                    SET IsEnabled = @IsEnabled, OffsetMinutes = @Offset, FixedTime = @FixedTime, PlaySound = @PlaySound
                    WHERE UserId = @UserId AND ReminderTypeId = @TypeId;
                ELSE
                    INSERT INTO dbo.NotificationSettings (UserId, ReminderTypeId, IsEnabled, OffsetMinutes, FixedTime, PlaySound)
                    VALUES (@UserId, @TypeId, @IsEnabled, @Offset, @FixedTime, @PlaySound);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();
            await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync();

            try
            {
                foreach (var s in settings)
                {
                    await using SqlCommand cmd = new(sql, connection, transaction);
                    cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                    cmd.Parameters.Add("@TypeId", SqlDbType.TinyInt).Value = s.ReminderTypeId;
                    cmd.Parameters.Add("@IsEnabled", SqlDbType.Bit).Value = s.IsEnabled;
                    cmd.Parameters.Add("@Offset", SqlDbType.SmallInt).Value = (object?)s.OffsetMinutes ?? DBNull.Value;
                    cmd.Parameters.Add("@FixedTime", SqlDbType.Time).Value = (object?)s.FixedTime ?? DBNull.Value;
                    cmd.Parameters.Add("@PlaySound", SqlDbType.Bit).Value = s.PlaySound;
                    await cmd.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        // مستخدم جديد: نسخ القيم الافتراضية التي حدّدها المشرف إلى إعداداته باستعلام واحد
        public async Task CopyDefaultsAsync(int userId)
        {
            const string sql = @"
                INSERT INTO dbo.NotificationSettings (UserId, ReminderTypeId, IsEnabled, OffsetMinutes, FixedTime, PlaySound)
                SELECT @UserId, t.ReminderTypeId, t.DefaultEnabled, t.DefaultOffsetMinutes, t.DefaultFixedTime, t.DefaultPlaySound
                FROM dbo.ReminderTypes t
                WHERE NOT EXISTS (SELECT 1 FROM dbo.NotificationSettings n
                                  WHERE n.UserId = @UserId AND n.ReminderTypeId = t.ReminderTypeId);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
