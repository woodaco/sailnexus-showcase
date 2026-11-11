using System.Net.Http.Json;
using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;

namespace SailNexus.Jobs;

/// <summary>
/// Hourly job that reads recent click-through signals from <c>SemanticSearchEvents</c> and
/// POSTs them to Python's collaborative filtering sync endpoint. This gives the CF engine
/// real user interaction data so its recommendations stop being cold-start guesses.
///
/// Scope: clicks in the last hour. Idempotency: the CF engine dedupes by (user_id, boat_id, interaction_type),
/// so re-sending the same event is harmless — we pick a fresh time window per run for simplicity.
/// </summary>
public class SemanticFeedbackSyncJob
{
    private readonly SailboatNexusContext _context;
    private readonly HttpClient _httpClient;
    private readonly ILogger<SemanticFeedbackSyncJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public SemanticFeedbackSyncJob(
        SailboatNexusContext context,
        IHttpClientFactory httpClientFactory,
        ILogger<SemanticFeedbackSyncJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _context = context;
        _httpClient = httpClientFactory.CreateClient("PythonScraperManager");
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    [AutomaticRetry(Attempts = 1)]
    [Queue("semantic")]
    public async Task RunAsync()
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(RunAsync));
            return;
        }

        var since = DateTime.UtcNow.AddHours(-1);

        // Pull click-through events that haven't been synced in this window yet.
        var clicks = await _context.SemanticSearchEvents
            .Where(e => e.ClickedBoatId != null
                        && e.ClickedAt != null
                        && e.ClickedAt >= since
                        && e.UserId != null)
            .Select(e => new
            {
                UserId = e.UserId!.Value,
                BoatId = e.ClickedBoatId!.Value
            })
            .ToListAsync();

        if (clicks.Count == 0)
        {
            _logger.LogDebug("Semantic feedback sync: no clicks in the last hour");
            return;
        }

        _logger.LogInformation("Semantic feedback sync: posting {Count} click signals to Python CF engine",
            clicks.Count);

        var successCount = 0;
        foreach (var click in clicks)
        {
            try
            {
                var body = new
                {
                    user_id = click.UserId.ToString(),
                    boat_listing_id = click.BoatId,
                    interaction_type = "click",
                    source = "hybrid_search"
                };

                var response = await _httpClient.PostAsJsonAsync(
                    "/api/v1/semantic/collaborative-filtering/interaction",
                    body,
                    JsonOptions);

                if (response.IsSuccessStatusCode)
                {
                    successCount++;
                }
                else
                {
                    _logger.LogDebug("CF interaction sync returned {StatusCode} for user={User} boat={Boat}",
                        response.StatusCode, click.UserId, click.BoatId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "CF interaction sync failed for user={User} boat={Boat}",
                    click.UserId, click.BoatId);
            }
        }

        _logger.LogInformation("Semantic feedback sync complete: {Success}/{Total} signals sent",
            successCount, clicks.Count);
    }
}
