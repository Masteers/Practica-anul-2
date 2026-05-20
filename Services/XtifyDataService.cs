using Microsoft.Data.SqlClient;
using MauiApp1.Models;

namespace MauiApp1.Services;

public class XtifyDataService
{
    private readonly string _connectionString;

    public XtifyDataService(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<LocalSong>> GetSongsAsync(int? currentUserId)
    {
        var songs = new List<LocalSong>();
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           SELECT
                               s.SongID,
                               s.SongTitle,
                               s.ArtistID,
                               s.AlbumID,
                               a.ArtistName,
                               COALESCE(al.AlbumTitle, 'Single') AS AlbumTitle,
                               s.FilePath,
                               COALESCE(s.CoverArtURL, COALESCE(al.CoverImageURL, '')) AS CoverArtURL,
                               s.Duration,
                               s.PlayCount,
                               s.UploadedAt,
                               CASE
                                   WHEN @CurrentUserID IS NULL THEN CAST(0 AS bit)
                                   WHEN EXISTS (
                                       SELECT 1
                                       FROM SongLikes sl
                                       WHERE sl.UserID = @CurrentUserID AND sl.SongID = s.SongID
                                   ) THEN CAST(1 AS bit)
                                   ELSE CAST(0 AS bit)
                               END AS IsLiked
                           FROM Songs s
                           INNER JOIN Artists a ON a.ArtistID = s.ArtistID
                           LEFT JOIN Albums al ON al.AlbumID = s.AlbumID
                           ORDER BY s.UploadedAt DESC, s.SongTitle
                           """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@CurrentUserID", currentUserId is > 0 ? currentUserId : DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            songs.Add(new LocalSong
            {
                DatabaseId = reader.GetInt32(0),
                Id = reader.GetInt32(0).ToString(),
                Title = reader.GetString(1),
                ArtistId = reader.GetInt32(2),
                AlbumId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                Artist = reader.GetString(4),
                AlbumTitle = reader.GetString(5),
                FilePath = reader.GetString(6),
                CoverImagePath = reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                DurationSeconds = reader.GetInt32(8),
                PlayCount = reader.GetInt32(9),
                AddedAt = reader.GetDateTime(10),
                IsLiked = reader.GetBoolean(11)
            });
        }

        return songs;
    }

    public async Task<int> AddSongAsync(LocalSong song, int? userId)
    {
        await using var connection = await OpenConnectionAsync();
        var artistId = await EnsureArtistAsync(connection, song.Artist, userId);
        var albumId = await EnsureAlbumAsync(connection, artistId, song.AlbumTitle, song.CoverImagePath);

        const string sql = """
                           INSERT INTO Songs (SongTitle, ArtistID, AlbumID, Duration, FilePath, CoverArtURL, PlayCount, UploadedByUserID, UploadedAt)
                           OUTPUT INSERTED.SongID
                           VALUES (@SongTitle, @ArtistID, @AlbumID, @Duration, @FilePath, @CoverArtURL, @PlayCount, @UploadedByUserID, GETDATE())
                           """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@SongTitle", song.Title);
        command.Parameters.AddWithValue("@ArtistID", artistId);
        command.Parameters.AddWithValue("@AlbumID", albumId is int value ? value : DBNull.Value);
        command.Parameters.AddWithValue("@Duration", Convert.ToInt32(Math.Round(Math.Max(0, song.DurationSeconds))));
        command.Parameters.AddWithValue("@FilePath", song.FilePath);
        command.Parameters.AddWithValue("@CoverArtURL", string.IsNullOrWhiteSpace(song.CoverImagePath) ? DBNull.Value : song.CoverImagePath);
        command.Parameters.AddWithValue("@PlayCount", song.PlayCount);
        command.Parameters.AddWithValue("@UploadedByUserID", userId is > 0 ? userId : DBNull.Value);

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task UpdateSongAsync(LocalSong song)
    {
        await using var connection = await OpenConnectionAsync();
        var artistId = await EnsureArtistAsync(connection, song.Artist, null);
        var albumId = await EnsureAlbumAsync(connection, artistId, song.AlbumTitle, song.CoverImagePath);

        const string sql = """
                           UPDATE Songs
                           SET SongTitle = @SongTitle,
                               ArtistID = @ArtistID,
                               AlbumID = @AlbumID,
                               Duration = @Duration,
                               FilePath = @FilePath,
                               CoverArtURL = @CoverArtURL,
                               PlayCount = @PlayCount
                           WHERE SongID = @SongID
                           """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@SongID", song.DatabaseId);
        command.Parameters.AddWithValue("@SongTitle", song.Title);
        command.Parameters.AddWithValue("@ArtistID", artistId);
        command.Parameters.AddWithValue("@AlbumID", albumId is int value ? value : DBNull.Value);
        command.Parameters.AddWithValue("@Duration", Convert.ToInt32(Math.Round(Math.Max(0, song.DurationSeconds))));
        command.Parameters.AddWithValue("@FilePath", song.FilePath);
        command.Parameters.AddWithValue("@CoverArtURL", string.IsNullOrWhiteSpace(song.CoverImagePath) ? DBNull.Value : song.CoverImagePath);
        command.Parameters.AddWithValue("@PlayCount", song.PlayCount);
        await command.ExecuteNonQueryAsync();
    }

    public async Task DeleteSongAsync(int songId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            var commands = new[]
            {
                "UPDATE FeedPosts SET SongID = NULL WHERE SongID = @SongID",
                "DELETE FROM SongLikes WHERE SongID = @SongID",
                "DELETE FROM Comments WHERE SongID = @SongID",
                "DELETE FROM ListeningHistory WHERE SongID = @SongID",
                "DELETE FROM PlaylistSongs WHERE SongID = @SongID",
                "DELETE FROM Songs WHERE SongID = @SongID"
            };

            foreach (var sql in commands)
            {
                await using var command = new SqlCommand(sql, connection, (SqlTransaction)transaction);
                command.Parameters.AddWithValue("@SongID", songId);
                await command.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task IncrementPlayCountAsync(int songId, int? userId)
    {
        await using var connection = await OpenConnectionAsync();

        const string updateSql = "UPDATE Songs SET PlayCount = PlayCount + 1 WHERE SongID = @SongID";
        await using (var updateCommand = new SqlCommand(updateSql, connection))
        {
            updateCommand.Parameters.AddWithValue("@SongID", songId);
            await updateCommand.ExecuteNonQueryAsync();
        }

        if (userId is not > 0)
            return;

        const string historySql = """
                                  INSERT INTO ListeningHistory (UserID, SongID, ListenedAt)
                                  VALUES (@UserID, @SongID, GETDATE())
                                  """;
        await using var historyCommand = new SqlCommand(historySql, connection);
        historyCommand.Parameters.AddWithValue("@UserID", userId.Value);
        historyCommand.Parameters.AddWithValue("@SongID", songId);
        await historyCommand.ExecuteNonQueryAsync();
    }

    public async Task ToggleSongLikeAsync(int songId, int userId)
    {
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           IF EXISTS (SELECT 1 FROM SongLikes WHERE UserID = @UserID AND SongID = @SongID)
                               DELETE FROM SongLikes WHERE UserID = @UserID AND SongID = @SongID;
                           ELSE
                               INSERT INTO SongLikes (UserID, SongID, LikedAt) VALUES (@UserID, @SongID, GETDATE());
                           """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@UserID", userId);
        command.Parameters.AddWithValue("@SongID", songId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<FeedPost>> GetFeedPostsAsync()
    {
        var posts = new List<FeedPost>();
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           SELECT
                               fp.PostID,
                               fp.SongID,
                               fp.UserID,
                               u.Username,
                               u.FullName,
                               COALESCE(u.AvatarURL, ''),
                               u.IsVerifiedArtist,
                               fp.PostText,
                               COALESCE(s.SongTitle, 'Status update'),
                               COALESCE(a.ArtistName, 'Xtify Feed'),
                               COALESCE(s.CoverArtURL, ''),
                               COALESCE(s.Duration, 0),
                               CASE
                                   WHEN fp.SongID IS NULL THEN 0
                                   ELSE (SELECT COUNT(*) FROM SongLikes sl WHERE sl.SongID = s.SongID)
                               END AS LikeCount,
                               CASE
                                   WHEN fp.SongID IS NULL THEN 0
                                   ELSE (SELECT COUNT(*) FROM Comments c2 WHERE c2.SongID = s.SongID)
                               END AS CommentCount,
                               COALESCE(s.PlayCount, 0),
                               fp.CreatedAt
                           FROM FeedPosts fp
                           INNER JOIN Users u ON u.UserID = fp.UserID
                           LEFT JOIN Songs s ON s.SongID = fp.SongID
                           LEFT JOIN Artists a ON a.ArtistID = s.ArtistID
                           ORDER BY fp.CreatedAt DESC
                           """;
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var username = reader.GetString(3);
            posts.Add(new FeedPost
            {
                DatabaseId = reader.GetInt32(0),
                SongId = reader.IsDBNull(1) ? 0 : reader.GetInt32(1),
                UserId = reader.GetInt32(2),
                Id = reader.GetInt32(0).ToString(),
                UserName = $"@{username}",
                DisplayName = reader.GetString(4),
                AvatarPath = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                IsVerifiedArtist = reader.GetBoolean(6),
                Caption = reader.GetString(7),
                SongTitle = reader.GetString(8),
                ArtistName = reader.GetString(9),
                CoverImagePath = reader.IsDBNull(10) ? string.Empty : reader.GetString(10),
                DurationSeconds = reader.GetInt32(11),
                LikeCount = reader.GetInt32(12),
                CommentCount = reader.GetInt32(13),
                ViewCount = reader.GetInt32(14),
                CreatedAt = reader.GetDateTime(15),
                AccentHex = PickAccent(username)
            });
        }

        return posts;
    }

    public async Task AddPostAsync(int userId, int? songId, string caption)
    {
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           INSERT INTO FeedPosts (UserID, SongID, PostText, CreatedAt)
                           VALUES (@UserID, @SongID, @PostText, GETDATE())
                           """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@UserID", userId);
        command.Parameters.AddWithValue("@SongID", songId is > 0 ? songId : DBNull.Value);
        command.Parameters.AddWithValue("@PostText", caption);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<ArtistProfile>> GetArtistsAsync(int? currentUserId)
    {
        var artists = new List<ArtistProfile>();
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           SELECT
                               a.ArtistID,
                               a.ArtistName,
                               COALESCE(u.Username, REPLACE(LOWER(a.ArtistName), ' ', '')) AS UserName,
                               COALESCE(g.GenreName, 'Independent') AS GenreName,
                               COALESCE(a.Bio, ''),
                               COALESCE(a.ImageURL, COALESCE(u.AvatarURL, '')),
                               COALESCE(u.IsVerifiedArtist, CAST(0 AS bit)) AS IsVerifiedArtist,
                               (SELECT COUNT(*) FROM ListeningHistory lh
                                INNER JOIN Songs s2 ON s2.SongID = lh.SongID
                                WHERE s2.ArtistID = a.ArtistID
                                  AND lh.ListenedAt >= DATEADD(day, -30, GETDATE())) AS MonthlyListeners,
                               (SELECT COUNT(*) FROM FollowsArtist fa WHERE fa.ArtistID = a.ArtistID) AS Followers,
                               CASE
                                   WHEN @CurrentUserID IS NULL THEN CAST(0 AS bit)
                                   WHEN EXISTS (
                                       SELECT 1 FROM FollowsArtist fa
                                       WHERE fa.UserID = @CurrentUserID AND fa.ArtistID = a.ArtistID
                                   ) THEN CAST(1 AS bit)
                                   ELSE CAST(0 AS bit)
                               END AS IsFollowed
                           FROM Artists a
                           LEFT JOIN Songs s ON s.ArtistID = a.ArtistID
                           LEFT JOIN Genres g ON g.GenreID = s.GenreID
                           LEFT JOIN Users u ON u.ArtistID = a.ArtistID
                           GROUP BY a.ArtistID, a.ArtistName, u.Username, g.GenreName, a.Bio, a.ImageURL, u.AvatarURL, u.IsVerifiedArtist
                           ORDER BY Followers DESC, a.ArtistName
                           """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@CurrentUserID", currentUserId is > 0 ? currentUserId : DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var userName = reader.GetString(2);
            artists.Add(new ArtistProfile
            {
                DatabaseId = reader.GetInt32(0),
                Id = reader.GetInt32(0).ToString(),
                DisplayName = reader.GetString(1),
                UserName = userName.StartsWith("@", StringComparison.Ordinal) ? userName : $"@{userName}",
                Genre = reader.GetString(3),
                Bio = reader.GetString(4),
                AvatarPath = reader.GetString(5),
                IsVerifiedArtist = reader.GetBoolean(6),
                MonthlyListeners = reader.GetInt32(7),
                Followers = reader.GetInt32(8),
                IsFollowed = reader.GetBoolean(9),
                AccentHex = PickAccent(reader.GetString(1))
            });
        }

        return artists;
    }

    public async Task ToggleFollowArtistAsync(int userId, int artistId)
    {
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           IF EXISTS (SELECT 1 FROM FollowsArtist WHERE UserID = @UserID AND ArtistID = @ArtistID)
                               DELETE FROM FollowsArtist WHERE UserID = @UserID AND ArtistID = @ArtistID;
                           ELSE
                               INSERT INTO FollowsArtist (UserID, ArtistID, FollowedAt) VALUES (@UserID, @ArtistID, GETDATE());
                           """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@UserID", userId);
        command.Parameters.AddWithValue("@ArtistID", artistId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<PlaylistSummary>> GetPlaylistsAsync(int? currentUserId)
    {
        var playlists = new List<PlaylistSummary>();
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           SELECT
                               p.PlaylistID,
                               p.PlaylistName,
                               u.FullName,
                               COALESCE(p.Description, ''),
                               COUNT(ps.SongID) AS TrackCount,
                               p.UserID,
                               p.CreatedAt
                           FROM Playlists p
                           INNER JOIN Users u ON u.UserID = p.UserID
                           LEFT JOIN PlaylistSongs ps ON ps.PlaylistID = p.PlaylistID
                           GROUP BY p.PlaylistID, p.PlaylistName, u.FullName, p.Description, p.UserID, p.CreatedAt
                           ORDER BY p.CreatedAt DESC, p.PlaylistName
                           """;
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var ownerId = reader.GetInt32(5);
            playlists.Add(new PlaylistSummary
            {
                DatabaseId = reader.GetInt32(0),
                Id = reader.GetInt32(0).ToString(),
                Name = reader.GetString(1),
                OwnerName = reader.GetString(2),
                Description = reader.GetString(3),
                TrackCount = reader.GetInt32(4),
                AccentHex = PickAccent(reader.GetString(1)),
                IsEditable = currentUserId is > 0 && ownerId == currentUserId
            });
        }

        return playlists;
    }

    public async Task<int> CreatePlaylistAsync(int userId, string name, string description, int? firstSongId)
    {
        await using var connection = await OpenConnectionAsync();
        const string insertSql = """
                                 INSERT INTO Playlists (PlaylistName, UserID, Description, IsPublic, CreatedAt)
                                 OUTPUT INSERTED.PlaylistID
                                 VALUES (@PlaylistName, @UserID, @Description, 1, GETDATE())
                                 """;
        await using var command = new SqlCommand(insertSql, connection);
        command.Parameters.AddWithValue("@PlaylistName", name);
        command.Parameters.AddWithValue("@UserID", userId);
        command.Parameters.AddWithValue("@Description", description);
        var playlistId = Convert.ToInt32(await command.ExecuteScalarAsync());

        if (firstSongId is > 0)
            await AddSongToPlaylistAsync(connection, playlistId, firstSongId.Value);

        return playlistId;
    }

    public async Task DeletePlaylistAsync(int playlistId, int userId)
    {
        await using var connection = await OpenConnectionAsync();
        const string sql = "DELETE FROM Playlists WHERE PlaylistID = @PlaylistID AND UserID = @UserID";
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@PlaylistID", playlistId);
        command.Parameters.AddWithValue("@UserID", userId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<AlbumSummary>> GetAlbumsAsync(int? currentUserId)
    {
        var albums = new List<AlbumSummary>();
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           SELECT
                               al.AlbumID,
                               al.AlbumTitle,
                               ar.ArtistName,
                               COALESCE(al.CoverImageURL, MAX(COALESCE(s.CoverArtURL, ''))) AS CoverImageURL,
                               COALESCE(al.ReleaseYear, YEAR(al.CreatedAt)) AS ReleaseYear,
                               COUNT(s.SongID) AS TrackCount,
                               (SELECT COUNT(*) FROM AlbumLikes ak WHERE ak.AlbumID = al.AlbumID) AS LikeCount,
                               CASE
                                   WHEN @CurrentUserID IS NULL THEN CAST(0 AS bit)
                                   WHEN EXISTS (
                                       SELECT 1 FROM AlbumLikes ak
                                       WHERE ak.UserID = @CurrentUserID AND ak.AlbumID = al.AlbumID
                                   ) THEN CAST(1 AS bit)
                                   ELSE CAST(0 AS bit)
                               END AS IsLiked
                           FROM Albums al
                           INNER JOIN Artists ar ON ar.ArtistID = al.ArtistID
                           LEFT JOIN Songs s ON s.AlbumID = al.AlbumID
                           GROUP BY al.AlbumID, al.AlbumTitle, ar.ArtistName, al.CoverImageURL, al.ReleaseYear, al.CreatedAt
                           ORDER BY al.CreatedAt DESC, al.AlbumTitle
                           """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@CurrentUserID", currentUserId is > 0 ? currentUserId : DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            albums.Add(new AlbumSummary
            {
                DatabaseId = reader.GetInt32(0),
                Id = reader.GetInt32(0).ToString(),
                Title = reader.GetString(1),
                ArtistName = reader.GetString(2),
                CoverImagePath = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                ReleaseYear = reader.GetInt32(4),
                TrackCount = reader.GetInt32(5),
                LikeCount = reader.GetInt32(6),
                IsLiked = reader.GetBoolean(7),
                AccentHex = PickAccent(reader.GetString(1))
            });
        }

        return albums;
    }

    public async Task ToggleAlbumLikeAsync(int albumId, int userId)
    {
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           IF EXISTS (SELECT 1 FROM AlbumLikes WHERE UserID = @UserID AND AlbumID = @AlbumID)
                               DELETE FROM AlbumLikes WHERE UserID = @UserID AND AlbumID = @AlbumID;
                           ELSE
                               INSERT INTO AlbumLikes (UserID, AlbumID, LikedAt) VALUES (@UserID, @AlbumID, GETDATE());
                           """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@UserID", userId);
        command.Parameters.AddWithValue("@AlbumID", albumId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task UpdateUserProfileAsync(User user)
    {
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           UPDATE Users
                           SET FullName = @FullName,
                               Username = @Username,
                               Email = @Email,
                               AvatarURL = @AvatarURL,
                               Bio = @Bio,
                               IsArtist = @IsArtist,
                               IsVerifiedArtist = @IsVerifiedArtist
                           WHERE UserID = @UserID
                           """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@UserID", user.Id);
        command.Parameters.AddWithValue("@FullName", user.FullName);
        command.Parameters.AddWithValue("@Username", user.Username);
        command.Parameters.AddWithValue("@Email", user.Email);
        command.Parameters.AddWithValue("@AvatarURL", string.IsNullOrWhiteSpace(user.AvatarUrl) ? DBNull.Value : user.AvatarUrl);
        command.Parameters.AddWithValue("@Bio", string.IsNullOrWhiteSpace(user.Bio) ? DBNull.Value : user.Bio);
        command.Parameters.AddWithValue("@IsArtist", user.IsArtist);
        command.Parameters.AddWithValue("@IsVerifiedArtist", user.IsVerifiedArtist);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<User>> GetUsersAsync()
    {
        var users = new List<User>();
        await using var connection = await OpenConnectionAsync();
        const string sql = """
                           SELECT UserID, FullName, Username, Email, PasswordHash, AvatarURL, Bio, CreatedAt, IsActive, IsArtist, IsVerifiedArtist
                           FROM Users
                           ORDER BY CreatedAt DESC, UserID DESC
                           """;
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            users.Add(new User
            {
                Id = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Username = reader.GetString(2),
                Email = reader.GetString(3),
                PasswordHash = reader.GetString(4),
                AvatarUrl = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                Bio = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                CreatedAt = reader.GetDateTime(7),
                IsActive = reader.GetBoolean(8),
                IsArtist = reader.GetBoolean(9),
                IsVerifiedArtist = reader.GetBoolean(10)
            });
        }

        return users;
    }

    public async Task<Dictionary<string, int>> GetDatabaseStatsAsync()
    {
        var stats = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        await using var connection = await OpenConnectionAsync();
        foreach (var table in new[] { "Users", "Artists", "Albums", "Songs", "Playlists", "SongLikes", "Comments", "FeedPosts", "FollowsArtist", "AlbumLikes" })
        {
            await using var command = new SqlCommand($"SELECT COUNT(*) FROM {table}", connection);
            stats[table] = Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        return stats;
    }

    private async Task<SqlConnection> OpenConnectionAsync()
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }

    private static async Task<int> EnsureArtistAsync(SqlConnection connection, string artistName, int? userId)
    {
        const string selectSql = "SELECT TOP 1 ArtistID FROM Artists WHERE ArtistName = @ArtistName";
        await using (var selectCommand = new SqlCommand(selectSql, connection))
        {
            selectCommand.Parameters.AddWithValue("@ArtistName", artistName);
            var existing = await selectCommand.ExecuteScalarAsync();
            if (existing != null && existing != DBNull.Value)
                return Convert.ToInt32(existing);
        }

        const string insertSql = """
                                 INSERT INTO Artists (ArtistName, Bio, ImageURL, CreatedAt)
                                 OUTPUT INSERTED.ArtistID
                                 VALUES (@ArtistName, @Bio, NULL, GETDATE())
                                 """;
        await using var insertCommand = new SqlCommand(insertSql, connection);
        insertCommand.Parameters.AddWithValue("@ArtistName", artistName);
        insertCommand.Parameters.AddWithValue("@Bio", $"Uploaded on Xtify by {artistName}.");
        return Convert.ToInt32(await insertCommand.ExecuteScalarAsync());
    }

    private static async Task<int?> EnsureAlbumAsync(SqlConnection connection, int artistId, string albumTitle, string coverPath)
    {
        if (string.IsNullOrWhiteSpace(albumTitle))
            return null;

        const string selectSql = "SELECT TOP 1 AlbumID FROM Albums WHERE ArtistID = @ArtistID AND AlbumTitle = @AlbumTitle";
        await using (var selectCommand = new SqlCommand(selectSql, connection))
        {
            selectCommand.Parameters.AddWithValue("@ArtistID", artistId);
            selectCommand.Parameters.AddWithValue("@AlbumTitle", albumTitle);
            var existing = await selectCommand.ExecuteScalarAsync();
            if (existing != null && existing != DBNull.Value)
                return Convert.ToInt32(existing);
        }

        const string insertSql = """
                                 INSERT INTO Albums (AlbumTitle, ArtistID, CoverImageURL, ReleaseYear, CreatedAt)
                                 OUTPUT INSERTED.AlbumID
                                 VALUES (@AlbumTitle, @ArtistID, @CoverImageURL, @ReleaseYear, GETDATE())
                                 """;
        await using var insertCommand = new SqlCommand(insertSql, connection);
        insertCommand.Parameters.AddWithValue("@AlbumTitle", albumTitle);
        insertCommand.Parameters.AddWithValue("@ArtistID", artistId);
        insertCommand.Parameters.AddWithValue("@CoverImageURL", string.IsNullOrWhiteSpace(coverPath) ? DBNull.Value : coverPath);
        insertCommand.Parameters.AddWithValue("@ReleaseYear", DateTime.Now.Year);
        return Convert.ToInt32(await insertCommand.ExecuteScalarAsync());
    }

    private static async Task AddSongToPlaylistAsync(SqlConnection connection, int playlistId, int songId)
    {
        const string orderSql = "SELECT ISNULL(MAX(OrderIndex), 0) + 1 FROM PlaylistSongs WHERE PlaylistID = @PlaylistID";
        int nextIndex;
        await using (var orderCommand = new SqlCommand(orderSql, connection))
        {
            orderCommand.Parameters.AddWithValue("@PlaylistID", playlistId);
            nextIndex = Convert.ToInt32(await orderCommand.ExecuteScalarAsync());
        }

        const string insertSql = """
                                 IF NOT EXISTS (SELECT 1 FROM PlaylistSongs WHERE PlaylistID = @PlaylistID AND SongID = @SongID)
                                     INSERT INTO PlaylistSongs (PlaylistID, SongID, OrderIndex, AddedAt)
                                     VALUES (@PlaylistID, @SongID, @OrderIndex, GETDATE())
                                 """;
        await using var insertCommand = new SqlCommand(insertSql, connection);
        insertCommand.Parameters.AddWithValue("@PlaylistID", playlistId);
        insertCommand.Parameters.AddWithValue("@SongID", songId);
        insertCommand.Parameters.AddWithValue("@OrderIndex", nextIndex);
        await insertCommand.ExecuteNonQueryAsync();
    }

    private static string PickAccent(string seed)
    {
        var colors = new[]
        {
            "#2563EB",
            "#06B6D4",
            "#0F766E",
            "#DB2777",
            "#7C3AED",
            "#EA580C"
        };

        if (string.IsNullOrWhiteSpace(seed))
            return colors[0];

        var index = Math.Abs(seed.GetHashCode()) % colors.Length;
        return colors[index];
    }
}
