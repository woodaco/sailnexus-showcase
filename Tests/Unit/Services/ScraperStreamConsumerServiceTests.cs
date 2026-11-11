using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Moq;
using SailNexus.DTOs.Scrapers;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Monitoring;
using SailNexus.Services.AdaptiveLearning;
using SailNexus.Services.Scrapers;
using SailNexus.Services.Semantic;
using StackExchange.Redis;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

public class ScraperStreamConsumerServiceTests : TestBase, IDisposable
{
    private readonly Mock<IConnectionMultiplexer> _mockRedis;
    private readonly Mock<IDatabase> _mockDb;
    private readonly Mock<IServiceScopeFactory> _mockScopeFactory;
    private readonly Mock<IServiceScope> _mockScope;
    private readonly Mock<IServiceProvider> _mockServiceProvider;
    private readonly Mock<IScraperIdempotencyService> _mockIdempotency;
    private readonly Mock<IMetricsService> _mockMetrics;
    private readonly Mock<IStreamMessageDispatcher> _mockDispatcher;
    private readonly Mock<ILogger<ScraperStreamConsumerService>> _mockLogger;
    private readonly ScraperStreamConsumerService _sut;

    // Dispatch-test collaborators — used when invoking the real
    // StreamMessageDispatcher directly. T-0688 Wave D extracted the
    // dispatcher; Wave E split its single IScraperCallbackManager dep
    // into three narrow services (status / semantic / fixture).
    private readonly Mock<IScraperStatusCallbackService> _mockStatusService;
    private readonly Mock<IScraperSemanticCallbackService> _mockSemanticService;
    private readonly Mock<IScraperFixtureCallbackService> _mockFixtureService;
    private readonly Mock<ISemanticBroadcaster> _mockBroadcaster;
    private readonly Mock<IAdaptiveLearningEventConsumer> _mockAdaptiveLearning;
    private readonly Mock<IScraperCancellationSignal> _mockCancellationSignal;
    private readonly Mock<ILogger<StreamMessageDispatcher>> _mockDispatcherLogger;

    public ScraperStreamConsumerServiceTests()
    {
        _mockRedis = new Mock<IConnectionMultiplexer>();
        _mockDb = new Mock<IDatabase>();
        _mockScopeFactory = new Mock<IServiceScopeFactory>();
        _mockScope = new Mock<IServiceScope>();
        _mockServiceProvider = new Mock<IServiceProvider>();
        _mockIdempotency = new Mock<IScraperIdempotencyService>();
        _mockMetrics = new Mock<IMetricsService>();
        _mockDispatcher = new Mock<IStreamMessageDispatcher>();
        _mockLogger = CreateMockLogger<ScraperStreamConsumerService>();

        _mockStatusService = new Mock<IScraperStatusCallbackService>();
        _mockSemanticService = new Mock<IScraperSemanticCallbackService>();
        _mockFixtureService = new Mock<IScraperFixtureCallbackService>();
        _mockBroadcaster = new Mock<ISemanticBroadcaster>();
        _mockAdaptiveLearning = new Mock<IAdaptiveLearningEventConsumer>();
        _mockCancellationSignal = new Mock<IScraperCancellationSignal>();
        _mockDispatcherLogger = CreateMockLogger<StreamMessageDispatcher>();

        // Wire up Redis
        _mockRedis.Setup(r => r.GetDatabase(It.IsAny<int>(), It.IsAny<object>()))
            .Returns(_mockDb.Object);

        // Wire up scope factory
        _mockScope.Setup(s => s.ServiceProvider).Returns(_mockServiceProvider.Object);
        _mockScopeFactory.Setup(f => f.CreateScope()).Returns(_mockScope.Object);

        // Wire up service resolution — the consumer resolves
        // IStreamMessageDispatcher from each per-message scope.
        _mockServiceProvider
            .Setup(sp => sp.GetService(typeof(IStreamMessageDispatcher)))
            .Returns(_mockDispatcher.Object);

        _sut = new ScraperStreamConsumerService(
            _mockRedis.Object,
            _mockScopeFactory.Object,
            _mockIdempotency.Object,
            _mockMetrics.Object,
            _mockLogger.Object);
    }

