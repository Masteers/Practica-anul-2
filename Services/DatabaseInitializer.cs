using Acornima.Ast;
using Microsoft.Data.SqlClient;

namespace MauiApp1.Services;

public class DatabaseInitializer
{
    private readonly string _connectionString;

    public DatabaseInitializer(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task InitializeAsync()
    {
        var builder = new SqlConnectionStringBuilder(_connectionString);
        var databaseName = builder.InitialCatalog;

        builder.InitialCatalog = "master";
        await using (var masterConnection = new SqlConnection(builder.ToString()))
        {
            await masterConnection.OpenAsync();
            var existsCommand = new SqlCommand("SELECT COUNT(*) FROM sys.databases WHERE name = @DatabaseName", masterConnection);
            existsCommand.Parameters.AddWithValue("@DatabaseName", databaseName);
            var databaseExists = Convert.ToInt32(await existsCommand.ExecuteScalarAsync()) > 0;
            if (!databaseExists)
            {
                var createCommand = new SqlCommand($"CREATE DATABASE [{databaseName}]", masterConnection);
                await createCommand.ExecuteNonQueryAsync();
            }
        }

        builder.InitialCatalog = databaseName;
        await using var connection = new SqlConnection(builder.ToString());
        await connection.OpenAsync();

        if (await HasUsersTableAsync(connection))
        {
            await EnsureSchemaAsync(connection);
        }
        else
        {
            var script = await ReadSqlScriptAsync();
            var commands = script.Split(new[] { "GO\r\n", "GO\n", "\r\nGO\r\n", "\nGO\n" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var commandText in commands)
            {
                if (string.IsNullOrWhiteSpace(commandText))
                    continue;

                await using var command = new SqlCommand(commandText, connection);
                await command.ExecuteNonQueryAsync();
            }
        }

        await EnsureSchemaAsync(connection);
        await RemoveLegacySarahJohnsonDataAsync(connection);
    }

    private async Task<bool> HasUsersTableAsync(SqlConnection connection)
    {
        const string sql = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Users'";
        await using var command = new SqlCommand(sql, connection);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
    }

    private async Task EnsureSchemaAsync(SqlConnection connection)
    {
        await EnsureColumnAsync(connection, "Users", "AvatarURL", "ALTER TABLE Users ADD AvatarURL NVARCHAR(500) NULL");
        await EnsureColumnAsync(connection, "Users", "Bio", "ALTER TABLE Users ADD Bio NVARCHAR(500) NULL");
        await EnsureColumnAsync(connection, "Users", "IsArtist", "ALTER TABLE Users ADD IsArtist BIT NOT NULL CONSTRAINT DF_Users_IsArtist DEFAULT 0");
        await EnsureColumnAsync(connection, "Users", "IsVerifiedArtist", "ALTER TABLE Users ADD IsVerifiedArtist BIT NOT NULL CONSTRAINT DF_Users_IsVerifiedArtist DEFAULT 0");
        await EnsureColumnAsync(connection, "Users", "ArtistID", "ALTER TABLE Users ADD ArtistID INT NULL");

        if (!await ConstraintExistsAsync(connection, "FK_Users_Artists"))
        {
            await ExecuteNonQueryAsync(connection, """
                                                IF EXISTS (
                                                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                                                    WHERE TABLE_NAME = 'Users' AND COLUMN_NAME = 'ArtistID'
                                                )
                                                BEGIN
                                                    ALTER TABLE Users
                                                    ADD CONSTRAINT FK_Users_Artists FOREIGN KEY (ArtistID) REFERENCES Artists(ArtistID);
                                                END
                                                """);
        }

        await EnsureColumnAsync(connection, "Artists", "ImageURL", "ALTER TABLE Artists ADD ImageURL NVARCHAR(500) NULL");
        await EnsureColumnAsync(connection, "Albums", "CoverImageURL", "ALTER TABLE Albums ADD CoverImageURL NVARCHAR(500) NULL");
        await EnsureColumnAsync(connection, "Playlists", "Description", "ALTER TABLE Playlists ADD Description NVARCHAR(500) NOT NULL CONSTRAINT DF_Playlists_Description DEFAULT ''");
        await EnsureColumnAsync(connection, "Songs", "UploadedByUserID", "ALTER TABLE Songs ADD UploadedByUserID INT NULL");

        if (!await ConstraintExistsAsync(connection, "FK_Songs_Users"))
        {
            await ExecuteNonQueryAsync(connection, """
                                                IF EXISTS (
                                                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                                                    WHERE TABLE_NAME = 'Songs' AND COLUMN_NAME = 'UploadedByUserID'
                                                )
                                                BEGIN
                                                    ALTER TABLE Songs
                                                    ADD CONSTRAINT FK_Songs_Users FOREIGN KEY (UploadedByUserID) REFERENCES Users(UserID);
                                                END
                                                """);
        }

        if (!await TableExistsAsync(connection, "AlbumLikes"))
        {
            await ExecuteNonQueryAsync(connection, """
                                                CREATE TABLE AlbumLikes (
                                                    UserID INT NOT NULL,
                                                    AlbumID INT NOT NULL,
                                                    LikedAt DATETIME DEFAULT GETDATE(),
                                                    PRIMARY KEY (UserID, AlbumID),
                                                    FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
                                                    FOREIGN KEY (AlbumID) REFERENCES Albums(AlbumID) ON DELETE CASCADE
                                                )
                                                """);
        }

        if (!await TableExistsAsync(connection, "FeedPosts"))
        {
            await ExecuteNonQueryAsync(connection, """
                                                CREATE TABLE FeedPosts (
                                                    PostID INT IDENTITY(1,1) PRIMARY KEY,
                                                    UserID INT NOT NULL,
                                                    SongID INT NULL,
                                                    PostText NVARCHAR(1000) NOT NULL,
                                                    CreatedAt DATETIME DEFAULT GETDATE(),
                                                    FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
                                                    FOREIGN KEY (SongID) REFERENCES Songs(SongID) ON DELETE SET NULL
                                                )
                                                """);
        }

        if (!await IndexExistsAsync(connection, "IX_AlbumLikes_AlbumID"))
        {
            await ExecuteNonQueryAsync(connection, "CREATE INDEX IX_AlbumLikes_AlbumID ON AlbumLikes(AlbumID)");
        }

        if (!await IndexExistsAsync(connection, "IX_FeedPosts_UserID"))
        {
            await ExecuteNonQueryAsync(connection, "CREATE INDEX IX_FeedPosts_UserID ON FeedPosts(UserID)");
        }

        if (!await IndexExistsAsync(connection, "IX_FeedPosts_CreatedAt"))
        {
            await ExecuteNonQueryAsync(connection, "CREATE INDEX IX_FeedPosts_CreatedAt ON FeedPosts(CreatedAt DESC)");
        }

        if (!await ViewExistsAsync(connection, "vw_SocialFeed"))
        {
            await CreateOrReplaceSocialFeedViewAsync(connection);
        }
        else
        {
            await ExecuteNonQueryAsync(connection, "DROP VIEW vw_SocialFeed");
            await CreateOrReplaceSocialFeedViewAsync(connection);
        }

        await BackfillArtistLinksAsync(connection);
        await BackfillFeedPostsAsync(connection);
    }

    private async Task BackfillArtistLinksAsync(SqlConnection connection)
    {
        const string sql = """
                           UPDATE u
                           SET ArtistID = a.ArtistID
                           FROM Users u
                           INNER JOIN Artists a ON a.ArtistName = u.FullName
                           WHERE u.IsArtist = 1
                             AND u.ArtistID IS NULL
                           """;
        await ExecuteNonQueryAsync(connection, sql);
    }

    private async Task RemoveLegacySarahJohnsonDataAsync(SqlConnection connection)
    {
        var commands = new[]
        {
            "DELETE FROM UserFollows WHERE FollowerID IN (SELECT UserID FROM Users WHERE Username = 'sarahjmusic') OR FollowedID IN (SELECT UserID FROM Users WHERE Username = 'sarahjmusic')",
            "DELETE FROM FollowsArtist WHERE UserID IN (SELECT UserID FROM Users WHERE Username = 'sarahjmusic') OR ArtistID IN (SELECT ArtistID FROM Artists WHERE ArtistName = 'Sarah Johnson')",
            "DELETE FROM AlbumLikes WHERE UserID IN (SELECT UserID FROM Users WHERE Username = 'sarahjmusic') OR AlbumID IN (SELECT AlbumID FROM Albums WHERE ArtistID IN (SELECT ArtistID FROM Artists WHERE ArtistName = 'Sarah Johnson'))",
            "DELETE FROM FeedPosts WHERE UserID IN (SELECT UserID FROM Users WHERE Username = 'sarahjmusic') OR SongID IN (SELECT SongID FROM Songs WHERE ArtistID IN (SELECT ArtistID FROM Artists WHERE ArtistName = 'Sarah Johnson'))",
            "DELETE FROM SongLikes WHERE UserID IN (SELECT UserID FROM Users WHERE Username = 'sarahjmusic') OR SongID IN (SELECT SongID FROM Songs WHERE ArtistID IN (SELECT ArtistID FROM Artists WHERE ArtistName = 'Sarah Johnson'))",
            "DELETE FROM Comments WHERE UserID IN (SELECT UserID FROM Users WHERE Username = 'sarahjmusic') OR SongID IN (SELECT SongID FROM Songs WHERE ArtistID IN (SELECT ArtistID FROM Artists WHERE ArtistName = 'Sarah Johnson'))",
            "DELETE FROM ListeningHistory WHERE UserID IN (SELECT UserID FROM Users WHERE Username = 'sarahjmusic') OR SongID IN (SELECT SongID FROM Songs WHERE ArtistID IN (SELECT ArtistID FROM Artists WHERE ArtistName = 'Sarah Johnson'))",
            "DELETE FROM PlaylistSongs WHERE SongID IN (SELECT SongID FROM Songs WHERE ArtistID IN (SELECT ArtistID FROM Artists WHERE ArtistName = 'Sarah Johnson'))",
            "DELETE FROM Songs WHERE ArtistID IN (SELECT ArtistID FROM Artists WHERE ArtistName = 'Sarah Johnson')",
            "DELETE FROM Albums WHERE ArtistID IN (SELECT ArtistID FROM Artists WHERE ArtistName = 'Sarah Johnson')",
            "DELETE FROM Users WHERE Username = 'sarahjmusic' OR Email = 'sarah@example.com'",
            "DELETE FROM Artists WHERE ArtistName = 'Sarah Johnson'"
        };

        foreach (var sql in commands)
            await ExecuteNonQueryAsync(connection, sql);
    }

    private static async Task BackfillFeedPostsAsync(SqlConnection connection)
    {
        const string sql = """
                           INSERT INTO FeedPosts (UserID, SongID, PostText, CreatedAt)
                           SELECT c.UserID, c.SongID, c.CommentText, c.CreatedAt
                           FROM Comments c
                           WHERE NOT EXISTS (
                               SELECT 1
                               FROM FeedPosts fp
                               WHERE fp.UserID = c.UserID
                                 AND ISNULL(fp.SongID, -1) = ISNULL(c.SongID, -1)
                                 AND fp.PostText = c.CommentText
                                 AND fp.CreatedAt = c.CreatedAt
                           )
                           """;
        await ExecuteNonQueryAsync(connection, sql);
    }

    private static async Task CreateOrReplaceSocialFeedViewAsync(SqlConnection connection)
    {
        const string sql = """
                           CREATE VIEW vw_SocialFeed AS
                           SELECT
                               fp.PostID,
                               u.UserID,
                               u.Username AS UserName,
                               u.FullName,
                               u.AvatarURL,
                               fp.SongID,
                               COALESCE(s.SongTitle, 'Status update') AS SongTitle,
                               COALESCE(a.ArtistName, 'Xtify Feed') AS ArtistName,
                               fp.PostText,
                               fp.CreatedAt,
                               COALESCE(s.PlayCount, 0) AS ViewCount,
                               CASE
                                   WHEN fp.SongID IS NULL THEN 0
                                   ELSE (SELECT COUNT(*) FROM SongLikes WHERE SongID = fp.SongID)
                               END AS LikeCount,
                               CASE
                                   WHEN fp.SongID IS NULL THEN 0
                                   ELSE (SELECT COUNT(*) FROM Comments WHERE SongID = fp.SongID)
                               END AS CommentCount
                           FROM FeedPosts fp
                           INNER JOIN Users u ON fp.UserID = u.UserID
                           LEFT JOIN Songs s ON fp.SongID = s.SongID
                           LEFT JOIN Artists a ON s.ArtistID = a.ArtistID
                           """;
        await ExecuteNonQueryAsync(connection, sql);
    }

    private async Task<string> ReadSqlScriptAsync()
    {
        await using var stream = await FileSystem.OpenAppPackageFileAsync("XtifyDB.sql");
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    } //i dunno
    private static async Task EnsureColumnAsync(SqlConnection connection, string tableName, string columnName, string alterSql)
    {
        const string sql = """
                           SELECT COUNT(*)
                           FROM INFORMATION_SCHEMA.COLUMNS
                           WHERE TABLE_NAME = @TableName AND COLUMN_NAME = @ColumnName
                           """;
        await using var checkCommand = new SqlCommand(sql, connection);
        checkCommand.Parameters.AddWithValue("@TableName", tableName);
        checkCommand.Parameters.AddWithValue("@ColumnName", columnName);
        var count = Convert.ToInt32(await checkCommand.ExecuteScalarAsync());
        if (count > 0)
            return;

        await using var alterCommand = new SqlCommand(alterSql, connection);
        await alterCommand.ExecuteNonQueryAsync();
    }

    private static async Task<bool> TableExistsAsync(SqlConnection connection, string tableName)
    {
        const string sql = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = @TableName";
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@TableName", tableName);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
    }

    private static async Task<bool> ConstraintExistsAsync(SqlConnection connection, string constraintName)
    {
        const string sql = "SELECT COUNT(*) FROM sys.objects WHERE type = 'F' AND name = @ConstraintName";
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@ConstraintName", constraintName);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
    }

    private static async Task<bool> IndexExistsAsync(SqlConnection connection, string indexName)
    {
        const string sql = "SELECT COUNT(*) FROM sys.indexes WHERE name = @IndexName";
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@IndexName", indexName);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
    }

    private static async Task<bool> ViewExistsAsync(SqlConnection connection, string viewName)
    {
        const string sql = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.VIEWS WHERE TABLE_NAME = @ViewName";
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@ViewName", viewName);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
    }
    private static async Task ExecuteNonQueryAsync(SqlConnection connection, string sql)
    {
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
