using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Analytics;
using SailNexus.Models.Auth;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class AdminRepository : GenericRepository<AdminAudit>, IAdminRepository
{
    private readonly IdentityContext _identityContext;

    public AdminRepository(SailboatNexusContext context, IdentityContext identityContext)
        : base(context)
    {
        _identityContext = identityContext;
    }

    // Override base methods to work with IdentityContext for AdminAudit operations
    public override async Task<AdminAudit?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _identityContext.AdminAuditLogs.FindAsync(id, cancellationToken);
    }

    public override async Task<List<AdminAudit>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _identityContext.AdminAuditLogs.ToListAsync(cancellationToken);
    }

    public override IQueryable<AdminAudit> GetQueryable()
    {
        return _identityContext.AdminAuditLogs.AsQueryable();
    }

    public override async Task<AdminAudit> AddAsync(AdminAudit entity, CancellationToken cancellationToken = default)
    {
        entity.Timestamp = DateTime.UtcNow;
        await _identityContext.AdminAuditLogs.AddAsync(entity);
        await _identityContext.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public override async Task<AdminAudit> UpdateAsync(AdminAudit entity, CancellationToken cancellationToken = default)
    {
        _identityContext.AdminAuditLogs.Update(entity);
        await _identityContext.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public override async Task DeleteAsync(AdminAudit entity, CancellationToken cancellationToken = default)
    {
        _identityContext.AdminAuditLogs.Remove(entity);
        await _identityContext.SaveChangesAsync(cancellationToken);
    }

    public override async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return await _identityContext.AdminAuditLogs.CountAsync(cancellationToken);
    }

    public override async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _identityContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<ScraperConfiguration>> GetAllScraperConfigurationsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ScraperConfigurations
            .Include(s => s.ScraperRuns.OrderByDescending(r => r.StartTime).Take(10))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperRun>> GetAllScraperRunsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ScraperRuns.ToListAsync(cancellationToken);
    }

    public async Task<int> GetOpenDataQualityIssuesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.DataQualityIssues.CountAsync(i => i.Status == "Open", cancellationToken);
    }

    public async Task<List<DataQualityIssue>> GetDataQualityIssuesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.DataQualityIssues.ToListAsync(cancellationToken);
    }

    public async Task<List<BoatListing>> GetListingsForDuplicateCheckAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings.Select(l => new BoatListing { Id = l.Id, Title = l.Title, Price = l.Price, Make = l.Make, Model = l.Model, SourceUrl = l.SourceUrl, Source = l.Source }).ToListAsync(cancellationToken);
    }

    public async Task<int> GetListingCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings.CountAsync(cancellationToken);
    }

    public async Task<int> GetMissingPriceCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings.CountAsync(l => l.Price <= 0, cancellationToken);
    }

    public async Task<int> GetMissingImageCountAsync(CancellationToken cancellationToken = default)
    {
        var listingIdsWithImages = _context.ListingImages.Select(img => img.BoatListingId).Distinct();
        return await _context.BoatListings.CountAsync(l => !listingIdsWithImages.Contains(l.Id), cancellationToken);
    }

    public async Task<int> GetMissingDescriptionCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings.CountAsync(l => string.IsNullOrEmpty(l.Description), cancellationToken);
    }

    public async Task<int> GetMissingLocationCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings.CountAsync(l => string.IsNullOrEmpty(l.City) || string.IsNullOrEmpty(l.State), cancellationToken);
    }

    public async Task<List<DataQualityMetric>> GetDataQualityMetricsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.DataQualityMetrics.Where(m => m.EntityType == "BoatListing").ToListAsync(cancellationToken);
    }

    public async Task<List<AdminAudit>> GetAuditLogsAsync(
        int page, int limit, string? action, string? userId, string? entityType,
        DateTime? startDate, DateTime? endDate, string? search, CancellationToken cancellationToken = default)
    {
        var query = _identityContext.AdminAuditLogs.AsQueryable();

        if (!string.IsNullOrEmpty(action))
        {
            query = query.Where(log => log.Action.Contains(action));
        }

        if (!string.IsNullOrEmpty(userId))
        {
            query = query.Where(log => log.UserId == userId);
        }

        if (!string.IsNullOrEmpty(entityType))
        {
            query = query.Where(log => log.EntityType == entityType);
        }

        if (startDate.HasValue)
        {
            query = query.Where(log => log.Timestamp >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(log => log.Timestamp <= endDate.Value);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(log =>
                log.Action.Contains(search) ||
                log.ErrorMessage != null && log.ErrorMessage.Contains(search) ||
                log.UserEmail != null && log.UserEmail.Contains(search));
        }

        return await query
            .OrderByDescending(log => log.Timestamp)
            .Skip((page - 1) * limit)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetAuditLogCountAsync(
        string? action, string? userId, string? entityType,
        DateTime? startDate, DateTime? endDate, string? search, CancellationToken cancellationToken = default)
    {
        var query = _identityContext.AdminAuditLogs.AsQueryable();

        if (!string.IsNullOrEmpty(action))
        {
            query = query.Where(log => log.Action.Contains(action));
        }

        if (!string.IsNullOrEmpty(userId))
        {
            query = query.Where(log => log.UserId == userId);
        }

        if (!string.IsNullOrEmpty(entityType))
        {
            query = query.Where(log => log.EntityType == entityType);
        }

        if (startDate.HasValue)
        {
            query = query.Where(log => log.Timestamp >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(log => log.Timestamp <= endDate.Value);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(log =>
                log.Action.Contains(search) ||
                log.Details != null && log.Details.Contains(search) ||
                log.UserEmail != null && log.UserEmail.Contains(search));
        }

        return await query.CountAsync(cancellationToken);
    }

    public async Task<List<AdminAudit>> GetAuditLogsForStatisticsAsync(DateTime startDate, CancellationToken cancellationToken = default)
    {
        return await _identityContext.AdminAuditLogs
            .AsNoTracking()
            .Where(log => log.Timestamp >= startDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<AdminAudit>> GetAuditLogsForExportAsync(
        string? action, string? userId, DateTime? startDate, DateTime? endDate, CancellationToken cancellationToken = default)
    {
        var query = _identityContext.AdminAuditLogs.AsQueryable();

        if (!string.IsNullOrEmpty(action))
            query = query.Where(log => log.Action.Contains(action));
        if (!string.IsNullOrEmpty(userId))
            query = query.Where(log => log.UserId == userId);
        if (startDate.HasValue)
            query = query.Where(log => log.Timestamp >= startDate.Value);
        if (endDate.HasValue)
            query = query.Where(log => log.Timestamp <= endDate.Value);

        return await query
            .OrderByDescending(log => log.Timestamp)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> DeleteOldAuditLogsAsync(DateTime cutoffDate, CancellationToken cancellationToken = default)
    {
        try
        {
            // Preferred: bulk server-side delete
            return await _identityContext.AdminAuditLogs
                .Where(log => log.Timestamp < cutoffDate)
                .ExecuteDeleteAsync();
        }
        catch (InvalidOperationException)
        {
            // Fallback for providers that don't support bulk operations (e.g., in-memory SQLite)
            var oldLogs = await _identityContext.AdminAuditLogs
                .Where(log => log.Timestamp < cutoffDate)
                .ToListAsync(cancellationToken);
            var deletedCount = oldLogs.Count;
            _identityContext.AdminAuditLogs.RemoveRange(oldLogs);
            await _identityContext.SaveChangesAsync(cancellationToken);
            return deletedCount;
        }
    }

    public async Task<AdminAudit> CreateAuditLogAsync(AdminAudit auditLog, CancellationToken cancellationToken = default)
    {
        auditLog.Timestamp = DateTime.UtcNow;
        _identityContext.AdminAuditLogs.Add(auditLog);
        await _identityContext.SaveChangesAsync(cancellationToken);
        return auditLog;
    }

    public async Task<List<AdminAudit>> GetAuditLogsAsync(int skip = 0, int take = 100, CancellationToken cancellationToken = default)
    {
        return await _identityContext.AdminAuditLogs
            .OrderByDescending(log => log.Timestamp)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ApplicationUser>> GetAllUsersAsync(CancellationToken cancellationToken = default)
    {
        return await _identityContext.Users.ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<string, object>> GetSystemStatsAsync(CancellationToken cancellationToken = default)
    {
        // Run queries against different DbContexts in parallel since they are independent.
        // _context and _identityContext are separate DbContext instances, so they are thread-safe
        // relative to each other. Queries within the same context run sequentially.
        var totalUsersTask = _identityContext.Users.CountAsync(cancellationToken);

        // These 3 use _context - must be sequential with each other (same DbContext)
        var totalListings = await _context.BoatListings.CountAsync(cancellationToken);
        var activeScrapers = await _context.ScraperConfigurations.CountAsync(s => s.IsActive, cancellationToken);
        var recentRuns = await _context.ScraperRuns.CountAsync(r => r.StartTime >= DateTime.UtcNow.AddDays(-7), cancellationToken);

        var totalUsers = await totalUsersTask;

        return new Dictionary<string, object>
        {
            {"TotalListings", totalListings},
            {"TotalUsers", totalUsers},
            {"ActiveScrapers", activeScrapers},
            {"RecentRuns", recentRuns}
        };
    }

    public async Task<List<ScraperRun>> GetRecentScraperRunsAsync(int hours = 24, CancellationToken cancellationToken = default)
    {
        return await _context.ScraperRuns
            .AsNoTracking()
            .Where(r => r.StartTime >= DateTime.UtcNow.AddHours(-hours))
            .OrderByDescending(r => r.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperRun>> GetScraperRunsForPeriodAsync(int scraperId, DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        return await _context.ScraperRuns
            .Where(r => r.ScraperConfigurationId == scraperId && r.StartTime >= start && r.StartTime <= end)
            .OrderBy(r => r.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperRun>> GetAllScraperRunsForPeriodAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        return await _context.ScraperRuns
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.StartTime >= start && r.StartTime <= end)
            .OrderBy(r => r.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<(List<ScraperRun> Items, int TotalCount)> GetAllScraperRunsForPeriodPagedAsync(
        DateTime start, DateTime end, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _context.ScraperRuns
            .Where(r => r.StartTime >= start && r.StartTime <= end);

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .Include(r => r.ScraperConfiguration)
            .OrderByDescending(r => r.StartTime)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task<bool> PerformSystemMaintenanceAsync(CancellationToken cancellationToken = default)
    {
        // Basic maintenance - could be expanded
        var cutoffDate = DateTime.UtcNow.AddDays(-30);
        await DeleteOldAuditLogsAsync(cutoffDate);
        return true;
    }


    public async Task<List<object>> GetListingsBySourceStatsAsync(CancellationToken cancellationToken = default)
    {
        var stats = await _context.BoatListings
            .GroupBy(l => l.Source)
            .Select(g => new { Source = g.Key, Count = g.Count() })
            .Cast<object>()
            .ToListAsync(cancellationToken);
        return stats;
    }

    public async Task<List<AdminAudit>> GetAuditLogsForExportAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        return await _identityContext.AdminAuditLogs
            .Where(log => log.Timestamp >= startDate && log.Timestamp <= endDate)
            .OrderByDescending(log => log.Timestamp)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<AdminAudit>> GetAuditLogsForExportAsync(string? action, string? userId, DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        var query = _identityContext.AdminAuditLogs.AsQueryable();

        if (!string.IsNullOrEmpty(action))
            query = query.Where(log => log.Action.Contains(action));

        if (!string.IsNullOrEmpty(userId))
            query = query.Where(log => log.UserId == userId);

        query = query.Where(log => log.Timestamp >= startDate && log.Timestamp <= endDate);

        return await query.OrderByDescending(log => log.Timestamp).ToListAsync(cancellationToken);
    }

    public async Task DeleteOldAuditLogsAsync(int daysToKeep, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-daysToKeep);
        await DeleteOldAuditLogsAsync(cutoffDate);
    }

    public async Task<List<BoatListing>> GetListingsForPeriodAsync(DateTime startDate, DateTime endDate, string? sourceFilter, CancellationToken cancellationToken = default)
    {
        var query = _context.BoatListings
            .Include(l => l.Images)
            .Where(l => l.FirstSeenDate >= startDate && l.FirstSeenDate <= endDate);

        if (!string.IsNullOrEmpty(sourceFilter))
        {
            query = query.Where(l => l.Source == sourceFilter);
        }

        return await query.ToListAsync(cancellationToken);
    }

}
