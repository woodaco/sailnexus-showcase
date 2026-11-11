using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class ScraperRepository : GenericRepository<ScraperConfiguration>, IScraperRepository
{
    private readonly ILogger<ScraperRepository> _logger;

    public ScraperRepository(SailboatNexusContext context, ILogger<ScraperRepository> logger) : base(context)
    {
        _logger = logger;
    }


    public async Task<ScraperRun?> GetScraperRunAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.ScraperRuns.FindAsync(id, cancellationToken);
    }

    public async Task<List<ScraperRun>> GetScraperRunsAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        return await _context.ScraperRuns.Where(r => r.ScraperConfigurationId == scraperId).ToListAsync(cancellationToken);
    }

    public async Task<ScraperRun> CreateScraperRunAsync(ScraperRun run, CancellationToken cancellationToken = default)
    {
        await _context.ScraperRuns.AddAsync(run);
        await _context.SaveChangesAsync(cancellationToken);
        return run;
    }

    public async Task<ScraperRun> UpdateScraperRunAsync(ScraperRun run, CancellationToken cancellationToken = default)
    {
        _context.ScraperRuns.Update(run);
        await _context.SaveChangesAsync(cancellationToken);
        return run;
    }


    public async Task<ScraperConfiguration?> GetScraperByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _dbSet
                .FirstOrDefaultAsync(s => s.Name == name, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper by name {ScraperName}", name);
            throw;
        }
    }


    // Additional missing methods
    public async Task<PagedResult<ScraperRun>> GetScraperRunsAsync(int scraperId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.ScraperRuns.Where(r => r.ScraperConfigurationId == scraperId);
            var totalCount = await query.CountAsync(cancellationToken);

            var items = await query
                .OrderByDescending(r => r.StartTime)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return new PagedResult<ScraperRun>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper runs for scraper {ScraperConfigurationId}", scraperId);
            throw;
        }
    }

    public async Task<ScraperAlert> CreateScraperAlertAsync(ScraperAlert alert, CancellationToken cancellationToken = default)
    {
        try
        {
            alert.CreatedAt = DateTime.UtcNow;
            _context.ScraperAlerts.Add(alert);
            await _context.SaveChangesAsync(cancellationToken);
            return alert;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating scraper alert");
            throw;
        }
    }

    public async Task<ScraperAlert?> GetScraperAlertByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.ScraperAlerts.FindAsync(id, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper alert {AlertId}", id);
            throw;
        }
    }

    public async Task<ScraperAlert> UpdateScraperAlertAsync(ScraperAlert alert, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.ScraperAlerts.Update(alert);
            await _context.SaveChangesAsync(cancellationToken);
            return alert;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating scraper alert {AlertId}", alert.Id);
            throw;
        }
    }

    public async Task DeleteScraperAlertAsync(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var alert = await _context.ScraperAlerts.FindAsync(id, cancellationToken);
            if (alert != null)
            {
                _context.ScraperAlerts.Remove(alert);
                await _context.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting scraper alert {AlertId}", id);
            throw;
        }
    }

    public async Task<List<ScraperAlert>> GetScraperAlertsAsync(int? scraperId, bool activeOnly, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.ScraperAlerts.AsQueryable();

            if (scraperId.HasValue)
            {
                query = query.Where(a => a.ScraperConfigurationId == scraperId.Value);
            }

            if (activeOnly)
            {
                query = query.Where(a => a.IsActive);
            }

            return await query.OrderByDescending(a => a.CreatedAt).ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper alerts");
            throw;
        }
    }

    public async Task<ScraperStatistics?> GetScraperStatisticsAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.ScraperStatistics
                .FirstOrDefaultAsync(s => s.ScraperConfigurationId == scraperId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper statistics for {ScraperConfigurationId}", scraperId);
            throw;
        }
    }

    public async Task<List<ScraperStatistics>> GetAllScraperStatisticsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.ScraperStatistics.ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all scraper statistics");
            throw;
        }
    }

    public async Task UpdateScraperStatisticsAsync(ScraperStatistics statistics, CancellationToken cancellationToken = default)
    {
        try
        {
            statistics.LastUpdated = DateTime.UtcNow;
            _context.ScraperStatistics.Update(statistics);
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating scraper statistics {StatisticsId}", statistics.Id);
            throw;
        }
    }

    public async Task<ScraperTemplate?> GetTemplateByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.ScraperTemplates
                .Include(t => t.Parameters)
                .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper template {TemplateId}", id);
            throw;
        }
    }

    public async Task<ScraperTemplate> CreateTemplateAsync(ScraperTemplate template, CancellationToken cancellationToken = default)
    {
        try
        {
            template.CreatedAt = DateTime.UtcNow;
            template.UpdatedAt = DateTime.UtcNow;

            _context.ScraperTemplates.Add(template);
            await _context.SaveChangesAsync(cancellationToken);
            return template;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating scraper template {TemplateName}", template.Name);
            throw;
        }
    }

    public async Task<ScraperTemplate> UpdateTemplateAsync(ScraperTemplate template, CancellationToken cancellationToken = default)
    {
        try
        {
            template.UpdatedAt = DateTime.UtcNow;
            _context.ScraperTemplates.Update(template);
            await _context.SaveChangesAsync(cancellationToken);
            return template;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating scraper template {TemplateId}", template.Id);
            throw;
        }
    }

    public async Task DeleteTemplateAsync(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var template = await _context.ScraperTemplates.FindAsync(id, cancellationToken);
            if (template != null)
            {
                _context.ScraperTemplates.Remove(template);
                await _context.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting scraper template {TemplateId}", id);
            throw;
        }
    }

    public async Task<List<ScraperTemplate>> GetAllTemplatesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.ScraperTemplates
                .Include(t => t.Parameters)
                .OrderBy(t => t.Name)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all scraper templates");
            throw;
        }
    }


    public async Task<List<ScraperConfiguration>> GetActiveScrapersAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _dbSet
                .Where(s => s.IsActive)
                .OrderBy(s => s.Name)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active scrapers");
            throw;
        }
    }

    public async Task<ScraperHealthStatus> GetHealthStatusAsync(int scraperId)
    {
        try
        {
            var config = await base.GetByIdAsync(scraperId);
            if (config == null)
            {
                return new ScraperHealthStatus
                {
                    ScraperConfigurationId = scraperId,
                    IsHealthy = false,
                    Status = "Configuration Not Found",
                    LastChecked = DateTime.UtcNow
                };
            }

            var recentRuns = await GetRunsByScraperAsync(scraperId, 10);
            var lastRun = recentRuns.FirstOrDefault();

            var isHealthy = lastRun != null &&
                            lastRun.Status == ScraperRunStatus.Success &&
                            lastRun.EndTime > DateTime.UtcNow.AddHours(-24);

            return new ScraperHealthStatus
            {
                ScraperConfigurationId = scraperId,
                IsHealthy = isHealthy,
                Status = lastRun?.Status.ToString() ?? "Unknown",
                LastChecked = DateTime.UtcNow,
                LastRun = lastRun?.StartTime,
                LastError = lastRun?.ErrorMessage
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting health status for scraper {ScraperConfigurationId}", scraperId);
            return new ScraperHealthStatus
            {
                ScraperConfigurationId = scraperId,
                IsHealthy = false,
                Status = "Error",
                LastChecked = DateTime.UtcNow,
                LastError = ex.Message
            };
        }
    }

    public async Task<List<ScraperRun>> GetRecentRunsAsync(int hours = 24, CancellationToken cancellationToken = default)
    {
        try
        {
            var cutoffTime = DateTime.UtcNow.AddHours(-hours);
            return await _context.ScraperRuns
                .Where(r => r.StartTime >= cutoffTime)
                .OrderByDescending(r => r.StartTime)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent runs");
            throw;
        }
    }

    public async Task<List<ScraperRun>> GetRunsByScraperAsync(int scraperId, int take = 50, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.ScraperRuns
                .Where(r => r.ScraperConfigurationId == scraperId)
                .OrderByDescending(r => r.StartTime)
                .Take(take)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting runs for scraper {ScraperConfigurationId}", scraperId);
            throw;
        }
    }

    public async Task<List<ScraperAlert>> GetAlertsForScraperAsync(int scraperId)
    {
        return await GetScraperAlertsAsync(scraperId, true);
    }

    // IScraperRepository interface methods
    public async Task<ScraperRun> CreateRunAsync(ScraperRun run, CancellationToken cancellationToken = default)
    {
        try
        {
            run.StartTime = DateTime.UtcNow;
            _context.ScraperRuns.Add(run);
            await _context.SaveChangesAsync(cancellationToken);
            return run;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating scraper run for scraper {ScraperConfigurationId}", run.ScraperConfigurationId);
            throw;
        }
    }

    public async Task<ScraperRun> UpdateRunAsync(ScraperRun run, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.ScraperRuns.Update(run);
            await _context.SaveChangesAsync(cancellationToken);
            return run;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating scraper run {RunId}", run.Id);
            throw;
        }
    }

    public async Task<List<ScraperRun>> GetRunsByScraperConfigurationIdAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.ScraperRuns
                .Where(r => r.ScraperConfigurationId == scraperId)
                .OrderByDescending(r => r.StartTime)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting runs for scraper {ScraperConfigurationId}", scraperId);
            throw;
        }
    }

    public async Task<ScraperStatistics> GetScraperStatsAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            var stats = await _context.ScraperStatistics
                .FirstOrDefaultAsync(s => s.ScraperConfigurationId == scraperId, cancellationToken);

            if (stats == null)
            {
                // Create default stats if none exist
                stats = new ScraperStatistics
                {
                    ScraperConfigurationId = scraperId,
                    TotalRuns = 0,
                    SuccessfulRuns = 0,
                    FailedRuns = 0,
                    TotalItemsScraped = 0,
                    TotalRunTime = TimeSpan.Zero,
                    AverageRunTime = TimeSpan.Zero,
                    LastUpdated = DateTime.UtcNow
                };
            }

            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper stats for {ScraperConfigurationId}", scraperId);
            throw;
        }
    }
}
