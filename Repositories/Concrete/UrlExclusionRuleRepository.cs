using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Configuration;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class UrlExclusionRuleRepository : IUrlExclusionRuleRepository
{
    private readonly SailboatNexusContext _context;

    public UrlExclusionRuleRepository(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<List<UrlExclusionRule>> GetAllAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var query = _context.UrlExclusionRules.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(r => r.IsActive);
        }
        return await query
            .OrderBy(r => r.Domain == null ? 0 : 1)   // globals first
            .ThenBy(r => r.Priority)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<UrlExclusionRule>> GetActiveForDomainAsync(string domain, CancellationToken cancellationToken = default)
    {
        var normalizedDomain = domain.ToLowerInvariant();
        return await _context.UrlExclusionRules
            .AsNoTracking()
            .Where(r => r.IsActive
                && (r.Domain == null || r.Domain.ToLower() == normalizedDomain))
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<UrlExclusionRule?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.UrlExclusionRules.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public void Add(UrlExclusionRule rule)
    {
        _context.UrlExclusionRules.Add(rule);
    }

    public void Update(UrlExclusionRule rule)
    {
        rule.UpdatedAt = DateTime.UtcNow;
        _context.UrlExclusionRules.Update(rule);
    }

    public void Remove(UrlExclusionRule rule)
    {
        _context.UrlExclusionRules.Remove(rule);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }
}
