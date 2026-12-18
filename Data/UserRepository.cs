using System;
using System.Data;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Models;

namespace RamadanCompanion.Data
{
     public class UserRepository
    {
        public async Task<User?> GetByEmailAsync(string email)
        {
            const string sql = @"
                SELECT UserId, FullName, Email, PasswordHash, Role, PreferredLanguage, IsActive, CreatedAt, LastLoginAt
                FROM dbo.Users
                WHERE Email = @Email;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 150).Value = email;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
            {
                return null;
            }

            int langOrdinal = reader.GetOrdinal("PreferredLanguage");
            int lastLoginOrdinal = reader.GetOrdinal("LastLoginAt");

            return new User
            {
                UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
                FullName = reader.GetString(reader.GetOrdinal("FullName")),
                Email = reader.GetString(reader.GetOrdinal("Email")),
                PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
                Role = reader.GetString(reader.GetOrdinal("Role")),
                PreferredLanguage = reader.IsDBNull(langOrdinal) ? null : reader.GetString(langOrdinal),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
                LastLoginAt = reader.IsDBNull(lastLoginOrdinal) ? null : reader.GetDateTime(lastLoginOrdinal)
            };
        }
        public async Task<User?> GetByIdAsync(int userId)
        {
            const string sql = @"
                SELECT UserId, FullName, Email, PasswordHash, Role, PreferredLanguage, IsActive, CreatedAt, LastLoginAt
                FROM dbo.Users
                WHERE UserId = @UserId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;

            await using SqlDataReader reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        internal static User Map(SqlDataReader reader)
        {
            int langOrdinal = reader.GetOrdinal("PreferredLanguage");
            int lastLoginOrdinal = reader.GetOrdinal("LastLoginAt");

            return new User
            {
                UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
                FullName = reader.GetString(reader.GetOrdinal("FullName")),
                Email = reader.GetString(reader.GetOrdinal("Email")),
                PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
                Role = reader.GetString(reader.GetOrdinal("Role")),
                PreferredLanguage = reader.IsDBNull(langOrdinal) ? null : reader.GetString(langOrdinal),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
                LastLoginAt = reader.IsDBNull(lastLoginOrdinal) ? null : reader.GetDateTime(lastLoginOrdinal)
            };
        }

        public async Task<bool> UpdateLastLoginAsync(int userId)
        {
            const string sql = @"
        UPDATE dbo.Users
        SET LastLoginAt = SYSUTCDATETIME()
        WHERE UserId = @UserId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;

            int rowsAffected = await cmd.ExecuteNonQueryAsync();
            return rowsAffected > 0;
        }
        public async Task<int> AddAsync(User user)
        {
            const string sql = @"
        INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, PreferredLanguage, IsActive, CreatedAt)
        VALUES (@FullName, @Email, @PasswordHash, @Role, @PreferredLanguage, @IsActive, SYSUTCDATETIME());
        SELECT CAST(SCOPE_IDENTITY() AS int);";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = user.FullName;
            cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 150).Value = user.Email;
            cmd.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 256).Value = user.PasswordHash;
            cmd.Parameters.Add("@Role", SqlDbType.NVarChar, 10).Value = user.Role;
            cmd.Parameters.Add("@PreferredLanguage", SqlDbType.Char, 2).Value =
                (object?)user.PreferredLanguage ?? DBNull.Value;
            cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = user.IsActive;

            object? result = await cmd.ExecuteScalarAsync();
            return result is null or DBNull ? 0 : Convert.ToInt32(result);
        }

        // هل البريد مستخدم من حساب آخر؟ (عند تعديل الملف الشخصي)
        public async Task<bool> EmailTakenAsync(string email, int exceptUserId)
        {
            const string sql = "SELECT COUNT(1) FROM dbo.Users WHERE Email = @Email AND UserId <> @UserId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 150).Value = email;
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = exceptUserId;

            object? result = await cmd.ExecuteScalarAsync();
            return result is not null and not DBNull && Convert.ToInt32(result) > 0;
        }

        public async Task<bool> UpdateProfileAsync(int userId, string fullName, string email, string language)
        {
            const string sql = @"
        UPDATE dbo.Users
        SET FullName = @FullName, Email = @Email, PreferredLanguage = @Language
        WHERE UserId = @UserId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = fullName;
            cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 150).Value = email;
            cmd.Parameters.Add("@Language", SqlDbType.Char, 2).Value = language;

            return await cmd.ExecuteNonQueryAsync() == 1;
        }

        public async Task<bool> UpdatePasswordAsync(int userId, string passwordHash)
        {
            const string sql = "UPDATE dbo.Users SET PasswordHash = @Hash WHERE UserId = @UserId;";

            await using SqlConnection connection = DbHelper.GetConnection();
            await connection.OpenAsync();

            await using SqlCommand cmd = new(sql, connection);
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@Hash", SqlDbType.NVarChar, 256).Value = passwordHash;

            return await cmd.ExecuteNonQueryAsync() == 1;
        }
    }
}
