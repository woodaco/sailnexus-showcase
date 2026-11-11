namespace SailNexus.Services.Semantic;

/// <summary>
/// Tiny bootstrap-time counts used by the manager-layer readiness gate
/// — "do we have any listings indexed?" / "any clusters yet?". Carved
/// off the god-interface so the readiness path doesn't pull in the
/// full CRUD surface.
/// </summary>
public interface ISemanticIntelligenceReadinessService
{
    Task<int> GetBoatListingCountAsync();
    Task<int> GetClusterCountAsync();
}

/// <summary>
/// Real-state response for the SignalR <c>RequestSemanticStatus</c> RPC.
/// Mirrors the legacy anonymous payload shape so the SPA contract stays
/// stable, but every field reflects observed DB state, not constants.
/// </summary>
public sealed record SemanticIntelligenceStatusDto(
    string Status,
    bool ServicesHealthy,
    int IndexedListingCount,
    int ClusterCount,
    DateTime LastUpdated);
