using System.Data.SqlClient;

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
        var sql = await ReadSqlScript();
        using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        using var cmd = new SqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<string> ReadSqlScript()
    {
        using var stream = await FileSystem.OpenAppPackageFileAsync("XtifyDB.sql");
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }
}