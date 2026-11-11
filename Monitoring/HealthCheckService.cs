using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Infrastructure;
using SailNexus.Services.Scrapers;
using StackExchange.Redis;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.NetworkInformation;

namespace SailNexus.Monitoring;

public class HealthCheckService : IHealthCheckService
{
    private readonly SailboatNexusContext _context;
    private readonly IdentityContext _identityContext;
    private readonly ILogger<HealthCheckService> _logger;
    private readonly IConfiguration _configuration;
    private readonly IConnectionMultiplexer _redis;
    private readonly IPythonScraperHealthService _pythonScraperService;
    private readonly ILlmHealthService _llmHealthService;
    private readonly IHostEnvironment _env;
    private readonly IDiskHealthProbe _diskProbe;

    private readonly ConcurrentDictionary<string, Func<Task<MonitoringServiceHealthStatus>>> _customHealthChecks = new();
    private readonly ConcurrentDictionary<string, List<HealthCheckHistory>> _healthHistory = new();
    private readonly ConcurrentDictionary<string, MonitoringServiceHealthStatus> _monitoringServices = new();
    private readonly object _historyLock = new();

    public HealthCheckService(
        SailboatNexusContext context,
        IdentityContext identityContext,
        ILogger<HealthCheckService> logger,
        IConfiguration configuration,
        IConnectionMultiplexer redis,
        IPythonScraperHealthService pythonScraperService,
        ILlmHealthService llmHealthService,
        IHostEnvironment env,
        IDiskHealthProbe diskProbe)
    {
        _context = context;
        _identityContext = identityContext;
        _logger = logger;
        _configuration = configuration;
        _redis = redis;
        _pythonScraperService = pythonScraperService;
        _llmHealthService = llmHealthService;
        _env = env;
        _diskProbe = diskProbe;
    }

    public async Task<SystemHealthStatus> GetSystemHealthAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var systemHealth = new SystemHealthStatus
        {
            CheckTime = DateTime.UtcNow
        };

