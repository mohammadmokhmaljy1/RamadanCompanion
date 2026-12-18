using System.Data;
using Microsoft.Data.SqlClient;

namespace RamadanCompanion.Data
{
    // أرقام لوحة تحكم المشرف
    public record DashboardStats(int UsersCount, int NewThisWeek, int ActiveToday, int DuasCount, IReadOnlyList<byte> DaysWithoutDua);

    // ملخص نشاط مستخدم في موسم (لصفحة تفاصيل المستخدم)
    public record UserSeasonSummary(int Pages, int FastedDays, int LoggedDays, int Goals, int CompletedGoals);

    // مستخدم في قائمة «أحدث المسجّلين»
    public record RecentUser(int UserId, string FullName, string? City, DateTime CreatedAt);

    public class AdminRepository
    {
        // عدد المستخدمين، الجدد هذا الأسبوع، النشطون اليوم، وأدعية الموسم
        // «نشط اليوم» = سجّل الدخول اليوم أو سجّل عبادة/قراءة ليوم رمضان الحالي
        public async Task<DashboardStats> GetStatsAsync(int? seasonId, byte daysCount, int ramadanDay, DateTime todayUtc)
        {
            const string sql = @"
                SELECT COUNT(1) FROM dbo.Users WHERE Role = N'User';

                SELECT COUNT(1) FROM dbo.Users WHERE Role = N'User' AND CreatedAt >= DATEADD(DAY, -7, @TodayUtc);

                SELECT COUNT(DISTINCT u.UserId)
                FROM dbo.Users u
                WHERE u.Role = N'User'
                  AND (u.LastLoginAt >= @TodayUtc
                       OR EXISTS (SELECT 1 FROM dbo.DailyWorshipLogs w
                                  WHERE w.UserId = u.UserId AND w.SeasonId = @SeasonId AND w.RamadanDay = @Day)
                       OR EXISTS (SELECT 1 FROM dbo.QuranReadingLogs r
                                  JOIN dbo.QuranPlans p ON p.PlanId = r.PlanId
                                  WHERE p.UserId = u.UserId AND p.SeasonId = @SeasonId AND r.RamadanDay = @Day));

                SELECT RamadanDay FROM dbo.DailyDuas WHERE SeasonId = @SeasonId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = (object?)seasonId ?? DBNull.Value;
            cmd.Parameters.Add("@Day", SqlDbType.TinyInt).Value = (byte)Math.Clamp(ramadanDay, 0, 30);
            cmd.Parameters.Add("@TodayUtc", SqlDbType.DateTime2).Value = todayUtc;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            int users = await ReadCountAsync(reader);
            await reader.NextResultAsync();
            int newUsers = await ReadCountAsync(reader);
            await reader.NextResultAsync();
            int active = await ReadCountAsync(reader);
            await reader.NextResultAsync();

            var withDua = new HashSet<byte>();
            while (await reader.ReadAsync())
            {
                withDua.Add(reader.GetByte(0));
            }

            var missing = seasonId is null
                ? new List<byte>()
                : Enumerable.Range(1, daysCount).Select(d => (byte)d).Where(d => !withDua.Contains(d)).ToList();

            return new DashboardStats(users, newUsers, active, withDua.Count, missing);
        }

        private static async Task<int> ReadCountAsync(SqlDataReader reader) =>
            await reader.ReadAsync() ? reader.GetInt32(0) : 0;

        // المستخدمون النشطون في كل يوم من أيام الموسم (سجّلوا عبادة أو قراءة)
        public async Task<Dictionary<int, int>> GetActiveByDayAsync(int seasonId)
        {
            const string sql = @"
                SELECT RamadanDay, COUNT(DISTINCT UserId)
                FROM (
                    SELECT w.UserId, w.RamadanDay
                    FROM dbo.DailyWorshipLogs w
                    WHERE w.SeasonId = @SeasonId
                    UNION
                    SELECT p.UserId, r.RamadanDay
                    FROM dbo.QuranReadingLogs r
                    JOIN dbo.QuranPlans p ON p.PlanId = r.PlanId
                    WHERE p.SeasonId = @SeasonId
                ) a
                GROUP BY RamadanDay;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;

            var result = new Dictionary<int, int>();
            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result[reader.GetByte(0)] = reader.GetInt32(1);
            }

            return result;
        }

        public async Task<List<RecentUser>> GetRecentUsersAsync(int count)
        {
            const string sql = @"
                SELECT TOP (@Count) u.UserId, u.FullName, s.City, u.CreatedAt
                FROM dbo.Users u
                LEFT JOIN dbo.UserSettings s ON s.UserId = u.UserId
                WHERE u.Role = N'User'
                ORDER BY u.CreatedAt DESC;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@Count", SqlDbType.Int).Value = count;

            var users = new List<RecentUser>();
            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(new RecentUser(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2),
                    reader.GetDateTime(3)));
            }

            return users;
        }

        // نشاط مستخدم في موسم: الصفحات المقروءة، أيام الصيام، أيام التسجيل، والأهداف
        public async Task<UserSeasonSummary> GetUserSummaryAsync(int userId, int seasonId)
        {
            const string sql = @"
                SELECT ISNULL(SUM(r.PagesCount), 0)
                FROM dbo.QuranReadingLogs r
                JOIN dbo.QuranPlans p ON p.PlanId = r.PlanId
                WHERE p.UserId = @UserId AND p.SeasonId = @SeasonId;

                SELECT COUNT(CASE WHEN Fasted = 1 THEN 1 END), COUNT(1)
                FROM dbo.DailyWorshipLogs
                WHERE UserId = @UserId AND SeasonId = @SeasonId;

                SELECT COUNT(1),
                       COUNT(CASE WHEN g.GoalType = 2
                                   AND (SELECT ISNULL(SUM(gp.Value), 0) FROM dbo.GoalProgress gp WHERE gp.GoalId = g.GoalId) >= g.TargetValue
                                  THEN 1 END)
                FROM dbo.Goals g
                WHERE g.UserId = @UserId AND g.SeasonId = @SeasonId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            int pages = await ReadCountAsync(reader);
            await reader.NextResultAsync();
            int fasted = 0, logged = 0;
            if (await reader.ReadAsync())
            {
                fasted = reader.GetInt32(0);
                logged = reader.GetInt32(1);
            }

            await reader.NextResultAsync();
            int goals = 0, completed = 0;
            if (await reader.ReadAsync())
            {
                goals = reader.GetInt32(0);
                completed = reader.GetInt32(1);
            }

            return new UserSeasonSummary(pages, fasted, logged, goals, completed);
        }
    }
}
