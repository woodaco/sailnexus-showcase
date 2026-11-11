using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.AdaptiveLearning.Providers;

/// <summary>
/// One source of recommendation cards. Implementations are small,
/// stateless, and DI-auto-registered via reflection in
/// <c>Extensions/ServiceCollectionExtensions.cs</c>.
///
/// Contract:
/// <list type="bullet">
///   <item>Same signal MUST produce same <see cref="LearningRecommendationCardDto.Id"/>
///         on every call (so accept/dismiss round-trip).</item>
///   <item>If the signal is absent, return an empty sequence — don't
///         emit "all clear" filler cards.</item>
///   <item>Read thresholds from <see cref="ProviderContext.Config"/>;
///         never hardcode.</item>
/// </list>
/// </summary>
public interface IRecommendationProvider
{
    /// <summary>
    /// Short stable key for telemetry / disambiguation when two providers
    /// happen to emit ids with the same prefix. Convention:
    /// <c>"underperforming-rule"</c>, <c>"overcap"</c>, etc.
    /// </summary>
    string ProviderKey { get; }

    IAsyncEnumerable<LearningRecommendationCardDto> GenerateAsync(
        ProviderContext ctx, CancellationToken cancellationToken);
}
