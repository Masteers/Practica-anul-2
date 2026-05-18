using Microsoft.Data.SqlClient;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using MauiApp1.Models;

namespace MauiApp1.Services;

public class AuthService
{
    private readonly string _connectionString;

    public AuthService(string connectionString)
    {
        _connectionString = connectionString;
        Debug.WriteLine($"AuthService: initializat cu șirul: {_connectionString}");
    }

    private string ComputeSha256Hash(string rawData)
    {
        using var sha256 = SHA256.Create();
        byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(rawData));
        return Convert.ToHexString(bytes).ToLower();
    }

    public async Task<User?> LoginAsync(string email, string password)
    {
        try
        {
            string passwordHash = ComputeSha256Hash(password);
            Debug.WriteLine($"LoginAsync: Încercare login pentru {email}");
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            Debug.WriteLine("LoginAsync: Conexiune deschisă cu succes.");

            string sql = "SELECT * FROM Users WHERE Email = @Email AND PasswordHash = @PasswordHash AND IsActive = 1";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Email", email);
            cmd.Parameters.AddWithValue("@PasswordHash", passwordHash);
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                Debug.WriteLine("LoginAsync: Utilizator găsit.");
                return new User
                {
                    Id = reader.GetInt32(reader.GetOrdinal("UserID")),
                    FullName = reader.GetString(reader.GetOrdinal("FullName")),
                    Username = reader.GetString(reader.GetOrdinal("Username")),
                    Email = reader.GetString(reader.GetOrdinal("Email")),
                    PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
                    AvatarUrl = reader["AvatarURL"]?.ToString() ?? string.Empty,
                    Bio = reader["Bio"]?.ToString() ?? string.Empty,
                    CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
                    IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                    IsArtist = reader["IsArtist"] != DBNull.Value && Convert.ToBoolean(reader["IsArtist"]),
                    IsVerifiedArtist = reader["IsVerifiedArtist"] != DBNull.Value && Convert.ToBoolean(reader["IsVerifiedArtist"])
                };
            }
            Debug.WriteLine("LoginAsync: Utilizator negăsit.");
            return null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"LoginAsync ERROR: {ex.Message}");
            throw;
        }
    }

    public async Task<bool> RegisterAsync(string fullName, string username, string email, string password, bool isArtistRegistration)
    {
        try
        {
            string passwordHash = ComputeSha256Hash(password);
            Debug.WriteLine($"RegisterAsync: Înregistrare {fullName}, {username}, {email}");
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            Debug.WriteLine("RegisterAsync: Conexiune deschisă.");

            string checkSql = "SELECT COUNT(*) FROM Users WHERE Email = @Email OR Username = @Username";
            using var checkCmd = new SqlCommand(checkSql, conn);
            checkCmd.Parameters.AddWithValue("@Email", email);
            checkCmd.Parameters.AddWithValue("@Username", username);
            int existing = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());
            if (existing > 0)
            {
                Debug.WriteLine("RegisterAsync: Email deja existent.");
                return false;
            }

            int? artistId = null;
            if (isArtistRegistration)
            {
                string artistSql = @"INSERT INTO Artists (ArtistName, Bio, ImageURL, CreatedAt)
                                     OUTPUT INSERTED.ArtistID
                                     VALUES (@ArtistName, @ArtistBio, NULL, GETDATE())";
                using var artistCmd = new SqlCommand(artistSql, conn);
                artistCmd.Parameters.AddWithValue("@ArtistName", fullName);
                artistCmd.Parameters.AddWithValue("@ArtistBio", "Certified musician on Xtify.");
                artistId = Convert.ToInt32(await artistCmd.ExecuteScalarAsync());
            }

            string sql = @"INSERT INTO Users (FullName, Username, Email, PasswordHash, AvatarURL, Bio, IsArtist, IsVerifiedArtist, ArtistID, CreatedAt, IsActive)
                           VALUES (@FullName, @Username, @Email, @PasswordHash, @AvatarURL, @Bio, @IsArtist, @IsVerifiedArtist, @ArtistID, GETDATE(), 1)";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@FullName", fullName);
            cmd.Parameters.AddWithValue("@Username", username);
            cmd.Parameters.AddWithValue("@Email", email);
            cmd.Parameters.AddWithValue("@PasswordHash", passwordHash);
            cmd.Parameters.AddWithValue("@AvatarURL", string.Empty);
            cmd.Parameters.AddWithValue("@Bio", isArtistRegistration ? "Certified musician on Xtify." : "Xtify listener.");
            cmd.Parameters.AddWithValue("@IsArtist", isArtistRegistration);
            cmd.Parameters.AddWithValue("@IsVerifiedArtist", isArtistRegistration);
            cmd.Parameters.AddWithValue("@ArtistID", artistId is int value ? value : DBNull.Value);
            int rows = await cmd.ExecuteNonQueryAsync();
            Debug.WriteLine($"RegisterAsync: Rânduri inserate: {rows}");
            return rows > 0;
        }
        catch (SqlException ex)
        {
            Debug.WriteLine($"RegisterAsync SQL Error: {ex.Message}");
            throw;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"RegisterAsync General Error: {ex.Message}");
            throw;
        }
    }

    public async Task UpdateProfileAsync(User user)
    {
        try
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            string sql = @"UPDATE Users
                           SET FullName = @FullName,
                               Username = @Username,
                               Email = @Email,
                               AvatarURL = @AvatarURL,
                               Bio = @Bio,
                               IsArtist = @IsArtist,
                               IsVerifiedArtist = @IsVerifiedArtist
                           WHERE UserID = @UserID";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@UserID", user.Id);
            cmd.Parameters.AddWithValue("@FullName", user.FullName);
            cmd.Parameters.AddWithValue("@Username", user.Username);
            cmd.Parameters.AddWithValue("@Email", user.Email);
            cmd.Parameters.AddWithValue("@AvatarURL", string.IsNullOrWhiteSpace(user.AvatarUrl) ? DBNull.Value : user.AvatarUrl);
            cmd.Parameters.AddWithValue("@Bio", string.IsNullOrWhiteSpace(user.Bio) ? DBNull.Value : user.Bio);
            cmd.Parameters.AddWithValue("@IsArtist", user.IsArtist);
            cmd.Parameters.AddWithValue("@IsVerifiedArtist", user.IsVerifiedArtist);
            await cmd.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"UpdateProfileAsync ERROR: {ex.Message}");
            throw;
        }
    }
}
