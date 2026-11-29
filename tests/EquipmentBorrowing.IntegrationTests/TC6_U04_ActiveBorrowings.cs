using System.Net;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U04 Active borrowings (UC-04; BR-14,19; API-14)
public class TC6_U04_ActiveBorrowings : ApiTestBase
{
    [Fact]
    public async Task Status_Active_returns_exactly_E1_E4_E5_with_correct_students_and_excludes_returned_E3()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var before = await Db.SnapshotAsync();

        var response = await Client.GetAsync("/api/v1/borrowings?status=Active");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rows = (await ReadAsync<List<ApiBorrowing>>(response)).OrderBy(b => b.EquipmentId).ToList();

        Assert.Equal(3, rows.Count);
        Assert.Equal(
            new[] { equipment["EQ-001"].Id, equipment["EQ-004"].Id, equipment["EQ-005"].Id },
            rows.Select(r => r.EquipmentId).ToArray());
        Assert.DoesNotContain(rows, r => r.EquipmentId == equipment["EQ-003"].Id);

        var e1 = rows.Single(r => r.EquipmentId == equipment["EQ-001"].Id);
        Assert.Equal(students["ST-100"].Id, e1.StudentId);
        Assert.Equal(new DateOnly(2026, 11, 1), e1.BorrowedDate);
        Assert.Equal(new DateOnly(2026, 11, 9), e1.ExpectedReturnDate);

        foreach (var code in new[] { "EQ-004", "EQ-005" })
        {
            var row = rows.Single(r => r.EquipmentId == equipment[code].Id);
            Assert.Equal(students["ST-300"].Id, row.StudentId);
            Assert.Equal(new DateOnly(2026, 11, 3), row.BorrowedDate);
            Assert.Equal(new DateOnly(2026, 11, 12), row.ExpectedReturnDate);
        }

        Assert.All(rows, r => Assert.Equal("Active", r.Status));
        Assert.All(rows, r => Assert.Null(r.ReturnedDate));

        Assert.Equal(before, await Db.SnapshotAsync());
    }
}
