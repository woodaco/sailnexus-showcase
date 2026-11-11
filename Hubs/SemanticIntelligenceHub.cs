using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Services.Semantic;
using System.Security.Claims;

namespace SailNexus.Hubs;

[Authorize]
public class SemanticIntelligenceHub : Hub
{
    private readonly ILogger<SemanticIntelligenceHub> _logger;
    // T-0688: only the personalized pipeline is exercised by this hub
    // (RequestPersonalizedRecommendations). Take the narrowest interface.
    private readonly IPersonalizedRecommendationManager _personalized;
    private readonly ISemanticIntelligenceReadinessService _readiness;

    public SemanticIntelligenceHub(
        ILogger<SemanticIntelligenceHub> logger,
        IPersonalizedRecommendationManager personalized,
        ISemanticIntelligenceReadinessService readiness)
    {
        _logger = logger;
        _personalized = personalized;
        _readiness = readiness;
    }

    /// <summary>Lightweight keepalive invoked by frontend to detect zombie connections.</summary>
    public Task Ping() => Task.CompletedTask;

    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier ?? Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        _logger.LogInformation(
            "SignalR hub connect: hub={HubName} connectionId={ConnectionId} userId={UserId}",
            nameof(SemanticIntelligenceHub), Context.ConnectionId, userId ?? "(anonymous)");

        await Groups.AddToGroupAsync(Context.ConnectionId, "SemanticIntelligence");

        if (!string.IsNullOrEmpty(userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"User_{userId}");
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier ?? Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        _logger.LogInformation(
            "SignalR hub disconnect: hub={HubName} connectionId={ConnectionId} userId={UserId}",
            nameof(SemanticIntelligenceHub), Context.ConnectionId, userId ?? "(anonymous)");

        await base.OnDisconnectedAsync(exception);
    }

