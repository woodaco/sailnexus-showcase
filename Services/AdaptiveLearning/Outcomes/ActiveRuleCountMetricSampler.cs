using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.AdaptiveLearning.Outcomes;

/// <summary>
/// Active rule count, scoped if a scraper is specified. Direction depends
/// on context — for an OverCapacity recommendation the operator wants this
/// to go DOWN (after pruning); for an AutoOpt-Disabled recommendation the
/// operator wants it to stabilize/decline as the optimizer prunes weak
/// rules. We declare HigherIsBetter=false here; providers that target
/// "more rules is good" can introduce their own sampler later.
/// </summary>
public sealed class ActiveRuleCountMetricSampler : IMetricSampler
{
    public string MetricKey => "active_rule_count";
    public bool HigherIsBetter => false;

    public async Task<decimal> SampleAsync(
        SailboatNexusContext db, int? scraperId, string? domain, CancellationToken ct)
    {
        var q = db.AdaptiveLearningRules.AsNoTracking().Where(r => r.IsActive);
        if (scraperId.HasValue) q = q.Where(r => r.ScraperId == scraperId.Value);
        if (!string.IsNullOrEmpty(domain)) q = q.Where(r => r.Domain == domain);
        return await q.CountAsync(ct);
    }
}
