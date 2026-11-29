using System.Net;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U01 Catalog (UC-01; BR-05-07,10,19; API-01)
public class TC6_U01_Catalog : ApiTestBase
{
    private sealed record EquipmentView(int Id, string EquipmentCode, string Name, string? Description, bool IsAvailable);

    [Fact]
    public async Task Seeded_catalog_returns_exactly_seven_items_and_changes_nothing()
    {
        var before = await Db.SnapshotAsync();

        var response = await Client.GetAsync("/api/v1/equipment");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = (await ReadAsync<List<EquipmentView>>(response))
            .OrderBy(i => i.EquipmentCode, StringComparer.Ordinal).ToList();

        Assert.Equal(7, items.Count);
        Assert.Equal(new[] { "EQ-001", "EQ-002", "EQ-003", "EQ-004", "EQ-005", "EQ-006", "EQ-007" },
            items.Select(i => i.EquipmentCode).ToArray());
        Assert.Equal(new[] { "Camera", "Laptop", "Projector", "Tablet", "Microphone", "Tripod", "Speaker" },
            items.Select(i => i.Name).ToArray());
        Assert.Equal(new[] { false, true, true, false, false, true, true },
            items.Select(i => i.IsAvailable).ToArray());
        Assert.All(items, i => Assert.True(i.Id > 0));
        Assert.Equal(7, items.Select(i => i.Id).Distinct().Count());

        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Empty_catalog_returns_200_and_an_empty_array()
    {
        await Db.ClearAllAsync();

        var response = await Client.GetAsync("/api/v1/equipment");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = await ReadAsync<List<EquipmentView>>(response);
        Assert.Empty(items);
        Assert.Equal(0, await Db.CountAsync("Equipment"));
    }
}
