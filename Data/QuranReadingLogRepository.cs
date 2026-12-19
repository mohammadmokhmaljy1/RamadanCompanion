using System.Data;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;

namespace RamadanCompanion.Data
{
    public class QuranReadingLogRepository
    {
        public async Task<int> AddAsync(QuranReadingLog log)
        {
            const string sql = @"
                INSERT INTO dbo.QuranReadingLogs (PlanId, RamadanDay, FromPage, ToPage)
                OUTPUT INSERTED.ReadingLogId
                VALUES (@PlanId, @Day, @From, @To);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@PlanId", SqlDbType.Int).Value = log.PlanId;
            cmd.Parameters.Add("@Day", SqlDbType.TinyInt).Value = log.RamadanDay;
            cmd.Parameters.Add("@From", SqlDbType.SmallInt).Value = log.FromPage;
            cmd.Parameters.Add("@To", SqlDbType.SmallInt).Value = log.ToPage;

            log.ReadingLogId = (int)(await cmd.ExecuteScalarAsync())!;
            return log.ReadingLogId;
        }

        // تعديل نطاق صفحات سجل موجود (لا نغيّر اليوم)
        public async Task<bool> UpdateAsync(int logId, short fromPage, short toPage)
        {
            const string sql = "UPDATE dbo.QuranReadingLogs SET FromPage = @From, ToPage = @To WHERE ReadingLogId = @Id;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@Id", SqlDbType.Int).Value = logId;
            cmd.Parameters.Add("@From", SqlDbType.SmallInt).Value = fromPage;
            cmd.Parameters.Add("@To", SqlDbType.SmallInt).Value = toPage;
            return await cmd.ExecuteNonQueryAsync() == 1;
        }

        public async Task<bool> DeleteAsync(int logId)
        {
            const string sql = "DELETE FROM dbo.QuranReadingLogs WHERE ReadingLogId = @Id;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@Id", SqlDbType.Int).Value = logId;
            return await cmd.ExecuteNonQueryAsync() == 1;
        }

        // مجموع الصفحات: كله، أو ليوم واحد إن أُعطي اليوم
        public async Task<int> GetPagesSumAsync(int planId, int? ramadanDay = null)
        {
            string sql = "SELECT ISNULL(SUM(PagesCount), 0) FROM dbo.QuranReadingLogs WHERE PlanId = @PlanId"
                         + (ramadanDay is null ? ";" : " AND RamadanDay = @Day;");

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@PlanId", SqlDbType.Int).Value = planId;
            if (ramadanDay is not null)
            {
                cmd.Parameters.Add("@Day", SqlDbType.TinyInt).Value = ramadanDay.Value;
            }

            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        // آخر التسجيلات (الأحدث أولاً)
        public async Task<List<QuranReadingLog>> GetRecentAsync(int planId, int top)
        {
            const string sql = @"
                SELECT TOP (@Top) ReadingLogId, PlanId, RamadanDay, FromPage, ToPage, PagesCount, CreatedAt
                FROM dbo.QuranReadingLogs
                WHERE PlanId = @PlanId
                ORDER BY CreatedAt DESC, ReadingLogId DESC;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@PlanId", SqlDbType.Int).Value = planId;
            cmd.Parameters.Add("@Top", SqlDbType.Int).Value = top;

            var list = new List<QuranReadingLog>();
            await using SqlDataReader r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new QuranReadingLog
                {
                    ReadingLogId = r.GetInt32(0),
                    PlanId = r.GetInt32(1),
                    RamadanDay = r.GetByte(2),
                    FromPage = r.GetInt16(3),
                    ToPage = r.GetInt16(4),
                    PagesCount = Convert.ToInt16(r.GetValue(5)),
                    CreatedAt = r.GetDateTime(6)
                });
            }

            return list;
        }
    }
}
