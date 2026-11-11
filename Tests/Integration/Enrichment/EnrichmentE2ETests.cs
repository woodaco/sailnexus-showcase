#nullable enable
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SailNexus.DTOs.Common;
using SailNexus.Data;
using SailNexus.DTOs.Enrichment;
using SailNexus.Engines.Abstract;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using SailNexus.Services.Enrichment;
using SailNexus.Tests.Integration.Fixtures;
using Xunit;

namespace SailNexus.Tests.Integration.Enrichment;

/// <summary>
/// End-to-end coverage for the enrichment flow: HTTP POST -> pipeline
/// publishes request (via captured IEnrichmentTransport) -> simulated
/// Python response drives ResumeAsync -> moderation + approval -> final
/// persistence. Redis is replaced by a capture fake so the full wire shape
/// is exercised without a broker dependency.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class EnrichmentE2ETests : IClassFixture<EnrichmentE2ETests.Factory>, IAsyncLifetime
{
    public sealed class CapturingTransport : IEnrichmentTransport
    {
        public List<EnrichmentRequestPayload> Requests { get; } = new();

        public Task PublishRequestAsync(EnrichmentRequestPayload payload, CancellationToken ct)
        {
            lock (Requests) Requests.Add(payload);
            return Task.CompletedTask;
        }
    }

    public sealed class RecordingHangfireClient : IBackgroundJobClient
    {
        public List<Job> Enqueued { get; } = new();

        public string Create(Job job, IState state)
        {
            lock (Enqueued) Enqueued.Add(job);
            return Guid.NewGuid().ToString();
        }

        public bool ChangeState(string jobId, IState state, string expectedState) => true;
    }

    public sealed class Factory : TestWebApplicationFactory
    {
        public CapturingTransport Transport { get; } = new();
        public RecordingHangfireClient Hangfire { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                // Swap in the capturing transport so we can assert what was
                // "XADD'd" without needing a real Redis instance.
                var toRemove = services.Where(d => d.ServiceType == typeof(IEnrichmentTransport)).ToList();
                foreach (var d in toRemove) services.Remove(d);
                services.AddSingleton<IEnrichmentTransport>(Transport);

                // Replace the Mock<IBackgroundJobClient> registered by the
                // base factory with a recording variant so we can observe
                // (and manually drive) what the manager enqueues.
                var hangfireRemove = services.Where(d => d.ServiceType == typeof(IBackgroundJobClient)).ToList();
                foreach (var d in hangfireRemove) services.Remove(d);
                services.AddSingleton<IBackgroundJobClient>(Hangfire);

                // The DescriptionStage calls ILLMEngine.GenerateTextAsync. The
                // integration test stack does not run a local LLM server, and
                // this test isn't about prose generation — it's about the
                // moderation gate. Stub the engine so DescriptionStage produces
                // a deterministic non-empty string and the pipeline can reach
                // PersistenceStage.
                var llmRemove = services.Where(d => d.ServiceType == typeof(ILLMEngine)).ToList();
                foreach (var d in llmRemove) services.Remove(d);
                var llmMock = new Mock<ILLMEngine>();
                llmMock.Setup(e => e.GenerateTextAsync(
                        It.IsAny<string>(),
                        It.IsAny<int>(),
                        It.IsAny<float>(),
                        It.IsAny<CancellationToken>()))
                    .ReturnsAsync("A classic 1985 Catalina 27 cruising sloop. Reliable family weekender with proven coastal performance.");
                services.AddSingleton<ILLMEngine>(llmMock.Object);
            });
        }
    }

    private readonly Factory _factory;
    private readonly HttpClient _adminClient;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Double-submit CSRF cookie for the test client.</summary>

    public EnrichmentE2ETests(Factory factory)
    {
        _factory = factory;
        _adminClient = _factory.CreateAdminClient();
    }

    /// <summary>
    /// Ensures the admin client carries a valid double-submit CSRF cookie+header.
    /// The middleware checks XSRF-TOKEN (cookie) == X-XSRF-TOKEN (header).
    /// We issue one via a GET, then echo it on every subsequent POST/PUT/DELETE/PATCH.
    /// </summary>
    public async Task InitializeAsync()
    {
        await _factory.SeedTestDataAsync();
        // Reset per-test captures.
        lock (_factory.Transport.Requests) _factory.Transport.Requests.Clear();
        lock (_factory.Hangfire.Enqueued) _factory.Hangfire.Enqueued.Clear();
    }

    public Task DisposeAsync()
    {
        _adminClient.Dispose();
        return Task.CompletedTask;
    }

    private static async Task<T> PollUntilAsync<T>(
        Func<Task<T?>> probe,
        Func<T, bool> predicate,
        TimeSpan timeout,
        string description) where T : class
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var v = await probe();
            if (v is not null && predicate(v)) return v;
            await Task.Delay(50);
        }
        throw new TimeoutException($"Timed out waiting for: {description}");
    }

    [Fact]
    public async Task FullEnrichmentFlow_PublishesRequest_RequiresModeration_AndCompletesOnApproval()
    {
        // 1. Seed a BoatListing.
        int listingId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var listing = new BoatListing
            {
                Title = "1985 Catalina 27",
                SourceUrl = "https://example.com/listing-e2e-1",
                Source = "E2ETest",
                Make = "Catalina",
                Model = "27",
                Year = 1985,
                Price = 15000m,
            };
            db.BoatListings.Add(listing);
            await db.SaveChangesAsync();
            listingId = listing.Id;
        }

        // 2. POST /api/boatenrichment/jobs as an admin.
        var startReq = new StartEnrichmentRunRequest(
            Scope: EnrichmentScope.Listing,
            Make: "Catalina",
            Model: "27",
            Year: 1985,
            BoatId: null,
            BoatListingId: listingId,
            Priority: EnrichmentPriority.Normal,
            ForceRefresh: false);

        var createResp = await _adminClient.PostAsJsonAsync("/api/boatenrichment/jobs", startReq);
        var createBody = await createResp.Content.ReadAsStringAsync();
        Assert.True(
            createResp.StatusCode == HttpStatusCode.Created,
            $"POST /api/boatenrichment/jobs should return 201 Created for a new listing-scope job; got {(int)createResp.StatusCode} {createResp.StatusCode}. Body: {createBody}");
        var createdDto = (await createResp.Content.ReadFromJsonAsync<ApiResponse<BoatEnrichmentJobDto>>(JsonOptions))?.Data;
        Assert.True(createdDto is not null, "Created response body must deserialize to BoatEnrichmentJobDto (controller contract)");
        Assert.True(
            createdDto!.Status == EnrichmentStatus.Queued,
            $"Newly created enrichment job must start in Queued status before pipeline runs; got {createdDto.Status}");
        var jobId = createdDto.Id;

        // 3. The manager enqueues to Hangfire — drive the pipeline manually
        // to mirror what the worker would do in production. (The factory's
        // base Hangfire mock never actually executes enqueued jobs.)
        Assert.True(
            _factory.Hangfire.Enqueued.Count > 0,
            "Manager.StartAsync must enqueue at least one Hangfire job to drive the pipeline; recording client saw none");

        using (var scope = _factory.Services.CreateScope())
        {
            var pipeline = scope.ServiceProvider.GetRequiredService<IBoatEnrichmentPipeline>();
            await pipeline.ExecuteAsync(jobId, CancellationToken.None);
        }

        // 4. Bounded poll for the SpecResolutionStage to have published a request.
        var captured = await PollUntilAsync(
            probe: () => Task.FromResult<List<EnrichmentRequestPayload>?>(
                _factory.Transport.Requests.ToList()),
            predicate: list => list.Any(r => r.JobId == jobId),
            timeout: TimeSpan.FromSeconds(5),
            description: "transport XADD of enrichment request");

        var requestPayload = captured.Single(r => r.JobId == jobId);
        Assert.True(
            requestPayload.Make == "Catalina",
            $"Published EnrichmentRequestPayload.Make must round-trip the StartEnrichmentRunRequest.Make; expected 'Catalina', got '{requestPayload.Make}'");
        Assert.True(
            requestPayload.Model == "27",
            $"Published EnrichmentRequestPayload.Model must round-trip the StartEnrichmentRunRequest.Model; expected '27', got '{requestPayload.Model}'");
        Assert.True(
            requestPayload.Scope == EnrichmentScope.Listing,
            $"Listing-scope job must publish Scope=Listing on the wire; got {requestPayload.Scope}");
        Assert.True(
            requestPayload.CaptureDom,
            "listing-scope enrichment requests must set CaptureDom=true so the Python worker persists DOM for moderation review");
        Assert.False(
            string.IsNullOrWhiteSpace(requestPayload.CorrelationId),
            "Every published enrichment request must carry a non-empty CorrelationId so the result envelope can be matched back to the job");

        // 5. Simulate the Python service producing 2 matches (mirrors what
        // the EnrichmentResultsConsumer would do after XREADGROUP). Feed
        // the payload directly into pipeline.ResumeAsync.
        var topMatch = new SailboatDataMatchDto(
            Id: 0,
            CanonicalName: "Catalina 27 Standard",
            SourceUrl: "https://sailboatdata.com/sailboat/catalina-27",
            SourceSlug: "catalina-27",
            Confidence: 0.97,
            Rank: 1,
            Specs: new SailboatDataSpecs(
                LengthOverallFt: 26.83m, LengthWaterlineFt: 21.83m, BeamFt: 8.83m,
                DraftFt: 4.0m, DisplacementLbs: 6350m, BallastLbs: 2700m,
                SailAreaSqFt: 340m, HullType: "Monohull", RigType: "Masthead Sloop",
                Designer: "Frank Butler", Builder: "Catalina Yachts",
                FirstYearBuilt: 1971, LastYearBuilt: 1991),
            DomCaptureId: null);
        var lowMatch = new SailboatDataMatchDto(
            Id: 0,
            CanonicalName: "Catalina 270",
            SourceUrl: "https://sailboatdata.com/sailboat/catalina-270",
            SourceSlug: "catalina-270",
            Confidence: 0.41,
            Rank: 2,
            Specs: new SailboatDataSpecs(
                LengthOverallFt: 26.83m, null, 8.83m, 4.0m, 6350m, 2700m, 340m,
                null, null, null, null, null, null),
            DomCaptureId: null);

        var resultPayload = new EnrichmentResultPayload(
            CorrelationId: requestPayload.CorrelationId,
            JobId: jobId,
            Outcome: EnrichmentOutcome.Success,
            Matches: new[] { topMatch, lowMatch },
            FailureReason: null);

        using (var scope = _factory.Services.CreateScope())
        {
            var pipeline = scope.ServiceProvider.GetRequiredService<IBoatEnrichmentPipeline>();
            await pipeline.ResumeAsync(jobId, resultPayload, CancellationToken.None);
        }

        // 6. Poll the GET endpoint until moderation is required.
        var moderationDto = await PollUntilAsync(
            probe: async () =>
            {
                var resp = await _adminClient.GetAsync($"/api/boatenrichment/jobs/{jobId}");
                return resp.IsSuccessStatusCode
                    ? (await resp.Content.ReadFromJsonAsync<ApiResponse<BoatEnrichmentJobDto>>(JsonOptions))?.Data
                    : null;
            },
            predicate: dto => dto.Status == EnrichmentStatus.AwaitingModeration
                              && dto.Moderation == ModerationStatus.Pending,
            timeout: TimeSpan.FromSeconds(5),
            description: "job to reach AwaitingModeration");

        Assert.True(
            moderationDto.MatchCount == 2,
            $"Moderation job must surface both candidate matches (top + low confidence) to the admin UI; expected MatchCount=2, got {moderationDto.MatchCount}");

        // 7. Approve with the top (high-confidence) match.
        int topMatchDbId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            topMatchDbId = await db.BoatEnrichmentJobs
                .Where(j => j.Id == jobId)
                .SelectMany(j => j.Matches)
                .OrderByDescending(m => m.ConfidenceScore)
                .Select(m => m.Id)
                .FirstAsync();
        }

        var approveReq = new ApproveEnrichmentMatchRequest(topMatchDbId, "approved by test");
        var approveResp = await _adminClient.PostAsJsonAsync(
            $"/api/boatenrichment/jobs/{jobId}/approve", approveReq);
        var approveBody = await approveResp.Content.ReadAsStringAsync();
        Assert.True(
            approveResp.StatusCode == HttpStatusCode.OK,
            $"POST /api/boatenrichment/jobs/{{id}}/approve with a valid matchId must return 200 OK; got {(int)approveResp.StatusCode} {approveResp.StatusCode}. Body: {approveBody}");

        // Approval re-enqueues the pipeline via Hangfire — drive it again.
        using (var scope = _factory.Services.CreateScope())
        {
            var pipeline = scope.ServiceProvider.GetRequiredService<IBoatEnrichmentPipeline>();
            await pipeline.ExecuteAsync(jobId, CancellationToken.None);
        }

        // 8. Poll until Completed.
        var finalDto = await PollUntilAsync(
            probe: async () =>
            {
                var resp = await _adminClient.GetAsync($"/api/boatenrichment/jobs/{jobId}");
                return resp.IsSuccessStatusCode
                    ? (await resp.Content.ReadFromJsonAsync<ApiResponse<BoatEnrichmentJobDto>>(JsonOptions))?.Data
                    : null;
            },
            predicate: dto => dto.Status == EnrichmentStatus.Completed,
            timeout: TimeSpan.FromSeconds(5),
            description: "job to reach Completed");

        // 9. Verify DB state — listing linked to a Boat, Boat.LastEnriched set.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var listing = await db.BoatListings
                .Include(l => l.Boat)
                .SingleAsync(l => l.Id == listingId);
            Assert.True(
                listing.BoatId is not null,
                "After approval+completion, the seeded BoatListing must be linked to a canonical Boat (BoatListing.BoatId set by persistence stage)");
            Assert.True(
                listing.Boat is not null,
                "BoatListing.Boat navigation must load the canonical Boat row created/matched during persistence");
            Assert.True(
                listing.Boat!.LastEnriched is not null,
                "Boat.LastEnriched must be stamped by the persistence stage on successful enrichment");
            var ageMinutes = (DateTime.UtcNow - listing.Boat.LastEnriched!.Value).TotalMinutes;
            Assert.True(
                ageMinutes < 5,
                $"Boat.LastEnriched must be set to ~now during this test run (within 5min); actual age = {ageMinutes:F2}min — possible clock drift or stale value");
        }
    }
}
