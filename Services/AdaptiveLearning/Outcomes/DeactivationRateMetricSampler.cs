using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.AdaptiveLearning.Outcomes;

/// <summary>Rule deactivations in the last 7 days (system-wide or per-scraper). Lower is better.</summary>
public sealed class DeactivationRateMetricSampler : IMetricSampler
{
    public string MetricKey => "deactivation_rate";
    public bool HigherIsBetter => false;

    public async Task<decimal> SampleAsync(
        SailboatNexusContext db, int? scraperId, string? domain, CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddDays(-7);
        var q = db.AdaptiveLearningRules
            .AsNoTracking()
            .Where(r => r.DeactivatedAt != null && r.DeactivatedAt > since);
        if (scraperId.HasValue) q = q.Where(r => r.ScraperId == scraperId.Value);
        if (!string.IsNullOrEmpty(domain)) q = q.Where(r => r.Domain == domain);
        return await q.CountAsync(ct);
    }
}
