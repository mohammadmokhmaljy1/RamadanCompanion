using System.Data;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;

namespace RamadanCompanion.Data
{
    public class QuranPlanRepository
    {
        private const string Columns =
            "PlanId, UserId, SeasonId, TargetKhatmas, CompletedKhatmas, LastPage, StartDay, CreatedAt, UpdatedAt";

        private static QuranPlan Map(SqlDataReader r) => new()
        {
            PlanId = r.GetInt32(0),
            UserId = r.GetInt32(1),
            SeasonId = r.GetInt32(2),
            TargetKhatmas = r.GetByte(3),
            CompletedKhatmas = r.GetByte(4),
            LastPage = r.GetInt16(5),
            StartDay = r.GetByte(6),
            CreatedAt = r.GetDateTime(7),
            UpdatedAt = r.GetDateTime(8)
        };

        // خطة المستخدم في الموسم (خطة واحدة لكل موسم)
        public async Task<QuranPlan?> GetAsync(int userId, int seasonId)
        {
            string sql = $"SELECT {Columns} FROM dbo.QuranPlans WHERE UserId = @UserId AND SeasonId = @SeasonId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        // ترجع رقم الخطة الجديدة
        public async Task<int> AddAsync(QuranPlan plan)
        {
            const string sql = @"
                INSERT INTO dbo.QuranPlans (UserId, SeasonId, TargetKhatmas, StartDay)
                OUTPUT INSERTED.PlanId
                VALUES (@UserId, @SeasonId, @TargetKhatmas, @StartDay);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = plan.UserId;
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = plan.SeasonId;
            cmd.Parameters.Add("@TargetKhatmas", SqlDbType.TinyInt).Value = plan.TargetKhatmas;
            cmd.Parameters.Add("@StartDay", SqlDbType.TinyInt).Value = plan.StartDay;

            plan.PlanId = (int)(await cmd.ExecuteScalarAsync())!;
            return plan.PlanId;
        }

        // آخر صفحة وصل إليها المستخدم (منها نقترح «من صفحة» في التسجيل التالي)
        public async Task UpdateLastPageAsync(int planId, short lastPage)
        {
            const string sql = @"
                UPDATE dbo.QuranPlans
                SET LastPage = @LastPage, UpdatedAt = SYSDATETIME()
                WHERE PlanId = @PlanId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@PlanId", SqlDbType.Int).Value = planId;
            cmd.Parameters.Add("@LastPage", SqlDbType.SmallInt).Value = lastPage;
            await cmd.ExecuteNonQueryAsync();
        }

        // تعديل عدد الختمات (الورد يُعاد حسابه من الصفحات المتبقية، فلا نغيّر السجلات)
        public async Task<bool> UpdateTargetAsync(int planId, byte targetKhatmas)
        {
            const string sql = @"
                UPDATE dbo.QuranPlans
                SET TargetKhatmas = @Target, UpdatedAt = SYSDATETIME()
                WHERE PlanId = @PlanId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@PlanId", SqlDbType.Int).Value = planId;
            cmd.Parameters.Add("@Target", SqlDbType.TinyInt).Value = targetKhatmas;
            return await cmd.ExecuteNonQueryAsync() == 1;
        }

        // نحفظ عدد الختمات التي هنّأنا المستخدم عليها حتى لا تظهر شاشة الإتمام مرتين
        public async Task UpdateCompletedAsync(int planId, byte completedKhatmas)
        {
            const string sql = @"
                UPDATE dbo.QuranPlans
                SET CompletedKhatmas = @Completed, UpdatedAt = SYSDATETIME()
                WHERE PlanId = @PlanId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@PlanId", SqlDbType.Int).Value = planId;
            cmd.Parameters.Add("@Completed", SqlDbType.TinyInt).Value = completedKhatmas;
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
