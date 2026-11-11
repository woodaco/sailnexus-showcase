using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.AdaptiveLearning.Outcomes;

/// <summary>
/// Count of unlearned ExtractionFeedback patterns in the last 30 days.
/// Lower is better — fewer unprocessed rejections means the feedback
/// pipeline is digesting moderator input.
/// </summary>
public sealed class UnlearnedPatternCountMetricSampler : IMetricSampler
{
    public string MetricKey => "unlearned_pattern_count";
    public bool HigherIsBetter => false;

    public async Task<decimal> SampleAsync(
        SailboatNexusContext db, int? scraperId, string? domain, CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddDays(-30);
        var q = db.Set<ExtractionFeedback>()
            .AsNoTracking()
            .Where(f => f.RejectedAt >= since && !f.LearningProcessed);
        if (!string.IsNullOrEmpty(domain)) q = q.Where(f => f.Domain == domain);
        return await q.CountAsync(ct);
    }
}
