using System.Net;
using System.Net.Http.Json;
using Npgsql;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-E05 Stale and conflicting state (UC-03,06; BR-10,15-16; API-10,11)
public class TC6_E05_StaleAndConflictingState : ApiTestBase
{
    private sealed record ErrorBody(string Code, string Message);

    private static int ActiveFor(List<BorrowingRow> rows, int equipmentId)
        => rows.Count(r => r.EquipmentId == equipmentId && r.Status == "Active");

    [Fact]
    public async Task A_stale_request_after_another_context_issued_E2_returns_409_and_leaves_E6_untouched()
    {
        var equipment = await Client.EquipmentByCodeAsync();   // this client now "knows" E2 and E6 are available
        var students = await Client.StudentsByNumberAsync();
        var e2 = equipment["EQ-002"];
        var e6 = equipment["EQ-006"];
        Assert.True(e2.IsAvailable);
        Assert.True(e6.IsAvailable);

        // Another context issues E2 first
        using var other = Factory.CreateClient();
        var first = await other.PostAsJsonAsync("/api/v1/borrowings",
            new { studentId = students["ST-400"].Id, equipmentId = e2.Id, expectedReturnDate = "2026-11-12" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var created = await ReadAsync<ApiBorrowing>(first);
        var snapshotAfterFirst = await Db.SnapshotAsync();

        // Stale single-item request for E2
        var stale = await Client.PostAsJsonAsync("/api/v1/borrowings",
            new { studentId = students["ST-100"].Id, equipmentId = e2.Id, expectedReturnDate = "2026-11-12" });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("conflict", (await ReadAsync<ErrorBody>(stale)).Code);

        // Stale multi-item request containing E2 and E6: the other item must not be partly issued
        var staleMulti = await Client.PostAsJsonAsync("/api/v1/checkout-requests",
            new { studentId = students["ST-100"].Id, equipmentIds = new[] { e2.Id, e6.Id }, expectedReturnDate = "2026-11-12" });
        Assert.Equal(HttpStatusCode.Conflict, staleMulti.StatusCode);

        // Fresh PostgreSQL readback
        var rows = await DbRead.BorrowingsAsync();
        Assert.Equal(1, ActiveFor(rows, e2.Id));
        Assert.Equal(created.Id, rows.Single(r => r.EquipmentId == e2.Id).Id);
        Assert.Equal(0, ActiveFor(rows, e6.Id));
        Assert.True(await DbRead.IsAvailableAsync(e6.Id));
        Assert.Equal(1, rows.Count(r => r.StudentId == students["ST-100"].Id && r.Status == "Active")); // S1 still has only E1
        Assert.Equal(snapshotAfterFirst, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task PostgreSQL_itself_rejects_a_second_active_row_for_the_same_item()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var e2 = equipment["EQ-002"];

        var first = await Client.PostAsJsonAsync("/api/v1/borrowings",
            new { studentId = students["ST-400"].Id, equipmentId = e2.Id, expectedReturnDate = "2026-11-12" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var before = await Db.SnapshotAsync();

        var ex = await Assert.ThrowsAsync<PostgresException>(() => DbArrange.ExecuteAsync(
            "INSERT INTO \"Borrowings\" (\"StudentId\", \"EquipmentId\", \"DateBorrowed\", \"ExpectedReturnDate\", \"ReturnedAt\", \"Status\") " +
            $"VALUES ({students["ST-100"].Id}, {e2.Id}, '2026-11-10', '2026-11-12', NULL, 'Active')"));

        Assert.Equal("23505", ex.SqlState);
        Assert.Equal("UX_Borrowings_EquipmentId_Active", ex.ConstraintName);
        Assert.Equal(1, ActiveFor(await DbRead.BorrowingsAsync(), e2.Id));
        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Two_simultaneous_requests_for_E2_give_exactly_one_201_and_one_409()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var e2 = equipment["EQ-002"];
        using var clientA = Factory.CreateClient();
        using var clientB = Factory.CreateClient();

        var responses = await Task.WhenAll(
            clientA.PostAsJsonAsync("/api/v1/borrowings", new { studentId = students["ST-100"].Id, equipmentId = e2.Id, expectedReturnDate = "2026-11-12" }),
            clientB.PostAsJsonAsync("/api/v1/borrowings", new { studentId = students["ST-400"].Id, equipmentId = e2.Id, expectedReturnDate = "2026-11-12" }));

        Assert.Equal(new[] { 201, 409 }, responses.Select(r => (int)r.StatusCode).OrderBy(c => c).ToArray());
        var rows = await DbRead.BorrowingsAsync();
        Assert.Equal(5, rows.Count);               // 4 fixture rows + exactly one new
        Assert.Equal(1, ActiveFor(rows, e2.Id));
        Assert.False(await DbRead.IsAvailableAsync(e2.Id));
    }
}
