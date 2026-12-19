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
    }
}
