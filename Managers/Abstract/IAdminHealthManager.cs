using SailNexus.DTOs.Admin;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Aggregates the five health pills surfaced on the admin dashboard HUD.
/// Each probe is fast (target &lt; 100 ms) and bounded — a slow source
/// surfaces as <c>state="unknown"</c> rather than blocking the response.
/// </summary>
public interface IAdminHealthManager
{
    Task<AdminHealthOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
}
