using SailNexus.Models.Safety;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Safety compliance reports + safety-certificate reads. Narrow slice
/// of the old <c>IDocumentationManager</c> god-interface (T-0688).
/// Matches the methods previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.Safety.cs</c>.
/// </summary>
public interface ISafetyComplianceManager
{
    Task<int> AddSafetyComplianceReportAsync(string userId, int boatId, SafetyComplianceReport report, CancellationToken cancellationToken = default);
    Task<List<SafetyComplianceReport>> GetSafetyComplianceHistoryAsync(int boatId);
    Task<List<SafetyCertificate>> GetSafetyCertificatesAsync(int boatId);
    Task<List<SafetyCertificate>> GetExpiringSafetyCertificatesAsync(DateTime beforeDate, CancellationToken cancellationToken = default);
}
