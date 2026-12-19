using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;

namespace RamadanCompanion.Data
{
    public class FastMissReasonRepository
    {
        public async Task<List<FastMissReason>> GetAllAsync()
        {
            const string sql = "SELECT FastMissReasonId, NameAr, NameEn FROM dbo.FastMissReasons ORDER BY FastMissReasonId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            var list = new List<FastMissReason>();
            await using SqlDataReader r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new FastMissReason
                {
                    FastMissReasonId = r.GetByte(0),
                    NameAr = r.IsDBNull(1) ? null : r.GetString(1),
                    NameEn = r.IsDBNull(2) ? null : r.GetString(2)
                });
            }

            return list;
        }
    }
}
