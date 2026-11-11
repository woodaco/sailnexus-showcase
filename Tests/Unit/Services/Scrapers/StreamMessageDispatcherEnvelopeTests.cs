using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Moq;
using SailNexus.DTOs.Scrapers;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Services.AdaptiveLearning;
using SailNexus.Services.Scrapers;
using SailNexus.Services.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Scrapers;

/// <summary>
/// The FAILURE half of <see cref="StreamMessageDispatcher"/>'s contract.
///
/// <c>Tests/Unit/Services/ScraperStreamConsumerServiceTests.cs</c> already pins the happy
/// paths (status, listings, gzip listings, semantic analysis, error, details-JSON). This
/// file pins everything that goes wrong, because the consequences are invisible in
/// production: <c>ProcessMessageAsync</c> does NOT ACK when dispatch throws, so a single
/// malformed envelope from the Python worker is redelivered by XAUTOCLAIM forever. Each
/// malformed-input case below therefore asserts the EXACT exception message that
/// <c>DispatchEnvelopeAsync</c> raises, not merely "it threw".
///
/// Also pinned here: the cross-process cancellation contract from CLAUDE.md — a terminal
/// run status must clear <c>scraper:run:{runId}:cancel_requested</c> — including its
/// case-insensitivity, both spellings (cancelled/canceled), the swallow-and-log when the
/// Redis clear fails, and the null-signal branch.
/// </summary>
[Trait("Category", "Unit")]
public class StreamMessageDispatcherEnvelopeTests
{
    private readonly Mock<IScraperStatusCallbackService> _statusService = new();
    private readonly Mock<IScraperSemanticCallbackService> _semanticService = new();
    private readonly Mock<IScraperFixtureCallbackService> _fixtureService = new();
    private readonly Mock<ISemanticBroadcaster> _broadcaster = new();
    private readonly Mock<IAdaptiveLearningEventConsumer> _adaptiveLearning = new();
    private readonly Mock<IScraperCancellationSignal> _cancellationSignal = new();
    private readonly Mock<ILogger<StreamMessageDispatcher>> _logger = new();

    private StreamMessageDispatcher CreateDispatcher(bool withCancellationSignal = true)
        => new(
            _statusService.Object,
            _semanticService.Object,
            _fixtureService.Object,
            _broadcaster.Object,
            _adaptiveLearning.Object,
            _logger.Object,
            withCancellationSignal ? _cancellationSignal.Object : null);

    // ------------------------------------------------------------------
    // ParseEnvelope — the malformed-envelope matrix (poison-message loop)
    // ------------------------------------------------------------------

