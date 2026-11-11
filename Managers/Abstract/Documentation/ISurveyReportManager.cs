using SailNexus.Models.Listings;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Survey-report CRUD + latest lookup. Narrow slice of the old
/// <c>IDocumentationManager</c> god-interface (T-0688). Matches the
/// methods previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.Surveys.cs</c>.
/// </summary>
public interface ISurveyReportManager
{
    Task<int> AddSurveyReportAsync(string userId, int boatId, SurveyReport report, CancellationToken cancellationToken = default);
    Task<bool> ValidateSurveyReportAsync(SurveyReport report);
    Task<List<SurveyReport>> GetSurveyHistoryAsync(int boatId);
    Task<SurveyReport?> GetLatestSurveyAsync(int boatId);
    Task<bool> UpdateSurveyReportAsync(int reportId, SurveyReport report, string userId);
    Task<bool> DeleteSurveyReportAsync(int reportId, string userId);
}
