using SailNexus.Engines.Abstract;

namespace SailNexus.Engines.Concrete;

/// <summary>
/// Engine for schedule conflict detection, optimization, and analytics.
/// Split into partial classes by responsibility under Engines/Concrete/Schedule/.
/// See README there.
/// </summary>
public partial class ScheduleEngine : IScheduleEngine
{
    private readonly ILogger<ScheduleEngine> _logger;

    public ScheduleEngine(ILogger<ScheduleEngine> logger)
    {
        _logger = logger;
    }
}
