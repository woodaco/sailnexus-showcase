namespace SailNexus.DTOs.Analytics.SystemMetrics;

public class RedisMetrics
{
    public long UsedMemoryBytes { get; set; }
    public int ConnectedClients { get; set; }
    public long UptimeSeconds { get; set; }
}
