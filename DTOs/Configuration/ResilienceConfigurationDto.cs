namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO for resilience configuration settings including circuit breaker, retry policies,
/// bulkhead isolation, and timeout settings.
/// </summary>
public class ResilienceConfigurationDto
{
    public int Id { get; set; }

    // General Retry Settings
    public int MaxRetries { get; set; } = 3;
    public int BaseDelaySeconds { get; set; } = 1;
    public int MaxDelaySeconds { get; set; } = 30;
    public int TimeoutSeconds { get; set; } = 30;

    // Circuit Breaker Settings
    public int CircuitBreakerFailureThreshold { get; set; } = 5;
    public int CircuitBreakerDurationSeconds { get; set; } = 60;
    public bool EnableCircuitBreaker { get; set; } = true;

    // Bulkhead Settings
    public int BulkheadMaxParallelization { get; set; } = 10;
    public int BulkheadMaxQueuingActions { get; set; } = 20;

    // Python Scraper Service Settings
    public int PythonScraperMaxRetries { get; set; } = 10;
    public int PythonScraperBaseDelay { get; set; } = 2;
    public int PythonScraperMaxDelay { get; set; } = 60;
    public int PythonScraperTimeout { get; set; } = 300;
    public int PythonScraperCBDuration { get; set; } = 120;

    // Audit Fields
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// Request DTO for updating resilience configuration.
/// </summary>
public class UpdateResilienceConfigurationRequest
{
    // General Retry Settings
    public int? MaxRetries { get; set; }
    public int? BaseDelaySeconds { get; set; }
    public int? MaxDelaySeconds { get; set; }
    public int? TimeoutSeconds { get; set; }

    // Circuit Breaker Settings
    public int? CircuitBreakerFailureThreshold { get; set; }
    public int? CircuitBreakerDurationSeconds { get; set; }
    public bool? EnableCircuitBreaker { get; set; }

    // Bulkhead Settings
    public int? BulkheadMaxParallelization { get; set; }
    public int? BulkheadMaxQueuingActions { get; set; }

    // Python Scraper Service Settings
    public int? PythonScraperMaxRetries { get; set; }
    public int? PythonScraperBaseDelay { get; set; }
    public int? PythonScraperMaxDelay { get; set; }
    public int? PythonScraperTimeout { get; set; }
    public int? PythonScraperCBDuration { get; set; }
}
