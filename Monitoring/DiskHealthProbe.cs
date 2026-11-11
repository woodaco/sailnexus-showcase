using System.Runtime.InteropServices;
using Microsoft.Extensions.Options;

namespace SailNexus.Monitoring;

public class DiskHealthOptions
{
    public List<string> MountPaths { get; set; } = new() { "/" };
}

public class DiskHealthProbe : IDiskHealthProbe
{
    private readonly DiskHealthOptions _options;
    private readonly ILogger<DiskHealthProbe> _logger;

    public DiskHealthProbe(IOptions<DiskHealthOptions> options, ILogger<DiskHealthProbe> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public IReadOnlyList<DiskUsageReport> Probe()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return ProbeWindows();

        return ProbeLinux();
    }

    private List<DiskUsageReport> ProbeWindows()
    {
        var results = new List<DiskUsageReport>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
            try
            {
                if (drive.TotalSize == 0) continue;
                var used = (1 - (double)drive.TotalFreeSpace / drive.TotalSize) * 100;
                results.Add(new DiskUsageReport(
                    drive.Name, drive.TotalFreeSpace, drive.TotalSize, Math.Round(used, 1)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogDebug(ex, "Skipping drive {Drive} during health check", drive.Name);
            }
        }
        return results;
    }

    private List<DiskUsageReport> ProbeLinux()
    {
        var results = new List<DiskUsageReport>();
        foreach (var path in _options.MountPaths)
        {
            try
            {
                var drive = new DriveInfo(path);
                if (!drive.IsReady || drive.TotalSize == 0) continue;
                var used = (1 - (double)drive.TotalFreeSpace / drive.TotalSize) * 100;
                results.Add(new DiskUsageReport(
                    path, drive.TotalFreeSpace, drive.TotalSize, Math.Round(used, 1)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                _logger.LogDebug(ex, "Skipping mount {Path} during health check", path);
            }
        }
        return results;
    }
}
