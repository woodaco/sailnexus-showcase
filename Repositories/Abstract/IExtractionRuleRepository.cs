using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for extraction rule data access following IDesign methodology.
/// Services should use this repository for data access rather than DbContext directly.
/// </summary>
public interface IExtractionRuleRepository
{
    /// <summary>
    /// Find an existing rule matching the given domain, field, type, and selector
    /// </summary>
    Task<ExtractionRule?> FindMatchingRuleAsync(string domain, string fieldName, string ruleType, string? selector, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get active, non-expired rules for a domain ordered by priority then confidence
    /// </summary>
    Task<List<ExtractionRule>> GetActiveRulesForDomainAsync(string domain, CancellationToken cancellationToken = default);

    /// <summary>
    /// Add a rule entity to the change tracker (does not save)
    /// </summary>
    void Add(ExtractionRule rule);

    /// <summary>
    /// Save all pending changes
    /// </summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
