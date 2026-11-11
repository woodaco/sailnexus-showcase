using SailNexus.Constants;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.UrlClassification;

/// <summary>
/// Production implementation of <see cref="IUrlPatternLearningService"/>.
///
/// Math:
///   - EMA update:  score_ema = α·observed + (1-α)·prev_ema
///     with α = <see cref="UrlClassificationDefaults.ScoreEmaAlpha"/> (0.2)
///     for smooth convergence that still reacts to sustained signal.
///
///   - Confidence: Wilson score lower bound at z = 1.96 (95% one-sided):
///       center = (p + z²/(2n)) / (1 + z²/n)
///       margin = z · sqrt((p(1-p)/n + z²/(4n²))) / (1 + z²/n)
///       confidence = max(0, center − margin)
///     Grows with sample size — a template with 2 positives out of 2 has
///     lower confidence than one with 20/20, even though the raw rate is
///     the same. This is exactly what we want.
///
///   - Auto-promote: when SupportCount ≥ <see cref="UrlClassificationDefaults.AutoPromoteMinSupport"/>
///     (10) AND positive_rate ≥ <see cref="UrlClassificationDefaults.AutoPromotePositiveRate"/>
///     (0.9), the template's category is locked to "detail" and its confidence
///     is boosted by <see cref="UrlClassificationDefaults.AutoPromoteConfidenceBoost"/>
///     (0.05, capped at 1.0).
///
///   - Auto-blacklist: when SupportCount ≥ <see cref="UrlClassificationDefaults.AutoBlacklistMinSupport"/>
///     (5) AND negative_rate ≥ <see cref="UrlClassificationDefaults.AutoBlacklistNegativeRate"/>
///     (0.8), <c>IsBlacklisted</c> is set.
///
/// User override: if <c>IsUserOverride</c> is true, the counters and EMA
/// still update so the admin can see the observed data, but category /
/// blacklist flags are NOT touched — the human's judgment sticks.
/// </summary>
public class UrlPatternLearningService : IUrlPatternLearningService
{
    // Wilson z-score for 95% one-sided confidence. This is the standard
    // value used by "n votes, k positive" ranking systems (reddit etc.).
    private const double WilsonZ = 1.96;

    private readonly IUrlClassificationPatternRepository _repository;
    private readonly ILogger<UrlPatternLearningService> _logger;

    public UrlPatternLearningService(
        IUrlClassificationPatternRepository repository,
        ILogger<UrlPatternLearningService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public Task<UrlClassificationPattern> RecordPositiveOutcomeAsync(
        string url,
        string source,
        string? category = null)
    {
        return RecordOutcomeAsync(
            url,
            category ?? UrlClassificationDefaults.Category.Detail,
            score: 1.0,
            success: true,
            source: source);
    }

    public Task<UrlClassificationPattern> RecordNegativeOutcomeAsync(
        string url,
        string source,
        string? category = null)
    {
        return RecordOutcomeAsync(
            url,
            category ?? UrlClassificationDefaults.Category.Excluded,
            score: 0.0,
            success: false,
            source: source);
    }

    public async Task<UrlClassificationPattern> RecordOutcomeAsync(
        string url,
        string category,
        double score,
        bool success,
        string source,
        string? precomputedTemplateHash = null,
        string? precomputedDomain = null,
        string? precomputedTemplate = null)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new ArgumentException("url is required", nameof(url));
        }

        // Resolve the (domain, templateHash, template) triple. We trust
        // precomputed values when provided (Python scraper path); otherwise
        // we normalize on the server side (extraction-review path).
        string domain;
        string templateHash;
        string templateString;

        if (!string.IsNullOrEmpty(precomputedTemplateHash)
            && !string.IsNullOrEmpty(precomputedDomain))
        {
            domain = precomputedDomain;
            templateHash = precomputedTemplateHash;
            templateString = precomputedTemplate ?? string.Empty;
        }
        else
        {
            var normalized = UrlTemplateNormalizer.Normalize(url);
            if (string.IsNullOrEmpty(normalized.TemplateHash))
            {
                _logger.LogWarning(
                    "UrlPatternLearningService: URL {Url} could not be normalized; skipping outcome record",
                    url);
                // with null. This entity is NOT saved to the DB.
                return new UrlClassificationPattern();
            }
            // Derive domain from the template (first segment before the '|').
            var pipeIdx = normalized.Template.IndexOf('|');
            domain = pipeIdx > 0 ? normalized.Template[..pipeIdx] : string.Empty;
            templateHash = normalized.TemplateHash;
            templateString = normalized.Template;
        }

        if (string.IsNullOrEmpty(domain) || string.IsNullOrEmpty(templateHash))
        {
            _logger.LogWarning(
                "UrlPatternLearningService: missing domain/templateHash for URL {Url}; skipping",
                url);
            return new UrlClassificationPattern();
        }

        var canonicalCategory = NormalizeCategory(category);
        var clampedScore = Math.Clamp(score, 0.0, 1.0);
        var now = DateTime.UtcNow;

        var pattern = await _repository.GetByKeyAsync(domain, templateHash);
        var isNew = pattern is null;

