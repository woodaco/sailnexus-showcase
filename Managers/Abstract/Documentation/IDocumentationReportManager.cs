using SailNexus.Models.Common;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// PDF/byte reports + documentation-score / gap analysis /
/// recommendations. Narrow slice of the old
/// <c>IDocumentationManager</c> god-interface (T-0688). Matches the
/// Reports &amp; Analytics region previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.HistoryAndOwnership.cs</c>.
/// </summary>
public interface IDocumentationReportManager
{
    Task<byte[]> GenerateBoatDocumentationReportAsync(int boatId, BoatReportType reportType, BoatReportOptions options);
    Task<byte[]> GenerateMaintenanceReportAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null);
    Task<byte[]> GenerateComplianceReportAsync(int boatId);
    Task<byte[]> GenerateOwnershipHistoryReportAsync(int boatId);
    Task<DocumentationScore> GetDocumentationScoreAsync(int boatId);
    Task<List<DocumentGap>> AnalyzeDocumentationGapsAsync(int boatId);
    Task<DocumentationRecommendations> GetDocumentationRecommendationsAsync(int boatId);
}
