using System.Net;
using System.Net.Http.Json;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U06 Atomic multi-item success (UC-06; BR-08-12,14-16,19; API-11)
public class TC6_U06_AtomicMultiItemSuccess : ApiTestBase
{
    private sealed record CheckoutBody(List<ApiBorrowing> Borrowings);

    [Fact]
    public async Task Checkout_of_E2_and_E6_by_S4_creates_two_active_records_and_makes_both_items_unavailable()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s4 = students["ST-400"];
        var e2 = equipment["EQ-002"];
        var e6 = equipment["EQ-006"];
        var rowsBefore = await DbRead.BorrowingsAsync();
        Assert.Equal(4, rowsBefore.Count);

        var post = await Client.PostAsJsonAsync("/api/v1/checkout-requests",
            new { studentId = s4.Id, equipmentIds = new[] { e2.Id, e6.Id }, expectedReturnDate = "2026-11-12" });

        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var body = await ReadAsync<CheckoutBody>(post);
        Assert.Equal(2, body.Borrowings.Count);
        Assert.All(body.Borrowings, b => Assert.True(b.Id > 0));
        Assert.Equal(2, body.Borrowings.Select(b => b.Id).Distinct().Count());
        Assert.All(body.Borrowings, b => Assert.Equal(s4.Id, b.StudentId));
        Assert.All(body.Borrowings, b => Assert.Equal("Active", b.Status));
        Assert.All(body.Borrowings, b => Assert.Equal(new DateOnly(2026, 11, 10), b.BorrowedDate));
        Assert.All(body.Borrowings, b => Assert.Equal(new DateOnly(2026, 11, 12), b.ExpectedReturnDate));
        Assert.Equal(new[] { e2.Id, e6.Id }.OrderBy(i => i),
            body.Borrowings.Select(b => b.EquipmentId).OrderBy(i => i));

        // Fresh PostgreSQL readback: both rows exist, both items unavailable, nothing else changed
        var rowsAfter = await DbRead.BorrowingsAsync();
        Assert.Equal(6, rowsAfter.Count);
        foreach (var created in body.Borrowings)
        {
            var row = Assert.Single(rowsAfter, r => r.Id == created.Id);
            Assert.Equal(s4.Id, row.StudentId);
            Assert.Equal(created.EquipmentId, row.EquipmentId);
            Assert.Equal("Active", row.Status);
            Assert.Null(row.ReturnedAt);
            Assert.False(await DbRead.IsAvailableAsync(created.EquipmentId));
        }
        Assert.Equal(5, await DbRead.UnavailableCountAsync()); // E1, E4, E5 + E2, E6
        var newIds = body.Borrowings.Select(b => b.Id).ToHashSet();
        Assert.Equal(rowsBefore, rowsAfter.Where(r => !newIds.Contains(r.Id)).ToList());
    }
}