        if (isNew)
        {
            pattern = new UrlClassificationPattern
            {
                Domain = domain,
                TemplateHash = templateHash,
                Template = string.IsNullOrEmpty(templateString) ? templateHash : templateString,
                Category = canonicalCategory,
                ScoreEma = clampedScore,
                CreatedAt = now,
            };
            _repository.Add(pattern);
        }
        else
        {
            // EMA update — α·observed + (1-α)·prior.
            pattern!.ScoreEma =
                UrlClassificationDefaults.ScoreEmaAlpha * clampedScore
                + (1 - UrlClassificationDefaults.ScoreEmaAlpha) * pattern.ScoreEma;
        }

        pattern.SupportCount += 1;
        if (success)
        {
            pattern.PositiveOutcomes += 1;
        }
        else
        {
            pattern.NegativeOutcomes += 1;
        }

        pattern.LastObservedAt = now;
        pattern.UpdatedAt = now;
        pattern.StaleAfter = now.AddDays(UrlClassificationDefaults.StalenessDaysDefault);

        // Recompute Wilson lower-bound confidence from the updated counts.
        pattern.Confidence = WilsonLowerBound(pattern.PositiveOutcomes, pattern.SupportCount);

        // Auto-promote / auto-blacklist only applies to rows the human has
        // NOT explicitly locked.
        if (!pattern.IsUserOverride)
        {
            ApplyAutoPromotion(pattern);
            ApplyAutoBlacklist(pattern);

            // whose observed category has changed materially. For existing
            // rows we leave the category alone unless auto-promote took
            // effect above — otherwise a single noisy observation would
            // thrash the classification.
            if (isNew)
            {
                pattern.Category = canonicalCategory;
            }
        }

        if (isNew)
        {
            // No need for an Update() call on a freshly-added entity.
        }
        else
        {
            _repository.Update(pattern);
        }

        await _repository.SaveChangesAsync();

        _logger.LogInformation(
            "UrlPatternLearning: {Source} {Outcome} on template {Domain}|{Hash} "
            + "(support={Support}, pos={Pos}, neg={Neg}, ema={Ema:F3}, "
            + "conf={Conf:F3}, category={Category}, blacklist={Blacklist})",
            source,
            success ? "POSITIVE" : "NEGATIVE",
            pattern.Domain,
            pattern.TemplateHash,
            pattern.SupportCount,
            pattern.PositiveOutcomes,
            pattern.NegativeOutcomes,
            pattern.ScoreEma,
            pattern.Confidence,
            pattern.Category,
            pattern.IsBlacklisted);

        return pattern;
    }

    // ── Internals ───────────────────────────────────────────────────────

    /// <summary>
    /// Wilson score interval lower bound for a Bernoulli proportion.
    /// Returns the lower end of a 95% one-sided confidence interval so
    /// small sample sizes are penalized (e.g. 2/2 is NOT the same as 20/20).
    /// </summary>
    internal static double WilsonLowerBound(int positive, int total)
    {
        if (total <= 0)
        {
            return 0.0;
        }
        if (positive < 0)
        {
            positive = 0;
        }
        if (positive > total)
        {
            positive = total;
        }

        double n = total;
        double p = positive / n;
        double z = WilsonZ;
        double z2 = z * z;

        double denominator = 1 + (z2 / n);
        double centre = (p + (z2 / (2 * n))) / denominator;
        double margin = z * Math.Sqrt(((p * (1 - p)) / n) + (z2 / (4 * n * n))) / denominator;

        return Math.Max(0.0, centre - margin);
    }

    private static void ApplyAutoPromotion(UrlClassificationPattern pattern)
    {
        if (pattern.SupportCount < UrlClassificationDefaults.AutoPromoteMinSupport)
        {
            return;
        }

        double positiveRate = (double)pattern.PositiveOutcomes / pattern.SupportCount;
        if (positiveRate < UrlClassificationDefaults.AutoPromotePositiveRate)
        {
            return;
        }

        pattern.Category = UrlClassificationDefaults.Category.Detail;
        pattern.Confidence = Math.Min(
            1.0,
            pattern.Confidence + UrlClassificationDefaults.AutoPromoteConfidenceBoost);
    }

    private static void ApplyAutoBlacklist(UrlClassificationPattern pattern)
    {
        if (pattern.SupportCount < UrlClassificationDefaults.AutoBlacklistMinSupport)
        {
            return;
        }

        double negativeRate = (double)pattern.NegativeOutcomes / pattern.SupportCount;
        if (negativeRate < UrlClassificationDefaults.AutoBlacklistNegativeRate)
        {
            return;
        }

        pattern.IsBlacklisted = true;
        pattern.Category = UrlClassificationDefaults.Category.Excluded;
    }

    private static string NormalizeCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return UrlClassificationDefaults.Category.Unknown;
        }
        var lower = category.Trim().ToLowerInvariant();
        return lower switch
        {
            UrlClassificationDefaults.Category.Detail => UrlClassificationDefaults.Category.Detail,
            UrlClassificationDefaults.Category.Listing => UrlClassificationDefaults.Category.Listing,
            UrlClassificationDefaults.Category.Pagination => UrlClassificationDefaults.Category.Pagination,
            UrlClassificationDefaults.Category.Navigation => UrlClassificationDefaults.Category.Navigation,
            UrlClassificationDefaults.Category.Excluded => UrlClassificationDefaults.Category.Excluded,
            _ => UrlClassificationDefaults.Category.Unknown,
        };
    }
}
