using Microsoft.Extensions.Options;
using SailNexus.Constants;
using SailNexus.Infrastructure.Boot;
using System.Text.Json;

namespace SailNexus.Infrastructure;

public interface IServiceDiscoveryService
{
    Task<ServiceEndpoint?> DiscoverServiceAsync(string serviceName);
    Task<bool> IsServiceHealthyAsync(string serviceName);
    Task<Dictionary<string, ServiceHealth>> GetAllServiceHealthAsync();
    Task RegisterServiceAsync(ServiceRegistration registration);
    Task DeregisterServiceAsync(string serviceId);

    /// <summary>
    /// Waits until the specified service becomes healthy, or timeout is reached.
    /// Use this at the start of background jobs to ensure dependencies are ready.
    /// </summary>
    /// <param name="serviceName">Name of the service to wait for</param>
    /// <param name="timeout">Maximum time to wait (default: 2 minutes)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if service became healthy, false if timeout reached</returns>
    Task<bool> WaitForServiceReadyAsync(string serviceName, TimeSpan? timeout = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cache-only readiness check — reads the last-known health flag set by
    /// the background poller without issuing a fresh HTTP probe. Safe to call
    /// from hot paths (status endpoints, dashboard polling) without adding
    /// latency during service startup.
    /// </summary>
    bool IsServiceReadyCached(string serviceName);
}

public class ServiceDiscoveryService : IServiceDiscoveryService
{
    private readonly ILogger<ServiceDiscoveryService> _logger;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IBootGate _bootGate;
    private readonly ServiceDiscoveryOptions _options;
    private readonly Dictionary<string, ServiceEndpoint> _serviceCache;
    private readonly Timer _healthCheckTimer;
    private readonly SemaphoreSlim _cacheLock;

    public ServiceDiscoveryService(
        ILogger<ServiceDiscoveryService> logger,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        IBootGate bootGate,
        IOptions<ServiceDiscoveryOptions> options)
    {
        _logger = logger;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _bootGate = bootGate;
        _options = options.Value;
        _serviceCache = new Dictionary<string, ServiceEndpoint>();
        _cacheLock = new SemaphoreSlim(1, 1);

        // Initialize known services (just sets up cache, no HTTP calls)
        InitializeKnownServices();

        // Start the readiness polling in background - this will actively check
        // when services become ready and log when they're available
        _ = Task.Run(async () => await WaitForServicesReadyAsync());

        // Start regular health check timer after initial readiness check completes
        // Timer starts after 2 minutes to give readiness polling time to complete
        _healthCheckTimer = new Timer(PerformHealthChecks, null,
            TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(_options.HealthCheckIntervalMinutes));

        _logger.LogInformation("ServiceDiscoveryService initialized. Polling for service readiness...");
    }

