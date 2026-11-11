using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Side-by-side comparison of 2-10 boat models — extracted from the
/// IBoatsManager god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatModelComparisonManager
{
    Task<BoatComparisonResult> CompareBoatsAsync(BoatComparisonRequest request, CancellationToken ct = default);
}
