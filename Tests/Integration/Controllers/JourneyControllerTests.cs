using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Journey;
using SailNexus.Managers.Abstract;
using SailNexus.Tests.Integration.Fixtures;
using Xunit;

namespace SailNexus.Tests.Integration.Controllers;

/// <summary>
/// Integration tests for every <c>/api/journey/*</c> endpoint added in wave 5
/// commit 8de1871a (cursor-paginated voyage timeline). Drives the live HTTP
/// pipeline (auth, model binding, query-string parsing, controller filters,
/// serialization) with the real <see cref="SailNexus.Controllers.Journey.JourneyController"/>.
///
/// The single collaborator — <see cref="IJourneyManager"/> — is replaced with
/// a Moq double so we can exercise the full controller surface (cursor pagination,
/// date-range filter, summary bootstrap, milestones / insights / thread smoke
/// checks) without standing up the journey collector graph or seeding rows
/// across half a dozen entity tables.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public class JourneyControllerTests
    : IClassFixture<JourneyControllerTests.JourneyFactory>, IAsyncLifetime
{
    private const string TestUserId = "test-user-id";

    private readonly JourneyFactory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public JourneyControllerTests(JourneyFactory factory)
    {
        _factory = factory;
        _factory.ResetMocks();
        _client = _factory.CreateAuthenticatedClient(TestUserId);
    }

    public Task InitializeAsync() => _factory.SeedTestDataAsync();

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    // ============================================================
    // 1. GET /api/journey?cursor=<base64>&limit=20 — paginated events
    //    with non-null next cursor when more pages remain.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetJourney_WithCursorAndLimit_ReturnsPagedEventsAndNextCursor()
    {
        // Server clamps limit to [1, 200] but otherwise honors it. Build a
        // synthetic next-cursor in the documented format (base64 of
        // "{ticks}:{eventId}") so the assertion proves the response surface.
        var pageOneCursor = BuildCursor(DateTime.UtcNow.AddDays(-1), "boat:42");

        JourneyQuery? captured = null;
        _factory.JourneyManager
            .Setup(m => m.GetJourneyAsync(TestUserId, It.IsAny<JourneyQuery>(), It.IsAny<CancellationToken>()))
            .Callback<string, JourneyQuery, CancellationToken>((_, q, _) => captured = q)
            .ReturnsAsync(new JourneyResponse
            {
                Items = BuildEvents(20),
                NextCursor = pageOneCursor,
                TotalCount = 250
            });

        // Caller passes a previously-issued cursor verbatim — same shape.
        var inboundCursor = BuildCursor(DateTime.UtcNow.AddDays(-2), "boat:9");
        var response = await _client.GetAsync(
            $"/api/journey?cursor={Uri.EscapeDataString(inboundCursor)}&limit=20");

        var rawBodyForOk = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"GET /api/journey?cursor=...&limit=20 must return 200 OK; got {(int)response.StatusCode} {response.StatusCode}. Body: {rawBodyForOk}");
        var body = JsonSerializer.Deserialize<ApiResponse<JourneyResponse>>(rawBodyForOk, JsonOptions);
        Assert.True(body is not null,
            "ApiResponse<JourneyResponse> failed to deserialize from /api/journey body — likely a contract drift between controller serialization and DTO shape.");
        Assert.True(body!.Success, $"ApiResponse.Success must be true on 200; envelope: {body.Message}");
        Assert.True(body.Data is not null,
            $"ApiResponse.Data must be populated on 200 OK from /api/journey; got null Data with Success={body.Success}, Message={body.Message}.");
        Assert.True(body.Data!.Items.Count == 20,
            $"Mid-feed page must surface all 20 mocked events to the client; got {body.Data.Items.Count}. The controller may be silently truncating or filtering items.");
        Assert.False(string.IsNullOrEmpty(body.Data.NextCursor),
            "Mid-feed responses must populate NextCursor so the client can request page 2.");
        Assert.True(body.Data.NextCursor == pageOneCursor,
            $"NextCursor must round-trip the manager's value verbatim so the client can resume pagination; expected '{pageOneCursor}', got '{body.Data.NextCursor}'.");

        // The controller must thread the inbound cursor + limit straight
        // through to the manager; otherwise pagination silently breaks.
        Assert.True(captured is not null,
            "JourneyManager.GetJourneyAsync was never invoked — the controller is short-circuiting before reaching the manager (auth filter, model binding, or routing failure).");
        Assert.True(captured!.Cursor == inboundCursor,
            $"Controller must forward the inbound ?cursor= query param verbatim to JourneyManager; expected '{inboundCursor}', got '{captured.Cursor}'. Cursor pagination is broken.");
        Assert.True(captured.Limit == 20,
            $"Controller must forward the inbound ?limit=20 verbatim to JourneyManager; got Limit={captured.Limit}. Pagination size is being mutated server-side.");
    }

    // ============================================================
    // 2. End-of-feed: manager returns null next-cursor → response
    //    surfaces null/empty so the frontend can stop paginating.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetJourney_AtEndOfFeed_ReturnsNullNextCursor()
    {
        _factory.JourneyManager
            .Setup(m => m.GetJourneyAsync(TestUserId, It.IsAny<JourneyQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new JourneyResponse
            {
                Items = BuildEvents(3),
                NextCursor = null,
                TotalCount = 3
            });

        var response = await _client.GetAsync("/api/journey?limit=20");

        var rawEndBody = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"GET /api/journey at end-of-feed must return 200 OK with an empty NextCursor (not a 4xx); got {(int)response.StatusCode} {response.StatusCode}. Body: {rawEndBody}");
        var body = JsonSerializer.Deserialize<ApiResponse<JourneyResponse>>(rawEndBody, JsonOptions);
        Assert.True(body is not null,
            "ApiResponse<JourneyResponse> failed to deserialize at end-of-feed — controller envelope shape regressed.");
        Assert.True(body!.Data is not null,
            $"End-of-feed response must still carry a Data payload (with empty NextCursor); got null Data, Success={body.Success}, Message={body.Message}.");
        Assert.True(body.Data!.Items.Count == 3,
            $"End-of-feed page must surface all 3 mocked events; got {body.Data.Items.Count}. Controller is dropping items at the tail of the feed.");
        // (continued after Items count — see message on NextCursor below)
        Assert.True(string.IsNullOrEmpty(body.Data.NextCursor),
            "End-of-feed responses must serialize NextCursor as null/empty so the client stops paginating.");
    }

    // ============================================================
    // 3. Date-range filter: ?since=&until= must be parsed and forwarded
    //    to the manager so events outside the window are excluded.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetJourney_WithSinceAndUntil_ForwardsDateRangeAndExcludesOutsideEvents()
    {
        var since = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var until = new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Utc);

        // Inside-window events (returned by the mock — proves the manager
        // result flows through serialization unchanged).
        var insideOne = BuildEvent("boat:1", new DateTime(2025, 1, 10, 12, 0, 0, DateTimeKind.Utc));
        var insideTwo = BuildEvent("boat:2", new DateTime(2025, 1, 20, 12, 0, 0, DateTimeKind.Utc));

        JourneyQuery? captured = null;
        _factory.JourneyManager
            .Setup(m => m.GetJourneyAsync(TestUserId, It.IsAny<JourneyQuery>(), It.IsAny<CancellationToken>()))
            .Callback<string, JourneyQuery, CancellationToken>((_, q, _) => captured = q)
            .ReturnsAsync(new JourneyResponse
            {
                Items = new List<JourneyEvent> { insideOne, insideTwo },
                NextCursor = null,
                TotalCount = 2
            });

        var url = $"/api/journey?since={since:o}&until={until:o}&limit=50";
        var response = await _client.GetAsync(url);

        var rawRangeBody = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"GET /api/journey with ?since=&until= must return 200 OK; got {(int)response.StatusCode} {response.StatusCode}. Body: {rawRangeBody}. Likely a model-binder failure on ISO-8601 round-trip parsing.");
        var body = JsonSerializer.Deserialize<ApiResponse<JourneyResponse>>(rawRangeBody, JsonOptions);
        Assert.True(body is not null,
            "Date-range query must return a deserializable ApiResponse<JourneyResponse>; got null body.");
        Assert.True(body!.Data is not null,
            $"Date-range query must populate Data with the in-window events; got null Data, Success={body.Success}, Message={body.Message}.");

        // (a) Controller forwards the parsed date window verbatim.
        Assert.True(captured is not null,
            "JourneyManager.GetJourneyAsync was not invoked for the date-range query — query-string binding for since/until likely failed (model-binder error, culture parse, or filter rejected).");
        Assert.True(captured!.Since == since,
            $"Controller must forward ?since= verbatim to JourneyManager; expected {since:o}, got {captured.Since:o}. Date-range filtering on the timeline is silently broken.");
        Assert.True(captured.Until == until,
            $"Controller must forward ?until= verbatim to JourneyManager; expected {until:o}, got {captured.Until:o}. Date-range filtering on the timeline is silently broken.");
        // If either of the above fail, the controller is dropping query-string
        // date binding — date-range filtering on the timeline silently breaks.

        // (b) Every returned event is inside [since, until). The mock controls
        //     this directly; the assertion guards against any future controller
        //     mutation that might swallow or reshape the page.
        Assert.All(body.Data!.Items, e =>
        {
            Assert.True(e.Timestamp >= since, $"Event {e.Id} at {e.Timestamp:o} predates since={since:o}");
            Assert.True(e.Timestamp < until, $"Event {e.Id} at {e.Timestamp:o} exceeds until={until:o}");
        });
        Assert.True(body.Data.Items.Count == 2,
            $"Date-range query must surface both in-window events; got {body.Data.Items.Count}. The controller is filtering items it shouldn't, or the mock plumbing regressed.");
    }

    // ============================================================
    // 4. /api/journey/summary — one-shot bootstrap shape (events,
    //    threads, milestones, stages, insights, current stage).
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetSummary_ReturnsBootstrapShapeWithAllSections()
    {
        var summary = new JourneySummary
        {
            Events = BuildEvents(5),
            Threads = new List<JourneyThread>
            {
                new() { ThreadKey = "boat:42", ThreadKind = "boat", Title = "Hunter 36", EventCount = 4 }
            },
            Milestones = new List<JourneyMilestone>
            {
                new()
                {
                    Code = "first_pursuit",
                    Name = "First Pursuit",
                    Description = "You moved a boat to Pursuing.",
                    Rarity = JourneyMilestoneRarity.Uncommon,
                    IsUnlocked = true,
                    Progress = 1,
                    Target = 1
                }
            },
            Stages = new List<JourneyStage>
            {
                new() { Code = JourneyStageCode.Dreaming, Name = "Dreaming", IsActive = false, IsReached = true },
                new() { Code = JourneyStageCode.Exploring, Name = "Exploring", IsActive = true, IsReached = true }
            },
            Insights = new JourneyInsights
            {
                TotalEvents = 5,
                PortsVisited = 2,
                NarrativeLines = new List<string> { "You favor weekday afternoons." },
                CategoryCounts = new Dictionary<string, int> { ["Sighting"] = 3, ["Interest"] = 2 }
            },
            CurrentStage = JourneyStageCode.Exploring
        };

        _factory.JourneyManager
            .Setup(m => m.GetSummaryAsync(TestUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(summary);

        var response = await _client.GetAsync("/api/journey/summary");

        var rawSummaryBody = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"GET /api/journey/summary must return 200 OK on bootstrap; got {(int)response.StatusCode} {response.StatusCode}. Body: {rawSummaryBody}");
        var body = JsonSerializer.Deserialize<ApiResponse<JourneySummary>>(rawSummaryBody, JsonOptions);
        Assert.True(body is not null,
            "ApiResponse<JourneySummary> failed to deserialize from /api/journey/summary — bootstrap envelope shape regressed.");
        Assert.True(body!.Success, $"Bootstrap summary must succeed; envelope message: {body.Message}");
        Assert.True(body.Data is not null,
            $"Bootstrap /api/journey/summary must populate Data on 200 OK; got null Data, Message={body.Message}.");

        var data = body.Data!;
        Assert.True(data.Events.Count == 5,
            $"Summary must surface all 5 seeded events to the bootstrap payload; got {data.Events.Count}. Events list is being truncated en route.");
        Assert.Single(data.Threads);
        Assert.True(data.Threads[0].ThreadKey == "boat:42",
            $"Summary must round-trip the seeded thread key 'boat:42'; got '{data.Threads[0].ThreadKey}'. Thread serialization regressed.");
        Assert.Single(data.Milestones);
        Assert.True(data.Milestones[0].Code == "first_pursuit",
            $"Summary must round-trip the seeded milestone Code 'first_pursuit'; got '{data.Milestones[0].Code}'.");
        Assert.True(data.Milestones[0].IsUnlocked,
            "Seeded 'first_pursuit' milestone arrived unlocked from the manager — IsUnlocked must serialize through.");
        Assert.True(data.Stages.Count == 2,
            $"Summary must surface both seeded stages (Dreaming reached + Exploring active); got {data.Stages.Count}. Stage serialization regressed.");
        Assert.True(data.CurrentStage == JourneyStageCode.Exploring,
            $"CurrentStage must round-trip the seeded value Exploring; got {data.CurrentStage}. Stage tracker on the dashboard would render the wrong active step.");
        Assert.True(data.Insights.TotalEvents == 5,
            $"Insights.TotalEvents must round-trip the seeded value 5; got {data.Insights.TotalEvents}. Aggregate stats are not flowing through the bootstrap envelope.");
        // DictionaryKeyPolicy = CamelCase in Program.cs lowercases the first
        // letter of every dictionary key on the wire, so "Sighting" arrives as
        // "sighting". Assert against the contract, not the seeded value.
        Assert.Contains("sighting", data.Insights.CategoryCounts.Keys);
    }

    // ============================================================
    // 5a. /api/journey/milestones smoke check.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetMilestones_ReturnsListOfCommendations()
    {
        var milestones = new List<JourneyMilestone>
        {
            new()
            {
                Code = "set_sail",
                Name = "Set Sail",
                Description = "Created your account.",
                Rarity = JourneyMilestoneRarity.Common,
                IsUnlocked = true,
                Progress = 1,
                Target = 1
            },
            new()
            {
                Code = "decisive",
                Name = "Decisive",
                Description = "Pursued five boats.",
                Rarity = JourneyMilestoneRarity.Rare,
                IsUnlocked = false,
                Progress = 2,
                Target = 5
            }
        };

        _factory.JourneyManager
            .Setup(m => m.GetMilestonesAsync(TestUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(milestones);

        var response = await _client.GetAsync("/api/journey/milestones");

        var rawMilestonesBody = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"GET /api/journey/milestones must return 200 OK; got {(int)response.StatusCode} {response.StatusCode}. Body: {rawMilestonesBody}");
        var body = JsonSerializer.Deserialize<ApiResponse<List<JourneyMilestone>>>(rawMilestonesBody, JsonOptions);
        Assert.True(body is not null,
            "ApiResponse<List<JourneyMilestone>> failed to deserialize from /api/journey/milestones — envelope shape regressed.");
        Assert.True(body!.Success, $"/api/journey/milestones envelope must report Success=true; message: {body.Message}");
        Assert.True(body.Data is not null,
            $"/api/journey/milestones must populate Data with the seeded milestone list; got null Data, Message={body.Message}.");
        Assert.True(body.Data!.Count == 2,
            $"Endpoint must surface both seeded milestones (set_sail unlocked + decisive locked); got {body.Data.Count}. List is being filtered or truncated.");
        Assert.True(body.Data[0].Code == "set_sail",
            $"Milestone[0].Code must round-trip 'set_sail'; got '{body.Data[0].Code}'. Order or Code serialization regressed.");
        Assert.True(body.Data[0].IsUnlocked,
            "'set_sail' was seeded as unlocked (Progress=Target=1); IsUnlocked must round-trip through serialization.");
        Assert.False(body.Data[1].IsUnlocked,
            "'decisive' was seeded with Progress=2 < Target=5; it must NOT be reported as unlocked.");
        Assert.True(body.Data[1].Progress == 2,
            $"Locked milestone must surface Progress=2 (seeded value) so the UI progress bar can render; got {body.Data[1].Progress}.");
        Assert.True(body.Data[1].Target == 5,
            $"Locked milestone must surface Target=5 (seeded value) so the UI knows the unlock threshold; got {body.Data[1].Target}.");
    }

    // ============================================================
    // 5b. /api/journey/insights smoke check.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetInsights_ReturnsAggregateStatsAndNarrative()
    {
        var insights = new JourneyInsights
        {
            TotalEvents = 42,
            TotalNauticalMiles = 137.5,
            PortsVisited = 7,
            DaysAtSea = 21,
            ActiveDayOfWeek = "Wednesday",
            ActiveHourBlock = "17:00-20:00",
            CategoryCounts = new Dictionary<string, int>
            {
                ["Sighting"] = 25,
                ["Interest"] = 12,
                ["Hail"] = 5
            },
            NarrativeLines = new List<string>
            {
                "Most active mid-week.",
                "You're drawn to coastal cruisers."
            },
            StoryParagraph = "Your voyage so far has covered 137 nautical miles across seven ports."
        };

        _factory.JourneyManager
            .Setup(m => m.GetInsightsAsync(TestUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(insights);

        var response = await _client.GetAsync("/api/journey/insights");

        var rawInsightsBody = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"GET /api/journey/insights must return 200 OK; got {(int)response.StatusCode} {response.StatusCode}. Body: {rawInsightsBody}");
        var body = JsonSerializer.Deserialize<ApiResponse<JourneyInsights>>(rawInsightsBody, JsonOptions);
        Assert.True(body is not null,
            "ApiResponse<JourneyInsights> failed to deserialize from /api/journey/insights — envelope shape regressed.");
        Assert.True(body!.Success, $"/api/journey/insights envelope must report Success=true; message: {body.Message}");
        Assert.True(body.Data is not null,
            $"/api/journey/insights must populate Data with the seeded insights; got null Data, Message={body.Message}.");

        var data = body.Data!;
        Assert.True(data.TotalEvents == 42,
            $"Insights.TotalEvents must round-trip seeded value 42; got {data.TotalEvents}. Aggregate count is being mutated by the controller.");
        Assert.True(data.PortsVisited == 7,
            $"Insights.PortsVisited must round-trip seeded value 7; got {data.PortsVisited}. Port-log aggregate regressed.");
        Assert.True(data.ActiveDayOfWeek == "Wednesday",
            $"Insights.ActiveDayOfWeek must round-trip seeded 'Wednesday'; got '{data.ActiveDayOfWeek}'. The 'most active day' UI line would mis-render.");
        Assert.True(data.CategoryCounts.Count == 3,
            $"Insights.CategoryCounts must surface all 3 seeded categories (Sighting/Interest/Hail); got {data.CategoryCounts.Count}. Dictionary serialization is dropping entries.");
        // DictionaryKeyPolicy = CamelCase lowercases the first letter on the wire.
        Assert.True(data.CategoryCounts["sighting"] == 25,
            $"Insights.CategoryCounts['sighting'] must round-trip 25; got {data.CategoryCounts.GetValueOrDefault("sighting")}. Per-category counts are being mutated.");
        Assert.True(data.NarrativeLines.Count == 2,
            $"Insights.NarrativeLines must surface both seeded narrative bullets; got {data.NarrativeLines.Count}. Narrative array regressed.");
        Assert.False(string.IsNullOrEmpty(data.StoryParagraph),
            "StoryParagraph drives the dashboard hero copy — it must serialize as a non-empty string.");
    }

    // ============================================================
    // 5c. /api/journey/thread/{key} smoke check — wraps the paginated
    //    GetJourney path with a fixed limit=200 and ThreadKey set.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetThread_FiltersByThreadKeyWithLargeLimit()
    {
        const string threadKey = "boat:42";

        JourneyQuery? captured = null;
        _factory.JourneyManager
            .Setup(m => m.GetJourneyAsync(TestUserId, It.IsAny<JourneyQuery>(), It.IsAny<CancellationToken>()))
            .Callback<string, JourneyQuery, CancellationToken>((_, q, _) => captured = q)
            .ReturnsAsync(new JourneyResponse
            {
                Items = new List<JourneyEvent>
                {
                    BuildEvent(threadKey + ":evt-1", DateTime.UtcNow.AddDays(-2), threadKey: threadKey),
                    BuildEvent(threadKey + ":evt-2", DateTime.UtcNow.AddDays(-1), threadKey: threadKey)
                },
                NextCursor = null,
                TotalCount = 2
            });

        var response = await _client.GetAsync($"/api/journey/thread/{Uri.EscapeDataString(threadKey)}");

        var rawThreadBody = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"GET /api/journey/thread/{{key}} must return 200 OK; got {(int)response.StatusCode} {response.StatusCode}. Body: {rawThreadBody}");
        var body = JsonSerializer.Deserialize<ApiResponse<JourneyResponse>>(rawThreadBody, JsonOptions);
        Assert.True(body is not null,
            "ApiResponse<JourneyResponse> failed to deserialize from /api/journey/thread/{key} — envelope shape regressed.");
        Assert.True(body!.Success, $"/api/journey/thread/{{key}} envelope must report Success=true; message: {body.Message}");
        Assert.True(body.Data is not null,
            $"/api/journey/thread/{{key}} must populate Data with the thread's events; got null Data, Message={body.Message}.");
        Assert.True(body.Data!.Items.Count == 2,
            $"Thread query must surface both seeded events for thread '{threadKey}'; got {body.Data.Items.Count}. Thread Items are being filtered or truncated.");
        Assert.All(body.Data.Items, e =>
            Assert.True(e.ThreadKey == threadKey,
                $"Every event returned by /api/journey/thread/{{key}} must carry ThreadKey='{threadKey}'; got '{e.ThreadKey}' on event {e.Id}. Thread filter leaked unrelated events."));

        // Controller documents thread/{key} as `limit=200`, ThreadKey set,
        // every other filter null. Verify the contract.
        Assert.True(captured is not null,
            "JourneyManager.GetJourneyAsync was never invoked for /api/journey/thread/{key} — controller is short-circuiting before delegating.");
        Assert.True(captured!.ThreadKey == threadKey,
            $"thread/{{key}} contract: ThreadKey must be forwarded verbatim from the route; expected '{threadKey}', got '{captured.ThreadKey}'.");
        Assert.True(captured.Limit == 200,
            $"thread/{{key}} contract: Limit must be hardcoded to 200 (unpaged thread view); got {captured.Limit}. Controller default changed.");
        Assert.True(captured.Since is null,
            $"thread/{{key}} contract: Since must be null (got {captured.Since:o}). The controller is leaking unrelated filter state into thread queries.");
        Assert.True(captured.Until is null,
            $"thread/{{key}} contract: Until must be null (got {captured.Until:o}). The controller is leaking unrelated filter state into thread queries.");
        Assert.True(captured.Cursor is null,
            $"thread/{{key}} contract: Cursor must be null (got '{captured.Cursor}'). Thread view is unpaged with limit=200.");
        Assert.True(captured.BoatListingId is null,
            $"thread/{{key}} contract: BoatListingId must be null (got {captured.BoatListingId}). Thread filtering is by ThreadKey only.");
        Assert.True(captured.Types is null,
            "thread/{key} contract: Types must be null. Thread queries do not filter by event type — that's a separate /api/journey query parameter.");
    }

    // ============================================================
    // Auth gating — all endpoints carry [Authorize] at the class level.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetJourney_WithoutAuth_Returns401()
    {
        using var anonClient = _factory.CreateClient();
        var response = await anonClient.GetAsync("/api/journey?limit=20");
        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized,
            $"Unauthenticated /api/journey must return 401 (got {(int)response.StatusCode} {response.StatusCode}). " +
            "If this regresses to 200/403, the [Authorize] attribute on JourneyController has been removed or " +
            "the auth pipeline has been mis-wired in the test factory.");
    }

    // ============================================================
    // Helpers
    // ============================================================

    private static List<JourneyEvent> BuildEvents(int count)
    {
        var list = new List<JourneyEvent>(count);
        var anchor = DateTime.UtcNow.AddDays(-count);
        for (int i = 0; i < count; i++)
        {
            list.Add(BuildEvent($"boat:{i + 1}", anchor.AddHours(i)));
        }
        return list;
    }

    private static JourneyEvent BuildEvent(string id, DateTime timestamp, string? threadKey = null)
    {
        return new JourneyEvent
        {
            Id = id,
            Type = JourneyEventType.BoatViewed,
            Category = JourneyEventCategory.Sighting,
            Timestamp = timestamp,
            Title = $"Viewed {id}",
            Subtitle = "Test subtitle",
            ThreadKey = threadKey ?? id,
            Icon = "Eye",
            GradientFrom = "ocean-400",
            GradientTo = "aqua-400"
        };
    }

    private static string BuildCursor(DateTime ts, string eventId)
    {
        // Controller-documented format: base64("{ticks}:{eventId}").
        var raw = $"{ts.Ticks}:{eventId}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
    }

    /// <summary>
    /// Test factory that swaps the production <see cref="IJourneyManager"/>
    /// implementation for a Moq double, so each test can stub a specific
    /// response without seeding the journey collector dependency graph.
    /// </summary>
    public sealed class JourneyFactory : TestWebApplicationFactory
    {
        public Mock<IJourneyManager> JourneyManager { get; } = new();

        public void ResetMocks()
        {
            JourneyManager.Reset();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                Replace(services, JourneyManager.Object);
            });
        }

        private static void Replace<T>(IServiceCollection services, T instance) where T : class
        {
            var existing = services.Where(d => d.ServiceType == typeof(T)).ToList();
            foreach (var d in existing) services.Remove(d);
            services.AddSingleton(typeof(T), instance);
        }
    }
}
