using System.Net;
using System.Net.Http.Json;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U16 Update equipment (UC-16; BR-05-07,10,14,16,19; API-07,09,16)
public class TC6_U16_UpdateEquipment : ApiTestBase
{
    [Fact]
    public async Task Editing_the_description_of_borrowed_E1_keeps_it_unavailable_and_keeps_its_history()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var e1 = equipment["EQ-001"];
        Assert.False(e1.IsAvailable);

        var equipmentBefore = await DbReadPeople.EquipmentAsync();
        var borrowingsBefore = await DbRead.BorrowingsAsync();
        var historyBefore = await ReadAsync<List<ApiBorrowing>>(
            await Client.GetAsync($"/api/v1/equipment/{e1.Id}/borrowings"));
        var originalRecord = Assert.Single(historyBefore);
        Assert.Equal("Active", originalRecord.Status);

        // Edit the descriptive field only
        var put = await Client.PutAsJsonAsync($"/api/v1/equipment/{e1.Id}",
            new { equipmentCode = "EQ-001", name = "Camera", description = "Mirrorless camera with 50mm lens" });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var updated = await ReadAsync<ApiEquipment>(put);
        Assert.Equal(e1.Id, updated.Id);
        Assert.Equal("EQ-001", updated.EquipmentCode);
        Assert.Equal("Camera", updated.Name);
        Assert.Equal("Mirrorless camera with 50mm lens", updated.Description);
        Assert.False(updated.IsAvailable); // availability not changed by editing

        // GET again and history again: same original active record
        var getAfter = await ReadAsync<ApiEquipment>(await Client.GetAsync($"/api/v1/equipment/{e1.Id}"));
        Assert.Equal(updated, getAfter);
        var historyResponse = await Client.GetAsync($"/api/v1/equipment/{e1.Id}/borrowings");
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
        var historyAfter = Assert.Single(await ReadAsync<List<ApiBorrowing>>(historyResponse));
        Assert.Equal(originalRecord.Id, historyAfter.Id);
        Assert.Equal(students["ST-100"].Id, historyAfter.StudentId);
        Assert.Equal("Active", historyAfter.Status);

        // Fresh PostgreSQL readback: same ID, still unavailable, relationships untouched
        var equipmentAfter = await DbReadPeople.EquipmentAsync();
        var row = Assert.Single(equipmentAfter, r => r.Id == e1.Id);
        Assert.Equal("Mirrorless camera with 50mm lens", row.Description);
        Assert.False(row.IsAvailable);
        Assert.Equal(equipmentBefore.Where(r => r.Id != e1.Id).ToList(), equipmentAfter.Where(r => r.Id != e1.Id).ToList());
        Assert.Equal(borrowingsBefore, await DbRead.BorrowingsAsync());
    }
}
