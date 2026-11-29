using System.Text.Json;
using Npgsql;

namespace EquipmentBorrowing.IntegrationTests;

public static class Lookups
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Resolves equipment IDs from the API, keyed by EQ-xxx code.</summary>
    public static async Task<Dictionary<string, ApiEquipment>> EquipmentByCodeAsync(this HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/equipment");
        response.EnsureSuccessStatusCode();
        var list = JsonSerializer.Deserialize<List<ApiEquipment>>(await response.Content.ReadAsStringAsync(), Json)!;
        return list.ToDictionary(e => e.EquipmentCode);
    }

    /// <summary>Resolves student IDs from the API, keyed by ST-xxx number.</summary>
    public static async Task<Dictionary<string, ApiStudent>> StudentsByNumberAsync(this HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/students");
        response.EnsureSuccessStatusCode();
        var list = JsonSerializer.Deserialize<List<ApiStudent>>(await response.Content.ReadAsStringAsync(), Json)!;
        return list.ToDictionary(s => s.StudentNumber);
    }
}

/// <summary>Direct SQL used only to ARRANGE a test situation (never to prove behavior).</summary>
public static class DbArrange
{
    public static async Task ExecuteAsync(string sql)
    {
        await using var connection = await Db.OpenFreshAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
