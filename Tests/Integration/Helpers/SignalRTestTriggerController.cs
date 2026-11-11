using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using System.Text.Json;

namespace SailNexus.Tests.Integration.Helpers;

/// <summary>
/// Test-only controller that provides endpoints for triggering SignalR events during E2E tests.
/// These endpoints are used by SignalRTestHelper to simulate real-time events.
/// This controller is registered in the test pipeline via TestWebApplicationFactory.AddApplicationPart.
///
/// IMPORTANT: The payloads accepted here must match what SignalRTestHelper sends,
/// and the event names must match what the hub event subscriptions expect.
/// </summary>
[ApiController]
[Route("api/test")]
public class SignalRTestTriggerController : ControllerBase
{
    private readonly IHubContext<ScraperHub> _scraperHub;
    private readonly IHubContext<NotificationHub> _notificationHub;
    private readonly IHubContext<PriceUpdateHub> _priceUpdateHub;
    private readonly IHubContext<SemanticIntelligenceHub> _semanticHub;

    public SignalRTestTriggerController(
        IHubContext<ScraperHub> scraperHub,
        IHubContext<NotificationHub> notificationHub,
        IHubContext<PriceUpdateHub> priceUpdateHub,
        IHubContext<SemanticIntelligenceHub> semanticHub)
    {
        _scraperHub = scraperHub;
        _notificationHub = notificationHub;
        _priceUpdateHub = priceUpdateHub;
        _semanticHub = semanticHub;
    }

    #region Scraper Events

