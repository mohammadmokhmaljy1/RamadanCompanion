using System.Data;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;

namespace RamadanCompanion.Data
{
    public class DailyDuaRepository
    {
        public async Task<DailyDua?> GetAsync(int seasonId, int ramadanDay)
        {
            const string sql = @"
                SELECT DuaId, SeasonId, RamadanDay, TextAr, TextEn
                FROM dbo.DailyDuas
                WHERE SeasonId = @SeasonId AND RamadanDay = @Day;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;
            cmd.Parameters.Add("@Day", SqlDbType.TinyInt).Value = ramadanDay;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                return null;
            }

            return new DailyDua
            {
                DuaId = reader.GetInt32(0),
                SeasonId = reader.GetInt32(1),
                RamadanDay = reader.GetByte(2),
                TextAr = reader.GetString(3),
                TextEn = reader.IsDBNull(4) ? null : reader.GetString(4)
            };
        }

        // للمشرف: كل أدعية الموسم مرتّبة حسب اليوم
        public async Task<List<DailyDua>> GetSeasonAsync(int seasonId)
        {
            const string sql = @"
                SELECT DuaId, SeasonId, RamadanDay, TextAr, TextEn
                FROM dbo.DailyDuas
                WHERE SeasonId = @SeasonId
                ORDER BY RamadanDay;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;

            var items = new List<DailyDua>();
            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                items.Add(new DailyDua
                {
                    DuaId = reader.GetInt32(0),
                    SeasonId = reader.GetInt32(1),
                    RamadanDay = reader.GetByte(2),
                    TextAr = reader.GetString(3),
                    TextEn = reader.IsDBNull(4) ? null : reader.GetString(4)
                });
            }

            return items;
        }

        // إضافة دعاء اليوم أو تعديله (دعاء واحد لكل يوم في الموسم)
        public async Task SaveAsync(DailyDua dua)
        {
            const string sql = @"
                MERGE dbo.DailyDuas WITH (HOLDLOCK) AS target
                USING (SELECT @SeasonId AS SeasonId, @Day AS RamadanDay) AS source
                    ON target.SeasonId = source.SeasonId AND target.RamadanDay = source.RamadanDay
                WHEN MATCHED THEN
                    UPDATE SET TextAr = @TextAr, TextEn = @TextEn
                WHEN NOT MATCHED THEN
                    INSERT (SeasonId, RamadanDay, TextAr, TextEn)
                    VALUES (@SeasonId, @Day, @TextAr, @TextEn);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = dua.SeasonId;
            cmd.Parameters.Add("@Day", SqlDbType.TinyInt).Value = dua.RamadanDay;
            cmd.Parameters.Add("@TextAr", SqlDbType.NVarChar, 500).Value = dua.TextAr;
            cmd.Parameters.Add("@TextEn", SqlDbType.NVarChar, 500).Value = (object?)dua.TextEn ?? DBNull.Value;

            await cmd.ExecuteNonQueryAsync();
        }
    }
}