    /// <summary>
    /// Actively polls all known services until they're ready, with proper logging.
    /// Waits for startup grace period before polling to give services time to start.
    /// </summary>
    private async Task WaitForServicesReadyAsync()
    {
        // Wait for startup grace period before polling
        // This gives external services (Python scraper, etc.) time to start up
        if (_options.StartupGracePeriodSeconds > 0)
        {
            _logger.LogInformation(
                "⏳ Waiting {Seconds}s startup grace period before polling external services...",
                _options.StartupGracePeriodSeconds);
            await Task.Delay(TimeSpan.FromSeconds(_options.StartupGracePeriodSeconds));
        }

        var servicesToCheck = new List<string>();

        await _cacheLock.WaitAsync();
        try
        {
            servicesToCheck.AddRange(_serviceCache.Keys);
        }
        finally
        {
            _cacheLock.Release();
        }

        if (servicesToCheck.Count == 0)
        {
            _logger.LogInformation("No external services configured to monitor");
            return;
        }

        _logger.LogInformation("Starting readiness polling for {Count} service(s): {Services}",
            servicesToCheck.Count, string.Join(", ", servicesToCheck));

        var readyServices = new HashSet<string>();
        var maxAttempts = 30; // Max 30 attempts = ~2.5 minutes with 5-second intervals
        var attempt = 0;

        while (readyServices.Count < servicesToCheck.Count && attempt < maxAttempts)
        {
            attempt++;

            foreach (var serviceName in servicesToCheck.Where(s => !readyServices.Contains(s)))
            {
                try
                {
                    var isReady = await CheckServiceReadyAsync(serviceName);
                    if (isReady)
                    {
                        readyServices.Add(serviceName);
                        _logger.LogInformation("✅ Service '{ServiceName}' is READY (attempt {Attempt})", serviceName, attempt);

                        // Update cache to mark as healthy
                        await _cacheLock.WaitAsync();
                        try
                        {
                            if (_serviceCache.TryGetValue(serviceName, out var endpoint))
                            {
                                endpoint.IsHealthy = true;
                                endpoint.LastHealthCheck = DateTime.UtcNow;
                                endpoint.ConsecutiveFailures = 0;
                            }
                        }
                        finally
                        {
                            _cacheLock.Release();
                        }

                        // Fire the boot-gate signal the first time python-scraper
                        // (under either of its known service names) reports ready,
                        // so downstream consumers — PythonScraperAuthHandler's log
                        // downgrade, RecommendationHub's deferred init, etc. —
                        // know they can stop tolerating connection refused.
                        if (serviceName is "python-scraper" or "python-llm")
                        {
                            _bootGate.Signal(BootSignals.PythonScraperReachable);
                        }
                    }
                }
                catch (Exception ex)
                {
                    // While the PythonScraper grace window is open, no amount of
                    // failures should fire WRN — the service is genuinely warming
                    // up (crawl4ai + playwright + LLM router can take 90s).
                    // After the grace closes, keep the existing escalation:
                    // first 2 attempts at DBG, attempt 3+ and every 5th after
                    // at WRN.
                    if (!_bootGate.ShouldLogAsWarning(BootGraceKeys.PythonScraper))
                    {
                        if (attempt == 3 || attempt % 5 == 0)
                        {
                            _logger.LogInformation(
                                "Service '{ServiceName}' not ready yet (attempt {Attempt}): {Error} (downgraded — {GraceKey} grace open)",
                                serviceName, attempt, ex.Message, BootGraceKeys.PythonScraper);
                        }
                        else
                        {
                            _logger.LogDebug("Service '{ServiceName}' not ready (attempt {Attempt}): {Error}",
                                serviceName, attempt, ex.Message);
                        }
                    }
                    else if (attempt < 3)
                    {
                        _logger.LogDebug("Service '{ServiceName}' not ready yet (attempt {Attempt}): {Error}",
                            serviceName, attempt, ex.Message);
                    }
                    else if (attempt == 3 || attempt % 5 == 0)
                    {
                        _logger.LogWarning("Service '{ServiceName}' not ready: {Error} (InnerException: {Inner})",
                            serviceName, ex.Message, ex.InnerException?.Message ?? "none");
                    }
                }
            }

            if (readyServices.Count < servicesToCheck.Count)
            {
                var pendingServices = servicesToCheck.Where(s => !readyServices.Contains(s)).ToList();
                if (attempt % 5 == 0) // Log every 5 attempts (~25 seconds)
                {
                    _logger.LogInformation("⏳ Waiting for services: {Services} (attempt {Attempt}/{MaxAttempts})",
                        string.Join(", ", pendingServices), attempt, maxAttempts);
                }
                await Task.Delay(TimeSpan.FromSeconds(5)); // Increased from 2 seconds to reduce rate limit pressure
            }
        }

        // Final status report
        var notReadyServices = servicesToCheck.Where(s => !readyServices.Contains(s)).ToList();
        if (notReadyServices.Count > 0)
        {
            _logger.LogWarning("⚠️ Some services did not become ready after {Attempts} attempts: {Services}",
                maxAttempts, string.Join(", ", notReadyServices));
        }
        else
        {
            _logger.LogInformation("🚀 All {Count} service(s) are READY!", readyServices.Count);
        }
    }