    public static TheoryData<string, Dictionary<string, string>> MalformedStatusEnvelopes()
    {
        var good = StatusFields(runId: 7, status: "running");

        Dictionary<string, string> Mutate(Action<Dictionary<string, string>> mutate)
        {
            var copy = new Dictionary<string, string>(good, StringComparer.OrdinalIgnoreCase);
            mutate(copy);
            return copy;
        }

        return new TheoryData<string, Dictionary<string, string>>
        {
            { "missing kind", Mutate(f => f.Remove("kind")) },
            { "empty kind", Mutate(f => f["kind"] = "") },
            { "missing run_id", Mutate(f => f.Remove("run_id")) },
            { "non-numeric run_id", Mutate(f => f["run_id"] = "abc") },
            { "empty run_id", Mutate(f => f["run_id"] = "") },
            { "missing payload", Mutate(f => f.Remove("payload")) },
            { "truncated payload json", Mutate(f => f["payload"] = "{not json") },
            { "json null payload", Mutate(f => f["payload"] = "null") },
            { "compressed flag with non-base64 payload", Mutate(f =>
                {
                    f["payload_compressed"] = "1";
                    f["payload"] = "!!!not-base64!!!";
                })
            },
            { "compressed flag with base64 that is not gzip", Mutate(f =>
                {
                    f["payload_compressed"] = "1";
                    f["payload"] = Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"status\":\"running\"}"));
                })
            }
        };
    }

    [Theory]
    [MemberData(nameof(MalformedStatusEnvelopes))]
    public async Task DispatchAsync_MalformedStatusEnvelope_ThrowsWithTheExactParseFailureMessage(
        string because, Dictionary<string, string> fields)
    {
        var dispatcher = CreateDispatcher();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            dispatcher.DispatchAsync(
                ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None));

        Assert.Equal("Failed to parse envelope of type StatusPayload", ex.Message);
        Assert.True(because.Length > 0);
        // Nothing may reach the handler when the envelope never parsed.
        _statusService.VerifyNoOtherCalls();
        _cancellationSignal.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task DispatchAsync_MalformedListingsEnvelope_NamesTheListingsPayloadTypeInTheMessage()
    {
        var fields = ListingsFields(runId: 3);
        fields["payload"] = "{not json";
        var dispatcher = CreateDispatcher();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            dispatcher.DispatchAsync(
                ScraperStreamConsumerService.StreamListings, fields, CancellationToken.None));

        Assert.Equal("Failed to parse envelope of type ListingsPayload", ex.Message);
    }

    [Fact]
    public async Task DispatchAsync_CompressedFlagOff_TreatsPayloadAsRawJsonNotBase64()
    {
        // Mutating the `compressed == "1"` comparison (e.g. to `compressed != "0"`, or to
        // "any non-empty value means compressed") makes this raw JSON go down the
        // base64/gzip path and the dispatch throws instead of delivering.
        var fields = StatusFields(runId: 55, status: "running");
        fields["payload_compressed"] = "0";
        _statusService
            .Setup(s => s.UpdateStatusAsync(It.IsAny<PythonScraperStatusUpdate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperStatusUpdateResult { Success = true });
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None);

        _statusService.Verify(s => s.UpdateStatusAsync(
            It.Is<PythonScraperStatusUpdate>(u => u.RunId == 55 && u.Status == "running"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DispatchAsync_AbsentCompressedFlag_AlsoMeansRawJson()
    {
        var fields = StatusFields(runId: 56, status: "running");
        fields.Remove("payload_compressed");
        _statusService
            .Setup(s => s.UpdateStatusAsync(It.IsAny<PythonScraperStatusUpdate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperStatusUpdateResult { Success = true });
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None);

        _statusService.Verify(s => s.UpdateStatusAsync(
            It.Is<PythonScraperStatusUpdate>(u => u.RunId == 56), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ------------------------------------------------------------------
    // ParseEnvelope — the tolerances of a WELL-formed envelope
    // ------------------------------------------------------------------

    [Fact]
    public async Task DispatchAsync_ScraperIdAbsent_FallsBackToThePayloadsConfigurationId()
    {
        var fields = StatusFields(runId: 8, status: "running", scraperConfigurationId: 91);
        fields.Remove("scraper_id");
        var captured = CaptureStatusUpdate();
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None);

        Assert.Equal(91, captured().ScraperConfigurationId);
    }

    [Fact]
    public async Task DispatchAsync_NonNumericScraperId_IsSilentlyIgnored_NotFatal()
    {
        // An unparseable scraper_id is a tolerated field (unlike run_id, which is fatal):
        // the envelope still dispatches and the payload's own id wins.
        var fields = StatusFields(runId: 8, status: "running", scraperConfigurationId: 91);
        fields["scraper_id"] = "abc";
        var captured = CaptureStatusUpdate();
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None);

        Assert.Equal(91, captured().ScraperConfigurationId);
    }

    [Fact]
    public async Task DispatchAsync_EnvelopeScraperIdWins_OverThePayloadConfigurationId()
    {
        var fields = StatusFields(runId: 8, status: "running", scraperConfigurationId: 91);
        fields["scraper_id"] = "17";
        var captured = CaptureStatusUpdate();
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None);

        Assert.Equal(17, captured().ScraperConfigurationId);
    }

    [Fact]
    public async Task DispatchAsync_OccurredAtRoundTripsAsUtc()
    {
        var fields = MarketIntelligenceFields(runId: 9);
        fields["occurred_at"] = "2026-01-02T03:04:05.0000000Z";
        var captured = CaptureMarketIntelligence();
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamSemantic, fields, CancellationToken.None);

        // Timestamp is env.OccurredAt.ToString("O").
        Assert.Equal("2026-01-02T03:04:05.0000000Z", captured().Timestamp);
        Assert.Equal(DateTimeKind.Utc, DateTime.Parse(captured().Timestamp, null,
            System.Globalization.DateTimeStyles.RoundtripKind).Kind);
    }

    [Theory]
    [InlineData("not-a-date")]
    [InlineData("")]
    public async Task DispatchAsync_UnparseableOccurredAt_FallsBackToNow(string occurredAt)
    {
        var fields = MarketIntelligenceFields(runId: 9);
        fields["occurred_at"] = occurredAt;
        var captured = CaptureMarketIntelligence();
        var dispatcher = CreateDispatcher();

        var before = DateTime.UtcNow.AddSeconds(-5);
        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamSemantic, fields, CancellationToken.None);
        var after = DateTime.UtcNow.AddSeconds(5);

        var stamped = DateTime.Parse(captured().Timestamp, null,
            System.Globalization.DateTimeStyles.RoundtripKind);
        Assert.InRange(stamped, before, after);
    }

    [Fact]
    public async Task DispatchAsync_AbsentOccurredAt_FallsBackToNow()
    {
        var fields = MarketIntelligenceFields(runId: 9);
        fields.Remove("occurred_at");
        var captured = CaptureMarketIntelligence();
        var dispatcher = CreateDispatcher();

        var before = DateTime.UtcNow.AddSeconds(-5);
        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamSemantic, fields, CancellationToken.None);
        var after = DateTime.UtcNow.AddSeconds(5);

        var stamped = DateTime.Parse(captured().Timestamp, null,
            System.Globalization.DateTimeStyles.RoundtripKind);
        Assert.InRange(stamped, before, after);
    }

    // ------------------------------------------------------------------
    // DispatchStatusAsync — result handling
    // ------------------------------------------------------------------

    [Fact]
    public async Task DispatchStatusAsync_FailedNonDuplicateResult_ThrowsWithTheExactRunAndMessage()
    {
        var fields = StatusFields(runId: 4242, status: "running");
        _statusService
            .Setup(s => s.UpdateStatusAsync(It.IsAny<PythonScraperStatusUpdate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperStatusUpdateResult
            {
                Success = false,
                Duplicate = false,
                Message = "db offline"
            });
        var dispatcher = CreateDispatcher();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            dispatcher.DispatchAsync(
                ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None));

        Assert.Equal("Status update failed for run 4242: db offline", ex.Message);
    }

    [Fact]
    public async Task DispatchStatusAsync_DuplicateResult_DoesNotThrowAndStillClearsTheCancelKey()
    {
        var fields = StatusFields(runId: 4242, status: "completed");
        _statusService
            .Setup(s => s.UpdateStatusAsync(It.IsAny<PythonScraperStatusUpdate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperStatusUpdateResult
            {
                Success = false,
                Duplicate = true,
                Message = "already applied"
            });
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None);

        _cancellationSignal.Verify(c => c.ClearAsync(4242, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ------------------------------------------------------------------
    // Terminal-status cancel-signal clear (CLAUDE.md cross-process contract)
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("completed")]
    [InlineData("failed")]
    [InlineData("cancelled")]
    [InlineData("canceled")]
    [InlineData("stopped")]
    [InlineData("COMPLETED")]
    [InlineData("Cancelled")]
    [InlineData("FaIlEd")]
    public async Task DispatchStatusAsync_TerminalStatus_ClearsTheCancelSignalForThatRun(string status)
    {
        var fields = StatusFields(runId: 4242, status: status);
        SetupStatusSuccess();
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None);

        _cancellationSignal.Verify(c => c.ClearAsync(4242, It.IsAny<CancellationToken>()), Times.Once);
        _cancellationSignal.Verify(c => c.ClearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("running")]
    [InlineData("queued")]
    [InlineData("in_progress")]
    [InlineData("paused")]
    [InlineData("")]
    public async Task DispatchStatusAsync_NonTerminalStatus_LeavesTheCancelSignalAlone(string status)
    {
        var fields = StatusFields(runId: 4242, status: status);
        SetupStatusSuccess();
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None);

        _cancellationSignal.Verify(
            c => c.ClearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DispatchStatusAsync_ClearThrows_IsSwallowedAndLoggedAsAWarning()
    {
        var fields = StatusFields(runId: 4242, status: "completed");
        SetupStatusSuccess();
        _cancellationSignal
            .Setup(c => c.ClearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("redis unreachable"));
        var dispatcher = CreateDispatcher();

        // Must NOT throw: the status itself was persisted, so re-delivering the message
        // would double-apply it. A stale cancel key is the lesser evil.
        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None);

        MockHelpers.VerifyLogCalled(_logger, LogLevel.Warning,
            "Failed to clear cancellation signal for run 4242");
    }

    [Fact]
    public async Task DispatchStatusAsync_NoCancellationSignalRegistered_TerminalStatusDoesNotThrow()
    {
        var fields = StatusFields(runId: 4242, status: "cancelled");
        SetupStatusSuccess();
        var dispatcher = CreateDispatcher(withCancellationSignal: false);

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamStatus, fields, CancellationToken.None);

        _statusService.Verify(s => s.UpdateStatusAsync(
            It.Is<PythonScraperStatusUpdate>(u => u.RunId == 4242), It.IsAny<CancellationToken>()),
            Times.Once);
        _cancellationSignal.Verify(
            c => c.ClearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ------------------------------------------------------------------
    // Unknown kinds / unknown streams — log-only default arms
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(ScraperStreamConsumerService.StreamListings, "nonsense")]
    [InlineData(ScraperStreamConsumerService.StreamListings, "")]
    [InlineData(ScraperStreamConsumerService.StreamSemantic, "nonsense")]
    [InlineData(ScraperStreamConsumerService.StreamSemantic, "adaptive_learning")]
    [InlineData(ScraperStreamConsumerService.StreamEnrichment, "nonsense")]
    [InlineData(ScraperStreamConsumerService.StreamFixture, "nonsense")]
    [InlineData(ScraperStreamConsumerService.StreamLearningRules, "nonsense")]
    [InlineData("scraper:unknown-stream", "boat")]
    [InlineData("", "boat")]
    public async Task DispatchAsync_UnknownStreamOrKind_IsLogOnlyAndTouchesNoCollaborator(
        string stream, string kind)
    {
        var fields = StatusFields(runId: 1, status: "running");
        fields["kind"] = kind;
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(stream, fields, CancellationToken.None);

        _statusService.VerifyNoOtherCalls();
        _semanticService.VerifyNoOtherCalls();
        _fixtureService.VerifyNoOtherCalls();
        _broadcaster.VerifyNoOtherCalls();
        _adaptiveLearning.VerifyNoOtherCalls();
        _cancellationSignal.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task DispatchAsync_UnknownStream_DoesNotEvenParseTheEnvelope()
    {
        // A garbage envelope on an unknown stream must not throw — the message is not
        // ours to poison-loop over.
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["kind"] = "boat",
            ["payload"] = "{not json"
        };
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync("scraper:not-a-stream", fields, CancellationToken.None);

        MockHelpers.VerifyLogCalled(_logger, LogLevel.Warning, "Unknown stream");
    }

    // ------------------------------------------------------------------
    // Gzip golden — the compressed wire format the Python worker emits
    // ------------------------------------------------------------------

    [Fact]
    public async Task DispatchListingsAsync_GzipCompressedPayload_RoundTripsEveryFieldExactly()
    {
        const string payloadJson = """
            {
              "listings": [
                {
                  "url": "https://example.com/boats/1",
                  "title": "Catalina 30",
                  "price": 24500.5,
                  "currency": "USD",
                  "year": 1987,
                  "make": "Catalina",
                  "model": "30",
                  "length_ft": 29.9,
                  "location": "Annapolis, MD",
                  "description": "Well maintained",
                  "image_urls": ["https://example.com/img/1.jpg"],
                  "raw_fields": {"hull_id": "CTY30123", "sails": 4}
                },
                {
                  "url": "https://example.com/boats/2",
                  "title": "J/24"
                }
              ],
              "count": 2
            }
            """;

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["kind"] = "boat",
            ["run_id"] = "77",
            ["correlation_id"] = "corr-boat-77",
            ["occurred_at"] = "2026-01-02T03:04:05.0000000Z",
            ["payload"] = GzipToBase64(payloadJson),
            ["payload_compressed"] = "1"
        };

        PythonScraperListingsUpdate? captured = null;
        _statusService
            .Setup(s => s.ProcessListingsAsync(It.IsAny<PythonScraperListingsUpdate>()))
            .Callback<PythonScraperListingsUpdate>(u => captured = u)
            .ReturnsAsync(new ScraperListingsUpdateResult { Success = true, ProcessedCount = 2 });
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamListings, fields, CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Equal(77, captured!.RunId);
        Assert.Equal(2, captured.Listings.Count);

        var first = captured.Listings[0];
        Assert.Equal("https://example.com/boats/1", first.Url);
        Assert.Equal("Catalina 30", first.ExtractedContent["title"]);
        Assert.Equal(24500.5, first.ExtractedContent["price"]);
        Assert.Equal("USD", first.ExtractedContent["currency"]);
        Assert.Equal(1987, first.ExtractedContent["year"]);
        Assert.Equal("Catalina", first.ExtractedContent["make"]);
        Assert.Equal("30", first.ExtractedContent["model"]);
        Assert.Equal(29.9, first.ExtractedContent["length_ft"]);
        Assert.Equal("Annapolis, MD", first.ExtractedContent["location"]);
        Assert.Equal("Well maintained", first.ExtractedContent["description"]);
        Assert.Equal("https://example.com/boats/1", first.ExtractedContent["url"]);
        // raw_fields are flattened into the same bag, JsonElement-converted.
        Assert.Equal("CTY30123", first.ExtractedContent["hull_id"]);
        // NOTE — every raw_fields number arrives as a DOUBLE, never a long. JsonElementToObject's
        // `element.TryGetInt64(out var l) ? l : element.GetDouble()` unifies both ternary arms to
        // double, so the Int64 branch is dead as far as the boxed CLR type is concerned. Downstream
        // consumers that pattern-match `case long` on ExtractedContent never match. Reported, not
        // fixed — pinning current behaviour so the fix is a deliberate, visible change.
        Assert.Equal(typeof(double), first.ExtractedContent["sails"].GetType());
        Assert.Equal(4d, (double)first.ExtractedContent["sails"]);
        Assert.Equal(
            new[] { "https://example.com/img/1.jpg" },
            Assert.IsAssignableFrom<IReadOnlyList<string>>(first.ExtractedContent["image_urls"]));

        // Absent optional fields must NOT be materialised as nulls.
        var second = captured.Listings[1];
        Assert.Equal("https://example.com/boats/2", second.Url);
        Assert.Equal("J/24", second.ExtractedContent["title"]);
        Assert.False(second.ExtractedContent.ContainsKey("price"));
        Assert.False(second.ExtractedContent.ContainsKey("image_urls"));
        Assert.Equal(new[] { "url", "title" }, second.ExtractedContent.Keys.ToArray());
    }

    [Fact]
    public async Task DispatchListingsAsync_RawFieldsNeverOverwriteAFirstClassField()
    {
        const string payloadJson = """
            {"listings":[{"url":"https://example.com/1","title":"real","raw_fields":{"title":"spoofed"}}],"count":1}
            """;
        var fields = ListingsFields(runId: 5);
        fields["payload"] = payloadJson;

        PythonScraperListingsUpdate? captured = null;
        _statusService
            .Setup(s => s.ProcessListingsAsync(It.IsAny<PythonScraperListingsUpdate>()))
            .Callback<PythonScraperListingsUpdate>(u => captured = u)
            .ReturnsAsync(new ScraperListingsUpdateResult { Success = true });
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamListings, fields, CancellationToken.None);

        Assert.Equal("real", captured!.Listings[0].ExtractedContent["title"]);
    }

    [Fact]
    public async Task DispatchListingsAsync_FailedNonDuplicateResult_ThrowsWithTheExactRunAndMessage()
    {
        var fields = ListingsFields(runId: 12);
        _statusService
            .Setup(s => s.ProcessListingsAsync(It.IsAny<PythonScraperListingsUpdate>()))
            .ReturnsAsync(new ScraperListingsUpdateResult
            {
                Success = false,
                Duplicate = false,
                Message = "constraint violation"
            });
        var dispatcher = CreateDispatcher();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            dispatcher.DispatchAsync(
                ScraperStreamConsumerService.StreamListings, fields, CancellationToken.None));

        Assert.Equal("Listings processing failed for run 12: constraint violation", ex.Message);
    }

    [Fact]
    public async Task DispatchListingsAsync_DuplicateResult_IsAcceptedSilently()
    {
        var fields = ListingsFields(runId: 12);
        _statusService
            .Setup(s => s.ProcessListingsAsync(It.IsAny<PythonScraperListingsUpdate>()))
            .ReturnsAsync(new ScraperListingsUpdateResult
            {
                Success = false,
                Duplicate = true,
                Message = "already processed"
            });
        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync(
            ScraperStreamConsumerService.StreamListings, fields, CancellationToken.None);

        _statusService.Verify(s => s.ProcessListingsAsync(It.IsAny<PythonScraperListingsUpdate>()), Times.Once);
    }

    [Fact]
    public async Task DispatchSemanticAsync_MarketIntelligenceFailure_ThrowsSoTheMessageIsNotAcked()
    {
        // W4-7 regression guard: this branch used to swallow a Python-side failure and ACK.
        var fields = MarketIntelligenceFields(runId: 31);
        _semanticService
            .Setup(s => s.ProcessMarketIntelligenceAsync(It.IsAny<MarketIntelligenceCallbackRequest>()))
            .ReturnsAsync(new MarketIntelligenceProcessingResult { Success = false, Message = "no segments" });
        var dispatcher = CreateDispatcher();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            dispatcher.DispatchAsync(
                ScraperStreamConsumerService.StreamSemantic, fields, CancellationToken.None));

        Assert.Equal("Market intelligence processing failed for run 31: no segments", ex.Message);
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private void SetupStatusSuccess()
        => _statusService
            .Setup(s => s.UpdateStatusAsync(It.IsAny<PythonScraperStatusUpdate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperStatusUpdateResult { Success = true });

    private Func<PythonScraperStatusUpdate> CaptureStatusUpdate()
    {
        PythonScraperStatusUpdate? captured = null;
        _statusService
            .Setup(s => s.UpdateStatusAsync(It.IsAny<PythonScraperStatusUpdate>(), It.IsAny<CancellationToken>()))
            .Callback<PythonScraperStatusUpdate, CancellationToken>((u, _) => captured = u)
            .ReturnsAsync(new ScraperStatusUpdateResult { Success = true });
        return () => captured ?? throw new InvalidOperationException("UpdateStatusAsync was never called");
    }

    private Func<MarketIntelligenceCallbackRequest> CaptureMarketIntelligence()
    {
        MarketIntelligenceCallbackRequest? captured = null;
        _semanticService
            .Setup(s => s.ProcessMarketIntelligenceAsync(It.IsAny<MarketIntelligenceCallbackRequest>()))
            .Callback<MarketIntelligenceCallbackRequest>(r => captured = r)
            .ReturnsAsync(new MarketIntelligenceProcessingResult { Success = true });
        return () => captured ?? throw new InvalidOperationException("ProcessMarketIntelligenceAsync was never called");
    }

    private static Dictionary<string, string> StatusFields(
        int runId, string status, int scraperConfigurationId = 5)
        => EnvelopeFields("status", runId, new
        {
            status,
            scraper_configuration_id = scraperConfigurationId,
            session_id = "sess-001"
        });

    private static Dictionary<string, string> ListingsFields(int runId)
        => EnvelopeFields("boat", runId, new
        {
            listings = new[] { new { url = "https://example.com/1", title = "Boat" } },
            count = 1
        });

    private static Dictionary<string, string> MarketIntelligenceFields(int runId)
        => EnvelopeFields("market_intelligence", runId, new
        {
            scraper_id = 5,
            analysis_id = "an-1"
        });

    private static Dictionary<string, string> EnvelopeFields(string kind, int runId, object payload)
        => new(StringComparer.OrdinalIgnoreCase)
        {
            ["kind"] = kind,
            ["run_id"] = runId.ToString(),
            ["scraper_id"] = "5",
            ["correlation_id"] = $"corr-{kind}-{runId}",
            ["occurred_at"] = "2026-01-02T03:04:05.0000000Z",
            ["payload"] = JsonSerializer.Serialize(payload),
            ["payload_compressed"] = "0"
        };

    private static string GzipToBase64(string input)
    {
        var bytes = Encoding.UTF8.GetBytes(input);
        using var output = new MemoryStream();
        using (var gz = new GZipStream(output, CompressionMode.Compress))
        {
            gz.Write(bytes, 0, bytes.Length);
        }
        return Convert.ToBase64String(output.ToArray());
    }
}
