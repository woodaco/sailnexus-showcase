using Moq;
using SailNexus.DTOs.Journey;
using SailNexus.Managers.Concrete;
using SailNexus.Managers.Concrete.Journey;
using SailNexus.Managers.Concrete.Journey.Collectors;
using SailNexus.Services;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for <see cref="JourneyManager"/>. Exercises merge ordering, per-type
/// filtering, thread filtering, cursor encoding/decoding, and error isolation
/// between collectors. Uses fake in-memory collectors so the tests never touch the
/// database and stay deterministic.
/// </summary>
public class JourneyManagerTests
{
    private readonly Mock<IUserService> _userService = new();
    private readonly Mock<ILogger<JourneyManager>> _logger = new();

    public JourneyManagerTests()
    {
        _userService.Setup(x => x.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(42);
    }

    [Fact]
    public async Task GetJourneyAsync_MergesCollectorsSortedDesc()
    {
        var earliest = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var middle = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);
        var latest = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);

        var viewCollector = FakeCollector.WithEvents(
            JourneyEventType.BoatViewed,
            new JourneyEvent { Id = "view:1", Type = JourneyEventType.BoatViewed, Timestamp = earliest, Title = "oldest" });

        var favCollector = FakeCollector.WithEvents(
            JourneyEventType.BoatFavorited,
            new JourneyEvent { Id = "favorite:1", Type = JourneyEventType.BoatFavorited, Timestamp = latest, Title = "newest" },
            new JourneyEvent { Id = "favorite:2", Type = JourneyEventType.BoatFavorited, Timestamp = middle, Title = "middle" });

        var sut = BuildSut(viewCollector, favCollector);
        var result = await sut.GetJourneyAsync("asp-1", new JourneyQuery { Limit = 10 });

