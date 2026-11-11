using SailNexus.Data;
using System.Text.Json;

namespace SailNexus.Services;
public interface IPythonAuditService
{
    Task LogPythonScraperEvent(string action, string scraperId, object? details = null, string? entityType = null);
    Task LogPythonServiceEvent(string action, object? details = null);
}

public class PythonAuditService : IPythonAuditService
{
    private readonly IdentityContext _identityContext;
    private readonly ILogger<PythonAuditService> _logger;
    private const string PYTHON_USER_ID = "python-service";
    private const string PYTHON_USER_EMAIL = "python-service@sailboatdealfinder.local";

    public PythonAuditService(IdentityContext identityContext, ILogger<PythonAuditService> logger)
    {
        _identityContext = identityContext;
        _logger = logger;
    }

    public async Task LogPythonScraperEvent(string action, string scraperId, object? details = null, string? entityType = null)
    {
        try
        {
            var auditLog = new Models.Analytics.AdminAudit
            {
                Action = action,
                EntityType = entityType ?? "PythonScraper",
                EntityId = int.TryParse(scraperId, out int scraperIdInt) ? scraperIdInt : null,
                UserId = PYTHON_USER_ID,
                UserEmail = PYTHON_USER_EMAIL,
                IpAddress = "127.0.0.1", // Python service is local
                UserAgent = "Python Scraper Service",
                NewValues = details != null ? JsonSerializer.Serialize(details) : null,
                Timestamp = DateTime.UtcNow
            };

            _identityContext.AdminAuditLogs.Add(auditLog);
            await _identityContext.SaveChangesAsync();

            _logger.LogDebug("Python scraper audit log created: {Action} for scraper {ScraperConfigurationId}", action, scraperId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create Python scraper audit log: {Action} for scraper {ScraperConfigurationId}", action, scraperId);
        }
    }

    public async Task LogPythonServiceEvent(string action, object? details = null)
    {
        try
        {
            var auditLog = new Models.Analytics.AdminAudit
            {
                Action = action,
                EntityType = "PythonService",
                EntityId = null, // Service level events don't have specific entity IDs
                UserId = PYTHON_USER_ID,
                UserEmail = PYTHON_USER_EMAIL,
                IpAddress = "127.0.0.1",
                UserAgent = "Python Scraper Service",
                NewValues = details != null ? JsonSerializer.Serialize(details) : null,
                Timestamp = DateTime.UtcNow
            };

            _identityContext.AdminAuditLogs.Add(auditLog);
            await _identityContext.SaveChangesAsync();

            _logger.LogDebug("Python service audit log created: {Action}", action);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create Python service audit log: {Action}", action);
        }
    }
}
