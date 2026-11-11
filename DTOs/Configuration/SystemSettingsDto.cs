namespace SailNexus.DTOs.Configuration;

public class SystemSettingsDto
{
    public int Id { get; set; }
    public string ApplicationName { get; set; } = "";
    public string Environment { get; set; } = "";
    public string Timezone { get; set; } = "";
    public int MaxConcurrentScrapers { get; set; }
    public int DefaultTimeout { get; set; }
    public int RetryAttempts { get; set; }
    public bool EnableLogging { get; set; }
    public string LogLevel { get; set; } = "";

    // Scheduling Configuration
    public string LoadBalancingStrategy { get; set; } = "RoundRobin";
    public int MinDelayBetweenScrapersSeconds { get; set; }
}

public class UpdateSystemSettingsRequest
{
    public string ApplicationName { get; set; } = "";
    public string Environment { get; set; } = "";
    public string Timezone { get; set; } = "";
    public int MaxConcurrentScrapers { get; set; }
    public int DefaultTimeout { get; set; }
    public int RetryAttempts { get; set; }
    public bool EnableLogging { get; set; }
    public string LogLevel { get; set; } = "";

    // Scheduling Configuration
    public string LoadBalancingStrategy { get; set; } = "RoundRobin";
    public int MinDelayBetweenScrapersSeconds { get; set; }
}