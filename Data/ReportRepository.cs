using System.Data;
using Microsoft.Data.SqlClient;

namespace RamadanCompanion.Data
{
    // مجاميع العبادات في فترة (من يوم إلى يوم)
    public record WorshipTotals(int LoggedDays, int FastedDays, int MissedFastDays, int CongregationPrayers, int TarawihNights, int TarawihRakats);

    // استعلامات التقارير: تجميع بالـ GROUP BY و SUM و COUNT مباشرة في SQL Server
    public class ReportRepository
    {
        // صفحات القرآن لكل يوم من أيام رمضان (الأيام التي لم يُقرأ فيها لا تظهر)
        public async Task<Dictionary<int, int>> GetPagesByDayAsync(int userId, int seasonId)
        {
            const string sql = @"
                SELECT l.RamadanDay, SUM(l.PagesCount) AS Pages
                FROM dbo.QuranReadingLogs l
                INNER JOIN dbo.QuranPlans p ON p.PlanId = l.PlanId
                WHERE p.UserId = @UserId AND p.SeasonId = @SeasonId
                GROUP BY l.RamadanDay
                ORDER BY l.RamadanDay;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;

            var result = new Dictionary<int, int>();
            await using SqlDataReader r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                result[r.GetByte(0)] = Convert.ToInt32(r.GetValue(1));
            }

            return result;
        }

        public async Task<WorshipTotals> GetWorshipTotalsAsync(int userId, int seasonId, int fromDay, int toDay)
        {
            const string sql = @"
                SELECT
                    COUNT(*)                                                    AS LoggedDays,
                    SUM(CASE WHEN Fasted = 1 THEN 1 ELSE 0 END)                 AS FastedDays,
                    SUM(CASE WHEN Fasted = 0 THEN 1 ELSE 0 END)                 AS MissedFastDays,
                    SUM(CAST(CongFajr AS INT) + CAST(CongDhuhr AS INT) + CAST(CongAsr AS INT)
                        + CAST(CongMaghrib AS INT) + CAST(CongIsha AS INT))     AS CongregationPrayers,
                    SUM(CASE WHEN TarawihRakats > 0 THEN 1 ELSE 0 END)          AS TarawihNights,
                    SUM(CAST(TarawihRakats AS INT))                             AS TarawihRakats
                FROM dbo.DailyWorshipLogs
                WHERE UserId = @UserId AND SeasonId = @SeasonId
                  AND RamadanDay BETWEEN @From AND @To;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;
            cmd.Parameters.Add("@From", SqlDbType.TinyInt).Value = fromDay;
            cmd.Parameters.Add("@To", SqlDbType.TinyInt).Value = toDay;

            await using SqlDataReader r = await cmd.ExecuteReaderAsync();
            await r.ReadAsync();

            // SUM على صفر سطور ترجع NULL
            int Int(int i) => r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i));
            return new WorshipTotals(Int(0), Int(1), Int(2), Int(3), Int(4), Int(5));
        }
    }
}
