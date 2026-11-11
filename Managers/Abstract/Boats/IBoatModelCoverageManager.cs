using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Aggregate spec-field coverage stats across the boat-model catalog —
/// extracted from the IBoatsManager god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatModelCoverageManager
{
    Task<BoatDataCoverageStats> GetBoatDataCoverageAsync(CancellationToken ct = default);
}
