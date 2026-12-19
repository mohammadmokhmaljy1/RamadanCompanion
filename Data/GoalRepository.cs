using System.Data;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;

namespace RamadanCompanion.Data
{
    public class GoalRepository
    {
        public const byte DailyType = 1;
        public const byte CumulativeType = 2;

        private const string Columns =
            "GoalId, UserId, SeasonId, Title, Description, GoalType, Unit, TargetValue, IsArchived, CreatedAt";

        private static Goal Map(SqlDataReader r) => new()
        {
            GoalId = r.GetInt32(0),
            UserId = r.GetInt32(1),
            SeasonId = r.GetInt32(2),
            Title = r.GetString(3),
            Description = r.IsDBNull(4) ? null : r.GetString(4),
            GoalType = r.GetByte(5),
            Unit = r.GetString(6),
            TargetValue = r.GetDecimal(7),
            IsArchived = r.GetBoolean(8),
            CreatedAt = r.GetDateTime(9)
        };

        // كل أهداف المستخدم في الموسم (النشطة والمؤرشفة) مع سجلات تقدّمها، في اتصال واحد
        public async Task<(List<Goal> Goals, List<GoalProgress> Progress)> GetSeasonAsync(int userId, int seasonId)
        {
            string sql = $@"
                SELECT {Columns} FROM dbo.Goals
                WHERE UserId = @UserId AND SeasonId = @SeasonId
                ORDER BY CreatedAt DESC;

                SELECT p.ProgressId, p.GoalId, p.RamadanDay, p.Value, p.UpdatedAt
                FROM dbo.GoalProgress p
                INNER JOIN dbo.Goals g ON g.GoalId = p.GoalId
                WHERE g.UserId = @UserId AND g.SeasonId = @SeasonId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;

            var goals = new List<Goal>();
            var progress = new List<GoalProgress>();
            await using SqlDataReader r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                goals.Add(Map(r));
            }

            await r.NextResultAsync();
            while (await r.ReadAsync())
            {
                progress.Add(new GoalProgress
                {
                    ProgressId = r.GetInt32(0),
                    GoalId = r.GetInt32(1),
                    RamadanDay = r.GetByte(2),
                    Value = r.GetDecimal(3),
                    UpdatedAt = r.GetDateTime(4)
                });
            }

            return (goals, progress);
        }

        public async Task<int> AddAsync(Goal goal)
        {
            const string sql = @"
                INSERT INTO dbo.Goals (UserId, SeasonId, Title, Description, GoalType, Unit, TargetValue)
                OUTPUT INSERTED.GoalId
                VALUES (@UserId, @SeasonId, @Title, @Description, @Type, @Unit, @Target);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = goal.UserId;
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = goal.SeasonId;
            cmd.Parameters.Add("@Title", SqlDbType.NVarChar, 100).Value = goal.Title;
            cmd.Parameters.Add("@Description", SqlDbType.NVarChar, 300).Value = (object?)goal.Description ?? DBNull.Value;
            cmd.Parameters.Add("@Type", SqlDbType.TinyInt).Value = goal.GoalType;
            cmd.Parameters.Add("@Unit", SqlDbType.NVarChar, 30).Value = goal.Unit;
            var target = cmd.Parameters.Add("@Target", SqlDbType.Decimal);
            target.Precision = 10;
            target.Scale = 2;
            target.Value = goal.TargetValue;

            goal.GoalId = (int)(await cmd.ExecuteScalarAsync())!;
            goal.CreatedAt = DateTime.Now;
            return goal.GoalId;
        }
    }
}
