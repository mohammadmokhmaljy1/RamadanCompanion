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

        public async Task<bool> UpdateAsync(Goal goal)
        {
            const string sql = @"
                UPDATE dbo.Goals
                SET Title = @Title, Description = @Description, GoalType = @Type, Unit = @Unit, TargetValue = @Target
                WHERE GoalId = @GoalId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@GoalId", SqlDbType.Int).Value = goal.GoalId;
            cmd.Parameters.Add("@Title", SqlDbType.NVarChar, 100).Value = goal.Title;
            cmd.Parameters.Add("@Description", SqlDbType.NVarChar, 300).Value = (object?)goal.Description ?? DBNull.Value;
            cmd.Parameters.Add("@Type", SqlDbType.TinyInt).Value = goal.GoalType;
            cmd.Parameters.Add("@Unit", SqlDbType.NVarChar, 30).Value = goal.Unit;
            var target = cmd.Parameters.Add("@Target", SqlDbType.Decimal);
            target.Precision = 10;
            target.Scale = 2;
            target.Value = goal.TargetValue;
            return await cmd.ExecuteNonQueryAsync() == 1;
        }

        // تقدّم اليوم: سطر واحد لكل هدف ويوم، فنضيف القيمة إلى الموجود أو ننشئ السطر
        public async Task AddProgressAsync(int goalId, int ramadanDay, decimal value)
        {
            const string sql = @"
                MERGE dbo.GoalProgress WITH (HOLDLOCK) AS target
                USING (SELECT @GoalId AS GoalId, @Day AS RamadanDay) AS source
                    ON target.GoalId = source.GoalId AND target.RamadanDay = source.RamadanDay
                WHEN MATCHED THEN
                    UPDATE SET Value = target.Value + @Value, UpdatedAt = SYSDATETIME()
                WHEN NOT MATCHED THEN
                    INSERT (GoalId, RamadanDay, Value) VALUES (@GoalId, @Day, @Value);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@GoalId", SqlDbType.Int).Value = goalId;
            cmd.Parameters.Add("@Day", SqlDbType.TinyInt).Value = ramadanDay;
            var v = cmd.Parameters.Add("@Value", SqlDbType.Decimal);
            v.Precision = 10;
            v.Scale = 2;
            v.Value = value;
            await cmd.ExecuteNonQueryAsync();
        }

        // الأرشفة (Soft Delete): نخفي الهدف من النشطة ونبقي سجلاته
        public async Task SetArchivedAsync(int goalId, bool archived)
        {
            const string sql = "UPDATE dbo.Goals SET IsArchived = @Archived WHERE GoalId = @GoalId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@GoalId", SqlDbType.Int).Value = goalId;
            cmd.Parameters.Add("@Archived", SqlDbType.Bit).Value = archived;
            await cmd.ExecuteNonQueryAsync();
        }

        // الحذف النهائي: سجلات التقدّم أولاً ثم الهدف (بسبب المفتاح الأجنبي) داخل Transaction واحدة
        public async Task DeleteAsync(int goalId)
        {
            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

            try
            {
                await using (SqlCommand progress = new("DELETE FROM dbo.GoalProgress WHERE GoalId = @GoalId;", connection, transaction))
                {
                    progress.Parameters.Add("@GoalId", SqlDbType.Int).Value = goalId;
                    await progress.ExecuteNonQueryAsync();
                }

                await using (SqlCommand goal = new("DELETE FROM dbo.Goals WHERE GoalId = @GoalId;", connection, transaction))
                {
                    goal.Parameters.Add("@GoalId", SqlDbType.Int).Value = goalId;
                    await goal.ExecuteNonQueryAsync();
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
