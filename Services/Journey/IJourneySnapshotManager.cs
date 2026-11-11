using SailNexus.DTOs.Journey;

namespace SailNexus.Services.Journey;

/// <summary>
/// Creates and retrieves public, anonymized, point-in-time captures of a
/// user's voyage. Backs the /api/journey/share and /api/journey/public/{token}
/// endpoints and the public snapshot page at /voyage/public/{token}.
/// </summary>
public interface IJourneySnapshotManager
{
    Task<VoyageShareResponse> CreateAsync(
        string aspNetUserId,
        string? displayName,
        CancellationToken ct = default);

    Task<VoyageSnapshotPayload?> GetByTokenAsync(
        string token,
        CancellationToken ct = default);

    Task<bool> RevokeAsync(
        string aspNetUserId,
        string token,
        CancellationToken ct = default);
}
