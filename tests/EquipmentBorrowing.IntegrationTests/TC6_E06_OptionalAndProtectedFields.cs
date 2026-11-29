using System.Net;
using System.Text;
using Npgsql;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-E06 Optional and protected fields (UC-13,16; BR-02-03,06-07,14,16; API-05,09)
public class TC6_E06_OptionalAndProtectedFields : ApiTestBase
{
    private sealed record ErrorBody(string Code, string Message);

    private Task<HttpResponseMessage> PutAsync(string url, string json)
        => Client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task<bool> IsNullAsync(string table, string column, int id)
    {
        await using var conn = new NpgsqlConnection(TestEnvironment.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT \"{column}\" IS NULL FROM \"{table}\" WHERE \"Id\" = {id}";
        return (bool)(await cmd.ExecuteScalarAsync())!;
    }

    private async Task AssertErrorAsync(HttpResponseMessage r, HttpStatusCode status, string code)
    {
        Assert.Equal(status, r.StatusCode);
        Assert.Equal(code, (await ReadAsync<ErrorBody>(r)).Code);
    }

    [Fact]
    public async Task Null_contact_clears_the_student_field_and_keeps_history()
    {
        var s1 = (await Client.StudentsByNumberAsync())["ST-100"];
        var loansBefore = (await DbRead.BorrowingsAsync()).Count(r => r.StudentId == s1.Id);
        Assert.Equal(2, loansBefore);

        var set = await PutAsync($"/api/v1/students/{s1.Id}",
            $"{{\"studentNumber\":\"ST-100\",\"fullName\":\"{s1.FullName}\",\"contact\":\"ext 123\"}}");
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.False(await IsNullAsync("Students", "Contact", s1.Id));

        var clear = await PutAsync($"/api/v1/students/{s1.Id}",
            $"{{\"studentNumber\":\"ST-100\",\"fullName\":\"{s1.FullName}\",\"contact\":null}}");
        Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
        Assert.Null((await ReadAsync<ApiStudent>(clear)).Contact);

        Assert.True(await IsNullAsync("Students", "Contact", s1.Id));          // fresh PostgreSQL read
        var rows = await DbRead.BorrowingsAsync();
        Assert.Equal(loansBefore, rows.Count(r => r.StudentId == s1.Id));
        Assert.Contains(rows, r => r.StudentId == s1.Id && r.Status == "Active");
        Assert.Contains(rows, r => r.StudentId == s1.Id && r.Status == "Returned");
    }

    [Fact]
    public async Task Null_description_clears_the_equipment_field_and_keeps_availability_and_history()
    {
        var e1 = (await Client.EquipmentByCodeAsync())["EQ-001"];
        Assert.False(e1.IsAvailable);

        var set = await PutAsync($"/api/v1/equipment/{e1.Id}",
            $"{{\"equipmentCode\":\"EQ-001\",\"name\":\"{e1.Name}\",\"description\":\"scratched lens\"}}");
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.False(await IsNullAsync("Equipment", "Description", e1.Id));

        var clear = await PutAsync($"/api/v1/equipment/{e1.Id}",
            $"{{\"equipmentCode\":\"EQ-001\",\"name\":\"{e1.Name}\",\"description\":null}}");
        Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
        var body = await ReadAsync<ApiEquipment>(clear);
        Assert.Null(body.Description);
        Assert.False(body.IsAvailable);

        Assert.True(await IsNullAsync("Equipment", "Description", e1.Id));     // fresh PostgreSQL read
        Assert.False(await DbRead.IsAvailableAsync(e1.Id));
        var rows = await DbRead.BorrowingsAsync();
        Assert.Equal(1, rows.Count(r => r.EquipmentId == e1.Id && r.Status == "Active"));
    }

    [Fact]
    public async Task Blank_protected_and_duplicate_updates_are_rejected_and_leave_rows_unchanged()
    {
        var students = await Client.StudentsByNumberAsync();
        var equipment = await Client.EquipmentByCodeAsync();
        var s1 = students["ST-100"];
        var e1 = equipment["EQ-001"];
        var before = await Db.SnapshotAsync();

        // Blank required fields -> 400 validation_failed
        await AssertErrorAsync(await PutAsync($"/api/v1/students/{s1.Id}",
            "{\"studentNumber\":\"  \",\"fullName\":\"X\",\"contact\":null}"), HttpStatusCode.BadRequest, "validation_failed");
        await AssertErrorAsync(await PutAsync($"/api/v1/students/{s1.Id}",
            "{\"studentNumber\":\"ST-100\",\"fullName\":\"\",\"contact\":null}"), HttpStatusCode.BadRequest, "validation_failed");
        await AssertErrorAsync(await PutAsync($"/api/v1/equipment/{e1.Id}",
            "{\"equipmentCode\":\"EQ-001\",\"name\":\"   \",\"description\":null}"), HttpStatusCode.BadRequest, "validation_failed");
        await AssertErrorAsync(await PutAsync($"/api/v1/equipment/{e1.Id}",
            "{\"equipmentCode\":\"\",\"name\":\"Camera\",\"description\":null}"), HttpStatusCode.BadRequest, "validation_failed");

        // Protected fields -> 400 invalid_request
        await AssertErrorAsync(await PutAsync($"/api/v1/equipment/{e1.Id}",
            "{\"equipmentCode\":\"EQ-001\",\"name\":\"Camera\",\"description\":\"x\",\"isAvailable\":true}"), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PutAsync($"/api/v1/students/{s1.Id}",
            "{\"studentNumber\":\"ST-100\",\"fullName\":\"X\",\"contact\":null,\"isEligible\":false}"), HttpStatusCode.BadRequest, "invalid_request");

        // Duplicates (exact, case and whitespace variants) -> 409
        await AssertErrorAsync(await PutAsync($"/api/v1/students/{s1.Id}",
            "{\"studentNumber\":\"st-200 \",\"fullName\":\"X\",\"contact\":null}"), HttpStatusCode.Conflict, "conflict");
        await AssertErrorAsync(await PutAsync($"/api/v1/equipment/{e1.Id}",
            "{\"equipmentCode\":\" eq-002\",\"name\":\"Camera\",\"description\":null}"), HttpStatusCode.Conflict, "conflict");

        // Fresh readback: nothing changed, availability and history intact
        Assert.Equal(before, await Db.SnapshotAsync());
        Assert.False(await DbRead.IsAvailableAsync(e1.Id));
    }
}
