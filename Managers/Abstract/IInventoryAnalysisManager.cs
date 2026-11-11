using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Inventory aggregates (location/manufacturer/year) and multi-year seasonal patterns.
/// Split out of the old god <c>IMarketAnalysisManager</c> (T-0688 Wave F slice).
/// Powers <c>GET /api/market/inventory-analysis</c> and <c>GET /api/market/seasonal-patterns</c>.
/// </summary>
public interface IInventoryAnalysisManager
{
    Task<InventoryAnalysisDto> GetInventoryAnalysisAsync(string? location = null, string? manufacturer = null, int? minYear = null, int? maxYear = null, CancellationToken cancellationToken = default);
    Task<SeasonalPatternsDto> GetSeasonalPatternsAsync(int years, string? category = null, CancellationToken cancellationToken = default);
}
