namespace SailNexus.Monitoring;

public record DiskUsageReport(
    string Name,
    long FreeSpaceBytes,
    long TotalSpaceBytes,
    double UsedPercentage);

public interface IDiskHealthProbe
{
    IReadOnlyList<DiskUsageReport> Probe();
}
