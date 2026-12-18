using System;
using System.Data;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;
using System.Threading.Tasks;

namespace RamadanCompanion.Data
{
   public class ReminderTypeRepository
    {
        public async Task<List<ReminderType>> GetAllAsync()
        {
            const string sql = @"
                SELECT ReminderTypeId, Code, NameAr, NameEn, DefaultEnabled, DefaultOffsetMinutes, DefaultFixedTime, DefaultPlaySound
                FROM dbo.ReminderTypes
                ORDER BY ReminderTypeId;";

            var items = new List<ReminderType>();

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();

            int idOrdinal = reader.GetOrdinal("ReminderTypeId");
            int codeOrdinal = reader.GetOrdinal("Code");
            int nameArOrdinal = reader.GetOrdinal("NameAr");
            int nameEnOrdinal = reader.GetOrdinal("NameEn");
            int enabledOrdinal = reader.GetOrdinal("DefaultEnabled");
            int offsetOrdinal = reader.GetOrdinal("DefaultOffsetMinutes");
            int fixedTimeOrdinal = reader.GetOrdinal("DefaultFixedTime");
            int playSoundOrdinal = reader.GetOrdinal("DefaultPlaySound");

            while (await reader.ReadAsync())
            {
                items.Add(new ReminderType
                {
                    ReminderTypeId = reader.GetByte(idOrdinal),
                    Code = reader.GetString(codeOrdinal),
                    NameAr = reader.GetString(nameArOrdinal),
                    NameEn = reader.IsDBNull(nameEnOrdinal) ? null : reader.GetString(nameEnOrdinal),
                    DefaultEnabled = reader.GetBoolean(enabledOrdinal),
                    DefaultOffsetMinutes = reader.IsDBNull(offsetOrdinal) ? null : reader.GetInt16(offsetOrdinal),
                    DefaultFixedTime = reader.IsDBNull(fixedTimeOrdinal) ? null : reader.GetTimeSpan(fixedTimeOrdinal),
                    DefaultPlaySound = reader.GetBoolean(playSoundOrdinal)
                });
            }

            return items;
        }

        public async Task<ReminderType?> GetByIdAsync(byte reminderTypeId)
        {
            const string sql = @"
                SELECT ReminderTypeId, Code, NameAr, NameEn, DefaultEnabled, DefaultOffsetMinutes, DefaultFixedTime, DefaultPlaySound
                FROM dbo.ReminderTypes
                WHERE ReminderTypeId = @ReminderTypeId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@ReminderTypeId", SqlDbType.TinyInt).Value = reminderTypeId;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
            {
                return null;
            }

            int idOrdinal = reader.GetOrdinal("ReminderTypeId");
            int codeOrdinal = reader.GetOrdinal("Code");
            int nameArOrdinal = reader.GetOrdinal("NameAr");
            int nameEnOrdinal = reader.GetOrdinal("NameEn");
            int enabledOrdinal = reader.GetOrdinal("DefaultEnabled");
            int offsetOrdinal = reader.GetOrdinal("DefaultOffsetMinutes");
            int fixedTimeOrdinal = reader.GetOrdinal("DefaultFixedTime");
            int playSoundOrdinal = reader.GetOrdinal("DefaultPlaySound");

            return new ReminderType
            {
                ReminderTypeId = reader.GetByte(idOrdinal),
                Code = reader.GetString(codeOrdinal),
                NameAr = reader.GetString(nameArOrdinal),
                NameEn = reader.IsDBNull(nameEnOrdinal) ? null : reader.GetString(nameEnOrdinal),
                DefaultEnabled = reader.GetBoolean(enabledOrdinal),
                DefaultOffsetMinutes = reader.IsDBNull(offsetOrdinal) ? null : reader.GetInt16(offsetOrdinal),
                DefaultFixedTime = reader.IsDBNull(fixedTimeOrdinal) ? null : reader.GetTimeSpan(fixedTimeOrdinal),
                DefaultPlaySound = reader.GetBoolean(playSoundOrdinal)
            };
        }

        // للمشرف: حفظ الأسماء والقيم الافتراضية لكل الأنواع دفعة واحدة (Transaction)
        public async Task UpdateDefaultsAsync(IEnumerable<ReminderType> types)
        {
            const string sql = @"
                UPDATE dbo.ReminderTypes
                SET NameAr = @NameAr, NameEn = @NameEn,
                    DefaultEnabled = @Enabled, DefaultOffsetMinutes = @Offset,
                    DefaultFixedTime = @FixedTime, DefaultPlaySound = @PlaySound
                WHERE ReminderTypeId = @Id;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();
            await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync();

            try
            {
                foreach (var type in types)
                {
                    await using SqlCommand cmd = new(sql, connection, transaction);
                    cmd.Parameters.Add("@Id", SqlDbType.TinyInt).Value = type.ReminderTypeId;
                    cmd.Parameters.Add("@NameAr", SqlDbType.NVarChar, 50).Value = type.NameAr;
                    cmd.Parameters.Add("@NameEn", SqlDbType.NVarChar, 50).Value = (object?)type.NameEn ?? DBNull.Value;
                    cmd.Parameters.Add("@Enabled", SqlDbType.Bit).Value = type.DefaultEnabled;
                    cmd.Parameters.Add("@Offset", SqlDbType.SmallInt).Value = (object?)type.DefaultOffsetMinutes ?? DBNull.Value;
                    cmd.Parameters.Add("@FixedTime", SqlDbType.Time).Value = (object?)type.DefaultFixedTime ?? DBNull.Value;
                    cmd.Parameters.Add("@PlaySound", SqlDbType.Bit).Value = type.DefaultPlaySound;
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
    }
}
