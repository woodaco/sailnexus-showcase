using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Services;
using SailNexus.Services.Configuration;
using Xunit;

namespace SailNexus.Tests.Unit.Hubs;

/// <summary>
/// Phase 3 characterization of FIND-002: hub methods a connected client can invoke
/// directly. Every hub is instantiated with mocked dependencies; the caller is an
/// ordinary signed-in principal (NameIdentifier <c>user-a</c>, role <c>User</c>).
///
/// The <c>CURRENT_*</c> tests that pinned the insecure behaviour were flipped by S16
/// into <c>FIXED_*</c> assertions: the fan-out methods no longer exist on the hubs.
/// Tests marked CONTRAST pin methods that refuse a non-owner / non-admin caller and
/// must stay green forever.
/// </summary>
[Trait("Category", "Unit")]
public class HubClientInvocationCharacterizationTests
{
    private const string CallerUserId = "user-a";
    private const string OtherUserId = "user-b";
    private const string CallerConnectionId = "conn-user-a";

    // ------------------------------------------------------------------
    // FIND-002 flipped by S16: the pinned insecure methods no longer exist.
    // SignalR dispatches exactly the public instance methods of a hub, so a
    // missing method is a method no client can invoke (HubClientBroadcastWireTests
    // proves the same over a real connection).
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(typeof(PriceUpdateHub), "BroadcastPriceUpdate")]
    [InlineData(typeof(PriceUpdateHub), "BroadcastMarketAlert")]
    [InlineData(typeof(PriceUpdateHub), "SendPriceUpdateToBoat")]
    [InlineData(typeof(RecommendationHub), "JoinRecommendationGroup")]
    [InlineData(typeof(RecommendationHub), "NotifyNewRecommendations")]
    [InlineData(typeof(NotificationHub), "SendScraperNotification")]
    [InlineData(typeof(NotificationHub), "SendNotificationToUser")]
    [InlineData(typeof(NotificationHub), "BroadcastNotification")]
    [InlineData(typeof(SchedulingHub), "SendBatchJobUpdates")]
    public void FIXED_FormerlyPinnedFanOutMethod_IsNoLongerClientInvokable(Type hubType, string methodName)
    {
        hubType.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
            .Where(m => m.Name == methodName)
            .Should().BeEmpty($"{hubType.Name}.{methodName} was a client-invokable fan-out (FIND-002)");
    }

    // ------------------------------------------------------------------
    // RecommendationHub.ClearUserCache — admin tool only
    // ------------------------------------------------------------------

    [Fact]
    public async Task CONTRAST_RecommendationHub_ClearUserCache_ForAnotherUser_IsRefused()
    {
        var harness = new HubHarness();
        var (hub, cache) = NewRecommendationHub();
        using var _hub = harness.Attach(hub);

        await hub.ClearUserCache(OtherUserId);

        cache.Verify(c => c.Remove(It.IsAny<object>()), Times.Never);
        harness.Clients.Verify(c => c.Group(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task FIXED_RecommendationHub_ClearUserCache_ForSelf_IsRefusedForNonAdmin()
    {
        // S16: ClearUserCache is an admin tool. The old inline check let the
        // owner through and only knew the "Admin" role (not SuperAdmin).
        var harness = new HubHarness();
        var (hub, cache) = NewRecommendationHub();
        using var _hub = harness.Attach(hub);

        await hub.ClearUserCache(CallerUserId);

        cache.Verify(c => c.Remove(It.IsAny<object>()), Times.Never);
        harness.Clients.Verify(c => c.Group(It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData(RoleNames.Admin)]
    [InlineData(RoleNames.SuperAdmin)]
    public async Task RecommendationHub_ClearUserCache_AdminCaller_ClearsAndNotifiesTarget(string role)
    {
        var harness = new HubHarness(role);
        var (hub, cache) = NewRecommendationHub();
        using var _hub = harness.Attach(hub);

        await hub.ClearUserCache(OtherUserId);

        cache.Verify(c => c.Remove($"recommendations_{OtherUserId}"), Times.Once);
        harness.GroupProxy($"User_{OtherUserId}").Verify(p => p.SendCoreAsync(
            SignalRMethods.Recommendation.CacheCleared, It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ------------------------------------------------------------------
    // Join* taking a user id refuses anyone other than the caller
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(OtherUserId)]
    [InlineData("")]
    [InlineData(null)]
    public async Task CONTRAST_NotificationHub_JoinUserGroup_NonCallerId_IsRefused(string? targetUserId)
    {
        var harness = new HubHarness();
        using var hub = harness.Attach(NewNotificationHub());

        await hub.JoinUserGroup(targetUserId!);
        await hub.JoinUserAlertGroup(targetUserId!);

        harness.Groups.Verify(g => g.AddToGroupAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task NotificationHub_JoinUserGroup_OwnId_JoinsOwnGroup()
    {
        var harness = new HubHarness();
        using var hub = harness.Attach(NewNotificationHub());

        await hub.JoinUserGroup(CallerUserId);

        harness.Groups.Verify(g => g.AddToGroupAsync(
            CallerConnectionId, $"User_{CallerUserId}", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(OtherUserId)]
    [InlineData("")]
    [InlineData(null)]
    public async Task CONTRAST_SchedulingHub_JoinUserScheduleGroup_NonCallerId_IsRefused(string? targetUserId)
    {
        var harness = new HubHarness();
        using var hub = harness.Attach(new SchedulingHub(NullLogger<SchedulingHub>.Instance));

        await hub.JoinUserScheduleGroup(targetUserId!);

        harness.Groups.Verify(g => g.AddToGroupAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ------------------------------------------------------------------
    // Construction helpers
    // ------------------------------------------------------------------

    private static (RecommendationHub Hub, Mock<IMemoryCache> Cache) NewRecommendationHub()
    {
        var cache = new Mock<IMemoryCache>();
        var hub = new RecommendationHub(
            Mock.Of<IPersonalizedRecommendationManager>(),
            Mock.Of<IBoatSimilarityManager>(),
            Mock.Of<IDealQualityAnalyzer>(),
            Mock.Of<IUserPreferencesManager>(),
            Mock.Of<IUserService>(),
            NullLogger<RecommendationHub>.Instance,
            cache.Object,
            Mock.Of<IServiceScopeFactory>(),
            Mock.Of<IHubContext<RecommendationHub>>());
        return (hub, cache);
    }

    private static NotificationHub NewNotificationHub() => new(
        NullLogger<NotificationHub>.Instance,
        Mock.Of<IMemoryCache>(),
        Mock.Of<IDatabaseConfigurationProvider>(),
        Mock.Of<IServiceScopeFactory>(),
        Mock.Of<IHubContext<RecommendationHub>>());

    /// <summary>
    /// Mocked hub plumbing: a <see cref="HubCallerContext"/> for <c>user-a</c> in role
    /// <c>User</c>, an <see cref="IHubCallerClients"/> whose All/Group/User/Others/Caller
    /// return per-target <see cref="IClientProxy"/> mocks, and an <see cref="IGroupManager"/>.
    /// </summary>
    private sealed class HubHarness
    {
        private readonly Dictionary<string, Mock<IClientProxy>> _groupProxies = new(StringComparer.Ordinal);

        public Mock<HubCallerContext> Context { get; } = new();
        public Mock<IHubCallerClients> Clients { get; } = new();
        public Mock<IGroupManager> Groups { get; } = new();
        public Mock<IClientProxy> AllProxy { get; } = NewProxy();

        public HubHarness(string role = RoleNames.User)
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, CallerUserId),
                new Claim(ClaimTypes.Role, role),
            }, authenticationType: "Test"));

            Context.SetupGet(c => c.User).Returns(principal);
            Context.SetupGet(c => c.UserIdentifier).Returns(CallerUserId);
            Context.SetupGet(c => c.ConnectionId).Returns(CallerConnectionId);

            Clients.SetupGet(c => c.All).Returns(AllProxy.Object);
            Clients.SetupGet(c => c.Others).Returns(NewProxy().Object);
            Clients.Setup(c => c.Group(It.IsAny<string>())).Returns((string name) => GroupProxy(name).Object);
            Clients.Setup(c => c.User(It.IsAny<string>())).Returns(NewProxy().Object);

            Groups.Setup(g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            Groups.Setup(g => g.RemoveFromGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
        }

        public THub Attach<THub>(THub hub) where THub : Hub
        {
            hub.Context = Context.Object;
            hub.Clients = Clients.Object;
            hub.Groups = Groups.Object;
            return hub;
        }

        public Mock<IClientProxy> GroupProxy(string name)
        {
            lock (_groupProxies)
            {
                if (!_groupProxies.TryGetValue(name, out var proxy))
                {
                    proxy = NewProxy();
                    _groupProxies[name] = proxy;
                }
                return proxy;
            }
        }

        private static Mock<IClientProxy> NewProxy()
        {
            var proxy = new Mock<IClientProxy>();
            proxy.Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            return proxy;
        }
    }
}
