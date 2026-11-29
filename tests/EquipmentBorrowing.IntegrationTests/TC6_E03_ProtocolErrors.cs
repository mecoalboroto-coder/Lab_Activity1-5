using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-E03 Protocol errors (UC-03,06,09,12,15; BR-08-12,17-18; API-04,08,10,11,14)
public class TC6_E03_ProtocolErrors : ApiTestBase
{
    private sealed record ErrorBody(string Code, string Message);

    private Task<HttpResponseMessage> PostRawAsync(string url, string json)
        => Client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));

    private Task<HttpResponseMessage> PutRawAsync(string url, string json)
        => Client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));

    private Task<HttpResponseMessage> PatchRawAsync(string url, string json)
        => Client.SendAsync(new HttpRequestMessage(HttpMethod.Patch, url)
        { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    /// <summary>Asserts the status, the contract error code, and that the body leaks no internals.</summary>
    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        var body = JsonSerializer.Deserialize<ErrorBody>(text, Json)!;
        Assert.Equal(code, body.Code);
        Assert.False(string.IsNullOrWhiteSpace(body.Message));
        foreach (var leak in new[] { "Exception", "StackTrace", "Npgsql", "Host=", "Password", "System.", "EquipmentBorrowing." })
            Assert.DoesNotContain(leak, text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Malformed_JSON_and_empty_bodies_return_400_invalid_request()
    {
        var before = await Db.SnapshotAsync();

        await AssertErrorAsync(await PostRawAsync("/api/v1/students", "{ this is not json"), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PostRawAsync("/api/v1/students", ""), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PostRawAsync("/api/v1/students", "[]"), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PostRawAsync("/api/v1/equipment", "{\"equipmentCode\":"), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings", "not json at all"), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PostRawAsync("/api/v1/checkout-requests", "{"), HttpStatusCode.BadRequest, "invalid_request");

        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Invalid_missing_wrong_type_and_protected_fields_return_400()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s4 = students["ST-400"].Id;
        var e2 = equipment["EQ-002"].Id;
        var before = await Db.SnapshotAsync();

        // Business-input validation (400 validation_failed)
        await AssertErrorAsync(await PostRawAsync("/api/v1/students", "{\"studentNumber\":\"ST-900\"}"), HttpStatusCode.BadRequest, "validation_failed");
        await AssertErrorAsync(await PostRawAsync("/api/v1/students", "{\"studentNumber\":\"   \",\"fullName\":\"X\"}"), HttpStatusCode.BadRequest, "validation_failed");
        await AssertErrorAsync(await PostRawAsync("/api/v1/equipment", "{\"equipmentCode\":\"EQ-900\",\"name\":\"  \"}"), HttpStatusCode.BadRequest, "validation_failed");
        await AssertErrorAsync(await PostRawAsync("/api/v1/checkout-requests",
            $"{{\"studentId\":{s4},\"equipmentIds\":[{e2}],\"expectedReturnDate\":\"2026-11-12\"}}"), HttpStatusCode.BadRequest, "validation_failed");
        await AssertErrorAsync(await PostRawAsync("/api/v1/checkout-requests",
            $"{{\"studentId\":{s4},\"equipmentIds\":[{e2},{e2}],\"expectedReturnDate\":\"2026-11-12\"}}"), HttpStatusCode.BadRequest, "validation_failed");

        // Contract-shape errors (400 invalid_request)
        await AssertErrorAsync(await PostRawAsync("/api/v1/students", "{\"studentNumber\":123,\"fullName\":\"X\"}"), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PostRawAsync("/api/v1/students", "{\"studentNumber\":\"ST-901\",\"fullName\":\"X\",\"isEligible\":false}"), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PostRawAsync("/api/v1/equipment", "{\"equipmentCode\":\"EQ-901\",\"name\":\"X\",\"isAvailable\":false}"), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings",
            $"{{\"studentId\":{s4},\"expectedReturnDate\":\"2026-11-12\"}}"), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings",
            $"{{\"studentId\":\"abc\",\"equipmentId\":{e2},\"expectedReturnDate\":\"2026-11-12\"}}"), HttpStatusCode.BadRequest, "invalid_request");
        await AssertErrorAsync(await PatchRawAsync($"/api/v1/students/{s4}/eligibility", "{}"), HttpStatusCode.BadRequest, "invalid_request");

        // Invalid query parameters
        await AssertErrorAsync(await Client.GetAsync("/api/v1/equipment?available=maybe"), HttpStatusCode.BadRequest, "invalid_query");
        await AssertErrorAsync(await Client.GetAsync("/api/v1/borrowings?status=Lost"), HttpStatusCode.BadRequest, "invalid_query");
        await AssertErrorAsync(await Client.GetAsync("/api/v1/borrowings?sort=name"), HttpStatusCode.BadRequest, "invalid_query");
        await AssertErrorAsync(await Client.GetAsync("/api/v1/borrowings?direction=sideways"), HttpStatusCode.BadRequest, "invalid_query");
        await AssertErrorAsync(await Client.GetAsync("/api/v1/borrowings?search=" + new string('a', 201)), HttpStatusCode.BadRequest, "invalid_query");

        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Invalid_and_non_future_dates_return_400()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s4 = students["ST-400"].Id;
        var e2 = equipment["EQ-002"].Id;
        var before = await Db.SnapshotAsync();

        foreach (var badDate in new[] { "\"2026-13-45\"", "\"not-a-date\"", "20261112", "\"12/11/2026\"" })
        {
            await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings",
                $"{{\"studentId\":{s4},\"equipmentId\":{e2},\"expectedReturnDate\":{badDate}}}"),
                HttpStatusCode.BadRequest, "invalid_request");
        }

        // Well-formed but not later than the checkout date D (2026-11-10)
        foreach (var notLater in new[] { "2026-11-10", "2026-11-01" })
        {
            await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings",
                $"{{\"studentId\":{s4},\"equipmentId\":{e2},\"expectedReturnDate\":\"{notLater}\"}}"),
                HttpStatusCode.BadRequest, "validation_failed");
        }

        Assert.Equal(before, await Db.SnapshotAsync());
        Assert.True(await DbRead.IsAvailableAsync(e2));
    }

    [Fact]
    public async Task Missing_resources_return_404_not_found()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s4 = students["ST-400"].Id;
        var e2 = equipment["EQ-002"].Id;
        var before = await Db.SnapshotAsync();

        await AssertErrorAsync(await Client.GetAsync("/api/v1/students/999999"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await Client.GetAsync("/api/v1/equipment/999999"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await Client.GetAsync("/api/v1/borrowings/999999"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings/999999/return", "{}"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await PutRawAsync("/api/v1/students/999999",
            "{\"studentNumber\":\"ST-777\",\"fullName\":\"Nobody\",\"contact\":null}"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await PatchRawAsync("/api/v1/students/999999/eligibility", "{\"isEligible\":false}"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings",
            $"{{\"studentId\":999999,\"equipmentId\":{e2},\"expectedReturnDate\":\"2026-11-12\"}}"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings",
            $"{{\"studentId\":{s4},\"equipmentId\":999999,\"expectedReturnDate\":\"2026-11-12\"}}"), HttpStatusCode.NotFound, "not_found");

        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Unknown_routes_return_404_not_found()
    {
        var before = await Db.SnapshotAsync();

        await AssertErrorAsync(await Client.GetAsync("/api/v1/nothing"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await Client.GetAsync("/nothing"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await Client.GetAsync("/api/v1/students/abc"), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await Client.GetAsync("/api/v2/students"), HttpStatusCode.NotFound, "not_found");

        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Unsupported_methods_on_known_routes_return_405_method_not_allowed()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s4 = students["ST-400"].Id;
        var e2 = equipment["EQ-002"].Id;
        var before = await Db.SnapshotAsync();

        await AssertErrorAsync(await Client.DeleteAsync("/api/v1/students"), HttpStatusCode.MethodNotAllowed, "method_not_allowed");
        await AssertErrorAsync(await Client.DeleteAsync($"/api/v1/students/{s4}"), HttpStatusCode.MethodNotAllowed, "method_not_allowed");
        await AssertErrorAsync(await PutRawAsync("/api/v1/equipment", "{}"), HttpStatusCode.MethodNotAllowed, "method_not_allowed");
        await AssertErrorAsync(await Client.DeleteAsync($"/api/v1/equipment/{e2}"), HttpStatusCode.MethodNotAllowed, "method_not_allowed");
        await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings/1", "{}"), HttpStatusCode.MethodNotAllowed, "method_not_allowed");
        await AssertErrorAsync(await Client.GetAsync("/api/v1/checkout-requests"), HttpStatusCode.MethodNotAllowed, "method_not_allowed");
        await AssertErrorAsync(await PutRawAsync($"/api/v1/students/{s4}/eligibility", "{\"isEligible\":true}"), HttpStatusCode.MethodNotAllowed, "method_not_allowed");

        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Business_conflicts_return_409_conflict_and_change_nothing()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var returnedLoan = (await DbRead.BorrowingsAsync()).Single(r => r.Status == "Returned");
        var before = await Db.SnapshotAsync();

        // Item already borrowed (E1)
        await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings",
            $"{{\"studentId\":{students["ST-400"].Id},\"equipmentId\":{equipment["EQ-001"].Id},\"expectedReturnDate\":\"2026-11-12\"}}"),
            HttpStatusCode.Conflict, "conflict");

        // Ineligible student (S2)
        await AssertErrorAsync(await PostRawAsync("/api/v1/borrowings",
            $"{{\"studentId\":{students["ST-200"].Id},\"equipmentId\":{equipment["EQ-002"].Id},\"expectedReturnDate\":\"2026-11-12\"}}"),
            HttpStatusCode.Conflict, "conflict");

        // Returning an already returned borrowing
        await AssertErrorAsync(await PostRawAsync($"/api/v1/borrowings/{returnedLoan.Id}/return", "{}"),
            HttpStatusCode.Conflict, "conflict");

        // Duplicate registration
        await AssertErrorAsync(await PostRawAsync("/api/v1/students", "{\"studentNumber\":\"ST-100\",\"fullName\":\"Copy\"}"),
            HttpStatusCode.Conflict, "conflict");

        Assert.Equal(before, await Db.SnapshotAsync());
    }
}
