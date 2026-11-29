using System.Net;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U07 Student history (UC-07; BR-14,19; API-03,15)
public class TC6_U07_StudentHistory : ApiTestBase
{
    private sealed record ErrorBody(string Code, string Message);

    [Fact]
    public async Task S1_history_has_active_E1_and_returned_E3_only()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s1 = students["ST-100"];
        var before = await Db.SnapshotAsync();

        var response = await Client.GetAsync($"/api/v1/students/{s1.Id}/borrowings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rows = (await ReadAsync<List<ApiBorrowing>>(response)).OrderBy(b => b.BorrowedDate).ToList();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(s1.Id, r.StudentId)); // no other student's records

        var e1 = rows.Single(r => r.EquipmentId == equipment["EQ-001"].Id);
        Assert.Equal("Active", e1.Status);
        Assert.Equal(new DateOnly(2026, 11, 1), e1.BorrowedDate);
        Assert.Equal(new DateOnly(2026, 11, 9), e1.ExpectedReturnDate);
        Assert.Null(e1.ReturnedDate);

        var e3 = rows.Single(r => r.EquipmentId == equipment["EQ-003"].Id);
        Assert.Equal("Returned", e3.Status);
        Assert.Equal(new DateOnly(2026, 11, 2), e3.BorrowedDate);
        Assert.Equal(new DateOnly(2026, 11, 12), e3.ExpectedReturnDate);
        Assert.Equal(new DateOnly(2026, 11, 8), e3.ReturnedDate);

        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task S4_with_no_borrowings_returns_200_and_an_empty_array()
    {
        var students = await Client.StudentsByNumberAsync();
        var before = await Db.SnapshotAsync();

        var response = await Client.GetAsync($"/api/v1/students/{students["ST-400"].Id}/borrowings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await ReadAsync<List<ApiBorrowing>>(response));
        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Missing_student_returns_404_with_a_safe_error_body()
    {
        var before = await Db.SnapshotAsync();

        var response = await Client.GetAsync("/api/v1/students/999999/borrowings");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await ReadAsync<ErrorBody>(response);
        Assert.Equal("not_found", error.Code);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Student_lookup_by_id_works_for_existing_and_missing_students()
    {
        var students = await Client.StudentsByNumberAsync();

        var found = await Client.GetAsync($"/api/v1/students/{students["ST-400"].Id}");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var student = await ReadAsync<ApiStudent>(found);
        Assert.Equal("ST-400", student.StudentNumber);
        Assert.Equal("Dani Ong", student.FullName);
        Assert.True(student.IsEligible);

        var missing = await Client.GetAsync("/api/v1/students/999999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
