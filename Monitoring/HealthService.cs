using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Models.Health;
using SailNexus.Models.Scrapers;

namespace SailNexus.Monitoring;

public class HealthService : IHealthService
{
    private readonly ILlmHealthService _llmHealthService;
    private readonly SailboatNexusContext _context;

    public HealthService(ILlmHealthService llmHealthService, SailboatNexusContext context)
    {
        _llmHealthService = llmHealthService;
        _context = context;
    }

    public Task<ApiHealthStatusDto> GetApiHealthAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new ApiHealthStatusDto
        {
            Status = "Healthy",
            Timestamp = DateTime.UtcNow,
            CheckedAt = DateTime.UtcNow,
            Version = "1.0.0"
        });
    }

    public async Task<LlmHealthStatus> GetLlmHealthAsync(CancellationToken cancellationToken = default)
    {
        return await _llmHealthService.GetHealthStatusAsync(cancellationToken);
    }

    public async Task<HealthComponentDto> GetDatabaseHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var dbHealthy = await _context.Database.CanConnectAsync(cancellationToken);
            return new HealthComponentDto
            {
                Name = "Database",
                Status = dbHealthy ? "Healthy" : "Unhealthy",
                Message = dbHealthy ? "Database connection successful" : "Database connection failed"
            };
        }
        catch (Exception ex)
        {
            return new HealthComponentDto
            {
                Name = "Database",
                Status = "Unhealthy",
                Message = $"Database error: {ex.Message}"
            };
        }
    }

    public async Task<HealthComponentDto> GetScraperHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var totalScrapers = await _context.ScraperConfigurations.CountAsync(cancellationToken);
            var activeScrapers = await _context.ScraperConfigurations.CountAsync(s => s.Status == ScraperStatus.Running, cancellationToken);
            var errorScrapers = await _context.ScraperConfigurations.CountAsync(s => s.Status == ScraperStatus.Error, cancellationToken);

            var scraperHealthPercentage = totalScrapers > 0 ? (double)(totalScrapers - errorScrapers) / totalScrapers * 100 : 100;
            var scraperStatus = scraperHealthPercentage >= 90 ? "Healthy" : scraperHealthPercentage >= 70 ? "Warning" : "Unhealthy";

            return new HealthComponentDto
            {
                Name = "Scrapers",
                Status = scraperStatus,
                Message = $"{activeScrapers}/{totalScrapers} scrapers running, {errorScrapers} in error state"
            };
        }
        catch (Exception ex)
        {
            return new HealthComponentDto
            {
                Name = "Scrapers",
                Status = "Unhealthy",
                Message = $"Scraper health check error: {ex.Message}"
            };
        }
    }
}