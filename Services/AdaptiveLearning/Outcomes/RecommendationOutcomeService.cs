using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.AdaptiveLearning.Outcomes;

public sealed class RecommendationOutcomeService : IRecommendationOutcomeService
{
    private readonly SailboatNexusContext _db;
    private readonly Dictionary<string, IMetricSampler> _samplersByKey;
    private readonly ILogger<RecommendationOutcomeService> _logger;

    public RecommendationOutcomeService(
        SailboatNexusContext db,
        IEnumerable<IMetricSampler> samplers,
        ILogger<RecommendationOutcomeService> logger)
    {
        _db = db;
        _samplersByKey = samplers.ToDictionary(s => s.MetricKey, StringComparer.OrdinalIgnoreCase);
        _logger = logger;
    }

    public async Task<AdaptiveLearningRecommendationOutcome?> RecordBaselineAsync(
        string insightId,
        LearningInsightKind kind,
        LearningInsightAction action,
        string? metricKey,
        string? aspNetUserId,
        int? scraperId,
        string? domain,
        int? relatedRuleId,
        int measurementWindowDays = 7,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(metricKey)) return null;
        if (!_samplersByKey.TryGetValue(metricKey, out var sampler))
        {
            _logger.LogDebug(
                "No IMetricSampler registered for key {MetricKey}; skipping baseline for {InsightId}",
                metricKey, insightId);
            return null;
        }

        // Idempotency: avoid writing two baselines for the same accepted
        // insight (admin might re-click). UNIQUE-ish via (InsightId, Action, AspNetUserId).
        var existing = await _db.AdaptiveLearningRecommendationOutcomes
            .FirstOrDefaultAsync(o => o.InsightId == insightId
                                   && o.Action == action
                                   && o.AspNetUserId == aspNetUserId,
                cancellationToken);
        if (existing is not null) return existing;

        var before = await sampler.SampleAsync(_db, scraperId, domain, cancellationToken);
        var row = new AdaptiveLearningRecommendationOutcome
        {
            InsightId = insightId,
            Kind = kind,
            Action = action,
            AcceptedAt = DateTime.UtcNow,
            AspNetUserId = aspNetUserId,
            MetricKey = metricKey,
            ScraperId = scraperId,
            Domain = domain,
            RelatedRuleId = relatedRuleId,
            BeforeMetricValue = before,
            MeasurementWindowDays = measurementWindowDays,
        };
        _db.AdaptiveLearningRecommendationOutcomes.Add(row);
        await _db.SaveChangesAsync(cancellationToken);
        return row;
    }

    public async Task<int> MeasurePendingAsync(
        DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var pending = await _db.AdaptiveLearningRecommendationOutcomes
            .Where(o => o.AfterMetricValue == null)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0) return 0;

        var measured = 0;
        foreach (var row in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var windowClose = row.AcceptedAt.AddDays(row.MeasurementWindowDays);
            if (nowUtc < windowClose) continue;
            if (!_samplersByKey.TryGetValue(row.MetricKey, out var sampler))
            {
                _logger.LogWarning(
                    "Pending outcome {Id} references unknown MetricKey {MetricKey}; skipping",
                    row.Id, row.MetricKey);
                continue;
            }

            var after = await sampler.SampleAsync(_db, row.ScraperId, row.Domain, cancellationToken);
            row.AfterMetricValue = after;
            row.MeasuredAt = nowUtc;
            row.ImprovementPct = ComputeImprovementPct(row.BeforeMetricValue, after, sampler.HigherIsBetter);
            measured++;
        }
        if (measured > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "AdaptiveLearning outcomes: measured {Count} pending rows", measured);
        }
        return measured;
    }

    private static decimal ComputeImprovementPct(decimal before, decimal after, bool higherIsBetter)
    {
        // Avoid divide-by-zero. When the baseline is zero, treat any
        // positive movement as 100% improvement and any negative as -100%
        // (in the operator's preferred direction).
        if (before == 0m)
        {
            if (after == 0m) return 0m;
            var sign = higherIsBetter ? Math.Sign((double)after) : -Math.Sign((double)after);
            return sign * 1.0m;
        }
        var raw = (after - before) / Math.Abs(before);
        return higherIsBetter ? raw : -raw;
    }
}
