using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class UrlClassificationPatternRepository : IUrlClassificationPatternRepository
{
    private readonly SailboatNexusContext _context;

    public UrlClassificationPatternRepository(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<UrlClassificationPattern?> GetByKeyAsync(string domain, string templateHash, CancellationToken cancellationToken = default)
    {
        return await _context.UrlClassificationPatterns
            .FirstOrDefaultAsync(p => p.Domain == domain && p.TemplateHash == templateHash, cancellationToken);
    }

    public async Task<List<UrlClassificationPattern>> GetAllActiveAsync(CancellationToken cancellationToken = default)
    {
        // "Active" = not blacklisted AND not expired. Blacklisted patterns
        // are still useful to return to the Python cache so it can
        // short-circuit them on read, so we include them separately below
        // — but filter out stale ones (Python will re-request on LLM tier
        // miss anyway).
        var now = DateTime.UtcNow;
        return await _context.UrlClassificationPatterns
            .AsNoTracking()
            .Where(p => p.StaleAfter == null || p.StaleAfter > now)
            .OrderBy(p => p.Domain)
            .ThenBy(p => p.TemplateHash)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<UrlClassificationPattern>> GetUpdatedSinceAsync(DateTime since, CancellationToken cancellationToken = default)
    {
        return await _context.UrlClassificationPatterns
            .AsNoTracking()
            .Where(p => p.UpdatedAt > since)
            .OrderBy(p => p.UpdatedAt)
            .ToListAsync(cancellationToken);
    }

    public void Add(UrlClassificationPattern pattern)
    {
        _context.UrlClassificationPatterns.Add(pattern);
    }

    public void Update(UrlClassificationPattern pattern)
    {
        pattern.UpdatedAt = DateTime.UtcNow;
        _context.UrlClassificationPatterns.Update(pattern);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }
}
