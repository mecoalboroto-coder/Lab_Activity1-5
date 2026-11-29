using System.Net;
using System.Net.Http.Json;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U15 Register equipment (UC-15; BR-05-06,10,16,19; API-07,08)
public class TC6_U15_RegisterEquipment : ApiTestBase
{
    private sealed record ErrorBody(string Code, string Message);

    [Fact]
    public async Task Registering_EQ_008_returns_201_available_by_default_and_a_duplicate_EQ_001_returns_409()
    {
        var before = await DbReadPeople.EquipmentAsync();
        Assert.Equal(7, before.Count);

        // Register EQ-008
        var post = await Client.PostAsJsonAsync("/api/v1/equipment",
            new { equipmentCode = "EQ-008", name = "Whiteboard", description = "Portable whiteboard" });

        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var created = await ReadAsync<ApiEquipment>(post);
        Assert.True(created.Id > 0);
        Assert.Equal("EQ-008", created.EquipmentCode);
        Assert.Equal("Whiteboard", created.Name);
        Assert.Equal("Portable whiteboard", created.Description);
        Assert.True(created.IsAvailable); // default for a new item

        // Location header, then GET it (API-07)
        Assert.NotNull(post.Headers.Location);
        Assert.EndsWith($"/api/v1/equipment/{created.Id}", post.Headers.Location!.ToString());
        var get = await Client.GetAsync(post.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(created, await ReadAsync<ApiEquipment>(get));

        // Fresh PostgreSQL readback: one new available item, others unchanged
        var afterRegister = await DbReadPeople.EquipmentAsync();
        Assert.Equal(8, afterRegister.Count);
        var row = Assert.Single(afterRegister, r => r.Identifier == "EQ-008");
        Assert.Equal(created.Id, row.Id);
        Assert.Equal("Whiteboard", row.Name);
        Assert.True(row.IsAvailable);
        Assert.Equal(before, afterRegister.Where(r => r.Id != created.Id).ToList());

        // Duplicate EQ-001 is rejected with 409 and nothing changes
        var snapshotBeforeDuplicate = await Db.SnapshotAsync();
        var duplicate = await Client.PostAsJsonAsync("/api/v1/equipment",
            new { equipmentCode = "EQ-001", name = "Second Camera", description = (string?)null });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var error = await ReadAsync<ErrorBody>(duplicate);
        Assert.Equal("conflict", error.Code);
        var afterDuplicate = await DbReadPeople.EquipmentAsync();
        Assert.Equal(8, afterDuplicate.Count);
        Assert.Single(afterDuplicate, r => r.Identifier == "EQ-001");
        Assert.DoesNotContain(afterDuplicate, r => r.Name == "Second Camera");
        Assert.Equal(snapshotBeforeDuplicate, await Db.SnapshotAsync());
    }
}
