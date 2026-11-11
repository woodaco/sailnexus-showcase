using SailNexus.Managers.Abstract.Configuration;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Behavior-preserving lift of the former
/// <c>ConfigurationManager.NotifyPythonServiceConfigReloadAsync</c>
/// out of the partial-class god-class as part of T-0688
/// (Wave F sub-slice 2 — Config family). Every narrow Config manager
/// takes this notifier instead of the full IConfigurationManager just
/// to fire the reload webhook.
/// </summary>
public sealed class PythonConfigReloadNotifier : IPythonConfigReloadNotifier
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<PythonConfigReloadNotifier> _logger;

    public PythonConfigReloadNotifier(
        IHttpClientFactory httpClientFactory,
        ILogger<PythonConfigReloadNotifier> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task NotifyPythonServiceConfigReloadAsync(CancellationToken cancellationToken = default)
    {
        const int maxRetries = 3;

        // Use the registered named client which includes PythonScraperAuthHandler
        // (adds the X-Api-Key header).
        var client = _httpClientFactory.CreateClient("PythonScraperManager");

        // Fast-path: if Python isn't up yet, skip the 3-retry dance entirely.
        // Python's own 60s poll will pick up whatever we just wrote to the DB
        // — firing the webhook now just produces 6+ wasted HTTP calls and a
        // stream of WARN/ERR log lines during cold boot.
        try
        {
            using var healthReq = new HttpRequestMessage(HttpMethod.Head, "api/v1/health");
            using var healthCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            healthCts.CancelAfter(TimeSpan.FromSeconds(1));
            using var healthResp = await client.SendAsync(healthReq, healthCts.Token);
            if (!healthResp.IsSuccessStatusCode)
            {
                _logger.LogInformation(
                    "Python service not yet reachable (status {Status}) — skipping reload webhook; " +
                    "changes will be picked up on Python's 60s poll.",
                    healthResp.StatusCode);
                return;
            }
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex,
                "Python service not yet reachable — skipping reload webhook; " +
                "changes will be picked up on Python's 60s poll.");
            return;
        }

        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                var response = await client.PostAsync(
                    "api/v1/admin/config/reload",
                    new StringContent("{}", System.Text.Encoding.UTF8, "application/json"),
                    cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadAsStringAsync(cancellationToken);
                    _logger.LogInformation(
                        "Python config reload confirmed on attempt {Attempt}: {Result}",
                        attempt, result);
                    return;
                }

                _logger.LogWarning(
                    "Python config reload attempt {Attempt}/{Max} returned {Status}",
                    attempt, maxRetries, response.StatusCode);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Python config reload attempt {Attempt}/{Max} failed",
                    attempt, maxRetries);
            }

            if (attempt < maxRetries)
            {
                await Task.Delay(TimeSpan.FromSeconds(2 * attempt), cancellationToken);
            }
        }

        // Warning, not Error — Python's polling fallback keeps the system
        // correct; a missed webhook is ~60s of stale routing, not an outage.
        _logger.LogWarning(
            "Failed to confirm Python config reload after {Max} attempts. " +
            "Python service will pick up changes via polling within 60 seconds.",
            maxRetries);
    }
}
