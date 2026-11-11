using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Side-by-side listing comparison (2-5 listings) with Best/Worst/Average
/// metrics. Extracted from the IBoatListingsManager god-interface as part
/// of T-0688 (Wave G).
/// </summary>
public interface IBoatListingComparisonManager
{
    Task<BoatListingComparisonResult> CompareBoatsAsync(BoatListingComparisonRequest request, CancellationToken ct = default);
}
