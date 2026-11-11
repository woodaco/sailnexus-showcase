using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for extraction rule data access following IDesign methodology.
/// </summary>
public class ExtractionRuleRepository : IExtractionRuleRepository
{
    private readonly SailboatNexusContext _context;

    public ExtractionRuleRepository(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<ExtractionRule?> FindMatchingRuleAsync(string domain, string fieldName, string ruleType, string? selector, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionRules
            .FirstOrDefaultAsync(r =>
                r.Domain == domain &&
                r.FieldName == fieldName &&
                r.RuleType == ruleType &&
                r.Selector == selector, cancellationToken);
    }

    public async Task<List<ExtractionRule>> GetActiveRulesForDomainAsync(string domain, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionRules
            .Where(r => r.Domain == domain && r.IsActive && (r.ExpiresAt == null || r.ExpiresAt > DateTime.UtcNow))
            .OrderByDescending(r => r.Priority)
            .ThenByDescending(r => r.Confidence)
            .ToListAsync(cancellationToken);
    }

    public void Add(ExtractionRule rule)
    {
        _context.ExtractionRules.Add(rule);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }
}
