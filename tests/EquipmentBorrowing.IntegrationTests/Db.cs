using Npgsql;

namespace EquipmentBorrowing.IntegrationTests;

/// <summary>Direct PostgreSQL access. Every call opens a brand-new connection.</summary>
public static class Db
{
    public static async Task<NpgsqlConnection> OpenFreshAsync()
    {
        var connection = new NpgsqlConnection(TestEnvironment.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    private static string FindResetScript()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var path = Path.Combine(dir.FullName, "scripts", "reset-test-data.sql");
            if (File.Exists(path)) return path;
            dir = dir.Parent;
        }
        throw new FileNotFoundException("scripts/reset-test-data.sql was not found above the test output folder.");
    }

    /// <summary>Wipes the test database and loads S1-S4 / E1-E7 relative to D.</summary>
    public static async Task ResetAsync()
    {
        await using var connection = await OpenFreshAsync();
        await using var command = new NpgsqlCommand(File.ReadAllText(FindResetScript()), connection);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task ClearAllAsync()
    {
        await using var connection = await OpenFreshAsync();
        await using var command = new NpgsqlCommand(
            "TRUNCATE TABLE \"Borrowings\", \"Equipment\", \"Students\" RESTART IDENTITY", connection);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<long> CountAsync(string table)
    {
        await using var connection = await OpenFreshAsync();
        await using var command = new NpgsqlCommand($"SELECT COUNT(*) FROM \"{table}\"", connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>Whole database state as text, for "no changes" comparisons.</summary>
    public static async Task<string> SnapshotAsync()
    {
        const string sql = """
            SELECT (SELECT COALESCE(jsonb_agg(to_jsonb(s) ORDER BY s."Id"), '[]'::jsonb) FROM "Students" s)::text
                || (SELECT COALESCE(jsonb_agg(to_jsonb(e) ORDER BY e."Id"), '[]'::jsonb) FROM "Equipment" e)::text
                || (SELECT COALESCE(jsonb_agg(to_jsonb(b) ORDER BY b."Id"), '[]'::jsonb) FROM "Borrowings" b)::text
            """;
        await using var connection = await OpenFreshAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (string)(await command.ExecuteScalarAsync())!;
    }
}
