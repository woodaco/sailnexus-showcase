using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Market report exports (PDF / Excel / CSV).
/// Split out of the old god <c>IMarketAnalysisManager</c> (T-0688 Wave F slice).
/// Powers <c>POST /api/market/export-report</c>.
/// </summary>
public interface IMarketReportManager
{
    Task<byte[]> GenerateMarketReportAsync(MarketReportExportRequest request, CancellationToken cancellationToken = default);
}
