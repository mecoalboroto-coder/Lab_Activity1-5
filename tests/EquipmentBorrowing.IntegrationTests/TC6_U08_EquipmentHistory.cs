using System.Net;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U08 Equipment history (UC-08; BR-14,19; API-07,16)
public class TC6_U08_EquipmentHistory : ApiTestBase
{
    private sealed record ErrorBody(string Code, string Message);

    [Fact]
    public async Task E1_history_is_one_active_record_of_S1()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var before = await Db.SnapshotAsync();

        var response = await Client.GetAsync($"/api/v1/equipment/{equipment["EQ-001"].Id}/borrowings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = Assert.Single(await ReadAsync<List<ApiBorrowing>>(response));
        Assert.Equal(equipment["EQ-001"].Id, row.EquipmentId);
        Assert.Equal(students["ST-100"].Id, row.StudentId);
        Assert.Equal("Active", row.Status);
        Assert.Equal(new DateOnly(2026, 11, 1), row.BorrowedDate);
        Assert.Null(row.ReturnedDate);
        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task E3_history_is_one_returned_record_of_S1()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();

        var response = await Client.GetAsync($"/api/v1/equipment/{equipment["EQ-003"].Id}/borrowings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = Assert.Single(await ReadAsync<List<ApiBorrowing>>(response));
        Assert.Equal(equipment["EQ-003"].Id, row.EquipmentId);
        Assert.Equal(students["ST-100"].Id, row.StudentId);
        Assert.Equal("Returned", row.Status);
        Assert.Equal(new DateOnly(2026, 11, 2), row.BorrowedDate);
        Assert.Equal(new DateOnly(2026, 11, 12), row.ExpectedReturnDate);
        Assert.Equal(new DateOnly(2026, 11, 8), row.ReturnedDate);
    }

    [Fact]
    public async Task E2_with_no_borrowings_returns_200_and_an_empty_array()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var before = await Db.SnapshotAsync();

        var response = await Client.GetAsync($"/api/v1/equipment/{equipment["EQ-002"].Id}/borrowings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await ReadAsync<List<ApiBorrowing>>(response));
        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Missing_equipment_returns_404_for_history_and_for_lookup()
    {
        var history = await Client.GetAsync("/api/v1/equipment/999999/borrowings");
        Assert.Equal(HttpStatusCode.NotFound, history.StatusCode);
        var error = await ReadAsync<ErrorBody>(history);
        Assert.Equal("not_found", error.Code);

        var lookup = await Client.GetAsync("/api/v1/equipment/999999");
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
    }

    [Fact]
    public async Task Equipment_lookup_by_id_returns_the_item()
    {
        var equipment = await Client.EquipmentByCodeAsync();

        var response = await Client.GetAsync($"/api/v1/equipment/{equipment["EQ-006"].Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = await ReadAsync<ApiEquipment>(response);
        Assert.Equal("EQ-006", item.EquipmentCode);
        Assert.Equal("Tripod", item.Name);
        Assert.True(item.IsAvailable);
    }
}
