using Npgsql;

namespace EquipmentBorrowing.IntegrationTests;

public sealed record BorrowingRow(
    int Id, int StudentId, int EquipmentId,
    DateOnly DateBorrowed, DateOnly ExpectedReturnDate, DateOnly? ReturnedAt, string Status);

/// <summary>Read-only PostgreSQL queries on a brand-new connection (independent of the API).</summary>
public static class DbRead
{
    public static async Task<List<BorrowingRow>> BorrowingsAsync()
    {
        const string sql = "SELECT \"Id\", \"StudentId\", \"EquipmentId\", \"DateBorrowed\", \"ExpectedReturnDate\", \"ReturnedAt\", \"Status\" FROM \"Borrowings\" ORDER BY \"Id\"";
        await using var connection = await Db.OpenFreshAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<BorrowingRow>();
        while (await reader.ReadAsync())
        {
            rows.Add(new BorrowingRow(
                reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2),
                reader.GetFieldValue<DateOnly>(3), reader.GetFieldValue<DateOnly>(4),
                reader.IsDBNull(5) ? null : reader.GetFieldValue<DateOnly>(5),
                reader.GetString(6)));
        }
        return rows;
    }

    public static async Task<bool> IsAvailableAsync(int equipmentId)
    {
        await using var connection = await Db.OpenFreshAsync();
        await using var command = new NpgsqlCommand("SELECT \"IsAvailable\" FROM \"Equipment\" WHERE \"Id\" = @id", connection);
        command.Parameters.AddWithValue("id", equipmentId);
        return (bool)(await command.ExecuteScalarAsync())!;
    }

    public static async Task<long> UnavailableCountAsync()
    {
        await using var connection = await Db.OpenFreshAsync();
        await using var command = new NpgsqlCommand("SELECT COUNT(*) FROM \"Equipment\" WHERE NOT \"IsAvailable\"", connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
