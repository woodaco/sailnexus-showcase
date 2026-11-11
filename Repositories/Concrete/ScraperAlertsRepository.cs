using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class ScraperAlertsRepository : GenericRepository<ScraperAlert>, IScraperAlertsRepository
{
    public ScraperAlertsRepository(SailboatNexusContext context) : base(context)
    {
    }

    /// <summary>
    /// Override GetByIdAsync to include related data
    /// </summary>
    public override async Task<ScraperAlert?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(a => a.ScraperConfiguration)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
    }

    /// <summary>
    /// Override GetAllAsync to include related data
    /// </summary>
    public override async Task<List<ScraperAlert>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(a => a.ScraperConfiguration)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperAlert>> GetActiveScraperAlertsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return await _dbSet
            .Include(a => a.ScraperConfiguration)
            .Where(sa => sa.IsActive)
            .Where(sa => sa.SnoozedUntil == null || sa.SnoozedUntil <= now)
            .Where(sa => sa.LastDismissedAt == null || sa.LastDismissedAt.Value.AddHours(24) <= now)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperAlert>> GetScraperAlertsByConfigurationAsync(int configurationId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(a => a.ScraperConfiguration)
            .Where(a => a.ScraperConfigurationId == configurationId)
            .ToListAsync(cancellationToken);
    }
}
