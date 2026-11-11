using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.AdaptiveLearning.Outcomes;

/// <summary>System-wide (or per-scraper) average PerformanceScore over active rules.</summary>
public sealed class AvgPerformanceMetricSampler : IMetricSampler
{
    public string MetricKey => "avg_performance";
    public bool HigherIsBetter => true;

    public async Task<decimal> SampleAsync(
        SailboatNexusContext db, int? scraperId, string? domain, CancellationToken ct)
    {
        var q = db.AdaptiveLearningRules.AsNoTracking().Where(r => r.IsActive);
        if (scraperId.HasValue) q = q.Where(r => r.ScraperId == scraperId.Value);
        if (!string.IsNullOrEmpty(domain)) q = q.Where(r => r.Domain == domain);

        var any = await q.AnyAsync(ct);
        if (!any) return 0m;
        return await q.AverageAsync(r => r.PerformanceScore, ct);
    }
}
