using System.Net;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U02 Available filtering (UC-02; BR-10,19; API-01)
public class TC6_U02_AvailableFiltering : ApiTestBase
{
    [Fact]
    public async Task Available_true_returns_only_E2_E3_E6_E7_and_excludes_E1_E4_E5()
    {
        var before = await Db.SnapshotAsync();

        var response = await Client.GetAsync("/api/v1/equipment?available=true");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = await ReadAsync<List<ApiEquipment>>(response);
        var codes = items.Select(i => i.EquipmentCode).OrderBy(c => c, StringComparer.Ordinal).ToArray();

        Assert.Equal(new[] { "EQ-002", "EQ-003", "EQ-006", "EQ-007" }, codes);
        Assert.DoesNotContain("EQ-001", codes);
        Assert.DoesNotContain("EQ-004", codes);
        Assert.DoesNotContain("EQ-005", codes);
        Assert.All(items, i => Assert.True(i.IsAvailable));

        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Available_true_returns_empty_array_when_nothing_is_available()
    {
        await DbArrange.ExecuteAsync("UPDATE \"Equipment\" SET \"IsAvailable\" = FALSE");
        var before = await Db.SnapshotAsync();

        var response = await Client.GetAsync("/api/v1/equipment?available=true");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await ReadAsync<List<ApiEquipment>>(response));
        Assert.Equal(before, await Db.SnapshotAsync());
    }
}