    /// <summary>
    /// Quick check if a service is ready (responds to health endpoint)
    /// </summary>
    private async Task<bool> CheckServiceReadyAsync(string serviceName)
    {
        ServiceEndpoint? endpoint;

        await _cacheLock.WaitAsync();
        try
        {
            _serviceCache.TryGetValue(serviceName, out endpoint);
        }
        finally
        {
            _cacheLock.Release();
        }

        if (endpoint == null) return false;

        var isPythonService = serviceName.StartsWith("python-");

        // For Python services, use absolute URL with explicit API key header
        // This avoids issues with named client configuration timing
        using var httpClient = _httpClientFactory.CreateClient();
        httpClient.Timeout = TimeSpan.FromSeconds(15);

        // Build absolute URL for all services
        var healthUrl = $"{endpoint.BaseUrl.TrimEnd('/')}{endpoint.HealthCheckPath}";

        // For Python services, add API key header explicitly
        if (isPythonService)
        {
            var apiKey = _configuration.GetValue<string>("PythonScraperService:ApiKey");
            if (!string.IsNullOrEmpty(apiKey))
            {
                httpClient.DefaultRequestHeaders.Add("X-API-Key", apiKey);
            }
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        HttpResponseMessage response;

        // FlareSolverr's HTTP server returns malformed responses that .NET HttpClient
        // cannot parse (throws "The response ended prematurely" regardless of HTTP version).
        // Use a TCP socket connection check instead — if we can connect, it's running.
        if (serviceName == "flaresolverr")
        {
            try
            {
                using var tcpClient = new System.Net.Sockets.TcpClient();
                await tcpClient.ConnectAsync(endpoint.Host, endpoint.Port, cts.Token);
                return true;
            }
            catch
            {
                return false;
            }
        }

        response = await httpClient.GetAsync(healthUrl, cts.Token);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            _logger.LogWarning("Health check for {Service} returned {StatusCode}: {Body}",
                serviceName, response.StatusCode, body.Length > 200 ? body[..200] : body);
            return false;
        }

        // For Python services, check the 'ready' field in the response body
        // The health endpoint now always returns HTTP 200, with ready=false during initialization
        if (isPythonService)
        {
            try
            {
                var body = await response.Content.ReadAsStringAsync();
                using var json = JsonDocument.Parse(body);
                if (json.RootElement.TryGetProperty("ready", out var readyProp))
                {
                    var isReady = readyProp.GetBoolean();
                    if (!isReady)
                    {
                        _logger.LogDebug("Health check for {Service} returned HTTP 200 but ready=false (initializing)",
                            serviceName);
                    }
                    return isReady;
                }
                // If no 'ready' field, fall back to HTTP status (which was successful)
                return true;
            }
            catch (JsonException ex)
            {
                _logger.LogWarning("Failed to parse health response JSON for {Service}: {Error}",
                    serviceName, ex.Message);
                // If we can't parse JSON, treat HTTP 200 as healthy
                return true;
            }
        }

        return true;
    }

