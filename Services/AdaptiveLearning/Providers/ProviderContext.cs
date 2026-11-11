using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.AdaptiveLearning.Providers;

/// <summary>
/// Carries everything an <see cref="IRecommendationProvider"/> or
/// <see cref="IInsightProvider"/> needs to read its signal. Providers
/// stay stateless — the context is passed in, never injected via DI on
/// the provider itself (so adding a provider doesn't require touching DI).
/// </summary>
/// <param name="Db">EF context for ad-hoc SQL the provider needs beyond
/// the existing repository helpers.</param>
/// <param name="Config">Latest <see cref="AdaptiveLearningConfiguration"/>
/// row. Providers should read thresholds from here (never hardcode).</param>
/// <param name="AspNetUserId">The admin requesting the board. Per-admin
/// dismissals filter against this — generators read it; providers
/// generally don't need it.</param>
/// <param name="NowUtc">Single clock value for the whole generation pass
/// so multiple providers comparing "X days ago" stay consistent.</param>
public sealed record ProviderContext(
    SailboatNexusContext Db,
    AdaptiveLearningConfiguration Config,
    string AspNetUserId,
    DateTime NowUtc);
