using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Owns the AntiBotConfiguration row + the DomainStrategyCache table —
/// behavior-preserving lift from <c>ConfigurationManager.AntiBot.cs</c>
/// as part of T-0688 (Wave F sub-slice 2 — Config family).
/// </summary>
public sealed class AntiBotConfigurationManager : IAntiBotConfigurationManager
{
    private readonly SailboatNexusContext _context;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<AntiBotConfigurationManager> _logger;

    public AntiBotConfigurationManager(
        SailboatNexusContext context,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<AntiBotConfigurationManager> logger)
    {
        _context = context;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<AntiBotConfiguration> GetAntiBotConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.AntiBotConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new AntiBotConfiguration
            {
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _context.AntiBotConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return config;
    }

    public async Task<AntiBotConfiguration?> GetAntiBotConfigurationSafeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.AntiBotConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Anti-bot config DB query failed - returning null for Python startup");
            return null;
        }
    }

    public async Task<AntiBotConfiguration> UpdateAntiBotConfigurationAsync(UpdateAntiBotConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        var config = await GetAntiBotConfigurationAsync(cancellationToken);

        if (request.DefaultFetchStrategy != null) config.DefaultFetchStrategy = request.DefaultFetchStrategy;
        if (request.EnableSessionWarmup.HasValue) config.EnableSessionWarmup = request.EnableSessionWarmup.Value;
        if (request.WarmupTimeoutMs.HasValue) config.WarmupTimeoutMs = request.WarmupTimeoutMs.Value;

        if (request.SessionTtlSeconds.HasValue) config.SessionTtlSeconds = request.SessionTtlSeconds.Value;
        if (request.MaxSessionsPerDomain.HasValue) config.MaxSessionsPerDomain = request.MaxSessionsPerDomain.Value;

        if (request.RateLimitMinDelayMs.HasValue) config.RateLimitMinDelayMs = request.RateLimitMinDelayMs.Value;
        if (request.RateLimitMaxDelayMs.HasValue) config.RateLimitMaxDelayMs = request.RateLimitMaxDelayMs.Value;
        if (request.RateLimitMaxConcurrentPerDomain.HasValue) config.RateLimitMaxConcurrentPerDomain = request.RateLimitMaxConcurrentPerDomain.Value;

        if (request.CircuitBreakerOpenSeconds.HasValue) config.CircuitBreakerOpenSeconds = request.CircuitBreakerOpenSeconds.Value;
        if (request.CircuitBreakerBotDetectionOpenSeconds.HasValue) config.CircuitBreakerBotDetectionOpenSeconds = request.CircuitBreakerBotDetectionOpenSeconds.Value;
        if (request.CircuitBreakerGeoBlockOpenSeconds.HasValue) config.CircuitBreakerGeoBlockOpenSeconds = request.CircuitBreakerGeoBlockOpenSeconds.Value;
        if (request.CircuitBreakerCloudflareOpenSeconds.HasValue) config.CircuitBreakerCloudflareOpenSeconds = request.CircuitBreakerCloudflareOpenSeconds.Value;
        if (request.CircuitBreakerRateLimitOpenSeconds.HasValue) config.CircuitBreakerRateLimitOpenSeconds = request.CircuitBreakerRateLimitOpenSeconds.Value;

        if (request.StrategyLearnerTtlSeconds.HasValue) config.StrategyLearnerTtlSeconds = request.StrategyLearnerTtlSeconds.Value;

        if (request.FetchTimeoutBaseMs.HasValue) config.FetchTimeoutBaseMs = request.FetchTimeoutBaseMs.Value;
        if (request.FetchTimeoutCapMs.HasValue) config.FetchTimeoutCapMs = request.FetchTimeoutCapMs.Value;
        if (request.FetchHttpBufferMs.HasValue) config.FetchHttpBufferMs = request.FetchHttpBufferMs.Value;
        if (request.DirectHttpConnectTimeoutMs.HasValue) config.DirectHttpConnectTimeoutMs = request.DirectHttpConnectTimeoutMs.Value;
        if (request.FlareSolverrCreateSessionTimeoutMs.HasValue) config.FlareSolverrCreateSessionTimeoutMs = request.FlareSolverrCreateSessionTimeoutMs.Value;
        if (request.FlareSolverrDestroySessionTimeoutMs.HasValue) config.FlareSolverrDestroySessionTimeoutMs = request.FlareSolverrDestroySessionTimeoutMs.Value;
        if (request.FlareSolverrListSessionsTimeoutMs.HasValue) config.FlareSolverrListSessionsTimeoutMs = request.FlareSolverrListSessionsTimeoutMs.Value;
        if (request.FlareSolverrHealthCheckTimeoutMs.HasValue) config.FlareSolverrHealthCheckTimeoutMs = request.FlareSolverrHealthCheckTimeoutMs.Value;

        if (request.SessionCleanupIntervalSeconds.HasValue) config.SessionCleanupIntervalSeconds = request.SessionCleanupIntervalSeconds.Value;

        if (request.CircuitBreakerGenericFailureThreshold.HasValue) config.CircuitBreakerGenericFailureThreshold = request.CircuitBreakerGenericFailureThreshold.Value;
        if (request.CircuitBreakerCloudflareFailureThreshold.HasValue) config.CircuitBreakerCloudflareFailureThreshold = request.CircuitBreakerCloudflareFailureThreshold.Value;
        if (request.CircuitBreakerBotDetectionFailureThreshold.HasValue) config.CircuitBreakerBotDetectionFailureThreshold = request.CircuitBreakerBotDetectionFailureThreshold.Value;
        if (request.CircuitBreakerGeoBlockFailureThreshold.HasValue) config.CircuitBreakerGeoBlockFailureThreshold = request.CircuitBreakerGeoBlockFailureThreshold.Value;
        if (request.CircuitBreakerRateLimitFailureThreshold.HasValue) config.CircuitBreakerRateLimitFailureThreshold = request.CircuitBreakerRateLimitFailureThreshold.Value;

        if (request.DomainTimeoutMultipliersJson != null) config.DomainTimeoutMultipliersJson = request.DomainTimeoutMultipliersJson;
        if (request.ProtectedDomainsJson != null) config.ProtectedDomainsJson = request.ProtectedDomainsJson;
        if (request.DomainProxyRequirementsJson != null) config.DomainProxyRequirementsJson = request.DomainProxyRequirementsJson;

        if (request.CurrentChromeUaWindows != null) config.CurrentChromeUaWindows = request.CurrentChromeUaWindows;
        if (request.CurrentChromeUaMac != null) config.CurrentChromeUaMac = request.CurrentChromeUaMac;
        if (request.CurrentFirefoxUaWindows != null) config.CurrentFirefoxUaWindows = request.CurrentFirefoxUaWindows;

        config.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task<AntiBotConfiguration> ResetAntiBotConfigurationToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _context.AntiBotConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        if (existing != null)
        {
            _context.AntiBotConfigurations.Remove(existing);
            await _context.SaveChangesAsync(cancellationToken);
        }
        var config = await GetAntiBotConfigurationAsync(cancellationToken);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task<List<DomainStrategyCache>> GetDomainStrategiesAsync(CancellationToken cancellationToken = default)
    {
        // Evict rows older than 24 h on read.
        var cutoff = DateTime.UtcNow.AddHours(-24);
        var stale = await _context.DomainStrategyCaches.Where(d => d.UpdatedAt < cutoff).ToListAsync(cancellationToken);
        if (stale.Count > 0)
        {
            _context.DomainStrategyCaches.RemoveRange(stale);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return await _context.DomainStrategyCaches
            .OrderByDescending(d => d.UpdatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<DomainStrategyCache> UpsertDomainStrategyAsync(UpsertDomainStrategyCacheRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedDomain = (request.Domain ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalizedDomain))
            throw new ArgumentException("Domain is required", nameof(request));

        var entry = await _context.DomainStrategyCaches.FindAsync(new object[] { normalizedDomain }, cancellationToken);
        if (entry == null)
        {
            entry = new DomainStrategyCache
            {
                Domain = normalizedDomain,
                NeedsFlareSolverr = request.NeedsFlareSolverr,
                UseProxy = request.UseProxy,
                LastProxyId = request.LastProxyId,
                SuccessCount = request.Success ? 1 : 0,
                FailureCount = request.Success ? 0 : 1,
                LastSuccessAt = request.Success ? DateTime.UtcNow : DateTime.UtcNow.AddYears(-1),
                UpdatedAt = DateTime.UtcNow
            };
            _context.DomainStrategyCaches.Add(entry);
        }
        else
        {
            if (request.NeedsFlareSolverr.HasValue) entry.NeedsFlareSolverr = request.NeedsFlareSolverr;
            if (request.UseProxy.HasValue) entry.UseProxy = request.UseProxy;
            if (request.LastProxyId.HasValue) entry.LastProxyId = request.LastProxyId;
            if (request.Success)
            {
                entry.SuccessCount++;
                entry.LastSuccessAt = DateTime.UtcNow;
            }
            else
            {
                entry.FailureCount++;
            }
            entry.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return entry;
    }

    public async Task<DomainStrategyCache> SetDomainPolicyAsync(SetDomainPolicyRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedDomain = (request.Domain ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalizedDomain))
            throw new ArgumentException("Domain is required", nameof(request));

        var strategy = (request.FetchStrategy ?? "auto").Trim().ToLowerInvariant();
        bool? needsFlareSolverr = strategy switch
        {
            "auto" => null,
            "flaresolverr" => true,
            "direct" => false,
            // Playwright is browser-mode but uses the direct fetch path (no
            // FlareSolverr container). DomainStrategyCache models that as
            // NeedsFlareSolverr=false; the strategy enum on the request side
            // is still surfaced for operator clarity in the admin UI.
            "playwright" => false,
            _ => throw new ArgumentException(
                $"Invalid fetchStrategy '{request.FetchStrategy}'. Must be one of: auto, playwright, flaresolverr, direct.",
                nameof(request))
        };

        // Validate proxy pool id (if provided) actually exists.
        if (request.ProxyPoolId.HasValue)
        {
            var exists = await _context.ProxyProviderConfigurations
                .AnyAsync(p => p.Id == request.ProxyPoolId.Value, cancellationToken);
            if (!exists)
            {
                throw new ArgumentException(
                    $"ProxyPoolId {request.ProxyPoolId.Value} does not match any ProxyProviderConfiguration.",
                    nameof(request));
            }
        }

        var entry = await _context.DomainStrategyCaches.FindAsync(new object[] { normalizedDomain }, cancellationToken);
        if (entry == null)
        {
            entry = new DomainStrategyCache
            {
                Domain = normalizedDomain,
                NeedsFlareSolverr = needsFlareSolverr,
                UseProxy = request.ProxyPoolId.HasValue ? true : (bool?)null,
                LastProxyId = request.ProxyPoolId,
                SuccessCount = 0,
                FailureCount = 0,
                LastSuccessAt = DateTime.UtcNow.AddYears(-1),
                UpdatedAt = DateTime.UtcNow
            };
            _context.DomainStrategyCaches.Add(entry);
        }
        else
        {
            entry.NeedsFlareSolverr = needsFlareSolverr;
            entry.LastProxyId = request.ProxyPoolId;
            entry.UseProxy = request.ProxyPoolId.HasValue ? true : (bool?)null;
            entry.UpdatedAt = DateTime.UtcNow;
            // Success/failure counters are deliberately NOT touched: this is
            // an admin override, not a learner observation.
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Anti-bot domain policy set: domain={Domain} strategy={Strategy} proxyPoolId={ProxyPoolId}",
            normalizedDomain, strategy, request.ProxyPoolId);

        // Notify Python service so its in-memory learner reloads the persisted
        // entry on the next probe instead of trusting its stale cached value.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return entry;
    }

    public async Task<int> ClearDomainStrategiesForProxyAsync(int proxyId, CancellationToken cancellationToken = default)
    {
        var rows = await _context.DomainStrategyCaches
            .Where(d => d.LastProxyId == proxyId)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0) return 0;
        _context.DomainStrategyCaches.RemoveRange(rows);
        await _context.SaveChangesAsync(cancellationToken);
        return rows.Count;
    }

    public async Task<int> ClearAllDomainStrategiesAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _context.DomainStrategyCaches.ToListAsync(cancellationToken);
        if (rows.Count == 0) return 0;
        _context.DomainStrategyCaches.RemoveRange(rows);
        await _context.SaveChangesAsync(cancellationToken);
        return rows.Count;
    }
}
