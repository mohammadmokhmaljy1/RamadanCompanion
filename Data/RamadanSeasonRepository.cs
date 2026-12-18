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

        // للمشرف: كل المواسم مع عدد المستخدمين الذين لهم خطة أو سجل أو هدف فيها
        public async Task<List<(RamadanSeason Season, int UsersCount)>> GetAllWithUsageAsync()
        {
            const string sql = @"
                SELECT s.SeasonId, s.HijriYear, s.StartDate, s.DaysCount,
                       (SELECT COUNT(*) FROM (
                            SELECT UserId FROM dbo.QuranPlans WHERE SeasonId = s.SeasonId
                            UNION
                            SELECT UserId FROM dbo.DailyWorshipLogs WHERE SeasonId = s.SeasonId
                            UNION
                            SELECT UserId FROM dbo.Goals WHERE SeasonId = s.SeasonId) u) AS UsersCount
                FROM dbo.RamadanSeasons s
                ORDER BY s.HijriYear DESC;";

            var items = new List<(RamadanSeason, int)>();
            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                items.Add((Map(reader), reader.GetInt32(4)));
            }

            return items;
        }

        // هل للموسم خطط أو سجلات أو أهداف؟ (الأدعية تُحذف معه تلقائياً بـ ON DELETE CASCADE)
        public async Task<bool> HasLinkedDataAsync(int seasonId)
        {
            const string sql = @"
                SELECT CASE WHEN
                    EXISTS (SELECT 1 FROM dbo.QuranPlans WHERE SeasonId = @SeasonId)
                    OR EXISTS (SELECT 1 FROM dbo.DailyWorshipLogs WHERE SeasonId = @SeasonId)
                    OR EXISTS (SELECT 1 FROM dbo.Goals WHERE SeasonId = @SeasonId)
                THEN 1 ELSE 0 END;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;

            object? result = await cmd.ExecuteScalarAsync();
            return result is not null and not DBNull && Convert.ToInt32(result) == 1;
        }

        public async Task<int> AddAsync(RamadanSeason season)
        {
            const string sql = @"
                INSERT INTO dbo.RamadanSeasons (HijriYear, StartDate, DaysCount)
                OUTPUT INSERTED.SeasonId
                VALUES (@HijriYear, @StartDate, @DaysCount);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            AddParameters(cmd, season);

            season.SeasonId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            return season.SeasonId;
        }

        public async Task<bool> UpdateAsync(RamadanSeason season)
        {
            const string sql = @"
                UPDATE dbo.RamadanSeasons
                SET HijriYear = @HijriYear, StartDate = @StartDate, DaysCount = @DaysCount
                WHERE SeasonId = @SeasonId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            AddParameters(cmd, season);
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = season.SeasonId;

            return await cmd.ExecuteNonQueryAsync() == 1;
        }

        public async Task<bool> DeleteAsync(int seasonId)
        {
            const string sql = "DELETE FROM dbo.RamadanSeasons WHERE SeasonId = @SeasonId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;

            return await cmd.ExecuteNonQueryAsync() == 1;
        }

        private static void AddParameters(SqlCommand cmd, RamadanSeason season)
        {
            cmd.Parameters.Add("@HijriYear", SqlDbType.SmallInt).Value = season.HijriYear;
            cmd.Parameters.Add("@StartDate", SqlDbType.Date).Value = season.StartDate.Date;
            cmd.Parameters.Add("@DaysCount", SqlDbType.TinyInt).Value = season.DaysCount;
        }
    }
}