    private void InitializeKnownServices()
    {
        try
        {
            // Add Python Scraper Service (basic health - FastAPI is up)
            var pythonServiceConfig = _configuration.GetSection("PythonScraperService");
            var pythonBaseUrl = pythonServiceConfig["BaseUrl"];
            if (!string.IsNullOrEmpty(pythonBaseUrl))
            {
                var pythonUri = new Uri(pythonBaseUrl);
                _serviceCache["python-scraper"] = new ServiceEndpoint
                {
                    ServiceName = "python-scraper",
                    ServiceId = "python-scraper-1",
                    Host = pythonUri.Host,
                    Port = pythonUri.Port,
                    Scheme = pythonUri.Scheme,
                    HealthCheckPath = "/api/v1/health", // Must match Docker healthcheck endpoint
                    BaseUrl = pythonBaseUrl,
                    Tags = new List<string> { "scraper", "python", "ai" },
                    LastHealthCheck = DateTime.UtcNow,
                    IsHealthy = false
                };

                // Add Python LLM Service (separate check - verifies local LLM connection)
                // This checks the LLM-specific health endpoint which only passes when the LLM server is ready
                _serviceCache["python-llm"] = new ServiceEndpoint
                {
                    ServiceName = "python-llm",
                    ServiceId = "python-llm-1",
                    Host = pythonUri.Host,
                    Port = pythonUri.Port,
                    Scheme = pythonUri.Scheme,
                    HealthCheckPath = "/api/v1/llm/health",
                    BaseUrl = pythonBaseUrl,
                    Tags = new List<string> { "llm", "python", "ai" },
                    LastHealthCheck = DateTime.UtcNow,
                    IsHealthy = false
                };
            }

            // Local LLM service discovery is handled via the database (LlmServers table).
            // The python-llm endpoint above already monitors LLM availability through the Python service.

            // Add FlareSolverr Service
            var flareConfig = _configuration.GetSection(ConfigurationKeys.FlareSolverr);
            var flareBaseUrl = flareConfig["BaseUrl"];
            if (!string.IsNullOrEmpty(flareBaseUrl))
            {
                var flareUri = new Uri(flareBaseUrl);
                _serviceCache["flaresolverr"] = new ServiceEndpoint
                {
                    ServiceName = "flaresolverr",
                    ServiceId = "flaresolverr-1",
                    Host = flareUri.Host,
                    Port = flareUri.Port,
                    Scheme = flareUri.Scheme,
                    HealthCheckPath = "/",
                    BaseUrl = flareBaseUrl,
                    Tags = new List<string> { "proxy", "cloudflare" },
                    LastHealthCheck = DateTime.UtcNow,
                    IsHealthy = false
                };
            }

            _logger.LogInformation("Initialized {ServiceCount} known services in discovery cache", _serviceCache.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initializing known services");
        }
    }

    public async Task<ServiceEndpoint?> DiscoverServiceAsync(string serviceName)
    {
        await _cacheLock.WaitAsync();
        try
        {
            if (_serviceCache.TryGetValue(serviceName, out var cachedEndpoint))
            {
                // Check if cache is fresh (within 5 minutes)
                if (DateTime.UtcNow - cachedEndpoint.LastUpdated < TimeSpan.FromMinutes(5))
                {
                    return cachedEndpoint;
                }
            }

            // If using Consul, query Consul
            if (_options.EnableConsul)
            {
                var consulEndpoint = await QueryConsulAsync(serviceName);
                if (consulEndpoint != null)
                {
                    _serviceCache[serviceName] = consulEndpoint;
                    return consulEndpoint;
                }
            }

            // Fall back to configuration-based discovery
            var configEndpoint = GetServiceFromConfiguration(serviceName);
            if (configEndpoint != null)
            {
                _serviceCache[serviceName] = configEndpoint;
                return configEndpoint;
            }

            return cachedEndpoint; // Return cached even if stale
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    public async Task<bool> IsServiceHealthyAsync(string serviceName)
    {
        var endpoint = await DiscoverServiceAsync(serviceName);
        if (endpoint == null) return false;

        try
        {
            var isPythonService = serviceName.StartsWith("python-");

            // Use generic client with explicit API key for all services
            using var httpClient = _httpClientFactory.CreateClient();
            httpClient.Timeout = TimeSpan.FromSeconds(15);

            // Build absolute URL for all services
            var healthUrl = $"{endpoint.BaseUrl.TrimEnd('/')}{endpoint.HealthCheckPath}";

            // For Python services, add API key header explicitly
            if (isPythonService)
            {
                var apiKey = _configuration.GetValue<string>("PythonScraperService:ApiKey");
                if (!string.IsNullOrEmpty(apiKey))
                {
                    httpClient.DefaultRequestHeaders.Add("X-API-Key", apiKey);
                }
            }

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var response = await httpClient.GetAsync(healthUrl, cts.Token);
            var isHealthy = response.IsSuccessStatusCode;

            // For Python services, check the 'ready' field in the response body
            // The health endpoint now always returns HTTP 200, with ready=false during initialization
            if (isPythonService && response.IsSuccessStatusCode)
            {
                try
                {
                    var body = await response.Content.ReadAsStringAsync();
                    using var json = JsonDocument.Parse(body);
                    if (json.RootElement.TryGetProperty("ready", out var readyProp))
                    {
                        isHealthy = readyProp.GetBoolean();
                        if (!isHealthy)
                        {
                            _logger.LogDebug("Health check for {Service} returned HTTP 200 but ready=false (initializing)",
                                serviceName);
                        }
                    }
                    // If no 'ready' field, keep isHealthy based on HTTP status
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning("Failed to parse health response JSON for {Service}: {Error}",
                        serviceName, ex.Message);
                    // If we can't parse JSON, treat HTTP 200 as healthy
                }
            }

            // Update cache
            await _cacheLock.WaitAsync();
            try
            {
                if (_serviceCache.TryGetValue(serviceName, out var cachedEndpoint))
                {
                    cachedEndpoint.IsHealthy = isHealthy;
                    cachedEndpoint.LastHealthCheck = DateTime.UtcNow;
                    cachedEndpoint.ConsecutiveFailures = isHealthy ? 0 : cachedEndpoint.ConsecutiveFailures + 1;
                }
            }
            finally
            {
                _cacheLock.Release();
            }

            if (isHealthy)
            {
                _logger.LogDebug("Health check passed for service {ServiceName}", serviceName);
            }

            return isHealthy;
        }
        catch (TaskCanceledException)
        {
            _logger.LogDebug("Health check timed out for service {ServiceName} - service may still be starting", serviceName);
            await UpdateHealthCheckFailure(serviceName);
            return false;
        }
        catch (HttpRequestException ex) when (ex.Message.Contains("ended prematurely") || ex.InnerException is System.IO.IOException)
        {
            // This specific error happens when the Python service is still starting up
            _logger.LogDebug("Service {ServiceName} appears to still be starting up (response ended prematurely)", serviceName);
            await UpdateHealthCheckFailure(serviceName);
            return false;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogDebug("Health check HTTP error for service {ServiceName}: {Message}", serviceName, ex.Message);
            await UpdateHealthCheckFailure(serviceName);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Health check failed for service {ServiceName}", serviceName);
            await UpdateHealthCheckFailure(serviceName);
            return false;
        }
    }

    private async Task UpdateHealthCheckFailure(string serviceName)
    {
        await _cacheLock.WaitAsync();
        try
        {
            if (_serviceCache.TryGetValue(serviceName, out var cachedEndpoint))
            {
                cachedEndpoint.IsHealthy = false;
                cachedEndpoint.LastHealthCheck = DateTime.UtcNow;
                cachedEndpoint.ConsecutiveFailures++;
            }
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    public bool IsServiceReadyCached(string serviceName)
    {
        // Intentionally avoids _cacheLock — the fields read here are
        // assignment-atomic primitives/structs, and a racy read just means
        // the caller might use last-tick's state (which is acceptable for
        // "is python booted yet" style checks).
        return _serviceCache.TryGetValue(serviceName, out var endpoint)
               && endpoint.IsHealthy;
    }

    public async Task<Dictionary<string, ServiceHealth>> GetAllServiceHealthAsync()
    {
        var results = new Dictionary<string, ServiceHealth>();

        await _cacheLock.WaitAsync();
        try
        {
            foreach (var kvp in _serviceCache)
            {
                var endpoint = kvp.Value;
                results[kvp.Key] = new ServiceHealth
                {
                    ServiceName = endpoint.ServiceName,
                    IsHealthy = endpoint.IsHealthy,
                    LastHealthCheck = endpoint.LastHealthCheck,
                    ConsecutiveFailures = endpoint.ConsecutiveFailures,
                    BaseUrl = endpoint.BaseUrl,
                    Status = GetServiceStatus(endpoint)
                };
            }
        }
        finally
        {
            _cacheLock.Release();
        }

        return results;
    }

    public async Task RegisterServiceAsync(ServiceRegistration registration)
    {
        if (_options.EnableConsul)
        {
            await RegisterWithConsulAsync(registration);
        }

        // Always update local cache
        await _cacheLock.WaitAsync();
        try
        {
            _serviceCache[registration.ServiceName] = new ServiceEndpoint
            {
                ServiceName = registration.ServiceName,
                ServiceId = registration.ServiceId,
                Host = registration.Host,
                Port = registration.Port,
                Scheme = registration.Scheme,
                HealthCheckPath = registration.HealthCheckPath,
                BaseUrl = $"{registration.Scheme}://{registration.Host}:{registration.Port}",
                Tags = registration.Tags ?? new List<string>(),
                LastUpdated = DateTime.UtcNow,
                IsHealthy = true,
                ConsecutiveFailures = 0
            };
        }
        finally
        {
            _cacheLock.Release();
        }

        _logger.LogInformation("Registered service {ServiceName} at {BaseUrl}",
            registration.ServiceName, $"{registration.Scheme}://{registration.Host}:{registration.Port}");
    }

    public async Task DeregisterServiceAsync(string serviceId)
    {
        if (_options.EnableConsul)
        {
            await DeregisterFromConsulAsync(serviceId);
        }

        await _cacheLock.WaitAsync();
        try
        {
            var toRemove = _serviceCache.Where(kvp => kvp.Value.ServiceId == serviceId).ToList();
            foreach (var kvp in toRemove)
            {
                _serviceCache.Remove(kvp.Key);
                _logger.LogInformation("Deregistered service {ServiceName} ({ServiceId})", kvp.Key, serviceId);
            }
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    public async Task<bool> WaitForServiceReadyAsync(string serviceName, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        var effectiveTimeout = timeout ?? TimeSpan.FromMinutes(2);
        var startTime = DateTime.UtcNow;
        var pollInterval = TimeSpan.FromSeconds(5);

        _logger.LogDebug("⏳ Waiting for service '{ServiceName}' to become ready (timeout: {Timeout}s)...",
            serviceName, effectiveTimeout.TotalSeconds);

        while (DateTime.UtcNow - startTime < effectiveTimeout)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                // ALWAYS do an active health check - don't trust the cache!
                // The cache can be stale if the service restarted since the last check.
                // This prevents "response ended prematurely" errors when the container is restarting.
                var isHealthy = await IsServiceHealthyAsync(serviceName);
                if (isHealthy)
                {
                    _logger.LogInformation("✅ Service '{ServiceName}' is ready (active check)", serviceName);
                    return true;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogDebug("Service '{ServiceName}' not ready yet: {Error}", serviceName, ex.Message);
            }

            await Task.Delay(pollInterval, cancellationToken);
        }

        _logger.LogWarning("⏱️ Timeout waiting for service '{ServiceName}' to become ready after {Timeout}s",
            serviceName, effectiveTimeout.TotalSeconds);
        return false;
    }

    private async Task<ServiceEndpoint?> QueryConsulAsync(string serviceName)
    {
        try
        {
            using var httpClient = _httpClientFactory.CreateClient("consul");
            var consulUrl = $"{_options.ConsulAddress}/v1/health/service/{serviceName}?passing=true";
            var response = await httpClient.GetAsync(consulUrl);

            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                var services = JsonSerializer.Deserialize<ConsulServiceResponse[]>(json);

                if (services?.Length > 0)
                {
                    var service = services[0];
                    return new ServiceEndpoint
                    {
                        ServiceName = serviceName,
                        ServiceId = service.Service.ID,
                        Host = service.Service.Address,
                        Port = service.Service.Port,
                        Scheme = "http",
                        BaseUrl = $"http://{service.Service.Address}:{service.Service.Port}",
                        Tags = service.Service.Tags?.ToList() ?? new List<string>(),
                        LastUpdated = DateTime.UtcNow,
                        IsHealthy = true
                    };
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to query Consul for service {ServiceName}", serviceName);
        }

        return null;
    }

    private ServiceEndpoint? GetServiceFromConfiguration(string serviceName)
    {
        try
        {
            var serviceConfig = _configuration.GetSection($"ServiceDiscovery:Services:{serviceName}");
            if (!serviceConfig.Exists()) return null;

            var host = serviceConfig["Host"] ?? "localhost";
            var port = serviceConfig.GetValue<int>("Port", 8080);
            var scheme = serviceConfig["Scheme"] ?? "http";
            var healthPath = serviceConfig["HealthCheckPath"] ?? "/health";

            return new ServiceEndpoint
            {
                ServiceName = serviceName,
                ServiceId = serviceConfig["ServiceId"] ?? $"{serviceName}-1",
                Host = host,
                Port = port,
                Scheme = scheme,
                HealthCheckPath = healthPath,
                BaseUrl = $"{scheme}://{host}:{port}",
                LastUpdated = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get service {ServiceName} from configuration", serviceName);
            return null;
        }
    }

    private async Task RegisterWithConsulAsync(ServiceRegistration registration)
    {
        try
        {
            using var httpClient = _httpClientFactory.CreateClient("consul");
            var consulUrl = $"{_options.ConsulAddress}/v1/agent/service/register";

            var consulRegistration = new
            {
                ID = registration.ServiceId,
                Name = registration.ServiceName,
                Address = registration.Host,
                Port = registration.Port,
                Tags = registration.Tags,
                Check = new
                {
                    HTTP = $"{registration.Scheme}://{registration.Host}:{registration.Port}{registration.HealthCheckPath}",
                    Interval = "30s",
                    Timeout = "10s"
                }
            };

            var json = JsonSerializer.Serialize(consulRegistration);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await httpClient.PutAsync(consulUrl, content);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Successfully registered {ServiceName} with Consul", registration.ServiceName);
            }
            else
            {
                _logger.LogWarning("Failed to register {ServiceName} with Consul: {StatusCode}",
                    registration.ServiceName, response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error registering service {ServiceName} with Consul", registration.ServiceName);
        }
    }

    private async Task DeregisterFromConsulAsync(string serviceId)
    {
        try
        {
            using var httpClient = _httpClientFactory.CreateClient("consul");
            var consulUrl = $"{_options.ConsulAddress}/v1/agent/service/deregister/{serviceId}";

            var response = await httpClient.PutAsync(consulUrl, null);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Successfully deregistered service {ServiceId} from Consul", serviceId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deregistering service {ServiceId} from Consul", serviceId);
        }
    }

    private void PerformHealthChecks(object? state)
    {
        _ = PerformHealthChecksInternalAsync();
    }

    private async Task PerformHealthChecksInternalAsync()
    {
        try
        {
            var servicesToCheck = new List<string>();

            await _cacheLock.WaitAsync();
            try
            {
                servicesToCheck.AddRange(_serviceCache.Keys);
            }
            finally
            {
                _cacheLock.Release();
            }

            var healthTasks = servicesToCheck.Select(async serviceName =>
            {
                try
                {
                    await IsServiceHealthyAsync(serviceName);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Health check failed for {ServiceName}", serviceName);
                }
            });

            await Task.WhenAll(healthTasks);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in periodic health check");
        }
    }

    private static string GetServiceStatus(ServiceEndpoint endpoint)
    {
        if (!endpoint.IsHealthy)
        {
            return endpoint.ConsecutiveFailures > 5 ? "critical" : "warning";
        }

        var timeSinceLastCheck = DateTime.UtcNow - endpoint.LastHealthCheck;
        return timeSinceLastCheck > TimeSpan.FromMinutes(10) ? "unknown" : "healthy";
    }

    public void Dispose()
    {
        _healthCheckTimer?.Dispose();
        _cacheLock?.Dispose();
    }
}

// Configuration classes
public class ServiceDiscoveryOptions
{
    public bool EnableConsul { get; set; }
    public string ConsulAddress { get; set; } = "http://localhost:8500";
    public string ServiceName { get; set; } = "sailboat-deal-finder";
    public string ServiceId { get; set; } = "sailboat-deal-finder-1";
    public int ServicePort { get; set; } = 7106;
    public string HealthCheckPath { get; set; } = "/health";
    public List<string> Tags { get; set; } = new();
    public int HealthCheckIntervalMinutes { get; set; } = 1;

    /// <summary>
    /// Seconds to wait before starting service discovery polling.
    /// Gives external services (like Python scraper) time to start up.
    /// The Python health endpoint now returns 200 during initialization (with ready=false),
    /// so we don't need a long grace period - we can start polling immediately.
    /// Default: 30 seconds.
    /// </summary>
    public int StartupGracePeriodSeconds { get; set; } = 30;
}

public class ServiceEndpoint
{
    public string ServiceName { get; set; } = "";
    public string ServiceId { get; set; } = "";
    public string Host { get; set; } = "";
    public int Port { get; set; }
    public string Scheme { get; set; } = "http";
    public string HealthCheckPath { get; set; } = "/health";
    public string BaseUrl { get; set; } = "";
    public List<string> Tags { get; set; } = new();
    public DateTime LastUpdated { get; set; }
    public DateTime LastHealthCheck { get; set; }
    public bool IsHealthy { get; set; }
    public int ConsecutiveFailures { get; set; }
}

public class ServiceRegistration
{
    public string ServiceName { get; set; } = "";
    public string ServiceId { get; set; } = "";
    public string Host { get; set; } = "";
    public int Port { get; set; }
    public string Scheme { get; set; } = "http";
    public string HealthCheckPath { get; set; } = "/health";
    public List<string>? Tags { get; set; }
}

public class ServiceHealth
{
    public string ServiceName { get; set; } = "";
    public bool IsHealthy { get; set; }
    public DateTime LastHealthCheck { get; set; }
    public int ConsecutiveFailures { get; set; }
    public string BaseUrl { get; set; } = "";
    public string Status { get; set; } = "";
}

// Consul response models
public class ConsulServiceResponse
{
    public ConsulService Service { get; set; } = new();
}

public class ConsulService
{
    public string ID { get; set; } = "";
    public string Service { get; set; } = "";
    public string Address { get; set; } = "";
    public int Port { get; set; }
    public string[]? Tags { get; set; }
}
