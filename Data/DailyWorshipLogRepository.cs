using System.Data;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;

namespace RamadanCompanion.Data
{
    public class DailyWorshipLogRepository
    {
        private const string Columns = @"WorshipLogId, UserId, SeasonId, RamadanDay, Fasted, FastMissReasonId,
            CongFajr, CongDhuhr, CongAsr, CongMaghrib, CongIsha, TarawihRakats, QiyamRakats, NawafilRakats,
            MorningAdhkar, EveningAdhkar, Sadaqah, UpdatedAt";

        private static DailyWorshipLog Map(SqlDataReader r) => new()
        {
            WorshipLogId = r.GetInt32(0),
            UserId = r.GetInt32(1),
            SeasonId = r.GetInt32(2),
            RamadanDay = r.GetByte(3),
            Fasted = r.GetBoolean(4),
            FastMissReasonId = r.IsDBNull(5) ? null : r.GetByte(5),
            CongFajr = r.GetBoolean(6),
            CongDhuhr = r.GetBoolean(7),
            CongAsr = r.GetBoolean(8),
            CongMaghrib = r.GetBoolean(9),
            CongIsha = r.GetBoolean(10),
            TarawihRakats = r.GetByte(11),
            QiyamRakats = r.GetByte(12),
            NawafilRakats = r.GetByte(13),
            MorningAdhkar = r.GetBoolean(14),
            EveningAdhkar = r.GetBoolean(15),
            Sadaqah = r.GetBoolean(16),
            UpdatedAt = r.GetDateTime(17)
        };

        public async Task<DailyWorshipLog?> GetAsync(int userId, int seasonId, int ramadanDay)
        {
            string sql = $@"SELECT {Columns} FROM dbo.DailyWorshipLogs
                            WHERE UserId = @UserId AND SeasonId = @SeasonId AND RamadanDay = @Day;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;
            cmd.Parameters.Add("@Day", SqlDbType.TinyInt).Value = ramadanDay;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        // كل سجلات الموسم (لشريط الأيام والتقارير)
        public async Task<List<DailyWorshipLog>> GetSeasonAsync(int userId, int seasonId)
        {
            string sql = $@"SELECT {Columns} FROM dbo.DailyWorshipLogs
                            WHERE UserId = @UserId AND SeasonId = @SeasonId
                            ORDER BY RamadanDay;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = seasonId;

            var list = new List<DailyWorshipLog>();
            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(Map(reader));
            }

            return list;
        }

        // Upsert: سجل واحد لكل يوم (UPDATE إن وُجد، وإلا INSERT) بأمر MERGE
        public async Task SaveAsync(DailyWorshipLog log)
        {
            const string sql = @"
                MERGE dbo.DailyWorshipLogs WITH (HOLDLOCK) AS target
                USING (SELECT @UserId AS UserId, @SeasonId AS SeasonId, @Day AS RamadanDay) AS source
                    ON target.UserId = source.UserId
                   AND target.SeasonId = source.SeasonId
                   AND target.RamadanDay = source.RamadanDay
                WHEN MATCHED THEN
                    UPDATE SET Fasted = @Fasted, FastMissReasonId = @Reason,
                               CongFajr = @CongFajr, CongDhuhr = @CongDhuhr, CongAsr = @CongAsr,
                               CongMaghrib = @CongMaghrib, CongIsha = @CongIsha,
                               TarawihRakats = @Tarawih, QiyamRakats = @Qiyam, NawafilRakats = @Nawafil,
                               MorningAdhkar = @Morning, EveningAdhkar = @Evening, Sadaqah = @Sadaqah,
                               UpdatedAt = SYSDATETIME()
                WHEN NOT MATCHED THEN
                    INSERT (UserId, SeasonId, RamadanDay, Fasted, FastMissReasonId,
                            CongFajr, CongDhuhr, CongAsr, CongMaghrib, CongIsha,
                            TarawihRakats, QiyamRakats, NawafilRakats, MorningAdhkar, EveningAdhkar, Sadaqah)
                    VALUES (@UserId, @SeasonId, @Day, @Fasted, @Reason,
                            @CongFajr, @CongDhuhr, @CongAsr, @CongMaghrib, @CongIsha,
                            @Tarawih, @Qiyam, @Nawafil, @Morning, @Evening, @Sadaqah);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = log.UserId;
            cmd.Parameters.Add("@SeasonId", SqlDbType.Int).Value = log.SeasonId;
            cmd.Parameters.Add("@Day", SqlDbType.TinyInt).Value = log.RamadanDay;
            cmd.Parameters.Add("@Fasted", SqlDbType.Bit).Value = log.Fasted;
            cmd.Parameters.Add("@Reason", SqlDbType.TinyInt).Value = log.Fasted || log.FastMissReasonId is null ? DBNull.Value : log.FastMissReasonId.Value;
            cmd.Parameters.Add("@CongFajr", SqlDbType.Bit).Value = log.CongFajr;
            cmd.Parameters.Add("@CongDhuhr", SqlDbType.Bit).Value = log.CongDhuhr;
            cmd.Parameters.Add("@CongAsr", SqlDbType.Bit).Value = log.CongAsr;
            cmd.Parameters.Add("@CongMaghrib", SqlDbType.Bit).Value = log.CongMaghrib;
            cmd.Parameters.Add("@CongIsha", SqlDbType.Bit).Value = log.CongIsha;
            cmd.Parameters.Add("@Tarawih", SqlDbType.TinyInt).Value = log.TarawihRakats;
            cmd.Parameters.Add("@Qiyam", SqlDbType.TinyInt).Value = log.QiyamRakats;
            cmd.Parameters.Add("@Nawafil", SqlDbType.TinyInt).Value = log.NawafilRakats;
            cmd.Parameters.Add("@Morning", SqlDbType.Bit).Value = log.MorningAdhkar;
            cmd.Parameters.Add("@Evening", SqlDbType.Bit).Value = log.EveningAdhkar;
            cmd.Parameters.Add("@Sadaqah", SqlDbType.Bit).Value = log.Sadaqah;
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