    /// <summary>
    /// Build a real <see cref="StreamMessageDispatcher"/> wired against the
    /// fixture mocks — used by tests that need to verify the dispatch table
    /// (envelope parsing → manager call). The consumer split moved this
    /// logic out of the BackgroundService, so these tests target the
    /// dispatcher directly.
    /// </summary>
    private StreamMessageDispatcher CreateDispatcher()
    {
        return new StreamMessageDispatcher(
            _mockStatusService.Object,
            _mockSemanticService.Object,
            _mockFixtureService.Object,
            _mockBroadcaster.Object,
            _mockAdaptiveLearning.Object,
            _mockDispatcherLogger.Object,
            _mockCancellationSignal.Object);
    }

    // Constructor Validation Tests

    [Fact]
    public void Constructor_ThrowsArgumentNull_WhenRedisIsNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ScraperStreamConsumerService(null!, _mockScopeFactory.Object, _mockIdempotency.Object, _mockMetrics.Object, _mockLogger.Object));
    }

    [Fact]
    public void Constructor_ThrowsArgumentNull_WhenScopeFactoryIsNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ScraperStreamConsumerService(_mockRedis.Object, null!, _mockIdempotency.Object, _mockMetrics.Object, _mockLogger.Object));
    }

    [Fact]
    public void Constructor_ThrowsArgumentNull_WhenIdempotencyIsNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ScraperStreamConsumerService(_mockRedis.Object, _mockScopeFactory.Object, null!, _mockMetrics.Object, _mockLogger.Object));
    }

    [Fact]
    public void Constructor_ThrowsArgumentNull_WhenMetricsIsNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ScraperStreamConsumerService(_mockRedis.Object, _mockScopeFactory.Object, _mockIdempotency.Object, null!, _mockLogger.Object));
    }

    [Fact]
    public void Constructor_ThrowsArgumentNull_WhenLoggerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ScraperStreamConsumerService(_mockRedis.Object, _mockScopeFactory.Object, _mockIdempotency.Object, _mockMetrics.Object, null!));
    }

    // Consumer Group Creation Tests

    [Fact]
    public async Task EnsureConsumerGroupsExistAsync_CreatesGroupsForAllStreams()
    {
        _mockDb.Setup(db => db.StreamCreateConsumerGroupAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);

        await _sut.EnsureConsumerGroupsExistAsync();

        // Assert — all 4 ACK-required streams should have groups created
        _mockDb.Verify(db => db.StreamCreateConsumerGroupAsync(
            "scraper:status", "scraper-dotnet-consumer", "0", true, CommandFlags.None), Times.Once);
        _mockDb.Verify(db => db.StreamCreateConsumerGroupAsync(
            "scraper:listings", "scraper-dotnet-consumer", "0", true, CommandFlags.None), Times.Once);
        _mockDb.Verify(db => db.StreamCreateConsumerGroupAsync(
            "scraper:semantic", "scraper-dotnet-consumer", "0", true, CommandFlags.None), Times.Once);
        _mockDb.Verify(db => db.StreamCreateConsumerGroupAsync(
            "scraper:errors", "scraper-dotnet-consumer", "0", true, CommandFlags.None), Times.Once);
    }

    [Fact]
    public async Task EnsureConsumerGroupsExistAsync_HandlesBusygroupError()
    {
        // Arrange — BUSYGROUP means group already exists
        _mockDb.Setup(db => db.StreamCreateConsumerGroupAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisServerException("BUSYGROUP Consumer Group name already exists"));

        // Act — should not throw
        var exception = await Record.ExceptionAsync(() => _sut.EnsureConsumerGroupsExistAsync());

        Assert.Null(exception);
    }

    [Fact]
    public async Task EnsureConsumerGroupsExistAsync_HandlesOtherRedisErrors()
    {
        _mockDb.Setup(db => db.StreamCreateConsumerGroupAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Connection refused"));

        // Act — should not throw (logs warning)
        var exception = await Record.ExceptionAsync(() => _sut.EnsureConsumerGroupsExistAsync());

        Assert.Null(exception);
    }

    // Status Message Dispatch Tests
    //
    // T-0688 Wave D: dispatch logic now lives in StreamMessageDispatcher.
    // These tests build the real dispatcher (with mock collaborators) and
    // call DispatchAsync directly. Envelope parsing + manager invocation
    // are the dispatcher's responsibility; ACK / idempotency / DLQ remain
    // on the consumer and are covered separately.

    [Fact]
    public async Task DispatchStatusMessage_ParsesEnvelopeAndCallsManager()
    {
        var fields = BuildEnvelopeFields(kind: "status", runId: 42, scraperId: 5,
            payload: new
            {
                status = "running",
                scraper_configuration_id = 5,
                session_id = "sess-001"
            });

        _mockStatusService.Setup(m => m.UpdateStatusAsync(
                It.IsAny<PythonScraperStatusUpdate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperStatusUpdateResult { Success = true });

        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync("scraper:status", fields, CancellationToken.None);

        _mockStatusService.Verify(m => m.UpdateStatusAsync(
            It.Is<PythonScraperStatusUpdate>(u =>
                u.RunId == 42 &&
                u.ScraperConfigurationId == 5 &&
                u.Status == "running" &&
                u.SessionId == "sess-001"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // Listings Message Dispatch Tests

    [Fact]
    public async Task DispatchListingsMessage_ParsesEnvelopeAndCallsManager()
    {
        var fields = BuildEnvelopeFields(kind: "boat", runId: 10,
            payload: new
            {
                listings = new[]
                {
                    new { url = "https://ex.com/1", title = "Catalina 27", price = 15000.0 },
                    new { url = "https://ex.com/2", title = "J/24", price = 8000.0 }
                },
                count = 2
            });

        _mockStatusService.Setup(m => m.ProcessListingsAsync(It.IsAny<PythonScraperListingsUpdate>()))
            .ReturnsAsync(new ScraperListingsUpdateResult { Success = true, ProcessedCount = 2 });

        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync("scraper:listings", fields, CancellationToken.None);

        _mockStatusService.Verify(m => m.ProcessListingsAsync(
            It.Is<PythonScraperListingsUpdate>(u => u.RunId == 10 && u.Listings.Count == 2)),
            Times.Once);
    }

    [Fact]
    public async Task DispatchListingsMessage_DecompressesGzipPayload()
    {
        // Arrange — create a compressed envelope payload (gzip + base64).
        // The dispatcher must transparently base64-decode + gunzip when
        // `payload_compressed == "1"`.
        var payloadJson = JsonSerializer.Serialize(new
        {
            listings = new[]
            {
                new { url = "https://ex.com/1", title = "Beneteau 40", price = 95000.0 }
            },
            count = 1
        });

        var compressedBase64 = CompressToBase64(payloadJson);

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["kind"] = "boat",
            ["run_id"] = "11",
            ["correlation_id"] = "corr-1",
            ["occurred_at"] = DateTime.UtcNow.ToString("O"),
            ["payload"] = compressedBase64,
            ["payload_compressed"] = "1"
        };

        _mockStatusService.Setup(m => m.ProcessListingsAsync(It.IsAny<PythonScraperListingsUpdate>()))
            .ReturnsAsync(new ScraperListingsUpdateResult { Success = true, ProcessedCount = 1 });

        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync("scraper:listings", fields, CancellationToken.None);

        _mockStatusService.Verify(m => m.ProcessListingsAsync(
            It.Is<PythonScraperListingsUpdate>(u => u.RunId == 11 && u.Listings.Count == 1)),
            Times.Once);
    }

    // Semantic Message Dispatch Tests

    [Fact]
    public async Task DispatchSemanticMessage_RoutesAnalysisKindToCallbackManager()
    {
        var fields = BuildEnvelopeFields(kind: "semantic_analysis", runId: 20, scraperId: 3,
            payload: new
            {
                scraper_id = 3,
                analysis_id = "analysis-abc"
            });

        _mockSemanticService.Setup(m => m.ProcessSemanticAnalysisAsync(
                It.IsAny<SemanticAnalysisCallbackRequest>()))
            .ReturnsAsync(new SemanticAnalysisProcessingResult { Success = true });

        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync("scraper:semantic", fields, CancellationToken.None);

        _mockSemanticService.Verify(m => m.ProcessSemanticAnalysisAsync(
            It.Is<SemanticAnalysisCallbackRequest>(r =>
                r.RunId == 20 &&
                r.ScraperId == 3 &&
                r.AnalysisResults != null &&
                r.AnalysisResults.AnalysisId == "analysis-abc")), Times.Once);
    }

    // Error Message Dispatch Tests

    [Fact]
    public async Task DispatchErrorMessage_DecodesPayloadAndCallsRecordError()
    {
        var fields = BuildEnvelopeFields(kind: "error", runId: 99, scraperId: 7,
            payload: new
            {
                error_code = 500,
                message = "Page load timed out",
                // Wire field is `stack` per ErrorPayload.cs JsonPropertyName.
                stack = "at scraper.py:42"
            });

        _mockFixtureService.Setup(m => m.RecordErrorAsync(
                It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<ErrorPayload>()))
            .ReturnsAsync(new ErrorProcessingResult { Success = true });

        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync("scraper:errors", fields, CancellationToken.None);

        _mockFixtureService.Verify(m => m.RecordErrorAsync(
            99,
            7,
            It.Is<ErrorPayload>(p =>
                p.ErrorCode == 500 &&
                p.Message == "Page load timed out" &&
                p.StackTrace == "at scraper.py:42")),
            Times.Once);
    }

    // Idempotency Tests

    [Fact]
    public async Task ProcessMessageAsync_DuplicateMessage_SkipsAndAcks()
    {
        var entry = CreateStreamEntry("6-0", new[]
        {
            new NameValueEntry("run_id", "1"),
            new NameValueEntry("scraper_id", "1"),
            new NameValueEntry("status", "running")
        });

        _mockIdempotency.Setup(i => i.IsProcessedAsync("scraper:status", "6-0"))
            .ReturnsAsync(true); // Already processed

        SetupAckSuccess();

        await _sut.ProcessMessageAsync(_mockDb.Object, "scraper:status", entry, CancellationToken.None);

        // Assert — narrow status service should NOT be called
        _mockStatusService.Verify(
            m => m.UpdateStatusAsync(It.IsAny<PythonScraperStatusUpdate>(), It.IsAny<CancellationToken>()), Times.Never);

        // But the message should be ACKed
        VerifyMessageAcked("scraper:status", "6-0");
    }

    // Failed Processing Tests

    [Fact]
    public async Task ProcessMessageAsync_FailedProcessing_DoesNotAck()
    {
        var entry = CreateStreamEntry("7-0", new[]
        {
            new NameValueEntry("run_id", "50"),
            new NameValueEntry("scraper_id", "10"),
            new NameValueEntry("status", "running")
        });

        _mockIdempotency.Setup(i => i.IsProcessedAsync("scraper:status", "7-0"))
            .ReturnsAsync(false);

        // T-0688 Wave D: failure now surfaces from the dispatcher, not
        // directly from the callback service.
        _mockDispatcher.Setup(d => d.DispatchAsync(
                It.IsAny<string>(),
                It.IsAny<Dictionary<string, string>>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database error"));

        // Act — should not throw (error is caught + tracked via delivery count)
        var exception = await Record.ExceptionAsync(() =>
            _sut.ProcessMessageAsync(_mockDb.Object, "scraper:status", entry, CancellationToken.None));

        // Assert — no exception propagated
        Assert.Null(exception);

        // Message should NOT be ACKed (delivery count < MaxDeliveryAttempts,
        // so the message stays pending for XAUTOCLAIM retry).
        _mockDb.Verify(db => db.StreamAcknowledgeAsync(
            It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
            It.IsAny<CommandFlags>()), Times.Never);

        // Idempotency should NOT be marked
        _mockIdempotency.Verify(
            i => i.MarkProcessedAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<TimeSpan?>()),
            Times.Never);
    }

    // Graceful Shutdown Tests

    [Fact]
    public async Task ExecuteAsync_StopsGracefully_WhenCancelled()
    {
        var cts = new CancellationTokenSource();

        _mockDb.Setup(db => db.StreamCreateConsumerGroupAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisServerException("BUSYGROUP Consumer Group name already exists"));

        // Return empty for all stream reads
        _mockDb.Setup(db => db.StreamReadGroupAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<RedisValue>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(Array.Empty<StreamEntry>());

        // StreamPendingAsync returns default struct (0 pending) — no claiming needed

        // Cancel after a brief period
        cts.CancelAfter(TimeSpan.FromMilliseconds(200));

        // Act — call the protected method via StartAsync/StopAsync
        await _sut.StartAsync(cts.Token);
        await Task.Delay(300); // Give it time to process
        await _sut.StopAsync(CancellationToken.None);

        // Assert — no exception means graceful shutdown
        // The consumer should have tried to read at least once
        _mockDb.Verify(db => db.StreamReadGroupAsync(
            It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
            It.IsAny<RedisValue>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()),
            Times.AtLeastOnce);
    }

    // Stale Message Claiming Tests

    [Fact]
    public async Task ClaimStalePendingMessagesAsync_SkipsWhenNoPendingMessages()
    {
        // Arrange — default StreamPendingInfo has PendingMessageCount = 0
        // (StreamPendingInfo is a struct, default value has 0 pending)

        await _sut.ClaimStalePendingMessagesAsync(CancellationToken.None);

        // Assert — no claim attempt should be made since PendingMessageCount is 0
        _mockDb.Verify(db => db.StreamClaimAsync(
            It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
            It.IsAny<long>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()),
            Times.Never);
    }

    [Fact]
    public async Task ClaimStalePendingMessagesAsync_HandlesErrorsGracefully()
    {
        // Arrange — StreamPendingAsync throws for all streams
        _mockDb.Setup(db => db.StreamPendingAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Connection lost"));

        // Act — should not throw
        var exception = await Record.ExceptionAsync(() =>
            _sut.ClaimStalePendingMessagesAsync(CancellationToken.None));

        Assert.Null(exception);
    }

    // ParseStreamEntry Tests

    [Fact]
    public void ParseStreamEntry_ConvertsNameValuePairsToDictionary()
    {
        var entry = CreateStreamEntry("1-0", new[]
        {
            new NameValueEntry("key1", "value1"),
            new NameValueEntry("key2", "value2"),
            new NameValueEntry("KEY3", "value3")
        });

        var dict = ScraperStreamConsumerService.ParseStreamEntry(entry);

        Assert.Equal("value1", dict["key1"]);
        Assert.Equal("value2", dict["key2"]);
        // Case-insensitive lookup
        Assert.Equal("value3", dict["key3"]);
    }

    // ReadAndProcessMessagesAsync Tests

    [Fact]
    public async Task ReadAndProcessMessagesAsync_ProcessesEntriesFromAllStreams()
    {
        // Arrange — status stream has one message, others are empty.
        // Consumer loop must read each ACK-required stream and hand each
        // entry to the dispatcher (mocked) for routing.
        var statusEntry = BuildEnvelopeEntry("20-0", kind: "status", runId: 1, scraperId: 1,
            payload: new { status = "running", scraper_configuration_id = 1 });

        _mockDb.Setup(db => db.StreamReadGroupAsync(
                "scraper:status", "scraper-dotnet-consumer", It.IsAny<RedisValue>(),
                ">", 10, It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(new[] { statusEntry });

        _mockDb.Setup(db => db.StreamReadGroupAsync(
                It.Is<RedisKey>(k => k != "scraper:status"),
                It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<RedisValue>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(Array.Empty<StreamEntry>());

        _mockIdempotency.Setup(i => i.IsProcessedAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(false);

        _mockDispatcher.Setup(d => d.DispatchAsync(
                It.IsAny<string>(),
                It.IsAny<Dictionary<string, string>>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        SetupAckSuccess();

        await _sut.ReadAndProcessMessagesAsync(CancellationToken.None);

        // Dispatcher should have been called exactly once, for the status entry.
        _mockDispatcher.Verify(d => d.DispatchAsync(
            "scraper:status",
            It.Is<Dictionary<string, string>>(f =>
                f["kind"] == "status" && f["run_id"] == "1"),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ReadAndProcessMessagesAsync_RecreatesGroup_OnNogroupError()
    {
        // Arrange — first call throws NOGROUP, second should succeed after re-creation
        var callCount = 0;
        _mockDb.Setup(db => db.StreamReadGroupAsync(
                "scraper:status", It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<RedisValue>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .Callback(() => callCount++)
            .ThrowsAsync(new RedisServerException("NOGROUP No such key or consumer group"));

        _mockDb.Setup(db => db.StreamReadGroupAsync(
                It.Is<RedisKey>(k => k != "scraper:status"),
                It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<RedisValue>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(Array.Empty<StreamEntry>());

        _mockDb.Setup(db => db.StreamCreateConsumerGroupAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);

        // Act — should not throw
        var exception = await Record.ExceptionAsync(() =>
            _sut.ReadAndProcessMessagesAsync(CancellationToken.None));

        Assert.Null(exception);
        // Consumer group re-creation should have been attempted
        _mockDb.Verify(db => db.StreamCreateConsumerGroupAsync(
            It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
            It.IsAny<bool>(), It.IsAny<CommandFlags>()), Times.AtLeastOnce);
    }

    // Status Message with Details Tests

    [Fact]
    public async Task DispatchStatusMessage_ParsesDetailsJson()
    {
        var fields = BuildEnvelopeFields(kind: "status", runId: 42, scraperId: 5,
            payload: new
            {
                status = "completed",
                scraper_configuration_id = 5,
                details = new Dictionary<string, object>
                {
                    ["pages_scraped"] = 5,
                    ["duration_seconds"] = 12.3
                }
            });

        _mockStatusService.Setup(m => m.UpdateStatusAsync(
                It.IsAny<PythonScraperStatusUpdate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperStatusUpdateResult { Success = true });

        var dispatcher = CreateDispatcher();

        await dispatcher.DispatchAsync("scraper:status", fields, CancellationToken.None);

        _mockStatusService.Verify(m => m.UpdateStatusAsync(
            It.Is<PythonScraperStatusUpdate>(u =>
                u.Details != null &&
                u.Details.ContainsKey("pages_scraped")), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // Resilience Tests

    [Fact]
    public async Task ReadAndProcessMessagesAsync_ContinuesOnStreamError()
    {
        // Arrange — status stream throws on read, but listings entries
        // should still be dispatched. The consumer's resilience contract is
        // "one stream failing does not stop the others".
        _mockDb.Setup(db => db.StreamReadGroupAsync(
                "scraper:status", It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<RedisValue>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisTimeoutException("Timeout reading status", CommandStatus.Unknown));

        var listingsEntry = BuildEnvelopeEntry("40-0", kind: "boat", runId: 100,
            payload: new { listings = Array.Empty<object>(), count = 0 });

        _mockDb.Setup(db => db.StreamReadGroupAsync(
                "scraper:listings", It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<RedisValue>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(new[] { listingsEntry });

        _mockDb.Setup(db => db.StreamReadGroupAsync(
                It.Is<RedisKey>(k => k != "scraper:status" && k != "scraper:listings"),
                It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<RedisValue>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(Array.Empty<StreamEntry>());

        _mockIdempotency.Setup(i => i.IsProcessedAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(false);

        _mockDispatcher.Setup(d => d.DispatchAsync(
                It.IsAny<string>(),
                It.IsAny<Dictionary<string, string>>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        SetupAckSuccess();

        await _sut.ReadAndProcessMessagesAsync(CancellationToken.None);

        // Assert — listings entry should still be dispatched despite the
        // status-stream failure earlier in the per-stream loop.
        _mockDispatcher.Verify(d => d.DispatchAsync(
            "scraper:listings",
            It.Is<Dictionary<string, string>>(f =>
                f["kind"] == "boat" && f["run_id"] == "100"),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // Helper Methods

    private static StreamEntry CreateStreamEntry(string id, NameValueEntry[] values)
    {
        return new StreamEntry(id, values);
    }

    /// <summary>
    /// Build a typed envelope StreamEntry matching what the Python
    /// RedisStreamPublisher writes: flat fields (kind, run_id, scraper_id,
    /// correlation_id, occurred_at) + a JSON <c>payload</c> field.
    /// </summary>
    private static StreamEntry BuildEnvelopeEntry(
        string id, string kind, int runId, object payload, int? scraperId = null)
    {
        var payloadJson = JsonSerializer.Serialize(payload);
        var fields = new List<NameValueEntry>
        {
            new("kind", kind),
            new("run_id", runId.ToString()),
            new("correlation_id", $"corr-{id}"),
            new("occurred_at", DateTime.UtcNow.ToString("O")),
            new("payload", payloadJson),
            new("payload_compressed", "0")
        };
        if (scraperId.HasValue)
            fields.Add(new NameValueEntry("scraper_id", scraperId.Value.ToString()));
        return new StreamEntry(id, fields.ToArray());
    }

    /// <summary>
    /// Build the same flat envelope as <see cref="BuildEnvelopeEntry"/> but
    /// as the case-insensitive dictionary the <see cref="IStreamMessageDispatcher"/>
    /// consumes directly. Used by the dispatcher-targeted tests that bypass
    /// the consumer's polling loop.
    /// </summary>
    private static Dictionary<string, string> BuildEnvelopeFields(
        string kind, int runId, object payload, int? scraperId = null)
    {
        var payloadJson = JsonSerializer.Serialize(payload);
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["kind"] = kind,
            ["run_id"] = runId.ToString(),
            ["correlation_id"] = $"corr-{kind}-{runId}",
            ["occurred_at"] = DateTime.UtcNow.ToString("O"),
            ["payload"] = payloadJson,
            ["payload_compressed"] = "0"
        };
        if (scraperId.HasValue)
            fields["scraper_id"] = scraperId.Value.ToString();
        return fields;
    }

    private static string CompressToBase64(string input)
    {
        var bytes = Encoding.UTF8.GetBytes(input);
        using var outputMs = new MemoryStream();
        using (var gz = new GZipStream(outputMs, CompressionMode.Compress))
        {
            gz.Write(bytes, 0, bytes.Length);
        }
        return Convert.ToBase64String(outputMs.ToArray());
    }

    private void SetupAckSuccess()
    {
        _mockDb.Setup(db => db.StreamAcknowledgeAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<CommandFlags>()))
            .ReturnsAsync(1L);
    }

    private void VerifyMessageAcked(string stream, string messageId)
    {
        _mockDb.Verify(db => db.StreamAcknowledgeAsync(
            (RedisKey)stream, (RedisValue)"scraper-dotnet-consumer", (RedisValue)messageId,
            It.IsAny<CommandFlags>()), Times.Once);
    }
}
