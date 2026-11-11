using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class ManagedLlmHealthProbe : IManagedLlmHealthProbe
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<ManagedLlmHealthProbe> _logger;

    public ManagedLlmHealthProbe(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpFactory,
        ILogger<ManagedLlmHealthProbe> logger)
    {
        _scopeFactory = scopeFactory;
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public async Task<bool> ProbeReadyOnceAsync(
        string containerName, int hostPort, string? apiKey, TimeSpan timeout, CancellationToken ct)
    {
        var client = _httpFactory.CreateClient();
        client.Timeout = timeout;
        // hostPort unused now that backend is in Docker — kept in signature
        // so existing callers don't need to change. Probe via the
        // container-DNS routing URL.
        _ = hostPort;
        var url = ManagedLlmHelpers.BuildRoutingUrl(containerName) + "/v1/models";
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrEmpty(apiKey))
            {
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
            }
            using var resp = await client.SendAsync(req, ct);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Readiness probe failed for container {Container}", containerName);
            return false;
        }
    }

    public async Task<ManagedLlmHealthSummary> GetHealthSummaryAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var rows = await db.ManagedLlmInstances
            .AsNoTracking()
            .Select(i => i.Status)
            .ToListAsync(ct);
        var total = rows.Count;
        var running = rows.Count(s => s == ManagedInstanceStatus.Running);
        // Healthy currently mirrors Running — the reconciler flips dead
        // containers to Crashed within its 30s tick. If we ever need a
        // tighter signal we can subtract instances whose LastError is recent.
        var healthy = running;
        return new ManagedLlmHealthSummary(total, running, healthy);
    }

    public async Task MarkInstanceRequestAsync(int instanceId, CancellationToken ct = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var cache = scope.ServiceProvider
                .GetService<SailNexus.Infrastructure.ICacheService>();
            if (cache is null) return;

            // Two-hour TTL — comfortably longer than the largest reasonable
            // IdleStopMinutes value, so the reaper sees a fresh "just used"
            // timestamp rather than a missing key on every active instance.
            await cache.SetAsync(
                ManagedLlmHelpers.LastRequestCacheKey(instanceId),
                DateTime.UtcNow,
                TimeSpan.FromHours(2),
                ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc,
                "MarkInstanceRequestAsync failed for instance {Id} (non-fatal)",
                instanceId);
        }
    }
}
