using System.Net;
using System.Net.Http.Json;
using Npgsql;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-E08 (automated part) Fresh connections after disposed contexts (UC-03,05,12,15; BR-13-14,19; API-03,07,10,12,13)
public class TC6_E08_FreshConnections : ApiTestBase
{
    private static async Task<(string Number, string Name)> StudentRowAsync(int id)
    {
        await using var conn = await Db.OpenFreshAsync();
        await using var cmd = new NpgsqlCommand("SELECT \"StudentNumber\", \"Name\" FROM \"Students\" WHERE \"Id\" = @id", conn);
        cmd.Parameters.AddWithValue("id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        Assert.True(await r.ReadAsync());
        return (r.GetString(0), r.GetString(1));
    }

    [Fact]
    public async Task Created_issued_and_returned_state_survives_disposed_contexts_and_is_read_on_fresh_connections()
    {
        // 1. Create student and equipment, issue a borrowing (first API instance = Client)
        var s = await Client.PostAsJsonAsync("/api/v1/students", new { studentNumber = "ST-800", fullName = "Eli Restart", contact = "ext 800" });
        Assert.Equal(HttpStatusCode.Created, s.StatusCode);
        var student = await ReadAsync<ApiStudent>(s);

        var e = await Client.PostAsJsonAsync("/api/v1/equipment", new { equipmentCode = "EQ-800", name = "Lamp", description = "desk lamp" });
        Assert.Equal(HttpStatusCode.Created, e.StatusCode);
        var item = await ReadAsync<ApiEquipment>(e);

        var b = await Client.PostAsJsonAsync("/api/v1/borrowings",
            new { studentId = student.Id, equipmentId = item.Id, expectedReturnDate = "2026-11-12" });
        Assert.Equal(HttpStatusCode.Created, b.StatusCode);
        var borrowing = await ReadAsync<ApiBorrowing>(b);

        // 2. Dispose the original API instance completely (its DbContexts go with it)
        Client.Dispose();
        await Factory.DisposeAsync();

        // 3. Fresh PostgreSQL connections, no API running
        var (number, name) = await StudentRowAsync(student.Id);
        Assert.Equal("ST-800", number);
        Assert.Equal("Eli Restart", name);
        Assert.False(await DbRead.IsAvailableAsync(item.Id));
        var rows = await DbRead.BorrowingsAsync();
        var row = rows.Single(r => r.Id == borrowing.Id);
        Assert.Equal(student.Id, row.StudentId);
        Assert.Equal(item.Id, row.EquipmentId);
        Assert.Equal("Active", row.Status);
        Assert.Equal(new DateOnly(2026, 11, 10), row.DateBorrowed);
        Assert.Equal(new DateOnly(2026, 11, 12), row.ExpectedReturnDate);
        Assert.Null(row.ReturnedAt);

        // 4. A second API instance returns the item
        Factory = new ApiFactory();
        Client = Factory.CreateClient();
        var ret = await Client.PostAsync($"/api/v1/borrowings/{borrowing.Id}/return",
            new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, ret.StatusCode);
        Client.Dispose();
        await Factory.DisposeAsync();

        // 5. Another fresh connection: history retained, item available again
        var after = (await DbRead.BorrowingsAsync()).Single(r => r.Id == borrowing.Id);
        Assert.Equal("Returned", after.Status);
        Assert.Equal(new DateOnly(2026, 11, 10), after.ReturnedAt);
        Assert.Equal(student.Id, after.StudentId);
        Assert.Equal(item.Id, after.EquipmentId);
        Assert.True(await DbRead.IsAvailableAsync(item.Id));

        // 6. A third API instance serves the same persisted record
        Factory = new ApiFactory();
        Client = Factory.CreateClient();
        var get = await Client.GetAsync($"/api/v1/borrowings/{borrowing.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var read = await ReadAsync<ApiBorrowing>(get);
        Assert.Equal("Returned", read.Status);
        Assert.Equal(borrowing.Id, read.Id);
        Assert.Equal(student.Id, read.StudentId);
        Assert.Equal(item.Id, read.EquipmentId);
    }
}

