using System.Net;
using System.Net.Http.Json;
using EquipmentBorrowing.Application.Exceptions;
using EquipmentBorrowing.Application.Interfaces;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-E04 PostgreSQL rollback (UC-06; BR-12,15-16,18; API-11)
public class TC6_E04_PostgresRollback : ApiTestBase
{
    private sealed record ErrorBody(string Code, string Message);

    /// <summary>
    /// Replaces the injector. Runs after SaveChanges and before Commit. From a SECOND connection it tries to insert
    /// an active row for the same item: that must wait on the uncommitted row, so PostgreSQL reports a lock timeout (55P03).
    /// </summary>
    private sealed class ProbeInjector : IFailureInjector
    {
        private readonly int _studentId;
        private readonly int _equipmentId;
        private readonly bool _fail;

        public ProbeInjector(int studentId, int equipmentId, bool fail)
        { _studentId = studentId; _equipmentId = equipmentId; _fail = fail; }

        public int Calls { get; private set; }
        public string Observed { get; private set; } = "not reached";

        public void BeforeCommit()
        {
            Calls++;
            try
            {
                using var conn = new NpgsqlConnection(TestEnvironment.ConnectionString);
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText =
                    "SET lock_timeout = '1000ms'; " +
                    "INSERT INTO \"Borrowings\" (\"StudentId\", \"EquipmentId\", \"DateBorrowed\", \"ExpectedReturnDate\", \"ReturnedAt\", \"Status\") " +
                    $"VALUES ({_studentId}, {_equipmentId}, '2026-11-10', '2026-11-12', NULL, 'Active')";
                cmd.ExecuteNonQuery();
                Observed = "second connection INSERT succeeded (no uncommitted row was in flight)";
            }
            catch (PostgresException ex)
            {
                Observed = ex.SqlState ?? "unknown";
            }

            if (_fail)
                throw new InjectedFailureException();
        }
    }

    private HttpClient ClientWith(ProbeInjector probe)
    {
        var factory = Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IFailureInjector>();
            s.AddSingleton<IFailureInjector>(probe);
        }));
        return factory.CreateClient();
    }

    [Fact]
    public async Task Fault_after_write_and_before_commit_returns_safe_500_and_leaves_fresh_state_identical()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s4 = students["ST-400"].Id;
        var s1 = students["ST-100"].Id;
        var e2 = equipment["EQ-002"].Id;
        var e6 = equipment["EQ-006"].Id;

        var baseline = await Db.SnapshotAsync();
        var baselineRows = await DbRead.BorrowingsAsync();
        Assert.Equal(4, baselineRows.Count);
        Assert.True(await DbRead.IsAvailableAsync(e2));
        Assert.True(await DbRead.IsAvailableAsync(e6));

        var probe = new ProbeInjector(s1, e2, fail: true);
        using var faulty = ClientWith(probe);

        var response = await faulty.PostAsJsonAsync("/api/v1/checkout-requests",
            new { studentId = s4, equipmentIds = new[] { e2, e6 }, expectedReturnDate = "2026-11-12" });

        // The fault was reached exactly once, after a real uncommitted write
        Assert.Equal(1, probe.Calls);
        Assert.Equal("55P03", probe.Observed);

        // Safe 500
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        var body = await ReadAsync<ErrorBody>(new HttpResponseMessage { Content = new StringContent(text) });
        Assert.Equal("server_error", body.Code);
        Assert.False(string.IsNullOrWhiteSpace(body.Message));
        foreach (var leak in new[] { "Exception", "StackTrace", "Npgsql", "Host=", "Password", "InjectedFailure", "EquipmentBorrowing." })
            Assert.DoesNotContain(leak, text, StringComparison.OrdinalIgnoreCase);

        // Fresh independent connection: identical to baseline
        var rows = await DbRead.BorrowingsAsync();
        Assert.Equal(4, rows.Count);
        Assert.DoesNotContain(rows, r => r.EquipmentId == e2 || r.EquipmentId == e6);
        Assert.DoesNotContain(rows, r => r.StudentId == s4);
        Assert.True(await DbRead.IsAvailableAsync(e2));
        Assert.True(await DbRead.IsAvailableAsync(e6));
        Assert.Equal(baseline, await Db.SnapshotAsync());
    }

    [Fact]
    public async Task Control_same_probe_without_a_fault_commits_and_still_observes_the_uncommitted_write()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s4 = students["ST-400"].Id;
        var s1 = students["ST-100"].Id;
        var e2 = equipment["EQ-002"].Id;
        var e6 = equipment["EQ-006"].Id;

        var probe = new ProbeInjector(s1, e2, fail: false);
        using var client = ClientWith(probe);

        var response = await client.PostAsJsonAsync("/api/v1/checkout-requests",
            new { studentId = s4, equipmentIds = new[] { e2, e6 }, expectedReturnDate = "2026-11-12" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, probe.Calls);
        Assert.Equal("55P03", probe.Observed);

        var rows = await DbRead.BorrowingsAsync();
        Assert.Equal(6, rows.Count);
        Assert.False(await DbRead.IsAvailableAsync(e2));
        Assert.False(await DbRead.IsAvailableAsync(e6));
    }
}
