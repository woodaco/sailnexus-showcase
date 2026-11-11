# ScheduleEngine partial-class split

`ScheduleEngine` was 1905 LOC implementing the entire `IScheduleEngine`
contract — conflict detection, scheduling intelligence, recurrence,
performance analysis, analytics, optimization, retry policy, templates, and
resource forecasting. Original file already had clean `#region` boundaries
that mapped naturally to partial files.

## Files

| File | LOC | Owns |
|------|-----|------|
| `Engines/Concrete/ScheduleEngine.cs` | 18 | Class declaration, fields, ctor |
| `Schedule/ScheduleEngine.Conflicts.cs` | 197 | Conflict detection + auto-resolution |
| `Schedule/ScheduleEngine.Scheduling.cs` | 215 | Scheduling intelligence + optimization (`OptimizeJobSchedulingTimeAsync`, `RebalanceScheduleAsync`, etc.) |
| `Schedule/ScheduleEngine.Recurrence.cs` | 101 | Recurrence + cron expression handling |
| `Schedule/ScheduleEngine.Performance.cs` | 142 | Performance prediction + capacity analysis |
| `Schedule/ScheduleEngine.Analytics.cs` | 137 | Reporting + statistics |
| `Schedule/ScheduleEngine.Helpers.cs` | 167 | Min/max time, conflict messaging, slot finding, median utilities |
| `Schedule/ScheduleEngine.Monitoring.cs` | ~50 | Stale/underperforming/attention-needed job detection |
| `Schedule/ScheduleEngine.Strategies.cs` | ~250 | First-fit / best-fit / priority / round-robin scheduling strategies, scraper distribution |
| `Schedule/ScheduleEngine.RetryAndTemplates.cs` | ~300 | Retry policy + template validation + job generation from templates + capacity utilization |
| `Schedule/ScheduleEngine.ResourceAndRecommendations.cs` | ~400 | Resource contention identification + optimization suggestions + bottleneck analysis + schedule recommendations |

Total: ~2000 LOC across 11 files (overhead is per-partial namespace + using
directives + class header). All 60+ public methods preserved verbatim. Single
DI registration unchanged.
