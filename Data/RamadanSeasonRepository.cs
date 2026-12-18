using System.Data;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;

namespace RamadanCompanion.Data
{
    public class RamadanSeasonRepository
    {
        private const string Columns = "SeasonId, HijriYear, StartDate, DaysCount";

        private static RamadanSeason Map(SqlDataReader r) => new()
        {
            SeasonId = r.GetInt32(0),
            HijriYear = r.GetInt16(1),
            StartDate = r.GetDateTime(2),
            DaysCount = r.GetByte(3)
        };

        // الموسم الحالي إن كنا داخله، وإلا أقرب موسم قادم، وإلا آخر موسم سابق
        public async Task<RamadanSeason?> GetCurrentOrNextAsync(DateTime today)
        {
            string sql = $@"
                SELECT TOP 1 {Columns}
                FROM dbo.RamadanSeasons
                WHERE DATEADD(DAY, DaysCount, StartDate) > @Today
                ORDER BY StartDate;

                SELECT TOP 1 {Columns}
                FROM dbo.RamadanSeasons
                ORDER BY StartDate DESC;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@Today", SqlDbType.Date).Value = today.Date;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return Map(reader);
            }

            await reader.NextResultAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<List<RamadanSeason>> GetAllAsync()
        {
            string sql = $"SELECT {Columns} FROM dbo.RamadanSeasons ORDER BY HijriYear DESC;";

            var items = new List<RamadanSeason>();
            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                items.Add(Map(reader));
            }

            return items;
        }
    }
}
