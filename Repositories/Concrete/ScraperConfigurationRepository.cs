using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class ScraperConfigurationRepository : GenericRepository<ScraperConfiguration>, IScraperConfigurationRepository
{
    public ScraperConfigurationRepository(SailboatNexusContext context) : base(context)
    {
    }

    // Override GetByIdAsync to include recent ScraperRuns (used for detail views and updates)
    public override async Task<ScraperConfiguration?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(s => s.ScraperRuns.OrderByDescending(r => r.StartTime).Take(50))
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    // Override GetAllAsync to include recent ScraperRuns (frontend dashboard needs this for metrics/recent runs)
    public override async Task<List<ScraperConfiguration>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(s => s.ScraperRuns.OrderByDescending(r => r.StartTime).Take(10))
            .ToListAsync(cancellationToken);
    }

    // GetActiveScrapersAsync - NO ScraperRuns for bulk operations like ExecuteAllScrapersAsync
    public async Task<List<ScraperConfiguration>> GetActiveScrapersAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(c => c.IsActive)
            .ToListAsync(cancellationToken);
    }

    // GetByTypeAsync - includes recent ScraperRuns since it's typically used for detail operations
    public async Task<ScraperConfiguration?> GetByTypeAsync(string scraperType, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(s => s.ScraperRuns.OrderByDescending(r => r.StartTime).Take(50))
            .FirstOrDefaultAsync(c => c.Name == scraperType, cancellationToken);
    }

    // GetScrapersByDomainAsync - no includes for performance (list operation)
    public async Task<List<ScraperConfiguration>> GetScrapersByDomainAsync(string domain, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(s => s.TargetUrl.Contains(domain))
            .ToListAsync(cancellationToken);
    }
}
