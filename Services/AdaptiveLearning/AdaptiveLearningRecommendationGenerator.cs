using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.Configuration;
using SailNexus.Models.Enums;
using SailNexus.Services.AdaptiveLearning.Providers;

namespace SailNexus.Services.AdaptiveLearning;

/// <summary>
/// Runs every <see cref="IRecommendationProvider"/> in parallel, dedupes
/// by stable id, filters out cards the admin has already dismissed /
/// accepted / created-rule, sorts by priority desc then confidence desc.
/// </summary>
public sealed class AdaptiveLearningRecommendationGenerator : IAdaptiveLearningRecommendationGenerator
{
    private static readonly Dictionary<string, int> PriorityRank = new(StringComparer.OrdinalIgnoreCase)
    {
        ["critical"] = 0,
        ["high"] = 1,
        ["medium"] = 2,
        ["low"] = 3,
    };

    private readonly SailboatNexusContext _db;
    private readonly IEnumerable<IRecommendationProvider> _providers;
    private readonly IAdaptiveLearningInsightDismissalRepository _dismissals;
    private readonly ILogger<AdaptiveLearningRecommendationGenerator> _logger;

    public AdaptiveLearningRecommendationGenerator(
        SailboatNexusContext db,
        IEnumerable<IRecommendationProvider> providers,
        IAdaptiveLearningInsightDismissalRepository dismissals,
        ILogger<AdaptiveLearningRecommendationGenerator> logger)
    {
        _db = db;
        _providers = providers;
        _dismissals = dismissals;
        _logger = logger;
    }

    public async Task<List<LearningRecommendationCardDto>> GenerateAsync(
        string aspNetUserId, CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var config = await LoadConfigAsync(cancellationToken);
        var ctx = new ProviderContext(_db, config, aspNetUserId ?? string.Empty, nowUtc);

        var dismissed = string.IsNullOrEmpty(aspNetUserId)
            ? new HashSet<string>(StringComparer.Ordinal)
            : await _dismissals.GetDismissedIdsAsync(
                aspNetUserId, LearningInsightKind.Recommendation, nowUtc, cancellationToken);

        // Run providers in parallel — each is independent SQL on the same
        // db context. Materialize each provider's enumerable into a list
        // sequentially since SailboatNexusContext is scoped (not thread-safe).
        var aggregated = new Dictionary<string, LearningRecommendationCardDto>(StringComparer.Ordinal);
        foreach (var provider in _providers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await foreach (var card in provider.GenerateAsync(ctx, cancellationToken))
                {
                    if (string.IsNullOrEmpty(card.Id))
                    {
                        _logger.LogWarning(
                            "Provider {Provider} emitted a card with empty id; skipping", provider.ProviderKey);
                        continue;
                    }
                    if (dismissed.Contains(card.Id)) continue;
                    aggregated[card.Id] = card;   // dedupe by id
                }
            }
            catch (Exception ex)
            {
                // A buggy provider must not take the whole board down. Log + skip.
                _logger.LogError(ex,
                    "Recommendation provider {Provider} failed; skipping", provider.ProviderKey);
            }
        }

        return aggregated.Values
            .OrderBy(c => PriorityRank.TryGetValue(c.Priority, out var rank) ? rank : 99)
            .ThenByDescending(c => c.Confidence)
            .ToList();
    }

    private async Task<AdaptiveLearningConfiguration> LoadConfigAsync(CancellationToken ct)
    {
        var row = await _db.AdaptiveLearningConfigurations
            .OrderByDescending(c => c.Id)
            .FirstOrDefaultAsync(ct);
        return row ?? new AdaptiveLearningConfiguration();
    }
}

public sealed class AdaptiveLearningInsightGenerator : IAdaptiveLearningInsightGenerator
{
    private readonly SailboatNexusContext _db;
    private readonly IEnumerable<IInsightProvider> _providers;
    private readonly IAdaptiveLearningInsightDismissalRepository _dismissals;
    private readonly ILogger<AdaptiveLearningInsightGenerator> _logger;

    public AdaptiveLearningInsightGenerator(
        SailboatNexusContext db,
        IEnumerable<IInsightProvider> providers,
        IAdaptiveLearningInsightDismissalRepository dismissals,
        ILogger<AdaptiveLearningInsightGenerator> logger)
    {
        _db = db;
        _providers = providers;
        _dismissals = dismissals;
        _logger = logger;
    }

    public async Task<List<LearningInsightCardDto>> GenerateAsync(
        string aspNetUserId, CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var config = await _db.AdaptiveLearningConfigurations
            .OrderByDescending(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken) ?? new AdaptiveLearningConfiguration();
        var ctx = new ProviderContext(_db, config, aspNetUserId ?? string.Empty, nowUtc);

        var dismissed = string.IsNullOrEmpty(aspNetUserId)
            ? new HashSet<string>(StringComparer.Ordinal)
            : await _dismissals.GetDismissedIdsAsync(
                aspNetUserId, LearningInsightKind.Insight, nowUtc, cancellationToken);

        var aggregated = new Dictionary<string, LearningInsightCardDto>(StringComparer.Ordinal);
        foreach (var provider in _providers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await foreach (var card in provider.GenerateAsync(ctx, cancellationToken))
                {
                    if (string.IsNullOrEmpty(card.Id))
                    {
                        _logger.LogWarning(
                            "Insight provider {Provider} emitted a card with empty id; skipping", provider.ProviderKey);
                        continue;
                    }
                    if (dismissed.Contains(card.Id)) continue;
                    aggregated[card.Id] = card;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Insight provider {Provider} failed; skipping", provider.ProviderKey);
            }
        }

        // Insights have no priority; sort by confidence desc, then category for stable grouping.
        return aggregated.Values
            .OrderBy(c => c.Category, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(c => c.Confidence)
            .ToList();
    }
}
