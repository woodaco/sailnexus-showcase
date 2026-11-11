using SailNexus.Constants;
using SailNexus.Infrastructure;
using System.Collections.Concurrent;

namespace SailNexus.Tests.Integration.Mocks;

/// <summary>
/// Mock service discovery service for testing without Consul or other service registries
/// </summary>
public class MockServiceDiscoveryService : IServiceDiscoveryService
{
    private readonly ConcurrentDictionary<string, ServiceRegistration> _registeredServices = new();
    private readonly ConcurrentDictionary<string, ServiceEndpoint> _serviceEndpoints = new();
    private readonly ConcurrentDictionary<string, ServiceHealth> _serviceHealth = new();

    /// <summary>
    /// Gets registered services for test verification
    /// </summary>
    public IReadOnlyDictionary<string, ServiceRegistration> RegisteredServices => _registeredServices;

    /// <summary>
    /// Controls whether service discovery operations should simulate failure
    /// </summary>
    public bool SimulateFailure { get; set; } = false;

    public Task<ServiceEndpoint?> DiscoverServiceAsync(string serviceName)
    {
        if (SimulateFailure)
        {
            return Task.FromResult<ServiceEndpoint?>(null);
        }

        if (_serviceEndpoints.TryGetValue(serviceName, out var endpoint))
        {
            return Task.FromResult<ServiceEndpoint?>(endpoint);
        }

        // Return a default endpoint for common services
        var defaultEndpoint = serviceName switch
        {
            "python-scraper" => new ServiceEndpoint
            {
                ServiceName = "python-scraper",
                ServiceId = "python-scraper-1",
                Host = "localhost",
                Port = 8001,
                Scheme = "http",
                BaseUrl = "http://localhost:8001",
                HealthCheckPath = "/health",
                IsHealthy = true,
                LastHealthCheck = DateTime.UtcNow
            },
            "local-llm" => new ServiceEndpoint
            {
                ServiceName = "local-llm",
                ServiceId = "local-llm-1",
                Host = "localhost",
                Port = 11434,
                Scheme = "http",
                BaseUrl = LlmDefaults.LocalLlmUrl,
                HealthCheckPath = "/v1/models",
                IsHealthy = true,
                LastHealthCheck = DateTime.UtcNow
            },
            _ => null
        };

        return Task.FromResult(defaultEndpoint);
    }

    public Task<bool> IsServiceHealthyAsync(string serviceName)
    {
        if (SimulateFailure)
        {
            return Task.FromResult(false);
        }

        if (_serviceHealth.TryGetValue(serviceName, out var health))
        {
            return Task.FromResult(health.IsHealthy);
        }

        // Default to healthy for mock
        return Task.FromResult(true);
    }

    public Task<Dictionary<string, ServiceHealth>> GetAllServiceHealthAsync()
    {
        var health = new Dictionary<string, ServiceHealth>
        {
            ["sailnexus-api"] = new ServiceHealth
            {
                ServiceName = "sailnexus-api",
                IsHealthy = true,
                LastHealthCheck = DateTime.UtcNow,
                Status = "healthy"
            },
            ["python-scraper"] = new ServiceHealth
            {
                ServiceName = "python-scraper",
                IsHealthy = !SimulateFailure,
                LastHealthCheck = DateTime.UtcNow,
                Status = SimulateFailure ? "unhealthy" : "healthy"
            },
            ["redis"] = new ServiceHealth
            {
                ServiceName = "redis",
                IsHealthy = true,
                LastHealthCheck = DateTime.UtcNow,
                Status = "healthy"
            }
        };

        foreach (var kvp in _serviceHealth)
        {
            health[kvp.Key] = kvp.Value;
        }

        return Task.FromResult(health);
    }

    public Task RegisterServiceAsync(ServiceRegistration registration)
    {
        if (SimulateFailure)
        {
            throw new Exception("Simulated service discovery failure");
        }

        _registeredServices[registration.ServiceId] = registration;

        var endpoint = new ServiceEndpoint
        {
            ServiceName = registration.ServiceName,
            ServiceId = registration.ServiceId,
            Host = registration.Host,
            Port = registration.Port,
            Scheme = registration.Scheme,
            HealthCheckPath = registration.HealthCheckPath,
            BaseUrl = $"{registration.Scheme}://{registration.Host}:{registration.Port}",
            Tags = registration.Tags ?? new List<string>(),
            IsHealthy = true,
            LastHealthCheck = DateTime.UtcNow
        };

        _serviceEndpoints[registration.ServiceName] = endpoint;

        _serviceHealth[registration.ServiceName] = new ServiceHealth
        {
            ServiceName = registration.ServiceName,
            IsHealthy = true,
            LastHealthCheck = DateTime.UtcNow,
            Status = "healthy"
        };

        return Task.CompletedTask;
    }

    public Task DeregisterServiceAsync(string serviceId)
    {
        if (SimulateFailure)
        {
            throw new Exception("Simulated service discovery failure");
        }

        _registeredServices.TryRemove(serviceId, out _);

        // Find and remove the corresponding endpoint
        var serviceName = _serviceEndpoints.FirstOrDefault(e => e.Value.ServiceId == serviceId).Key;
        if (serviceName != null)
        {
            _serviceEndpoints.TryRemove(serviceName, out _);
            _serviceHealth.TryRemove(serviceName, out _);
        }

        return Task.CompletedTask;
    }

    public async Task<bool> WaitForServiceReadyAsync(string serviceName, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        // In mock mode, services are always "ready" unless we're simulating failure
        await Task.Delay(10, cancellationToken);
        return !SimulateFailure;
    }

    public bool IsServiceReadyCached(string serviceName)
    {
        if (SimulateFailure) return false;
        if (_serviceHealth.TryGetValue(serviceName, out var health))
        {
            return health.IsHealthy;
        }
        // Default to ready in the mock so tests don't have to register every service.
        return true;
    }

    /// <summary>
    /// Sets the health status of a specific service for testing
    /// </summary>
    public void SetServiceHealth(string serviceName, bool isHealthy, string? message = null)
    {
        _serviceHealth[serviceName] = new ServiceHealth
        {
            ServiceName = serviceName,
            IsHealthy = isHealthy,
            LastHealthCheck = DateTime.UtcNow,
            Status = isHealthy ? "healthy" : "unhealthy",
            BaseUrl = message ?? ""
        };
    }

    /// <summary>
    /// Adds a service endpoint for testing
    /// </summary>
    public void AddServiceEndpoint(ServiceEndpoint endpoint)
    {
        _serviceEndpoints[endpoint.ServiceName] = endpoint;
    }

    /// <summary>
    /// Resets all mock state
    /// </summary>
    public void Reset()
    {
        _registeredServices.Clear();
        _serviceEndpoints.Clear();
        _serviceHealth.Clear();
        SimulateFailure = false;
    }
}
