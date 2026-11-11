using System.Security.Claims;
using System.Text.Encodings.Web;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Models.Configuration;
using SailNexus.Services;
using SailNexus.Services.Configuration;
using Xunit;

namespace SailNexus.Tests.Unit.Hubs;

/// <summary>
/// S16 / FIND-002 over the wire: a real SignalR client connected to the real
/// hub classes (in-process <see cref="TestServer"/>, long polling) tries to
/// invoke every fan-out method the hubs used to expose.
///
/// The caller is deliberately an <b>Admin</b>: the earlier slice role-gated these
/// methods, which still let an admin session (or a stolen admin token) forge
/// events for every user. After S16 the server must answer "Method does not
/// exist" whatever the caller's role. On the pre-S16 code these invocations
/// either succeeded (admin passes the gate; ungated Join/Notify methods) — so
/// every case here fails on the old hubs.
/// </summary>
[Trait("Category", "Unit")]
public sealed class HubClientBroadcastWireTests : IAsyncLifetime
{
    private const string RoleHeader = "X-Test-Role";
    private WebApplication _app = null!;
    private TestServer _server = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        builder.Services.AddSignalR();
        builder.Services.AddAuthentication(TestAuthHandler.Scheme)
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.Scheme, _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddMemoryCache();

        var configProvider = new Mock<IDatabaseConfigurationProvider>();
        configProvider.Setup(p => p.GetSignalRConfigurationAsync()).ReturnsAsync(new SignalRConfiguration());
        builder.Services.AddSingleton(configProvider.Object);
        builder.Services.AddSingleton(Mock.Of<IPersonalizedRecommendationManager>());
        builder.Services.AddSingleton(Mock.Of<IBoatSimilarityManager>());
        builder.Services.AddSingleton(Mock.Of<IDealQualityAnalyzer>());
        builder.Services.AddSingleton(Mock.Of<IUserPreferencesManager>());
        builder.Services.AddSingleton(Mock.Of<IUserService>());

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapHub<PriceUpdateHub>("/hubs/price");
        _app.MapHub<RecommendationHub>("/hubs/recommendation");
        _app.MapHub<NotificationHub>("/hubs/notification");
        _app.MapHub<SchedulingHub>("/hubs/scheduling");