        Assert.Equal(3, result.Items.Count);
        Assert.Equal("newest", result.Items[0].Title);
        Assert.Equal("middle", result.Items[1].Title);
        Assert.Equal("oldest", result.Items[2].Title);
        Assert.Null(result.NextCursor);
    }

    [Fact]
    public async Task GetJourneyAsync_FiltersCollectorsByRequestedTypes()
    {
        var viewCollector = FakeCollector.WithEvents(
            JourneyEventType.BoatViewed,
            new JourneyEvent { Id = "view:1", Type = JourneyEventType.BoatViewed, Timestamp = DateTime.UtcNow, Title = "view" });

        var favCollector = FakeCollector.WithEvents(
            JourneyEventType.BoatFavorited,
            new JourneyEvent { Id = "favorite:1", Type = JourneyEventType.BoatFavorited, Timestamp = DateTime.UtcNow, Title = "favorite" });

        var sut = BuildSut(viewCollector, favCollector);
        var result = await sut.GetJourneyAsync("asp-1", new JourneyQuery
        {
            Types = new[] { JourneyEventType.BoatFavorited },
            Limit = 10,
        });

        Assert.Single(result.Items);
        Assert.Equal("favorite", result.Items[0].Title);
        Assert.False(viewCollector.WasCalled, "BoatViewed collector should be skipped when it doesn't handle any requested type");
        Assert.True(favCollector.WasCalled);
    }

    [Fact]
    public async Task GetJourneyAsync_FiltersByThreadKey()
    {
        var favCollector = FakeCollector.WithEvents(
            JourneyEventType.BoatFavorited,
            new JourneyEvent
            {
                Id = "favorite:1", Type = JourneyEventType.BoatFavorited,
                Timestamp = DateTime.UtcNow, ThreadKey = "boat:123", Title = "match"
            },
            new JourneyEvent
            {
                Id = "favorite:2", Type = JourneyEventType.BoatFavorited,
                Timestamp = DateTime.UtcNow.AddMinutes(-5), ThreadKey = "boat:456", Title = "other"
            });

        var sut = BuildSut(favCollector);
        var result = await sut.GetJourneyAsync("asp-1", new JourneyQuery
        {
            ThreadKey = "boat:123",
            Limit = 10,
        });

        Assert.Single(result.Items);
        Assert.Equal("match", result.Items[0].Title);
    }

    [Fact]
    public async Task GetJourneyAsync_FiltersByBoatId()
    {
        var events = new[]
        {
            new JourneyEvent { Id = "favorite:1", Type = JourneyEventType.BoatFavorited, Timestamp = DateTime.UtcNow, ThreadKey = "boat:7", Title = "a" },
            new JourneyEvent { Id = "favorite:2", Type = JourneyEventType.BoatFavorited, Timestamp = DateTime.UtcNow, ThreadKey = "boat:8", Title = "b" },
        };
        var sut = BuildSut(FakeCollector.WithEvents(JourneyEventType.BoatFavorited, events));

        var result = await sut.GetJourneyAsync("asp-1", new JourneyQuery { BoatListingId = 7, Limit = 10 });

        Assert.Single(result.Items);
        Assert.Equal("a", result.Items[0].Title);
    }

    [Fact]
    public async Task GetJourneyAsync_PaginatesViaCursor()
    {
        var now = DateTime.UtcNow;
        var events = Enumerable.Range(0, 5)
            .Select(i => new JourneyEvent
            {
                Id = $"view:{i}",
                Type = JourneyEventType.BoatViewed,
                Timestamp = now.AddMinutes(-i),
                Title = $"event-{i}",
            })
            .ToArray();
        var sut = BuildSut(FakeCollector.WithEvents(JourneyEventType.BoatViewed, events));

        var page1 = await sut.GetJourneyAsync("asp-1", new JourneyQuery { Limit = 2 });
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal("event-0", page1.Items[0].Title);
        Assert.Equal("event-1", page1.Items[1].Title);
        Assert.NotNull(page1.NextCursor);

        var page2 = await sut.GetJourneyAsync("asp-1", new JourneyQuery { Limit = 2, Cursor = page1.NextCursor });
        Assert.Equal(2, page2.Items.Count);
        Assert.Equal("event-2", page2.Items[0].Title);
        Assert.Equal("event-3", page2.Items[1].Title);
        Assert.NotNull(page2.NextCursor);

        var page3 = await sut.GetJourneyAsync("asp-1", new JourneyQuery { Limit = 2, Cursor = page2.NextCursor });
        Assert.Single(page3.Items);
        Assert.Equal("event-4", page3.Items[0].Title);
        Assert.Null(page3.NextCursor);
    }

    [Fact]
    public async Task GetJourneyAsync_IsolatesCollectorErrors()
    {
        var good = FakeCollector.WithEvents(
            JourneyEventType.BoatFavorited,
            new JourneyEvent { Id = "favorite:1", Type = JourneyEventType.BoatFavorited, Timestamp = DateTime.UtcNow, Title = "ok" });

        var bad = FakeCollector.Throwing(JourneyEventType.BoatViewed, new InvalidOperationException("boom"));

        var sut = BuildSut(good, bad);
        var result = await sut.GetJourneyAsync("asp-1", new JourneyQuery { Limit = 10 });

        Assert.Single(result.Items);
        Assert.Equal("ok", result.Items[0].Title);
    }

    [Fact]
    public void CursorRoundTripsThroughEncodeDecode()
    {
        var ts = new DateTime(2026, 4, 4, 12, 34, 56, DateTimeKind.Utc);
        var encoded = JourneyManager.EncodeCursor(ts, "favorite:99");

        Assert.True(JourneyManager.TryDecodeCursor(encoded, out var decodedTs, out var decodedId));
        Assert.Equal(ts, decodedTs);
        Assert.Equal("favorite:99", decodedId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-base64!")]
    [InlineData("bm90LWEtdmFsaWQtY3Vyc29y")] // base64 of "not-a-valid-cursor"
    public void InvalidCursorReturnsFalse(string? cursor)
    {
        Assert.False(JourneyManager.TryDecodeCursor(cursor, out _, out _));
    }

    [Fact]
    public async Task GetJourneyAsync_ClampsLimitAbove200()
    {
        var now = DateTime.UtcNow;
        var events = Enumerable.Range(0, 300)
            .Select(i => new JourneyEvent
            {
                Id = $"view:{i}",
                Type = JourneyEventType.BoatViewed,
                Timestamp = now.AddMinutes(-i),
                Title = $"e{i}",
            })
            .ToArray();
        var sut = BuildSut(FakeCollector.WithEvents(JourneyEventType.BoatViewed, events));

        var result = await sut.GetJourneyAsync("asp-1", new JourneyQuery { Limit = 10000 });

        Assert.Equal(200, result.Items.Count);
    }

    [Fact]
    public async Task GetJourneyAsync_ThrowsForMissingUserId()
    {
        var sut = BuildSut();
        await Assert.ThrowsAsync<ArgumentException>(
            () => sut.GetJourneyAsync("", new JourneyQuery { Limit = 10 }));
    }

    private JourneyManager BuildSut(params IJourneyEventCollector[] collectors)
    {
        var stageCalculator = new JourneyStageCalculator();
        var milestoneCalculator = new JourneyMilestoneCalculator();
        var insightsCalculator = new JourneyInsightsCalculator();
        var threadBuilder = new JourneyThreadBuilder(stageCalculator);
        return new JourneyManager(
            collectors,
            _userService.Object,
            stageCalculator,
            milestoneCalculator,
            insightsCalculator,
            threadBuilder,
            _logger.Object);
    }

    /// <summary>
    /// Minimal <see cref="IJourneyEventCollector"/> implementation for tests that
    /// returns a pre-baked list of events (or throws).
    /// </summary>
    private sealed class FakeCollector : IJourneyEventCollector
    {
        public IReadOnlyCollection<JourneyEventType> HandledTypes { get; private init; } = Array.Empty<JourneyEventType>();
        public bool WasCalled { get; private set; }
        private IReadOnlyList<JourneyEvent> _events = Array.Empty<JourneyEvent>();
        private Exception? _throw;

        public static FakeCollector WithEvents(JourneyEventType handled, params JourneyEvent[] events) =>
            new() { HandledTypes = new[] { handled }, _events = events };

        public static FakeCollector Throwing(JourneyEventType handled, Exception ex) =>
            new() { HandledTypes = new[] { handled }, _throw = ex };

        public Task<IReadOnlyList<JourneyEvent>> CollectAsync(
            int userId, string aspNetUserId, DateTime? since, DateTime? until, int limit,
            JourneyCollectorFilter filter, CancellationToken ct)
        {
            WasCalled = true;
            if (_throw is not null) throw _throw;
            // W8-1: collectors now enforce the filter at the SQL layer; mirror
            // that semantic in the fake so tests for thread/boat filtering still
            // exercise the contract (the manager no longer post-filters).
            IReadOnlyList<JourneyEvent> rows = _events;
            if (filter.BoatListingId is int boatId)
            {
                var threadKey = $"boat:{boatId}";
                rows = rows.Where(e => e.ThreadKey == threadKey).ToList();
            }
            else if (!string.IsNullOrEmpty(filter.ThreadKey))
            {
                rows = rows.Where(e => e.ThreadKey == filter.ThreadKey).ToList();
            }
            return Task.FromResult(rows);
        }
    }
}
