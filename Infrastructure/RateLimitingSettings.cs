namespace SailNexus.Infrastructure;

public class RateLimitingSettings
{
    public int MaxRequests { get; set; } = 100; // Default to 100 requests
    public int WindowSeconds { get; set; } = 60; // Default to 60 seconds
}
