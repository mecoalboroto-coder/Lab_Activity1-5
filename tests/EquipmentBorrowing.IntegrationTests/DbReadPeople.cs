using Npgsql;

namespace EquipmentBorrowing.IntegrationTests;

public sealed record StudentRow(int Id, string StudentNumber, string Name, string? Contact, bool IsAllowedToBorrow);

public sealed record EquipmentRow(int Id, string Identifier, string Name, string? Description, bool IsAvailable);

/// <summary>Read-only PostgreSQL queries on a brand-new connection (independent of the API).</summary>
public static class DbReadPeople
{
    public static async Task<List<StudentRow>> StudentsAsync()
    {
        const string sql = "SELECT \"Id\", \"StudentNumber\", \"Name\", \"Contact\", \"IsAllowedToBorrow\" FROM \"Students\" ORDER BY \"Id\"";
        await using var connection = await Db.OpenFreshAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<StudentRow>();
        while (await reader.ReadAsync())
            rows.Add(new StudentRow(reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetBoolean(4)));
        return rows;
    }

    public static async Task<List<EquipmentRow>> EquipmentAsync()
    {
        const string sql = "SELECT \"Id\", \"Identifier\", \"Name\", \"Description\", \"IsAvailable\" FROM \"Equipment\" ORDER BY \"Id\"";
        await using var connection = await Db.OpenFreshAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<EquipmentRow>();
        while (await reader.ReadAsync())
            rows.Add(new EquipmentRow(reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetBoolean(4)));
        return rows;
    }
}
