using System.Net;
using System.Net.Http.Json;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U13 Update student (UC-13; BR-01-03,14,16,19; API-02,03,05,15)
public class TC6_U13_UpdateStudent : ApiTestBase
{
    private static (int Id, int StudentId, int EquipmentId, string Status, DateOnly Borrowed, DateOnly Due, DateOnly? Returned) Key(ApiBorrowing b)
        => (b.Id, b.StudentId, b.EquipmentId, b.Status, b.BorrowedDate, b.ExpectedReturnDate, b.ReturnedDate);

    [Fact]
    public async Task Updating_S1_changes_name_and_contact_but_keeps_identity_and_borrowing_relationships()
    {
        var students = await Client.StudentsByNumberAsync();
        var s1 = students["ST-100"];
        var studentsBefore = await DbReadPeople.StudentsAsync();
        var borrowingsBefore = await DbRead.BorrowingsAsync();

        // API-02: matching and non-matching search
        var hit = await Client.GetAsync("/api/v1/students?search=ST-100");
        Assert.Equal(HttpStatusCode.OK, hit.StatusCode);
        var found = Assert.Single(await ReadAsync<List<ApiStudent>>(hit));
        Assert.Equal(s1.Id, found.Id);

        var miss = await Client.GetAsync("/api/v1/students?search=ST-999");
        Assert.Equal(HttpStatusCode.OK, miss.StatusCode);
        Assert.Empty(await ReadAsync<List<ApiStudent>>(miss));

        // GET S1 and its history before the edit
        var getBefore = await Client.GetAsync($"/api/v1/students/{s1.Id}");
        Assert.Equal(HttpStatusCode.OK, getBefore.StatusCode);
        Assert.Equal("Ada Cruz", (await ReadAsync<ApiStudent>(getBefore)).FullName);
        var historyBefore = await ReadAsync<List<ApiBorrowing>>(await Client.GetAsync($"/api/v1/students/{s1.Id}/borrowings"));
        Assert.Equal(2, historyBefore.Count);

        // PUT changed name and contact
        var put = await Client.PutAsJsonAsync($"/api/v1/students/{s1.Id}",
            new { studentNumber = "ST-100", fullName = "Ada Cruz-Santos", contact = "ada.santos@example.test" });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var updated = await ReadAsync<ApiStudent>(put);
        Assert.Equal(s1.Id, updated.Id);
        Assert.Equal("ST-100", updated.StudentNumber);
        Assert.Equal("Ada Cruz-Santos", updated.FullName);
        Assert.Equal("ada.santos@example.test", updated.Contact);
        Assert.True(updated.IsEligible);

        // GET again and history again: same identity, same borrowings
        var getAfter = await ReadAsync<ApiStudent>(await Client.GetAsync($"/api/v1/students/{s1.Id}"));
        Assert.Equal(updated, getAfter);
        var historyAfterResponse = await Client.GetAsync($"/api/v1/students/{s1.Id}/borrowings");
        Assert.Equal(HttpStatusCode.OK, historyAfterResponse.StatusCode);
        var historyAfter = await ReadAsync<List<ApiBorrowing>>(historyAfterResponse);
        Assert.Equal(historyBefore.Select(Key).OrderBy(k => k.Id), historyAfter.Select(Key).OrderBy(k => k.Id));

        // Fresh PostgreSQL readback
        var studentsAfter = await DbReadPeople.StudentsAsync();
        var row = Assert.Single(studentsAfter, r => r.Id == s1.Id);
        Assert.Equal("ST-100", row.StudentNumber);
        Assert.Equal("Ada Cruz-Santos", row.Name);
        Assert.Equal("ada.santos@example.test", row.Contact);
        Assert.True(row.IsAllowedToBorrow);
        Assert.Equal(studentsBefore.Where(r => r.Id != s1.Id).ToList(), studentsAfter.Where(r => r.Id != s1.Id).ToList());
        Assert.Equal(borrowingsBefore, await DbRead.BorrowingsAsync()); // active and returned foreign keys unchanged
    }
}
