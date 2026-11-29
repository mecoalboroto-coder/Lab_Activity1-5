using System.Net;
using System.Net.Http.Json;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U03 Single borrowing (UC-03; BR-08-11,14-16,19; API-10,13)
public class TC6_U03_SingleBorrowing : ApiTestBase
{
    [Fact]
    public async Task Borrowing_E2_by_S4_returns_201_Location_active_record_and_persists_one_row()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s4 = students["ST-400"];
        var e2 = equipment["EQ-002"];
        var rowsBefore = await DbRead.BorrowingsAsync();
        Assert.Equal(4, rowsBefore.Count);
        Assert.True(await DbRead.IsAvailableAsync(e2.Id));

        // POST S4 / E2 due D+2
        var post = await Client.PostAsJsonAsync("/api/v1/borrowings",
            new { studentId = s4.Id, equipmentId = e2.Id, expectedReturnDate = "2026-11-12" });

        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var created = await ReadAsync<ApiBorrowing>(post);
        Assert.True(created.Id > 0);
        Assert.Equal(s4.Id, created.StudentId);
        Assert.Equal(e2.Id, created.EquipmentId);
        Assert.Equal(new DateOnly(2026, 11, 10), created.BorrowedDate);   // server date D
        Assert.Equal(new DateOnly(2026, 11, 12), created.ExpectedReturnDate);
        Assert.Equal("Active", created.Status);
        Assert.Null(created.ReturnedDate);

        // Location header, then GET it (API-13)
        Assert.NotNull(post.Headers.Location);
        Assert.EndsWith($"/api/v1/borrowings/{created.Id}", post.Headers.Location!.ToString());
        var get = await Client.GetAsync(post.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var fetched = await ReadAsync<ApiBorrowing>(get);
        Assert.Equal(created.Id, fetched.Id);
        Assert.Equal("Active", fetched.Status);
        Assert.Equal(s4.Id, fetched.StudentId);
        Assert.Equal(e2.Id, fetched.EquipmentId);

        // Fresh PostgreSQL readback
        var rowsAfter = await DbRead.BorrowingsAsync();
        Assert.Equal(5, rowsAfter.Count);
        var newRow = Assert.Single(rowsAfter, r => r.StudentId == s4.Id && r.EquipmentId == e2.Id);
        Assert.Equal(created.Id, newRow.Id);
        Assert.Equal("Active", newRow.Status);
        Assert.Equal(new DateOnly(2026, 11, 10), newRow.DateBorrowed);
        Assert.Equal(new DateOnly(2026, 11, 12), newRow.ExpectedReturnDate);
        Assert.Null(newRow.ReturnedAt);
        Assert.False(await DbRead.IsAvailableAsync(e2.Id));
        Assert.Equal(4, await DbRead.UnavailableCountAsync()); // E1, E2, E4, E5 only

        // The four original rows are untouched
        Assert.Equal(rowsBefore, rowsAfter.Where(r => r.Id != created.Id).ToList());
    }
}
