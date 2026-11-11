using SailNexus.Models.Scheduling;

namespace SailNexus.Models.Configuration;

public class SystemSettings
{
    public int Id { get; set; }
    public string ApplicationName { get; set; } = "SailNexus";
    public string Environment { get; set; } = "Development";
    public string Timezone { get; set; } = "UTC";
    public int MaxConcurrentScrapers { get; set; } = 3;
    public int DefaultTimeout { get; set; } = 300;
    public int RetryAttempts { get; set; } = 5;
    public bool EnableLogging { get; set; } = true;
    public string LogLevel { get; set; } = "Information";

    // Scheduling Configuration
    public LoadBalancingStrategy LoadBalancingStrategy { get; set; } = LoadBalancingStrategy.RoundRobin;
    public int MinDelayBetweenScrapersSeconds { get; set; } = 30;
    public int? LastExecutedScraperId { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
