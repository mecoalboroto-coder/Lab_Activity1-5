using System.Net;
using System.Net.Http.Json;
using Npgsql;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-E01 Normalized uniqueness (UC-12-13,15-16; BR-01,03,05,07,16; API-04,05,08,09)
public class TC6_E01_NormalizedUniqueness : ApiTestBase
{
    [Fact]
    public async Task Student_number_case_and_whitespace_variants_are_rejected_with_409_and_change_nothing()
    {
        var students = await Client.StudentsByNumberAsync();
        var before = await Db.SnapshotAsync();

        foreach (var variant in new[] { "st-100", "  ST-100  ", "St-100", " st-100" })
        {
            var response = await Client.PostAsJsonAsync("/api/v1/students",
                new { studentNumber = variant, fullName = "Duplicate Person", contact = (string?)null });
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        // Update case (API-05): changing S4 to a variant of S3's number
        var put = await Client.PutAsJsonAsync($"/api/v1/students/{students["ST-400"].Id}",
            new { studentNumber = "st-300", fullName = "Dani Ong", contact = (string?)null });
        Assert.Equal(HttpStatusCode.Conflict, put.StatusCode);

        Assert.Equal(4, await Db.CountAsync("Students"));
        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Equipment_code_case_and_whitespace_variants_are_rejected_with_409_and_change_nothing()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var before = await Db.SnapshotAsync();

        foreach (var variant in new[] { "eq-001", " EQ-002 ", "Eq-003" })
        {
            var response = await Client.PostAsJsonAsync("/api/v1/equipment",
                new { equipmentCode = variant, name = "Duplicate Item", description = (string?)null });
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        // Update case (API-09): changing E6's code to a variant of E7's code
        var put = await Client.PutAsJsonAsync($"/api/v1/equipment/{equipment["EQ-006"].Id}",
            new { equipmentCode = "eq-007", name = "Tripod", description = (string?)null });
        Assert.Equal(HttpStatusCode.Conflict, put.StatusCode);

        Assert.Equal(7, await Db.CountAsync("Equipment"));
        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task PostgreSQL_itself_rejects_a_duplicate_student_number_that_bypasses_the_API()
    {
        var before = await Db.SnapshotAsync();

        var ex = await Assert.ThrowsAsync<PostgresException>(() => DbArrange.ExecuteAsync(
            "INSERT INTO \"Students\" (\"StudentNumber\", \"Name\", \"Contact\", \"IsAllowedToBorrow\") VALUES (' st-100 ', 'Direct Duplicate', NULL, TRUE)"));

        Assert.Equal("23505", ex.SqlState); // unique_violation
        Assert.Equal("UX_Students_StudentNumber_Normalized", ex.ConstraintName);
        Assert.Equal(4, await Db.CountAsync("Students"));
        Assert.Equal(before, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task PostgreSQL_itself_rejects_a_duplicate_equipment_identifier_that_bypasses_the_API()
    {
        var before = await Db.SnapshotAsync();

        var ex = await Assert.ThrowsAsync<PostgresException>(() => DbArrange.ExecuteAsync(
            "INSERT INTO \"Equipment\" (\"Identifier\", \"Name\", \"Description\", \"IsAvailable\") VALUES ('eq-001 ', 'Direct Duplicate', NULL, TRUE)"));

        Assert.Equal("23505", ex.SqlState);
        Assert.Equal("UX_Equipment_Identifier_Normalized", ex.ConstraintName);
        Assert.Equal(7, await Db.CountAsync("Equipment"));
        Assert.Equal(before, await Db.SnapshotAsync());
    }
}
