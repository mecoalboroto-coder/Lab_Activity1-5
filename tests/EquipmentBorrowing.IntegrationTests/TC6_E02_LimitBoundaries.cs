using System.Net;
using System.Net.Http.Json;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-E02 Limit boundaries (UC-03,06; BR-08-12,15; API-10,11). Maximum is three active borrowings per student.
// Each subcase is its own test, so the database is reset for each one.
public class TC6_E02_LimitBoundaries : ApiTestBase
{
    private sealed record ErrorBody(string Code, string Message);
    private sealed record CheckoutBody(List<ApiBorrowing> Borrowings);

    private static int ActiveCount(List<BorrowingRow> rows, int studentId)
        => rows.Count(r => r.StudentId == studentId && r.Status == "Active");

    [Fact]
    public async Task S3_with_two_active_can_borrow_E2_singly_to_reach_exactly_three()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s3 = students["ST-300"];
        Assert.Equal(2, ActiveCount(await DbRead.BorrowingsAsync(), s3.Id));

        var response = await Client.PostAsJsonAsync("/api/v1/borrowings",
            new { studentId = s3.Id, equipmentId = equipment["EQ-002"].Id, expectedReturnDate = "2026-11-12" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var rows = await DbRead.BorrowingsAsync();
        Assert.Equal(5, rows.Count);
        Assert.Equal(3, ActiveCount(rows, s3.Id));
        Assert.False(await DbRead.IsAvailableAsync(equipment["EQ-002"].Id));
        Assert.True(await DbRead.IsAvailableAsync(equipment["EQ-006"].Id)); // untouched
    }

    [Fact]
    public async Task S1_with_one_active_can_check_out_E2_and_E6_together_to_reach_exactly_three()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s1 = students["ST-100"];
        Assert.Equal(1, ActiveCount(await DbRead.BorrowingsAsync(), s1.Id));

        var response = await Client.PostAsJsonAsync("/api/v1/checkout-requests",
            new { studentId = s1.Id, equipmentIds = new[] { equipment["EQ-002"].Id, equipment["EQ-006"].Id }, expectedReturnDate = "2026-11-12" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, (await ReadAsync<CheckoutBody>(response)).Borrowings.Count);
        var rows = await DbRead.BorrowingsAsync();
        Assert.Equal(6, rows.Count);
        Assert.Equal(3, ActiveCount(rows, s1.Id));
        Assert.False(await DbRead.IsAvailableAsync(equipment["EQ-002"].Id));
        Assert.False(await DbRead.IsAvailableAsync(equipment["EQ-006"].Id));
    }

    [Fact]
    public async Task S3_with_two_active_cannot_check_out_two_more_and_nothing_is_partly_written()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s3 = students["ST-300"];
        var rowsBefore = await DbRead.BorrowingsAsync();
        var snapshot = await Db.SnapshotAsync();

        var response = await Client.PostAsJsonAsync("/api/v1/checkout-requests",
            new { studentId = s3.Id, equipmentIds = new[] { equipment["EQ-002"].Id, equipment["EQ-006"].Id }, expectedReturnDate = "2026-11-12" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("conflict", (await ReadAsync<ErrorBody>(response)).Code);
        var rowsAfter = await DbRead.BorrowingsAsync();
        Assert.Equal(rowsBefore, rowsAfter);
        Assert.Equal(2, ActiveCount(rowsAfter, s3.Id));
        Assert.True(await DbRead.IsAvailableAsync(equipment["EQ-002"].Id));
        Assert.True(await DbRead.IsAvailableAsync(equipment["EQ-006"].Id));
        Assert.Equal(snapshot, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task S3_at_exactly_three_cannot_borrow_a_fourth_item_singly()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s3 = students["ST-300"];

        var third = await Client.PostAsJsonAsync("/api/v1/borrowings",
            new { studentId = s3.Id, equipmentId = equipment["EQ-002"].Id, expectedReturnDate = "2026-11-12" });
        Assert.Equal(HttpStatusCode.Created, third.StatusCode);
        var snapshot = await Db.SnapshotAsync();

        var fourth = await Client.PostAsJsonAsync("/api/v1/borrowings",
            new { studentId = s3.Id, equipmentId = equipment["EQ-006"].Id, expectedReturnDate = "2026-11-12" });

        Assert.Equal(HttpStatusCode.Conflict, fourth.StatusCode);
        Assert.Equal(3, ActiveCount(await DbRead.BorrowingsAsync(), s3.Id));
        Assert.True(await DbRead.IsAvailableAsync(equipment["EQ-006"].Id));
        Assert.Equal(snapshot, await Db.SnapshotAsync());
    }
}
