using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using SailNexus.Hubs;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// SignalR fan-out endpoints used by the E2E <c>SignalRTestHelper</c>
/// to drive hub broadcasts from the test process. Each endpoint resolves
/// the appropriate <see cref="IHubContext{THub}"/> from a fresh DI scope
/// and pushes the message to the same group(s) the production code uses.
/// </summary>
public sealed partial class TestFixturesController
{
    public sealed record HubScraperStatusBody(string ScraperId, string Status, object? Details);
    public sealed record HubScraperProgressBody(string ScraperId, object Progress);
    public sealed record HubScraperLifecycleBody(string ScraperId, object? Payload);
    public sealed record HubScraperSubscriptionBody(int ScraperId, string Status, object? Details);

    public sealed record HubNotificationUserBody(string UserId, object Notification);
    public sealed record HubNotificationAdminBody(object Notification);
    public sealed record HubNotificationAllBody(object Notification);

    public sealed record HubPriceAlertBody(string? UserId, object AlertData);
    public sealed record HubPriceDropBody(string? UserId, int BoatId, decimal OldPrice, decimal NewPrice);
    public sealed record HubPriceUpdateBody(int BoatId, decimal NewPrice);
    public sealed record HubMarketTrendBody(string Category, object TrendData);
    public sealed record HubAlertTriggeredBody(string? UserId, int AlertId, string AlertName, int MatchCount, object[] Boats);

    public sealed record HubSemanticAnalysisBody(string AnalysisId, object? Data);
    public sealed record HubSemanticClusteringBody(string AnalysisId, object Data);
    public sealed record HubSemanticRecommendationsBody(string UserId, object Data);
    public sealed record HubSemanticMarketBody(string ScraperId, string Status, object? Details);

    [HttpPost("signalr/scraper/status")]
    public async Task<IActionResult> SignalRScraperStatus([FromBody] HubScraperStatusBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<ScraperHub>>();
        await hub.Clients.Group("MonitoringGroup").SendAsync("ReceiveScraperStatusUpdate", body.ScraperId, body.Status, body.Details, ct);
        await hub.Clients.Group("AdminNotifications").SendAsync("ReceiveScraperStatusUpdate", body.ScraperId, body.Status, body.Details, ct);
        return Ok();
    }

    [HttpPost("signalr/scraper/progress")]
    public async Task<IActionResult> SignalRScraperProgress([FromBody] HubScraperProgressBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<ScraperHub>>();
        await hub.Clients.Group("MonitoringGroup").SendAsync("ReceiveScraperProgress", body.ScraperId, body.Progress, ct);
        return Ok();
    }

    [HttpPost("signalr/scraper/started")]
    public async Task<IActionResult> SignalRScraperStarted([FromBody] HubScraperLifecycleBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<ScraperHub>>();
        var payload = new { scraperId = body.ScraperId, pythonService = true, details = body.Payload };
        await hub.Clients.All.SendAsync("ScrapingStarted", payload, ct);
        return Ok();
    }

    [HttpPost("signalr/scraper/completed")]
    public async Task<IActionResult> SignalRScraperCompleted([FromBody] HubScraperLifecycleBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<ScraperHub>>();
        var payload = new { scraperId = body.ScraperId, pythonService = true, result = body.Payload };
        await hub.Clients.All.SendAsync("ScrapingCompleted", payload, ct);
        return Ok();
    }

    [HttpPost("signalr/scraper/error")]
    public async Task<IActionResult> SignalRScraperError([FromBody] HubScraperLifecycleBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<ScraperHub>>();
        var payload = new
        {
            scraperId = body.ScraperId,
            pythonService = true,
            error = body.Payload ?? new { message = "Test error", code = "TEST_ERROR" }
        };
        await hub.Clients.All.SendAsync("ScrapingError", payload, ct);
        return Ok();
    }

    [HttpPost("signalr/scraper/subscription-notification")]
    public async Task<IActionResult> SignalRScraperSubscriptionNotification(
        [FromBody] HubScraperSubscriptionBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();
        var payload = new { scraperId = body.ScraperId, status = body.Status, details = body.Details, timestamp = DateTime.UtcNow.ToString("o") };
        await hub.Clients.Group($"Scraper_{body.ScraperId}").SendAsync("ReceiveScraperStatusUpdate", payload, ct);
        return Ok();
    }

    [HttpPost("signalr/notification/user")]
    public async Task<IActionResult> SignalRNotificationUser([FromBody] HubNotificationUserBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();
        if (!string.IsNullOrEmpty(body.UserId))
            await hub.Clients.Group($"User_{body.UserId}").SendAsync("ReceiveNotification", body.Notification, ct);
        else
            await hub.Clients.All.SendAsync("ReceiveNotification", body.Notification, ct);
        return Ok();
    }

    [HttpPost("signalr/notification/all")]
    public async Task<IActionResult> SignalRNotificationAll([FromBody] HubNotificationAllBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();
        await hub.Clients.All.SendAsync("ReceiveNotification", body.Notification, ct);
        return Ok();
    }

    [HttpPost("signalr/notification/admins")]
    public async Task<IActionResult> SignalRNotificationAdmins([FromBody] HubNotificationAdminBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();
        await hub.Clients.Group("AdminNotifications").SendAsync("ReceiveNotification", body.Notification, ct);
        return Ok();
    }

