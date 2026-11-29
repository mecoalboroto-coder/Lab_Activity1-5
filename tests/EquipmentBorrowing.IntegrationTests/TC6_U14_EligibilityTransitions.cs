using System.Net;
using System.Net.Http.Json;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U14 Eligibility transitions (UC-14; BR-04,08,13-14,19; API-06,10,12)
public class TC6_U14_EligibilityTransitions : ApiTestBase
{
    private Task<HttpResponseMessage> SetEligibilityAsync(int studentId, bool eligible)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/students/{studentId}/eligibility")
        {
            Content = JsonContent.Create(new { isEligible = eligible })
        };
        return Client.SendAsync(request);
    }

    [Fact]
    public async Task Restrict_S1_then_issue_is_refused_return_still_works_then_permit_and_issue_succeeds()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s1 = students["ST-100"];
        var e1 = equipment["EQ-001"];
        var e2 = equipment["EQ-002"];
        var rows0 = await DbRead.BorrowingsAsync();
        var originalLoan = rows0.Single(r => r.EquipmentId == e1.Id);

        // 1. Restrict S1: 200, original loan survives
        var restrict = await SetEligibilityAsync(s1.Id, false);
        Assert.Equal(HttpStatusCode.OK, restrict.StatusCode);
        Assert.False((await ReadAsync<ApiStudent>(restrict)).IsEligible);
        var studentRow = Assert.Single(await DbReadPeople.StudentsAsync(), r => r.Id == s1.Id);
        Assert.False(studentRow.IsAllowedToBorrow);
        Assert.Equal(rows0, await DbRead.BorrowingsAsync());
        Assert.False(await DbRead.IsAvailableAsync(e1.Id));

        // 2. Attempt to issue E2 to restricted S1: 409, no new loan, E2 untouched
        var snapshotRestricted = await Db.SnapshotAsync();
        var refused = await Client.PostAsJsonAsync("/api/v1/borrowings",
            new { studentId = s1.Id, equipmentId = e2.Id, expectedReturnDate = "2026-11-12" });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(rows0, await DbRead.BorrowingsAsync());
        Assert.True(await DbRead.IsAvailableAsync(e2.Id));
        Assert.Equal(snapshotRestricted, await Db.SnapshotAsync());

        // 3. Return E1 while restricted: allowed, history retained
        var ret = await Client.PostAsJsonAsync($"/api/v1/borrowings/{originalLoan.Id}/return", new { });
        Assert.Equal(HttpStatusCode.OK, ret.StatusCode);
        var afterReturn = await DbRead.BorrowingsAsync();
        Assert.Equal(4, afterReturn.Count);
        var returnedRow = Assert.Single(afterReturn, r => r.Id == originalLoan.Id);
        Assert.Equal("Returned", returnedRow.Status);
        Assert.Equal(new DateOnly(2026, 11, 10), returnedRow.ReturnedAt);
        Assert.True(await DbRead.IsAvailableAsync(e1.Id));

        // 4. Permit S1
        var permit = await SetEligibilityAsync(s1.Id, true);
        Assert.Equal(HttpStatusCode.OK, permit.StatusCode);
        Assert.True((await ReadAsync<ApiStudent>(permit)).IsEligible);
        Assert.True(Assert.Single(await DbReadPeople.StudentsAsync(), r => r.Id == s1.Id).IsAllowedToBorrow);

        // 5. Issue E2 to S1 again: 201 and persisted
        var issued = await Client.PostAsJsonAsync("/api/v1/borrowings",
            new { studentId = s1.Id, equipmentId = e2.Id, expectedReturnDate = "2026-11-12" });
        Assert.Equal(HttpStatusCode.Created, issued.StatusCode);
        var created = await ReadAsync<ApiBorrowing>(issued);
        var finalRows = await DbRead.BorrowingsAsync();
        Assert.Equal(5, finalRows.Count);
        var newRow = Assert.Single(finalRows, r => r.Id == created.Id);
        Assert.Equal(s1.Id, newRow.StudentId);
        Assert.Equal(e2.Id, newRow.EquipmentId);
        Assert.Equal("Active", newRow.Status);
        Assert.False(await DbRead.IsAvailableAsync(e2.Id));
        Assert.Contains(finalRows, r => r.Id == originalLoan.Id && r.Status == "Returned"); // history survives
    }
}
