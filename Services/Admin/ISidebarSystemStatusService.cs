using SailNexus.DTOs.Admin.SystemStatus;

namespace SailNexus.Services.Admin;

/// <summary>
/// Aggregator for the compact "System Status" widget pinned to the bottom
/// of every admin page. Composes scraper-run, LLM-stats, managed-LLM,
/// enrichment, Hangfire, and container metrics into a single
/// <see cref="SidebarSystemStatusDto"/> and derives the health pill level
/// server-side so the frontend never has to reproduce the logic.
/// </summary>
public interface ISidebarSystemStatusService
{
    Task<SidebarSystemStatusDto> GetAsync(CancellationToken ct = default);
}
