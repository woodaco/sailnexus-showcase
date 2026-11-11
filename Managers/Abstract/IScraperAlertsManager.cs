using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.DTOs.Scrapers;

namespace SailNexus.Managers.Abstract;

public interface IScraperAlertsManager
{
    Task<List<ScraperAlertDto>> GetScraperAlertsAsync(CancellationToken cancellationToken = default);
    Task<ScraperAlertDto> CreateScraperAlertAsync(CreateScraperAlertRequest request, string userId, CancellationToken cancellationToken = default);
    Task<ScraperAlertDto> UpdateScraperAlertAsync(int id, UpdateScraperAlertRequest request, string userId, CancellationToken cancellationToken = default);
    Task DeleteScraperAlertAsync(int id, string userId, CancellationToken cancellationToken = default);
    Task<AlertTestResultDto> TestAlertAsync(int id);
    Task<SystemHealthDto> GetSystemHealthAsync(CancellationToken cancellationToken = default);
    Task<List<ActiveAlertDto>> GetActiveAlertsAsync();

    Task DismissAlertAsync(int id, string userId);
    Task<List<ActiveAlertDto>> GetCriticalAlertsAsync();
    Task<int> SilenceNonCriticalAlertsAsync(string userId);
}