    public async Task SubscribeToAnalysis(string analysisId)
    {
        try
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Analysis_{analysisId}");
            _logger.LogDebug("User subscribed to analysis {AnalysisId}", analysisId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("SubscribeToAnalysis cancelled for {AnalysisId}", analysisId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error subscribing to analysis {AnalysisId}", analysisId);
            try
            {
                await Clients.Caller.SendAsync(SignalRMethods.Scraper.SemanticError, new SemanticErrorEvent($"Failed to subscribe to analysis {analysisId}"));
            }
            catch (OperationCanceledException)
        {
            // Caller disconnected mid-call — SignalR raises OperationCanceledException
            // on the hub task. Nothing to do; the connection is gone and no
            // observable state needs cleanup.
        }
        }
    }

    /// <summary>
    /// Opt the caller into the cluster admin group so they receive
    /// ClusteringStarted / Progress / Finished / ClusterChanged events.
    /// The frontend store calls this on bridge init; we don't gate on
    /// admin role here because the hub is already JWT-authenticated and
    /// the events leak no business data not already in the admin API.
    /// </summary>
    public async Task SubscribeToClusterAdmin()
    {
        try
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                SignalRMethods.SemanticIntelligence.ClusterAdminGroup);
            _logger.LogDebug("Connection {ConnectionId} joined ClusterAdmin group", Context.ConnectionId);
        }
        catch (OperationCanceledException)
        {
            // Caller disconnected mid-call — SignalR raises OperationCanceledException
            // on the hub task. Nothing to do; the connection is gone and no
            // observable state needs cleanup.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error joining ClusterAdmin group");
        }
    }

    public async Task UnsubscribeFromClusterAdmin()
    {
        try
        {
            await Groups.RemoveFromGroupAsync(
                Context.ConnectionId,
                SignalRMethods.SemanticIntelligence.ClusterAdminGroup);
        }
        catch (OperationCanceledException)
        {
            // Caller disconnected mid-call — SignalR raises OperationCanceledException
            // on the hub task. Nothing to do; the connection is gone and no
            // observable state needs cleanup.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error leaving ClusterAdmin group");
        }
    }

    public async Task UnsubscribeFromAnalysis(string analysisId)
    {
        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Analysis_{analysisId}");
            _logger.LogDebug("User unsubscribed from analysis {AnalysisId}", analysisId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("UnsubscribeFromAnalysis cancelled for {AnalysisId}", analysisId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unsubscribing from analysis {AnalysisId}", analysisId);
        }
    }

    public async Task SubscribeToScraper(int scraperId)
    {
        try
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Scraper_{scraperId}");
            _logger.LogDebug("User subscribed to scraper {ScraperId} semantic updates", scraperId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("SubscribeToScraper cancelled for {ScraperId}", scraperId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error subscribing to scraper {ScraperId}", scraperId);
            try
            {
                await Clients.Caller.SendAsync(SignalRMethods.Scraper.SemanticError, new SemanticErrorEvent($"Failed to subscribe to scraper {scraperId}"));
            }
            catch (OperationCanceledException)
        {
            // Caller disconnected mid-call — SignalR raises OperationCanceledException
            // on the hub task. Nothing to do; the connection is gone and no
            // observable state needs cleanup.
        }
        }
    }

    public async Task UnsubscribeFromScraper(int scraperId)
    {
        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Scraper_{scraperId}");
            _logger.LogDebug("User unsubscribed from scraper {ScraperId} semantic updates", scraperId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("UnsubscribeFromScraper cancelled for {ScraperId}", scraperId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unsubscribing from scraper {ScraperId}", scraperId);
        }
    }

    public async Task SubscribeToMarketCategory(string marketCategory)
    {
        try
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Market_{marketCategory}");
            _logger.LogDebug("User subscribed to market category {MarketCategory}", marketCategory);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("SubscribeToMarketCategory cancelled for {MarketCategory}", marketCategory);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error subscribing to market category {MarketCategory}", marketCategory);
            try
            {
                await Clients.Caller.SendAsync(SignalRMethods.Scraper.SemanticError, new SemanticErrorEvent($"Failed to subscribe to market category {marketCategory}"));
            }
            catch (OperationCanceledException)
        {
            // Caller disconnected mid-call — SignalR raises OperationCanceledException
            // on the hub task. Nothing to do; the connection is gone and no
            // observable state needs cleanup.
        }
        }
    }

    public async Task UnsubscribeFromMarketCategory(string marketCategory)
    {
        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Market_{marketCategory}");
            _logger.LogDebug("User unsubscribed from market category {MarketCategory}", marketCategory);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("UnsubscribeFromMarketCategory cancelled for {MarketCategory}", marketCategory);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unsubscribing from market category {MarketCategory}", marketCategory);
        }
    }

    public async Task RequestSemanticStatus()
    {
        try
        {
            var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            _logger.LogDebug("User {UserId} requested semantic intelligence status", userId);

            int indexedListingCount = 0;
            int clusterCount = 0;
            bool servicesHealthy = true;
            string status = "Available";

            try
            {
                indexedListingCount = await _readiness.GetBoatListingCountAsync();
                clusterCount = await _readiness.GetClusterCountAsync();
                if (indexedListingCount == 0 && clusterCount == 0)
                {
                    status = "NotReady";
                    servicesHealthy = false;
                }
            }
            catch (Exception readinessEx)
            {
                _logger.LogWarning(readinessEx, "Semantic readiness probe failed");
                status = "Degraded";
                servicesHealthy = false;
            }

            var payload = new SemanticIntelligenceStatusDto(
                Status: status,
                ServicesHealthy: servicesHealthy,
                IndexedListingCount: indexedListingCount,
                ClusterCount: clusterCount,
                LastUpdated: DateTime.UtcNow);

            await Clients.Caller.SendAsync(SignalRMethods.Scraper.SemanticStatusResponse, payload);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("RequestSemanticStatus cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error providing semantic status");
            try
            {
                await Clients.Caller.SendAsync(SignalRMethods.Scraper.SemanticError, new SemanticErrorEvent("Failed to get status"));
            }
            catch (OperationCanceledException)
        {
            // Caller disconnected mid-call — SignalR raises OperationCanceledException
            // on the hub task. Nothing to do; the connection is gone and no
            // observable state needs cleanup.
        }
        }
    }

    // W11-3: SignalR can bind the strongly-typed envelope directly via its
    // System.Text.Json hub-protocol pipeline — no need to round-trip through
    // Dictionary<string, object> + Serialize + Deserialize. The hub method
    // surface now matches what the controller hands the manager.
    public async Task RequestPersonalizedRecommendations(RecommendationRequest request)
    {
        try
        {
            var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                await Clients.Caller.SendAsync(SignalRMethods.Scraper.SemanticError, new SemanticErrorEvent("User not authenticated"));
                return;
            }

            _logger.LogDebug("User {UserId} requested personalized recommendations", userId);

            request ??= new RecommendationRequest();
            var result = await _personalized.GetPersonalizedRecommendationsAsync(userId, request);

            await Clients.Caller.SendAsync(SignalRMethods.Scraper.RecommendationUpdate, new
            {
                RequestId = Guid.NewGuid().ToString(),
                Status = "Completed",
                Recommendations = result.Recommendations,
                Insights = result.Insights,
                Alternatives = result.Alternatives,
                MarketContext = result.MarketContext,
                PersonalizationScore = result.PersonalizationScore,
                GeneratedAt = DateTime.UtcNow
            });
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("RequestPersonalizedRecommendations cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating personalized recommendations");
            try
            {
                await Clients.Caller.SendAsync(SignalRMethods.Scraper.SemanticError, new SemanticErrorEvent("Failed to generate recommendations"));
            }
            catch (OperationCanceledException)
        {
            // Caller disconnected mid-call — SignalR raises OperationCanceledException
            // on the hub task. Nothing to do; the connection is gone and no
            // observable state needs cleanup.
        }
        }
    }

    // W1-11: All Send* broadcast methods removed. Any authenticated client
    // could previously invoke them and forge admin-visible events on the
    // SemanticIntelligence group. Per CLAUDE.md, broadcasts originate
    // inside the stream consumer / background service via
    // ISemanticBroadcaster — never from a hub server method. Client
    // surface is now strictly Subscribe*/Unsubscribe*/Request* RPCs.
}

/// <summary>
/// W4-12: typed envelope for SemanticError SignalR pushes. Replaces the
/// anonymous <c>new { Error = "…" }</c> payloads scattered across the hub
/// — every client now receives the same JSON shape (`{ "error": "…" }`)
/// and TypeScript codegen can model it.
/// </summary>
public sealed record SemanticErrorEvent(string Error);

public class SemanticAnalysisProgressDto
{
    public string AnalysisId { get; set; } = "";
    public string AnalysisType { get; set; } = "";
    public string CurrentPhase { get; set; } = "";
    public int PercentageComplete { get; set; }
    public string StatusMessage { get; set; } = "";
    public long EstimatedRemainingMs { get; set; }
    public Dictionary<string, object> PhaseDetails { get; set; } = new();
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class SemanticInsightDto
{
    public string InsightId { get; set; } = "";
    public string InsightType { get; set; } = "";
    public string InsightCategory { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Confidence { get; set; }
    public Dictionary<string, object> Data { get; set; } = new();
    public List<string> ActionableItems { get; set; } = new();
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
}
