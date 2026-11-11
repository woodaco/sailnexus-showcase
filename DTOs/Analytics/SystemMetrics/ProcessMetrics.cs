namespace SailNexus.DTOs.Analytics.SystemMetrics;

public class ProcessMetrics
{
    public double ProcessCpuPercent { get; set; }
    public long ProcessMemoryBytes { get; set; }
    public long GcHeapBytes { get; set; }
    public int ThreadCount { get; set; }
    public double UptimeSeconds { get; set; }
}
