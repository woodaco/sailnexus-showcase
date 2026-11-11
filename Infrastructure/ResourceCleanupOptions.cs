namespace SailNexus.Infrastructure;

/// <summary>
/// Configuration options for the ResourceCleanupService
/// </summary>
public class ResourceCleanupOptions
{
    public int CleanupIntervalMinutes { get; set; } = 5;
    public int MemoryPressureCheckSeconds { get; set; } = 30;
    public int ResourceAuditIntervalMinutes { get; set; } = 15;
    public double MemoryPressureThreshold { get; set; } = 0.8;
    public long MaxMemoryUsageMB { get; set; } = 2048;
    public int MaxCleanupTasksPerCycle { get; set; } = 50;
    public bool EnableProactiveCleanup { get; set; } = true;
    public bool EnableMemoryPressureResponse { get; set; } = true;
    public bool EnableResourceLeakDetection { get; set; } = true;
}