    [HttpPost("signalr/price-alert")]
    public async Task<IActionResult> SignalRPriceAlert([FromBody] HubPriceAlertBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();
        if (!string.IsNullOrEmpty(body.UserId))
            await hub.Clients.Group($"User_{body.UserId}").SendAsync("ReceivePriceAlert", body.AlertData, ct);
        else
            await hub.Clients.All.SendAsync("ReceivePriceAlert", body.AlertData, ct);
        return Ok();
    }

    [HttpPost("signalr/price-drop")]
    public async Task<IActionResult> SignalRPriceDrop([FromBody] HubPriceDropBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();
        var payload = new
        {
            boatId = body.BoatId,
            oldPrice = body.OldPrice,
            newPrice = body.NewPrice,
            priceChange = body.OldPrice - body.NewPrice,
            percentChange = body.OldPrice == 0 ? 0 : ((body.OldPrice - body.NewPrice) / body.OldPrice) * 100,
            timestamp = DateTime.UtcNow.ToString("o"),
        };
        if (!string.IsNullOrEmpty(body.UserId))
            await hub.Clients.Group($"User_{body.UserId}").SendAsync("PriceDropAlert", payload, ct);
        else
            await hub.Clients.All.SendAsync("PriceDropAlert", payload, ct);
        return Ok();
    }

    [HttpPost("signalr/price-update")]
    public async Task<IActionResult> SignalRPriceUpdate([FromBody] HubPriceUpdateBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<PriceUpdateHub>>();
        var priceUpdate = new
        {
            boatId = body.BoatId,
            currentPrice = body.NewPrice,
            source = "scraper",
            timestamp = DateTime.UtcNow.ToString("o"),
        };
        await hub.Clients.Group($"Boat_{body.BoatId}").SendAsync("ReceivePriceUpdate", priceUpdate, ct);
        await hub.Clients.All.SendAsync("ReceivePriceUpdate", priceUpdate, ct);

        var ranges = new[] { (0m, 50000m), (50000m, 100000m), (100000m, 200000m), (200000m, 500000m), (500000m, decimal.MaxValue) };
        foreach (var (min, max) in ranges)
        {
            if (body.NewPrice >= min && body.NewPrice < max)
            {
                var rangePayload = new { boatId = body.BoatId, priceUpdate, priceRange = new { min, max } };
                await hub.Clients.Group($"PriceRange_{min}_{max}").SendAsync("ReceivePriceRangeAlert", rangePayload, ct);
                break;
            }
        }
        var locationPayload = new { boatId = body.BoatId, currentPrice = body.NewPrice, timestamp = DateTime.UtcNow.ToString("o") };
        await hub.Clients.All.SendAsync("ReceiveLocationPriceAlert", locationPayload, ct);
        return Ok();
    }

    [HttpPost("signalr/market-trend")]
    public async Task<IActionResult> SignalRMarketTrend([FromBody] HubMarketTrendBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<PriceUpdateHub>>();
        await hub.Clients.Group($"Market_{body.Category}").SendAsync("ReceiveMarketTrendUpdate", body.TrendData, ct);
        await hub.Clients.All.SendAsync("ReceiveMarketTrendUpdate", body.TrendData, ct);
        return Ok();
    }

    [HttpPost("signalr/alert-triggered")]
    public async Task<IActionResult> SignalRAlertTriggered([FromBody] HubAlertTriggeredBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();
        var payload = new
        {
            alertId = body.AlertId,
            alertName = body.AlertName,
            matchCount = body.MatchCount,
            boats = body.Boats,
            triggeredAt = DateTime.UtcNow,
        };
        if (!string.IsNullOrEmpty(body.UserId))
            await hub.Clients.Group($"User_{body.UserId}").SendAsync("AlertTriggered", payload, ct);
        else
            await hub.Clients.All.SendAsync("AlertTriggered", payload, ct);
        return Ok();
    }

    [HttpPost("signalr/semantic/analysis-started")]
    public async Task<IActionResult> SignalRSemanticAnalysisStarted([FromBody] HubSemanticAnalysisBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<SemanticIntelligenceHub>>();
        await hub.Clients.All.SendAsync("SemanticAnalysisStarted", body.AnalysisId, body.Data, ct);
        return Ok();
    }

    [HttpPost("signalr/semantic/analysis-completed")]
    public async Task<IActionResult> SignalRSemanticAnalysisCompleted([FromBody] HubSemanticAnalysisBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<SemanticIntelligenceHub>>();
        await hub.Clients.All.SendAsync("SemanticAnalysisCompleted", body.AnalysisId, body.Data, ct);
        return Ok();
    }

    [HttpPost("signalr/semantic/clustering")]
    public async Task<IActionResult> SignalRSemanticClustering([FromBody] HubSemanticClusteringBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<ScraperHub>>();
        await hub.Clients.All.SendAsync("ClusteringResults", body.AnalysisId, body.Data, ct);
        return Ok();
    }

    [HttpPost("signalr/semantic/recommendations")]
    public async Task<IActionResult> SignalRSemanticRecommendations([FromBody] HubSemanticRecommendationsBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<ScraperHub>>();
        await hub.Clients.All.SendAsync("PersonalizedRecommendations", body.Data, ct);
        return Ok();
    }

    [HttpPost("signalr/semantic/market-intelligence")]
    public async Task<IActionResult> SignalRSemanticMarketIntelligence([FromBody] HubSemanticMarketBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<SemanticIntelligenceHub>>();
        var payload = new { scraperId = body.ScraperId, status = body.Status, details = body.Details };
        await hub.Clients.Group("SemanticIntelligence").SendAsync("MarketIntelligenceUpdate", payload, ct);
        return Ok();
    }
}