    /// <summary>
    /// Trigger scraper status update.
    /// SignalRTestHelper sends: { scraperId, status, details, timestamp }
    /// ScraperHub sends "ReceiveScraperStatusUpdate" with (scraperId, status, details) to MonitoringGroup.
    /// Must send separate arguments to match hub signature: SendAsync("ReceiveScraperStatusUpdate", scraperId, status, details).
    /// </summary>
    [HttpPost("trigger-scraper-status")]
    public async Task<IActionResult> TriggerScraperStatus([FromBody] JsonElement payload)
    {
        var scraperId = payload.GetProperty("scraperId").GetString() ?? "";
        var status = payload.GetProperty("status").GetString() ?? "";
        var details = payload.TryGetProperty("details", out var d) ? (object?)d : null;

        // Send to MonitoringGroup to match ScraperHub.SendScraperStatusUpdate behavior
        await _scraperHub.Clients.Group("MonitoringGroup").SendAsync(SignalRMethods.Scraper.ReceiveScraperStatusUpdate, scraperId, status, details);
        // Also send to AdminNotifications group to match ScraperHub behavior
        await _scraperHub.Clients.Group("AdminNotifications").SendAsync(SignalRMethods.Scraper.ReceiveScraperStatusUpdate, scraperId, status, details);
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger scraper progress update.
    /// SignalRTestHelper sends: { scraperId, progress, timestamp }
    /// ScraperHub sends "ReceiveScraperProgress" with (scraperId, progress) to MonitoringGroup.
    /// Must send separate arguments to match hub signature.
    /// </summary>
    [HttpPost("trigger-scraper-progress")]
    public async Task<IActionResult> TriggerScraperProgress([FromBody] JsonElement payload)
    {
        var scraperId = payload.GetProperty("scraperId").GetString() ?? "";
        var progress = payload.TryGetProperty("progress", out var p) ? (object?)p : null;

        await _scraperHub.Clients.Group("MonitoringGroup").SendAsync(SignalRMethods.Scraper.ReceiveScraperProgress, scraperId, progress);
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger scraper started event.
    /// SignalRTestHelper sends: { scraperId, details, timestamp }
    /// ScraperHub sends "ScrapingStarted" with { scraperId, pythonService, details }.
    /// </summary>
    [HttpPost("trigger-scraper-started")]
    public async Task<IActionResult> TriggerScraperStarted([FromBody] JsonElement payload)
    {
        var scraperId = payload.GetProperty("scraperId").GetString() ?? "";
        var details = payload.TryGetProperty("details", out var d) ? (object?)d : null;

        await _scraperHub.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingStarted, new
        {
            scraperId,
            pythonService = true,
            details
        });
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger scraper completed event.
    /// SignalRTestHelper sends: { scraperId, result, timestamp }
    /// ScraperHub sends "ScrapingCompleted" with { scraperId, pythonService, result }.
    /// </summary>
    [HttpPost("trigger-scraper-completed")]
    public async Task<IActionResult> TriggerScraperCompleted([FromBody] JsonElement payload)
    {
        var scraperId = payload.GetProperty("scraperId").GetString() ?? "";
        var result = payload.TryGetProperty("result", out var r) ? (object?)r : null;

        await _scraperHub.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingCompleted, new
        {
            scraperId,
            pythonService = true,
            result
        });
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger scraper error event.
    /// SignalRTestHelper sends: { scraperId, error, timestamp }
    /// ScraperHub sends "ScrapingError" with { scraperId, pythonService, error }.
    /// </summary>
    [HttpPost("trigger-scraper-error")]
    public async Task<IActionResult> TriggerScraperError([FromBody] JsonElement payload)
    {
        var scraperId = payload.GetProperty("scraperId").GetString() ?? "";
        var error = payload.TryGetProperty("error", out var e) ? (object?)e : null;

        await _scraperHub.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingError, new
        {
            scraperId,
            pythonService = true,
            error
        });
        return Ok(new { success = true });
    }

    #endregion

    #region Price Alert Events (sent via NotificationHub)

    /// <summary>
    /// Trigger price alert for a user.
    /// SignalRTestHelper sends: { userId, alert: { alertId, alertName, boatId, oldPrice, newPrice }, timestamp }
    /// NotificationHub sends "ReceivePriceAlert" to User_{userId} group.
    /// </summary>
    [HttpPost("trigger-price-alert")]
    public async Task<IActionResult> TriggerPriceAlert([FromBody] JsonElement payload)
    {
        var userId = payload.TryGetProperty("userId", out var u) ? u.GetString() : null;
        var alert = payload.TryGetProperty("alert", out var a) ? (object?)a : null;

        if (!string.IsNullOrEmpty(userId))
        {
            await _notificationHub.Clients.Group($"User_{userId}").SendAsync(SignalRMethods.Notification.ReceivePriceAlert, alert);
        }
        else
        {
            await _notificationHub.Clients.All.SendAsync(SignalRMethods.Notification.ReceivePriceAlert, alert);
        }
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger price drop alert for a user.
    /// SignalRTestHelper sends: { userId, boatId, oldPrice, newPrice, priceChange, percentChange, timestamp }
    /// NotificationHub sends "PriceDropAlert" to User_{userId} group.
    /// </summary>
    [HttpPost("trigger-price-drop-alert")]
    public async Task<IActionResult> TriggerPriceDropAlert([FromBody] JsonElement payload)
    {
        var userId = payload.TryGetProperty("userId", out var u) ? u.GetString() : null;

        var message = new
        {
            boatId = payload.TryGetProperty("boatId", out var b) ? b.GetInt32() : 0,
            oldPrice = payload.TryGetProperty("oldPrice", out var op) ? op.GetDecimal() : 0m,
            newPrice = payload.TryGetProperty("newPrice", out var np) ? np.GetDecimal() : 0m,
            priceChange = payload.TryGetProperty("priceChange", out var pc) ? pc.GetDecimal() : 0m,
            percentChange = payload.TryGetProperty("percentChange", out var pct) ? pct.GetDecimal() : 0m,
            timestamp = DateTime.UtcNow.ToString("o")
        };

        if (!string.IsNullOrEmpty(userId))
        {
            await _notificationHub.Clients.Group($"User_{userId}").SendAsync(SignalRMethods.Notification.PriceDropAlert, message);
        }
        else
        {
            await _notificationHub.Clients.All.SendAsync(SignalRMethods.Notification.PriceDropAlert, message);
        }
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger price update for a boat.
    /// SignalRTestHelper sends: { boatId, newPrice, timestamp }
    /// PriceUpdateHub sends "ReceivePriceUpdate" to all clients (and price range groups).
    /// </summary>
    [HttpPost("trigger-price-update")]
    public async Task<IActionResult> TriggerPriceUpdate([FromBody] JsonElement payload)
    {
        var boatId = payload.TryGetProperty("boatId", out var b) ? b.GetInt32() : 0;
        var newPrice = payload.TryGetProperty("newPrice", out var np) ? np.GetDecimal() : 0m;

        var priceUpdate = new
        {
            boatId,
            currentPrice = newPrice,
            source = "scraper",
            timestamp = DateTime.UtcNow.ToString("o")
        };

        // Send to boat-specific group and all clients
        await _priceUpdateHub.Clients.Group($"Boat_{boatId}").SendAsync(SignalRMethods.PriceUpdate.ReceivePriceUpdate, priceUpdate);
        await _priceUpdateHub.Clients.All.SendAsync(SignalRMethods.PriceUpdate.ReceivePriceUpdate, priceUpdate);

        // Also send price range alerts for common price ranges
        var priceRanges = new[]
        {
            (0m, 50000m),
            (50000m, 100000m),
            (100000m, 200000m),
            (200000m, 500000m),
            (500000m, decimal.MaxValue)
        };

        foreach (var (min, max) in priceRanges)
        {
            if (newPrice >= min && newPrice < max)
            {
                var groupName = $"PriceRange_{min}_{max}";
                await _priceUpdateHub.Clients.Group(groupName).SendAsync(SignalRMethods.Notification.ReceivePriceRangeAlert, new
                {
                    boatId,
                    priceUpdate,
                    priceRange = new { min, max }
                });
                break;
            }
        }

        // Also send location price alerts to all location groups
        // (simplified: send to all, which would include location groups)
        await _priceUpdateHub.Clients.All.SendAsync(SignalRMethods.Notification.ReceiveLocationPriceAlert, new
        {
            boatId,
            currentPrice = newPrice,
            timestamp = DateTime.UtcNow.ToString("o")
        });

        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger market trend update.
    /// SignalRTestHelper sends: { category, trendData, timestamp }
    /// PriceUpdateHub sends "ReceiveMarketTrendUpdate" to Market_{category} group.
    /// </summary>
    [HttpPost("trigger-market-trend")]
    public async Task<IActionResult> TriggerMarketTrend([FromBody] JsonElement payload)
    {
        var category = payload.TryGetProperty("category", out var c) ? c.GetString() ?? "" : "";
        var trendData = payload.TryGetProperty("trendData", out var t) ? (object?)t : null;

        await _priceUpdateHub.Clients.Group($"Market_{category}").SendAsync(SignalRMethods.PriceUpdate.ReceiveMarketTrendUpdate, trendData);
        // Also send to all for tests that aren't in a specific group
        await _priceUpdateHub.Clients.All.SendAsync(SignalRMethods.PriceUpdate.ReceiveMarketTrendUpdate, trendData);
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger alert triggered notification.
    /// SignalRTestHelper sends: { userId, alertId, alertName, matchCount, boats, timestamp }
    /// NotificationHub sends "AlertTriggered" to User_{userId} group.
    /// </summary>
    [HttpPost("trigger-alert-triggered")]
    public async Task<IActionResult> TriggerAlertTriggered([FromBody] JsonElement payload)
    {
        var userId = payload.TryGetProperty("userId", out var u) ? u.GetString() : null;
        var alertId = payload.TryGetProperty("alertId", out var ai) ? ai.GetInt32() : 0;
        var alertName = payload.TryGetProperty("alertName", out var an) ? an.GetString() : "";
        var matchCount = payload.TryGetProperty("matchCount", out var mc) ? mc.GetInt32() : 0;
        var boats = payload.TryGetProperty("boats", out var b) ? (object?)b : null;

        var alertPayload = new
        {
            alertId,
            alertName,
            matchCount,
            boats,
            triggeredAt = DateTime.UtcNow
        };

        if (!string.IsNullOrEmpty(userId))
        {
            await _notificationHub.Clients.Group($"User_{userId}").SendAsync(SignalRMethods.Notification.AlertTriggered, alertPayload);
        }
        else
        {
            await _notificationHub.Clients.All.SendAsync(SignalRMethods.Notification.AlertTriggered, alertPayload);
        }
        return Ok(new { success = true });
    }

    #endregion

    #region Notification Events

    /// <summary>
    /// Trigger notification for a user.
    /// SignalRTestHelper sends: { userId, notification: { type, ... }, timestamp }
    /// NotificationHub sends "ReceiveNotification" to User_{userId} group.
    /// </summary>
    [HttpPost("trigger-notification")]
    public async Task<IActionResult> TriggerNotification([FromBody] JsonElement payload)
    {
        var userId = payload.TryGetProperty("userId", out var u) ? u.GetString() : null;
        var notification = payload.TryGetProperty("notification", out var n) ? (object?)n : null;

        if (!string.IsNullOrEmpty(userId))
        {
            await _notificationHub.Clients.Group($"User_{userId}").SendAsync(SignalRMethods.Notification.ReceiveNotification, notification);
        }
        else
        {
            await _notificationHub.Clients.All.SendAsync(SignalRMethods.Notification.ReceiveNotification, notification);
        }
        return Ok(new { success = true });
    }

    /// <summary>
    /// Broadcast notification to all users.
    /// SignalRTestHelper sends: { notification, timestamp }
    /// NotificationHub sends "ReceiveNotification" to all.
    /// </summary>
    [HttpPost("broadcast-notification")]
    public async Task<IActionResult> BroadcastNotification([FromBody] JsonElement payload)
    {
        var notification = payload.TryGetProperty("notification", out var n) ? (object?)n : null;

        await _notificationHub.Clients.All.SendAsync(SignalRMethods.Notification.ReceiveNotification, notification);
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger admin-only notification.
    /// SignalRTestHelper sends: { notification, timestamp }
    /// NotificationHub sends "ReceiveNotification" to AdminNotifications group.
    /// The group name "AdminNotifications" matches what NotificationHub.OnConnectedAsync uses
    /// and what NotificationHub.JoinAdminGroup uses.
    /// </summary>
    [HttpPost("trigger-admin-notification")]
    public async Task<IActionResult> TriggerAdminNotification([FromBody] JsonElement payload)
    {
        var notification = payload.TryGetProperty("notification", out var n) ? (object?)n : null;

        await _notificationHub.Clients.Group("AdminNotifications").SendAsync(SignalRMethods.Notification.ReceiveNotification, notification);
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger a malformed notification for error handling tests.
    /// Sends a deliberately malformed payload that should not crash clients.
    /// </summary>
    [HttpPost("trigger-malformed-notification")]
    public async Task<IActionResult> TriggerMalformedNotification()
    {
        // Send a notification with null/incomplete data to test graceful handling
        await _notificationHub.Clients.All.SendAsync(SignalRMethods.Notification.ReceiveNotification, (object?)null);
        return Ok(new { success = true });
    }

    #endregion

    #region Semantic Intelligence Events

    /// <summary>
    /// Trigger semantic analysis started.
    /// SignalRTestHelper sends: { analysisId, analysisData, timestamp }
    /// SemanticIntelligenceHub sends "SemanticAnalysisStarted" with (analysisId, analysisData) as separate arguments.
    /// Must send separate arguments to match hub signature.
    /// </summary>
    [HttpPost("trigger-semantic-analysis-started")]
    public async Task<IActionResult> TriggerSemanticAnalysisStarted([FromBody] JsonElement payload)
    {
        var analysisId = payload.TryGetProperty("analysisId", out var ai) ? ai.GetString() ?? "" : "";
        var analysisData = payload.TryGetProperty("analysisData", out var ad) ? (object?)ad : null;

        await _semanticHub.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticAnalysisStarted, analysisId, analysisData);
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger semantic analysis completed.
    /// SignalRTestHelper sends: { analysisId, analysisResult, timestamp }
    /// SemanticIntelligenceHub sends "SemanticAnalysisCompleted" with (analysisId, analysisResult) as separate arguments.
    /// Must send separate arguments to match hub signature.
    /// </summary>
    [HttpPost("trigger-semantic-analysis-completed")]
    public async Task<IActionResult> TriggerSemanticAnalysisCompleted([FromBody] JsonElement payload)
    {
        var analysisId = payload.TryGetProperty("analysisId", out var ai) ? ai.GetString() ?? "" : "";
        var analysisResult = payload.TryGetProperty("analysisResult", out var ar) ? (object?)ar : null;

        await _semanticHub.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticAnalysisCompleted, analysisId, analysisResult);
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger personalized recommendations.
    /// SignalRTestHelper sends: { userId, recommendationsData, timestamp }
    /// ScraperHub sends "PersonalizedRecommendations" to the specific user.
    /// </summary>
    [HttpPost("trigger-personalized-recommendations")]
    public async Task<IActionResult> TriggerPersonalizedRecommendations([FromBody] JsonElement payload)
    {
        var userId = payload.TryGetProperty("userId", out var u) ? u.GetString() : null;
        var recommendationsData = payload.TryGetProperty("recommendationsData", out var rd) ? (object?)rd : null;

        if (!string.IsNullOrEmpty(userId))
        {
            // ScraperHub uses Clients.User(userId) for personalized recommendations,
            // but in E2E tests the user identifier may not match. Send to all instead.
            await _scraperHub.Clients.All.SendAsync(SignalRMethods.Recommendation.PersonalizedRecommendations, recommendationsData);
        }
        else
        {
            await _scraperHub.Clients.All.SendAsync(SignalRMethods.Recommendation.PersonalizedRecommendations, recommendationsData);
        }
        return Ok(new { success = true });
    }

    /// <summary>
    /// Trigger clustering results.
    /// SignalRTestHelper sends: { analysisId, clusteringData, timestamp }
    /// ScraperHub sends "ClusteringResults" with (analysisId, clusteringData) as separate arguments.
    /// Must send separate arguments to match hub signature.
    /// </summary>
    [HttpPost("trigger-clustering-results")]
    public async Task<IActionResult> TriggerClusteringResults([FromBody] JsonElement payload)
    {
        var analysisId = payload.TryGetProperty("analysisId", out var ai) ? ai.GetString() ?? "" : "";
        var clusteringData = payload.TryGetProperty("clusteringData", out var cd) ? (object?)cd : null;

        await _scraperHub.Clients.All.SendAsync(SignalRMethods.Scraper.ClusteringResults, analysisId, clusteringData);
        return Ok(new { success = true });
    }

    #endregion
}
