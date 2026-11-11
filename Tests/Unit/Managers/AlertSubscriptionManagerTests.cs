using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Alerts;
using SailNexus.Hubs;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Alerts;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for <see cref="AlertSubscriptionManager"/> covering CRUD and
/// pause/resume/counts paths against an in-memory <see cref="SailboatNexusContext"/>.
/// SQL-Server-specific paths (unique-constraint collisions) are exercised
/// through integration tests, not here.
/// </summary>
public class AlertSubscriptionManagerTests : IDisposable
{
    private readonly SailboatNexusContext _context;
    private readonly Mock<ISubscriptionEnforcementService> _mockEnforcement;
    private readonly Mock<ILogger<AlertSubscriptionManager>> _mockLogger;
    private readonly Mock<IHubContext<NotificationHub>> _mockHubContext;
    private readonly Mock<IHubClients> _mockHubClients;
    private readonly Mock<IClientProxy> _mockClientProxy;
    private readonly AlertSubscriptionManager _sut;
    private bool _disposed;

    public AlertSubscriptionManagerTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"AlertSubMgrTest_{Guid.NewGuid()}")
            .Options;
        _context = new SailboatNexusContext(options);
        _context.Database.EnsureCreated();

        _mockEnforcement = new Mock<ISubscriptionEnforcementService>();
        _mockLogger = new Mock<ILogger<AlertSubscriptionManager>>();

        // Wire the SignalR mocking triple: IHubContext -> IHubClients ->
        // IClientProxy. The manager calls the extension method SendAsync, which
        // forwards to the real interface method SendCoreAsync(string, object?[],
        // CancellationToken) — that is the leaf Moq can actually record, so the
        // setup and verifications below target SendCoreAsync (matching the
        // established pattern in RecommendationBroadcastJobTests).
        _mockClientProxy = new Mock<IClientProxy>();
        _mockClientProxy
            .Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _mockHubClients = new Mock<IHubClients>();
        _mockHubClients
            .Setup(c => c.Group(It.IsAny<string>()))
            .Returns(_mockClientProxy.Object);
        _mockHubClients
            .Setup(c => c.User(It.IsAny<string>()))
            .Returns(_mockClientProxy.Object);

        _mockHubContext = new Mock<IHubContext<NotificationHub>>();
        _mockHubContext
            .SetupGet(h => h.Clients)
            .Returns(_mockHubClients.Object);

        _sut = new AlertSubscriptionManager(
            _context, _mockEnforcement.Object, _mockLogger.Object, _mockHubContext.Object);
    }

    private static object BoatWatchCriteriaPayload(int boatListingId = 1) => new
    {
        boatListingId,
        priceDropPct = 10m,
        watchListingRemoved = true,
    };

    private async Task<AlertSubscription> SeedSubscriptionAsync(
        int userId, AlertSubscriptionKind kind = AlertSubscriptionKind.BoatWatch)
    {
        var sub = new AlertSubscription
        {
            UserId = userId,
            Kind = kind,
            Name = "Test sub",
            IsActive = true,
            CriteriaJson = "{\"boatListingId\":1}",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        _context.AlertSubscriptions.Add(sub);
        await _context.SaveChangesAsync();
        return sub;
    }

    #region CreateAsync

    [Fact]
    public async Task CreateAsync_ValidBoatWatchRequest_PersistsSubscriptionAndAuditRow()
    {
        var request = new CreateAlertSubscriptionRequest
        {
            Kind = AlertSubscriptionKind.BoatWatch,
            Name = "Watching #1",
            Criteria = BoatWatchCriteriaPayload(),
        };

        var dto = await _sut.CreateAsync(userId: 1, request, aspNetUserId: "aspnet-1", CancellationToken.None);

        Assert.NotEqual(0, dto.Id);
        Assert.Equal("Watching #1", dto.Name);
        Assert.Equal(AlertSubscriptionKind.BoatWatch, dto.Kind);
        Assert.False(dto.RequiresProTier);
        Assert.Equal(1, await _context.AlertSubscriptions.CountAsync());
        Assert.Equal(1, await _context.AlertSubscriptionAudits.CountAsync(a => a.ChangeType == "created"));
    }

    [Fact]
    public async Task CreateAsync_InvalidKind_ThrowsInvalidOperationException()
    {
        var request = new CreateAlertSubscriptionRequest
        {
            Kind = AlertSubscriptionKind.System,
            Criteria = new { },
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.CreateAsync(userId: 1, request, aspNetUserId: "aspnet-1", CancellationToken.None));

        Assert.Contains("invalid_kind", ex.Message);
        Assert.Equal(0, await _context.AlertSubscriptions.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_ProGatedKindWithoutPro_ThrowsProGate()
    {
        _mockEnforcement.Setup(e => e.CanUseAIFeaturesAsync(7)).ReturnsAsync(false);
        var request = new CreateAlertSubscriptionRequest
        {
            Kind = AlertSubscriptionKind.DealWatch,
            Criteria = new { thresholdPct = 15m },
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.CreateAsync(userId: 7, request, aspNetUserId: "aspnet-7", CancellationToken.None));

        Assert.Equal("pro_gate", ex.Message);
    }

    #endregion

    #region GetAsync / ListAsync

    [Fact]
    public async Task GetAsync_OwnedByUser_ReturnsDto()
    {
        var sub = await SeedSubscriptionAsync(userId: 3);

        var dto = await _sut.GetAsync(userId: 3, sub.Id, CancellationToken.None);

        Assert.NotNull(dto);
        Assert.Equal(sub.Id, dto!.Id);
    }

    [Fact]
    public async Task GetAsync_OwnedByDifferentUser_ReturnsNull()
    {
        var sub = await SeedSubscriptionAsync(userId: 3);

        var dto = await _sut.GetAsync(userId: 4, sub.Id, CancellationToken.None);

        Assert.Null(dto);
    }

    [Fact]
    public async Task ListAsync_FiltersByKindWhenProvided()
    {
        await SeedSubscriptionAsync(userId: 5, kind: AlertSubscriptionKind.BoatWatch);
        await SeedSubscriptionAsync(userId: 5, kind: AlertSubscriptionKind.SavedSearchWatch);

        var list = await _sut.ListAsync(
            userId: 5, kindFilter: AlertSubscriptionKind.BoatWatch, CancellationToken.None);

        Assert.Single(list);
        Assert.Equal(AlertSubscriptionKind.BoatWatch, list[0].Kind);
    }

    #endregion

    #region UpdateAsync

    [Fact]
    public async Task UpdateAsync_OwnedSubscription_AppliesPartialChangesAndAudits()
    {
        var sub = await SeedSubscriptionAsync(userId: 9);
        var request = new UpdateAlertSubscriptionRequest { Name = "Renamed" };

        var dto = await _sut.UpdateAsync(userId: 9, sub.Id, request, aspNetUserId: "aspnet-9", CancellationToken.None);

        Assert.NotNull(dto);
        Assert.Equal("Renamed", dto!.Name);
        Assert.Equal(1, await _context.AlertSubscriptionAudits.CountAsync(a => a.ChangeType == "edited"));
    }

    [Fact]
    public async Task UpdateAsync_NotOwned_ReturnsNull()
    {
        var sub = await SeedSubscriptionAsync(userId: 9);

        var dto = await _sut.UpdateAsync(
            userId: 99, subscriptionId: sub.Id, request: new UpdateAlertSubscriptionRequest { Name = "x" },
            aspNetUserId: "aspnet-99", cancellationToken: CancellationToken.None);

        Assert.Null(dto);
    }

    #endregion

    #region DeleteAsync (soft-delete)

    [Fact]
    public async Task DeleteAsync_Owned_SoftDeletesAndReturnsTrue()
    {
        var sub = await SeedSubscriptionAsync(userId: 11);

        var ok = await _sut.DeleteAsync(userId: 11, subscriptionId: sub.Id, aspNetUserId: "aspnet-11", CancellationToken.None);

        Assert.True(ok);
        // Re-query directly without going through the global query filter so we can
        // observe the soft-delete state.
        var raw = await _context.AlertSubscriptions
            .IgnoreQueryFilters()
            .FirstAsync(s => s.Id == sub.Id);
        Assert.NotNull(raw.DeletedAt);
        Assert.False(raw.IsActive);
    }

    [Fact]
    public async Task DeleteAsync_Missing_ReturnsFalse()
    {
        var ok = await _sut.DeleteAsync(userId: 11, subscriptionId: 9999, aspNetUserId: null, CancellationToken.None);

        Assert.False(ok);
    }

    #endregion

    #region PauseAsync / ResumeAsync

    [Fact]
    public async Task PauseAsync_NoExplicitUntil_DefaultsToSevenDays()
    {
        var sub = await SeedSubscriptionAsync(userId: 13);
        var before = DateTime.UtcNow;

        var dto = await _sut.PauseAsync(
            userId: 13, sub.Id, until: null, CancellationToken.None);

        Assert.NotNull(dto);
        Assert.NotNull(dto!.PausedUntil);
        var diff = dto.PausedUntil!.Value - before;
        Assert.InRange(diff.TotalDays, 6.9, 7.1);
    }

    [Fact]
    public async Task ResumeAsync_PausedSubscription_ClearsPauseAndReactivates()
    {
        var sub = await SeedSubscriptionAsync(userId: 13);
        sub.PausedUntil = DateTime.UtcNow.AddDays(3);
        sub.IsActive = false;
        await _context.SaveChangesAsync();

        var dto = await _sut.ResumeAsync(userId: 13, sub.Id, CancellationToken.None);

        Assert.NotNull(dto);
        Assert.Null(dto!.PausedUntil);
        Assert.True(dto.IsActive);
    }

    #endregion

    #region GetCountsByGroupAsync

    [Fact]
    public async Task GetCountsByGroupAsync_BucketsKindsCorrectly()
    {
        await SeedSubscriptionAsync(userId: 20, kind: AlertSubscriptionKind.BoatWatch);
        await SeedSubscriptionAsync(userId: 20, kind: AlertSubscriptionKind.DreamBoatWatch);
        await SeedSubscriptionAsync(userId: 20, kind: AlertSubscriptionKind.SavedSearchWatch);
        await SeedSubscriptionAsync(userId: 20, kind: AlertSubscriptionKind.DealWatch);
        await SeedSubscriptionAsync(userId: 20, kind: AlertSubscriptionKind.SimilarBoatWatch);
        await SeedSubscriptionAsync(userId: 20, kind: AlertSubscriptionKind.MarketWatch);

        var counts = await _sut.GetCountsByGroupAsync(userId: 20, CancellationToken.None);

        Assert.Equal(2, counts.WatchedBoats);
        Assert.Equal(1, counts.SavedSearches);
        Assert.Equal(3, counts.SmartDiscoveries);
    }

    #endregion

    #region SignalR broadcast contract

    // The manager must push a live SignalR event to the mutating user's group
    // after each successful create / update / delete so the alerts page
    // reconciles without a refetch. Payload: { id, kind }.
    //
    // Verifications target IClientProxy.SendCoreAsync — the real interface
    // method the SendAsync(...) extension forwards to — because Moq can only
    // record interface members, not extension methods. The payload lands at
    // args[0] (SendAsync(string, TArgs) wraps it in a single-element array).

    private static bool HasIdAndKindPayload(object?[] args, int expectedId, byte expectedKind)
    {
        if (args.Length < 1) return false;
        var payload = args[0];
        if (payload is null) return false;
        dynamic dyn = (dynamic)payload!;
        return (int)dyn.id == expectedId && (byte)dyn.kind == expectedKind;
    }

    [Fact]
    public async Task CreateAsync_BroadcastsAlertCreated_ToUserGroup_ExactlyOnce_WithIdAndKind()
    {
        var request = new CreateAlertSubscriptionRequest
        {
            Kind = AlertSubscriptionKind.BoatWatch,
            Name = "Watching #1",
            Criteria = BoatWatchCriteriaPayload(),
        };

        var dto = await _sut.CreateAsync(userId: 1, request, aspNetUserId: "aspnet-1", CancellationToken.None);

        _mockClientProxy.Verify(
            p => p.SendCoreAsync(
                It.Is<string>(m => m == "AlertCreated"),
                It.Is<object[]>(args => HasIdAndKindPayload(args, dto.Id, (byte)AlertSubscriptionKind.BoatWatch)),
                It.IsAny<CancellationToken>()),
            Times.Once);
        // And it went to the correct user group, not the whole hub.
        _mockHubClients.Verify(c => c.Group($"User_aspnet-1"), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_BroadcastsAlertUpdated_ExactlyOnce()
    {
        var sub = await SeedSubscriptionAsync(userId: 9);

        var dto = await _sut.UpdateAsync(
            userId: 9, subscriptionId: sub.Id,
            request: new UpdateAlertSubscriptionRequest { Name = "Renamed" },
            aspNetUserId: "aspnet-9", cancellationToken: CancellationToken.None);

        Assert.NotNull(dto);
        _mockClientProxy.Verify(
            p => p.SendCoreAsync(
                It.Is<string>(m => m == "AlertUpdated"),
                It.Is<object[]>(args => HasIdAndKindPayload(args, sub.Id, (byte)sub.Kind)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_BroadcastsAlertDeleted_ExactlyOnce()
    {
        var sub = await SeedSubscriptionAsync(userId: 11);
        var id = sub.Id;
        var kind = (byte)sub.Kind;

        var ok = await _sut.DeleteAsync(userId: 11, subscriptionId: id, aspNetUserId: "aspnet-11", CancellationToken.None);

        Assert.True(ok);
        _mockClientProxy.Verify(
            p => p.SendCoreAsync(
                It.Is<string>(m => m == "AlertDeleted"),
                It.Is<object[]>(args => HasIdAndKindPayload(args, id, kind)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_NullAspNetUserId_PersistsButDoesNotBroadcast()
    {
        var request = new CreateAlertSubscriptionRequest
        {
            Kind = AlertSubscriptionKind.BoatWatch,
            Name = "Watching #1",
            Criteria = BoatWatchCriteriaPayload(),
        };

        var dto = await _sut.CreateAsync(userId: 1, request, aspNetUserId: null, CancellationToken.None);

        Assert.NotEqual(0, dto.Id);
        _mockClientProxy.Verify(
            p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_Missing_Sub_DoesNotBroadcast()
    {
        var ok = await _sut.DeleteAsync(userId: 11, subscriptionId: 9999, aspNetUserId: "aspnet-11", CancellationToken.None);

        Assert.False(ok);
        _mockClientProxy.Verify(
            p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    #endregion

    public void Dispose()
    {
        if (_disposed) return;
        _context.Dispose();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
