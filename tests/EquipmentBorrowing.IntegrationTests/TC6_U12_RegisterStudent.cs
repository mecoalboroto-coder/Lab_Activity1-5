using System.Net;
using System.Net.Http.Json;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-U12 Register student (UC-12; BR-01-02,16,19; API-03,04)
public class TC6_U12_RegisterStudent : ApiTestBase
{
    [Fact]
    public async Task Registering_ST_500_returns_201_with_generated_ID_Location_default_eligible_and_a_durable_row()
    {
        var before = await DbReadPeople.StudentsAsync();
        Assert.Equal(4, before.Count);

        var post = await Client.PostAsJsonAsync("/api/v1/students",
            new { studentNumber = "ST-500", fullName = "Eli Reyes", contact = "eli.reyes@example.test" });

        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var created = await ReadAsync<ApiStudent>(post);
        Assert.True(created.Id > 0);
        Assert.Equal("ST-500", created.StudentNumber);
        Assert.Equal("Eli Reyes", created.FullName);
        Assert.Equal("eli.reyes@example.test", created.Contact);
        Assert.True(created.IsEligible); // default for a new student

        // Location header, then GET it (API-03)
        Assert.NotNull(post.Headers.Location);
        Assert.EndsWith($"/api/v1/students/{created.Id}", post.Headers.Location!.ToString());
        var get = await Client.GetAsync(post.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var fetched = await ReadAsync<ApiStudent>(get);
        Assert.Equal(created, fetched);

        // Fresh PostgreSQL readback: exactly one new durable student, others untouched
        var after = await DbReadPeople.StudentsAsync();
        Assert.Equal(5, after.Count);
        var row = Assert.Single(after, r => r.StudentNumber == "ST-500");
        Assert.Equal(created.Id, row.Id);
        Assert.Equal("Eli Reyes", row.Name);
        Assert.Equal("eli.reyes@example.test", row.Contact);
        Assert.True(row.IsAllowedToBorrow);
        Assert.Equal(before, after.Where(r => r.Id != created.Id).ToList());
        Assert.Equal(4, await Db.CountAsync("Borrowings")); // no borrowings created
    }
}