        await _app.StartAsync();
        _server = _app.GetTestServer();
    }

    public async Task DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    public static IEnumerable<object[]> FormerFanOutInvocations()
    {
        object payload = new { message = "forged", price = 1m };
        object?[] Args(params object?[] a) => a;

        // PriceUpdateHub
        yield return new object[] { "/hubs/price", "SendPriceUpdateToBoat", Args(42, payload) };
        yield return new object[] { "/hubs/price", "SendMarketTrendUpdate", Args("cruiser", payload) };
        yield return new object[] { "/hubs/price", "BroadcastPriceUpdate", Args(payload) };
        yield return new object[] { "/hubs/price", "BroadcastMarketTrendUpdate", Args(payload) };
        yield return new object[] { "/hubs/price", "NotifyPriceChange", Args(42, payload) };
        yield return new object[] { "/hubs/price", "NotifyMarketTrend", Args("cruiser", payload) };
        yield return new object[] { "/hubs/price", "BroadcastMarketAlert", Args(payload) };
        yield return new object[] { "/hubs/price", "NotifyPriceRangeAlert", Args(0m, 50000m, payload) };
        yield return new object[] { "/hubs/price", "NotifyLocationPriceAlert", Args("Annapolis", payload) };
        yield return new object[] { "/hubs/price", "ProcessBatchPriceUpdates", Args(new[] { new { boatId = 42, priceUpdate = payload } }) };

        // RecommendationHub
        yield return new object[] { "/hubs/recommendation", "JoinRecommendationGroup", Args("User_victim") };
        yield return new object[] { "/hubs/recommendation", "LeaveRecommendationGroup", Args("User_victim") };
        yield return new object[] { "/hubs/recommendation", "SendPersonalizedRecommendations", Args("victim", new { }) };
        yield return new object[] { "/hubs/recommendation", "BroadcastMarketTrends", Args(new { }) };
        yield return new object[] { "/hubs/recommendation", "NotifyNewRecommendations", Args("victim", 3) };
        yield return new object[] { "/hubs/recommendation", "SendScoreUpdate", Args(42, 9.5m, "forged") };
        yield return new object[] { "/hubs/recommendation", "NotifyDealQualityChange", Args(42, new { }) };
        yield return new object[] { "/hubs/recommendation", "BroadcastSeasonalInsights", Args(new { }) };
        yield return new object[] { "/hubs/recommendation", "NotifySimilarBoatsFound", Args("victim", 42, Array.Empty<object>()) };
        yield return new object[] { "/hubs/recommendation", "PreloadRecommendations", Args(new[] { "victim" }) };

        // NotificationHub
        yield return new object[] { "/hubs/notification", "SendNotificationToUser", Args("victim", payload) };
        yield return new object[] { "/hubs/notification", "SendPriceAlertToUser", Args("victim", payload) };
        yield return new object[] { "/hubs/notification", "BroadcastNotification", Args(payload) };
        yield return new object[] { "/hubs/notification", "SendNotificationToSpecificUser", Args("victim", payload) };
        yield return new object[] { "/hubs/notification", "SendPriceAlertToSpecificUser", Args("victim", payload) };
        yield return new object[] { "/hubs/notification", "BroadcastSystemNotification", Args(payload) };
        yield return new object[] { "/hubs/notification", "SendAdminNotification", Args(payload) };
        yield return new object[] { "/hubs/notification", "SendScraperNotification", Args(7, payload) };
        yield return new object[] { "/hubs/notification", "SendNotificationWithRetry", Args("victim", payload, 1) };
        yield return new object[] { "/hubs/notification", "SendBatchNotifications", Args(new Dictionary<string, object> { ["victim"] = payload }) };
        yield return new object[] { "/hubs/notification", "SendPriceDropAlert", Args("victim", payload) };
        yield return new object[] { "/hubs/notification", "SendAlertTriggered", Args("victim", 1, "alert", 1, Array.Empty<object>()) };
        yield return new object[] { "/hubs/notification", "SendAlertHistoryUpdate", Args("victim", payload) };

        // SchedulingHub
        yield return new object[] { "/hubs/scheduling", "SendBatchJobUpdates", Args(new object[] { new { jobId = 1 } }) };
    }

    [Theory]
    [MemberData(nameof(FormerFanOutInvocations))]
    public async Task FormerFanOutMethod_EvenForAnAdmin_DoesNotExistOnTheWire(string path, string method, object?[] args)
    {
        await using var connection = await ConnectAsync(path, RoleNames.Admin);

        var act = () => connection.InvokeCoreAsync(method, args);

        (await act.Should().ThrowAsync<HubException>())
            .Which.Message.Should().Contain("Method does not exist", $"{method} must not be invokable by a client (FIND-002)");
    }

    [Theory]
    [InlineData("/hubs/price")]
    [InlineData("/hubs/recommendation")]
    [InlineData("/hubs/notification")]
    [InlineData("/hubs/scheduling")]
    public async Task Ping_StillInvokable_ProvesTheHarnessReachesTheHub(string path)
    {
        await using var connection = await ConnectAsync(path, RoleNames.User);

        var act = () => connection.InvokeCoreAsync("Ping", Array.Empty<object?>());

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task ClearUserCache_OrdinaryUser_IsRejectedByTheInvocationGate()
    {
        await using var connection = await ConnectAsync("/hubs/recommendation", RoleNames.User);

        var act = () => connection.InvokeCoreAsync("ClearUserCache", new object?[] { TestAuthHandler.UserId });

        (await act.Should().ThrowAsync<HubException>())
            .Which.Message.Should().Contain("unauthorized");
    }

    [Theory]
    [InlineData(RoleNames.Admin)]
    [InlineData(RoleNames.SuperAdmin)]
    public async Task ClearUserCache_AdminCaller_IsAccepted(string role)
    {
        await using var connection = await ConnectAsync("/hubs/recommendation", role);

        var act = () => connection.InvokeCoreAsync("ClearUserCache", new object?[] { "someone-else" });

        await act.Should().NotThrowAsync();
    }

    private async Task<HubConnection> ConnectAsync(string path, string role)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_server.BaseAddress, path), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => _server.CreateHandler();
                options.Headers[RoleHeader] = role;
            })
            .Build();
        await connection.StartAsync();
        return connection;
    }

    private sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string Scheme = "HubWireTest";
        public const string UserId = "user-a";

        public TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers.TryGetValue(RoleHeader, out var value) && !string.IsNullOrEmpty(value)
                ? value.ToString()
                : RoleNames.User;

            var identity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, UserId),
                new Claim(ClaimTypes.Role, role),
            }, Scheme);

            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme)));
        }
    }
}
