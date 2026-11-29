using System.Net;
using System.Net.Http.Json;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U05 Return and history (UC-05; BR-10,13-14,19; API-12,13)
public class TC6_U05_ReturnAndHistory : ApiTestBase
{
    [Fact]
    public async Task Returning_S1_E1_sets_Returned_dated_D_keeps_the_record_and_a_repeat_returns_409_unchanged()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s1 = students["ST-100"];
        var e1 = equipment["EQ-001"];

        // Find the original active S1/E1 record through the API
        var activeResponse = await Client.GetAsync("/api/v1/borrowings?status=Active");
        var active = await ReadAsync<List<ApiBorrowing>>(activeResponse);
        var original = Assert.Single(active, b => b.EquipmentId == e1.Id);
        Assert.Equal(s1.Id, original.StudentId);
        var rowsBefore = await DbRead.BorrowingsAsync();
        Assert.Equal(4, rowsBefore.Count);
        Assert.False(await DbRead.IsAvailableAsync(e1.Id));

        // First return
        var first = await Client.PostAsJsonAsync($"/api/v1/borrowings/{original.Id}/return", new { });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var returned = await ReadAsync<ApiBorrowing>(first);
        Assert.Equal(original.Id, returned.Id);
        Assert.Equal(s1.Id, returned.StudentId);
        Assert.Equal(e1.Id, returned.EquipmentId);
        Assert.Equal("Returned", returned.Status);
        Assert.Equal(new DateOnly(2026, 11, 10), returned.ReturnedDate);
        Assert.Equal(original.BorrowedDate, returned.BorrowedDate);
        Assert.Equal(original.ExpectedReturnDate, returned.ExpectedReturnDate);

        // History: GET shows the same record, now Returned
        var get = await Client.GetAsync($"/api/v1/borrowings/{original.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var fetched = await ReadAsync<ApiBorrowing>(get);
        Assert.Equal("Returned", fetched.Status);
        Assert.Equal(new DateOnly(2026, 11, 10), fetched.ReturnedDate);
        Assert.Equal(s1.Id, fetched.StudentId);
        Assert.Equal(e1.Id, fetched.EquipmentId);

        // Fresh PostgreSQL readback: same record retained (not deleted), item available
        var rowsAfterFirst = await DbRead.BorrowingsAsync();
        Assert.Equal(4, rowsAfterFirst.Count);
        var row = Assert.Single(rowsAfterFirst, r => r.Id == original.Id);
        Assert.Equal("Returned", row.Status);
        Assert.Equal(new DateOnly(2026, 11, 10), row.ReturnedAt);
        Assert.Equal(s1.Id, row.StudentId);
        Assert.Equal(e1.Id, row.EquipmentId);
        Assert.True(await DbRead.IsAvailableAsync(e1.Id));
        Assert.Equal(rowsBefore.Where(r => r.Id != original.Id).ToList(),
            rowsAfterFirst.Where(r => r.Id != original.Id).ToList());

        // Repeat return: 409 and nothing changes
        var snapshotAfterFirst = await Db.SnapshotAsync();
        var second = await Client.PostAsJsonAsync($"/api/v1/borrowings/{original.Id}/return", new { });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(snapshotAfterFirst, await Db.SnapshotAsync());
    }
}
