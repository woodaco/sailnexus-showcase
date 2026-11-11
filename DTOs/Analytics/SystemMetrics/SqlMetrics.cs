namespace SailNexus.DTOs.Analytics.SystemMetrics;

public class SqlMetrics
{
    public int ConnectionCount { get; set; }
    public int SessionCount { get; set; }
    public long TransactionsPerSecond { get; set; }
    public long TotalLogicalReads { get; set; }
}