        try
        {
            var serviceHealthTasks = new[]
            {
                CheckDatabaseHealthAsync(cancellationToken),
                CheckIdentityDatabaseHealthAsync(cancellationToken),
                CheckRedisHealthAsync(cancellationToken),
                CheckPythonScraperHealthAsync(cancellationToken),
                CheckLlmHealthAsync(cancellationToken),
                CheckDiskSpaceHealthAsync(cancellationToken),
                CheckMemoryHealthAsync(cancellationToken),
                CheckNetworkHealthAsync(cancellationToken)
            };

            var serviceHealthResults = await Task.WhenAll(serviceHealthTasks);

            // Add custom health checks
            foreach (var customCheck in _customHealthChecks)
            {
                try
                {
                    var result = await customCheck.Value();
                    _monitoringServices[customCheck.Key] = result;
                    systemHealth.ServiceStatuses[customCheck.Key] = result;
                }
                catch (Exception ex)
                {
                    var errorStatus = new MonitoringServiceHealthStatus
                    {
                        ServiceName = customCheck.Key,
                        IsHealthy = false,
                        Status = "Error",
                        ErrorMessage = ex.Message,
                        CheckTime = DateTime.UtcNow,
                        Level = ServiceHealthLevel.Optional
                    };
                    _monitoringServices[customCheck.Key] = errorStatus;
                    systemHealth.ServiceStatuses[customCheck.Key] = errorStatus;
                }
            }

            foreach (var service in serviceHealthResults)
            {
                _monitoringServices[service.ServiceName] = service;
                systemHealth.ServiceStatuses[service.ServiceName] = service;
                RecordHealthHistory(service);
            }

            // Determine overall health
            var unhealthyServices = systemHealth.ServiceStatuses.Count(s => !s.Value.IsHealthy);

            if (unhealthyServices > 0)
            {
                systemHealth.IsHealthy = false;
                systemHealth.OverallStatus = HealthStatus.Degraded;
                systemHealth.ErrorMessage = $"{unhealthyServices} service(s) unhealthy";
            }
            else
            {
                systemHealth.IsHealthy = true;
                systemHealth.OverallStatus = HealthStatus.Healthy;
            }

            stopwatch.Stop();
            systemHealth.ResponseTime = stopwatch.Elapsed;

            _logger.LogInformation("System health check completed in {ElapsedMs}ms. Status: {Status} ({HealthPercentage:F1}%)",
                stopwatch.ElapsedMilliseconds, systemHealth.OverallStatus, systemHealth.HealthPercentage);

            return systemHealth;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            systemHealth.IsHealthy = false;
            systemHealth.OverallStatus = HealthStatus.Unhealthy;
            systemHealth.ErrorMessage = $"Health check system error: {ex.Message}";
            systemHealth.ResponseTime = stopwatch.Elapsed;

            _logger.LogError(ex, "System health check failed");
            return systemHealth;
        }
    }

    public async Task<MonitoringServiceHealthStatus> GetServiceHealthAsync(string serviceName, CancellationToken cancellationToken = default)
    {
        return serviceName.ToLowerInvariant() switch
        {
            "database" => await CheckDatabaseHealthAsync(cancellationToken),
            "identity" => await CheckIdentityDatabaseHealthAsync(cancellationToken),
            "redis" => await CheckRedisHealthAsync(cancellationToken),
            "python-scraper" => await CheckPythonScraperHealthAsync(cancellationToken),
            "llm" => await CheckLlmHealthAsync(cancellationToken),
            "disk" => await CheckDiskSpaceHealthAsync(cancellationToken),
            "memory" => await CheckMemoryHealthAsync(cancellationToken),
            "network" => await CheckNetworkHealthAsync(cancellationToken),
            _ when _customHealthChecks.ContainsKey(serviceName) => await _customHealthChecks[serviceName](),
            _ => new MonitoringServiceHealthStatus
            {
                ServiceName = serviceName,
                IsHealthy = false,
                Status = "Unknown",
                ErrorMessage = "Service not found"
            }
        };
    }

    public async Task<Dictionary<string, MonitoringServiceHealthStatus>> GetAllServicesHealthAsync(CancellationToken cancellationToken = default)
    {
        await GetSystemHealthAsync(cancellationToken); // Ensure the monitoring services are populated
        return _monitoringServices.ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
    }

    public void RegisterHealthCheck(string name, Func<Task<MonitoringServiceHealthStatus>> healthCheck)
    {
        _customHealthChecks[name] = healthCheck;
        _logger.LogInformation("Registered custom health check: {Name}", name);
    }

    public Task<List<HealthCheckHistory>> GetHealthHistoryAsync(string serviceName, TimeSpan period, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - period;

        lock (_historyLock)
        {
            if (_healthHistory.TryGetValue(serviceName, out var history))
            {
                return Task.FromResult(history.Where(h => h.CheckTime >= cutoff).OrderBy(h => h.CheckTime).ToList());
            }
        }

        return Task.FromResult(new List<HealthCheckHistory>());
    }

    /// <summary>
    /// Level for checks that measure the machine the process runs on rather
    /// than a dependency the app owns (disk-space reads the container's root
    /// filesystem, network pings a public address). In a real deployment that
    /// host is ours and a full disk or a dead uplink means the instance cannot
    /// serve, so the check is Critical. On a developer workstation or a test
    /// stack (Testing in-process, E2E docker compose) the "host" is a shared
    /// box whose disk and uplink belong to someone else: an E2E container's
    /// overlay root reports the CI runner's docker volume, which crossing 90%
    /// must not make the app under test answer 503 on /api/health/ready.
    /// There the check still reports (degraded) but never gates readiness.
    /// </summary>
    internal static ServiceHealthLevel HostScopedCheckLevel(IHostEnvironment env)
        => env.IsDevelopment() || env.IsAnyTestEnvironment()
            ? ServiceHealthLevel.Important
            : ServiceHealthLevel.Critical;

    private async Task<MonitoringServiceHealthStatus> CheckDatabaseHealthAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var status = new MonitoringServiceHealthStatus
        {
            ServiceName = "database",
            Level = ServiceHealthLevel.Critical
        };

        try
        {
            // Test connection and query
            await _context.Database.OpenConnectionAsync(cancellationToken);
            var connectionState = _context.Database.GetDbConnection().State;

            // Test a simple query
            var count = await _context.BoatListings.CountAsync(cancellationToken);

            stopwatch.Stop();
            status.IsHealthy = true;
            status.Status = "Healthy";
            status.ResponseTime = stopwatch.Elapsed;
            status.Details["ConnectionState"] = connectionState.ToString();
            status.Details["ListingCount"] = count;
            status.Details["DatabaseName"] = _context.Database.GetDbConnection().Database;

            await _context.Database.CloseConnectionAsync();
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            status.IsHealthy = false;
            status.Status = "Unhealthy";
            status.ErrorMessage = ex.Message;
            status.ResponseTime = stopwatch.Elapsed;

            _logger.LogError(ex, "Database health check failed");
        }

        return status;
    }

    private async Task<MonitoringServiceHealthStatus> CheckIdentityDatabaseHealthAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var status = new MonitoringServiceHealthStatus
        {
            ServiceName = "identity-database",
            Level = ServiceHealthLevel.Critical
        };

        try
        {
            await _identityContext.Database.OpenConnectionAsync(cancellationToken);
            var connectionState = _identityContext.Database.GetDbConnection().State;

            // Test a simple query
            var userCount = await _identityContext.Users.CountAsync(cancellationToken);

            stopwatch.Stop();
            status.IsHealthy = true;
            status.Status = "Healthy";
            status.ResponseTime = stopwatch.Elapsed;
            status.Details["ConnectionState"] = connectionState.ToString();
            status.Details["UserCount"] = userCount;
            status.Details["DatabaseName"] = _identityContext.Database.GetDbConnection().Database;

            await _identityContext.Database.CloseConnectionAsync();
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            status.IsHealthy = false;
            status.Status = "Unhealthy";
            status.ErrorMessage = ex.Message;
            status.ResponseTime = stopwatch.Elapsed;

            _logger.LogError(ex, "Identity database health check failed");
        }

        return status;
    }

    private async Task<MonitoringServiceHealthStatus> CheckRedisHealthAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var status = new MonitoringServiceHealthStatus
        {
            ServiceName = "redis",
            Level = ServiceHealthLevel.Important
        };

        try
        {
            var database = _redis.GetDatabase();
            var testKey = "health-check:" + Guid.NewGuid().ToString("N");
            var testValue = DateTime.UtcNow.Ticks.ToString();

            // Test set and get
            await database.StringSetAsync(testKey, testValue, TimeSpan.FromSeconds(10));
            var retrievedValue = await database.StringGetAsync(testKey);
            await database.KeyDeleteAsync(testKey);

            stopwatch.Stop();

            if (retrievedValue == testValue)
            {
                status.IsHealthy = true;
                status.Status = "Healthy";
                status.Details["IsConnected"] = _redis.IsConnected;
                status.Details["Endpoints"] = string.Join(", ", _redis.GetEndPoints().Select(e => e.ToString()));
            }
            else
            {
                status.IsHealthy = false;
                status.Status = "Unhealthy";
                status.ErrorMessage = "Redis test operation failed";
            }

            status.ResponseTime = stopwatch.Elapsed;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            status.IsHealthy = false;
            status.Status = "Unhealthy";
            status.ErrorMessage = ex.Message;
            status.ResponseTime = stopwatch.Elapsed;

            _logger.LogError(ex, "Redis health check failed");
        }

        return status;
    }

    private async Task<MonitoringServiceHealthStatus> CheckPythonScraperHealthAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var status = new MonitoringServiceHealthStatus
        {
            ServiceName = "python-scraper",
            Level = ServiceHealthLevel.Important
        };

        try
        {
            var healthResponse = await _pythonScraperService.GetServiceHealthAsync(cancellationToken);

            stopwatch.Stop();
            status.IsHealthy = true;
            status.Status = "Healthy";
            status.ResponseTime = stopwatch.Elapsed;
            status.Details = healthResponse;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            status.IsHealthy = false;
            status.Status = "Unhealthy";
            status.ErrorMessage = ex.Message;
            status.ResponseTime = stopwatch.Elapsed;

            _logger.LogError(ex, "Python scraper health check failed");
        }

        return status;
    }

    private async Task<MonitoringServiceHealthStatus> CheckLlmHealthAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var status = new MonitoringServiceHealthStatus
        {
            ServiceName = "llm",
            Level = ServiceHealthLevel.Optional
        };

        try
        {
            var healthStatus = await _llmHealthService.GetHealthStatusAsync(cancellationToken);

            stopwatch.Stop();
            status.IsHealthy = healthStatus.IsHealthy;
            status.Status = healthStatus.IsHealthy ? "Healthy" : "Unhealthy";
            status.ResponseTime = stopwatch.Elapsed;
            status.Details["IsHealthy"] = healthStatus.IsHealthy;
            status.Details["Status"] = healthStatus.Status ?? "";
            status.Details["ErrorMessage"] = healthStatus.ErrorMessage ?? "";
            status.Details["ResponseTime"] = healthStatus.ResponseTime.ToString();

            if (!healthStatus.IsHealthy)
            {
                status.ErrorMessage = healthStatus.ErrorMessage ?? "LLM service is not healthy";
            }
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            status.IsHealthy = false;
            status.Status = "Unhealthy";
            status.ErrorMessage = ex.Message;
            status.ResponseTime = stopwatch.Elapsed;

            _logger.LogError(ex, "LLM health check failed");
        }

        return status;
    }

    private Task<MonitoringServiceHealthStatus> CheckDiskSpaceHealthAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var status = new MonitoringServiceHealthStatus
        {
            ServiceName = "disk-space",
            Level = HostScopedCheckLevel(_env)
        };

        try
        {
            var reports = _diskProbe.Probe();
            var diskDetails = new Dictionary<string, object>();
            var anyDiskLow = false;

            foreach (var r in reports)
            {
                diskDetails[r.Name] = new
                {
                    FreeSpaceGB = r.FreeSpaceBytes / (1024L * 1024 * 1024),
                    TotalSpaceGB = r.TotalSpaceBytes / (1024L * 1024 * 1024),
                    UsedPercentage = r.UsedPercentage
                };

                if (r.UsedPercentage > 90)
                    anyDiskLow = true;
            }

            stopwatch.Stop();
            status.IsHealthy = !anyDiskLow && reports.Count > 0;
            status.Status = anyDiskLow ? "Warning" : (reports.Count == 0 ? "Unknown" : "Healthy");
            status.ResponseTime = stopwatch.Elapsed;
            status.Details = diskDetails;

            if (anyDiskLow)
                status.ErrorMessage = "One or more disks are running low on space (>90% full)";
            else if (reports.Count == 0)
                status.ErrorMessage = "No accessible mount points reported";
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            status.IsHealthy = false;
            status.Status = "Unhealthy";
            status.ErrorMessage = ex.Message;
            status.ResponseTime = stopwatch.Elapsed;

            _logger.LogError(ex, "Disk space health check failed");
        }

        return Task.FromResult(status);
    }

    private Task<MonitoringServiceHealthStatus> CheckMemoryHealthAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var status = new MonitoringServiceHealthStatus
        {
            ServiceName = "memory",
            Level = ServiceHealthLevel.Important
        };

        try
        {
            var process = Process.GetCurrentProcess();
            var workingSetMB = process.WorkingSet64 / (1024 * 1024);
            var privateMemoryMB = process.PrivateMemorySize64 / (1024 * 1024);

            // Get system memory info
            var memoryInfo = GC.GetTotalMemory(false) / (1024 * 1024);

            stopwatch.Stop();

            var isMemoryHigh = workingSetMB > 2048; // Alert if using more than 2GB

            status.IsHealthy = !isMemoryHigh;
            status.Status = isMemoryHigh ? "Warning" : "Healthy";
            status.ResponseTime = stopwatch.Elapsed;
            status.Details["WorkingSetMB"] = workingSetMB;
            status.Details["PrivateMemoryMB"] = privateMemoryMB;
            status.Details["ManagedMemoryMB"] = memoryInfo;
            status.Details["GCCollectionCount"] = GC.CollectionCount(0);

            if (isMemoryHigh)
            {
                status.ErrorMessage = $"High memory usage: {workingSetMB}MB";
            }
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            status.IsHealthy = false;
            status.Status = "Unhealthy";
            status.ErrorMessage = ex.Message;
            status.ResponseTime = stopwatch.Elapsed;

            _logger.LogError(ex, "Memory health check failed");
        }

        return Task.FromResult(status);
    }

    private async Task<MonitoringServiceHealthStatus> CheckNetworkHealthAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var status = new MonitoringServiceHealthStatus
        {
            ServiceName = "network",
            Level = HostScopedCheckLevel(_env)
        };

        try
        {
            var ping = new Ping();
            var reply = await ping.SendPingAsync("8.8.8.8", TimeSpan.FromMilliseconds(5000), cancellationToken: cancellationToken).ConfigureAwait(false);

            stopwatch.Stop();
            status.IsHealthy = reply.Status == IPStatus.Success;
            status.Status = reply.Status == IPStatus.Success ? "Healthy" : "Unhealthy";
            status.ResponseTime = stopwatch.Elapsed;
            status.Details["PingStatus"] = reply.Status.ToString();

            if (reply.Status == IPStatus.Success)
            {
                status.Details["PingTimeMs"] = reply.RoundtripTime;
            }
            else
            {
                status.ErrorMessage = $"Network ping failed: {reply.Status}";
            }
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            status.IsHealthy = false;
            status.Status = "Unhealthy";
            status.ErrorMessage = ex.Message;
            status.ResponseTime = stopwatch.Elapsed;

            _logger.LogError(ex, "Network health check failed");
        }

        return status;
    }

    private void RecordHealthHistory(MonitoringServiceHealthStatus status)
    {
        var history = new HealthCheckHistory
        {
            ServiceName = status.ServiceName,
            CheckTime = status.CheckTime,
            IsHealthy = status.IsHealthy,
            Status = status.Status,
            ResponseTime = status.ResponseTime,
            ErrorMessage = status.ErrorMessage
        };

        lock (_historyLock)
        {
            if (!_healthHistory.ContainsKey(status.ServiceName))
            {
                _healthHistory[status.ServiceName] = new List<HealthCheckHistory>();
            }

            var serviceHistory = _healthHistory[status.ServiceName];
            serviceHistory.Add(history);

            // Keep only last 1000 records per service
            if (serviceHistory.Count > 1000)
            {
                serviceHistory.RemoveRange(0, serviceHistory.Count - 1000);
            }
        }
    }
}
