using System.Net;
using System.Text;
using EquipmentBorrowing.Application.Exceptions;
using EquipmentBorrowing.Application.Interfaces;
using EquipmentBorrowing.Desktop.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EquipmentBorrowing.IntegrationTests;

// TC6-E07 Transport and uncertain outcome (UC-03,06; BR-18-19; API-10,11)
// Uses the desktop's real CampusApiClient (compiled from its original source) with controlled transports.
public class TC6_E07_TransportAndUncertainOutcome : ApiTestBase
{
    private static readonly DateOnly Due = new(2026, 11, 12);

    private sealed class RecordingHandler : DelegatingHandler
    {
        private readonly Func<HttpRequestMessage, Func<HttpRequestMessage, Task<HttpResponseMessage>>, Task<HttpResponseMessage>> _behaviour;
        public int Calls { get; private set; }

        public RecordingHandler(HttpMessageHandler? inner,
            Func<HttpRequestMessage, Func<HttpRequestMessage, Task<HttpResponseMessage>>, Task<HttpResponseMessage>> behaviour)
        {
            if (inner is not null) InnerHandler = inner;
            _behaviour = behaviour;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return _behaviour(request, r => base.SendAsync(r, ct));
        }
    }

    private sealed class ThrowingInjector : IFailureInjector
    {
        public int Calls { get; private set; }
        public void BeforeCommit() { Calls++; throw new InjectedFailureException(); }
    }

    private static CampusApiClient ClientOver(HttpMessageHandler handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/api/v1/") });

    [Fact]
    public async Task E07a_unreachable_API_gives_no_HTTP_response_handling_and_no_retry()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var before = await Db.SnapshotAsync();

        var handler = new RecordingHandler(null, (_, _) =>
            throw new HttpRequestException(HttpRequestError.ConnectionError, "simulated: connection refused"));
        var api = ClientOver(handler);

        var result = await api.CheckoutAsync(students["ST-400"].Id, new[] { equipment["EQ-002"].Id, equipment["EQ-006"].Id }, Due);

        Assert.False(result.Success);
        Assert.Equal(ApiErrorKind.Unreachable, result.Error);
        Assert.Contains("No HTTP response was received", result.Message);
        Assert.DoesNotContain("HTTP 500", result.Message);
        Assert.DoesNotContain("unknown", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, handler.Calls);                       // no automatic retry

        var read = await api.GetStudentsAsync();               // a read is also reported as unreachable
        Assert.Equal(ApiErrorKind.Unreachable, read.Error);
        Assert.Equal(2, handler.Calls);

        Assert.Equal(before, await Db.SnapshotAsync());        // nothing was sent, nothing changed
    }

    [Fact]
    public async Task E07b_reachable_API_with_controlled_fault_gives_a_received_500_and_no_partial_writes()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var before = await Db.SnapshotAsync();

        var injector = new ThrowingInjector();
        using var faulty = Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IFailureInjector>();
            s.AddSingleton<IFailureInjector>(injector);
        }));
        var handler = new RecordingHandler(faulty.Server.CreateHandler(), (req, forward) => forward(req));
        var api = ClientOver(handler);

        var result = await api.CheckoutAsync(students["ST-400"].Id, new[] { equipment["EQ-002"].Id, equipment["EQ-006"].Id }, Due);

        Assert.Equal(1, injector.Calls);                       // the fault was reached
        Assert.False(result.Success);
        Assert.Equal(ApiErrorKind.ServerError, result.Error);
        Assert.Contains("HTTP 500", result.Message);
        Assert.DoesNotContain("No HTTP response", result.Message);   // distinct from E07a
        Assert.DoesNotContain("Exception", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Npgsql", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, handler.Calls);                        // no automatic retry

        Assert.Equal(before, await Db.SnapshotAsync());        // fresh read: nothing written
    }

    [Fact]
    public async Task E07c_lost_acknowledgement_after_a_real_commit_is_reported_unknown_not_retried_and_verified_fresh()
    {
        var equipment = await Client.EquipmentByCodeAsync();
        var students = await Client.StudentsByNumberAsync();
        var s4 = students["ST-400"].Id;
        var e2 = equipment["EQ-002"].Id;
        var e6 = equipment["EQ-006"].Id;

        // Forward the request to the real API (the commit really happens), then lose the response.
        var handler = new RecordingHandler(Factory.Server.CreateHandler(), async (req, forward) =>
        {
            using var real = await forward(req);
            Assert.Equal(HttpStatusCode.Created, real.StatusCode);
            throw new HttpRequestException(HttpRequestError.ResponseEnded, "simulated: connection lost before the response arrived");
        });
        var api = ClientOver(handler);

        var result = await api.CheckoutAsync(s4, new[] { e2, e6 }, Due);

        Assert.False(result.Success);
        Assert.Equal(ApiErrorKind.OutcomeUnknown, result.Error);
        Assert.Contains("unknown", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("not retried", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, handler.Calls);                        // no automatic retry

        // The client cannot know; only a fresh independent PostgreSQL read can. Here both rows exist (all-or-none).
        var rows = await DbRead.BorrowingsAsync();
        Assert.Equal(6, rows.Count);
        Assert.Equal(2, rows.Count(r => r.StudentId == s4 && r.Status == "Active"));
        Assert.False(await DbRead.IsAvailableAsync(e2));
        Assert.False(await DbRead.IsAvailableAsync(e6));
    }

    [Fact]
    public async Task E07c_server_reported_outcome_unknown_body_maps_to_OutcomeUnknown_client_mapping_only()
    {
        var students = await Client.StudentsByNumberAsync();
        var equipment = await Client.EquipmentByCodeAsync();
        var before = await Db.SnapshotAsync();

        // Canned response: proves ONLY the client's mapping of code=outcome_unknown, not any database state.
        var handler = new RecordingHandler(null, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent(
                "{\"code\":\"outcome_unknown\",\"message\":\"The connection was lost while saving, so the result is unknown. The data was not retried.\"}",
                Encoding.UTF8, "application/json")
        }));
        var api = ClientOver(handler);

        var result = await api.CheckoutAsync(students["ST-400"].Id, new[] { equipment["EQ-002"].Id }, Due);

        Assert.Equal(ApiErrorKind.OutcomeUnknown, result.Error);
        Assert.NotEqual(ApiErrorKind.ServerError, result.Error);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(before, await Db.SnapshotAsync());
    }
}
