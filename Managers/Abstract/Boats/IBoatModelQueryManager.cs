using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Read-side queries against the canonical boat-model catalog
/// (Catalina 34, Beneteau Oceanis 41, etc.) — extracted from the
/// IBoatsManager god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatModelQueryManager
{
    Task<PagedResult<BoatDto>> GetBoatsAsync(BoatSearchRequest searchRequest, CancellationToken ct = default);

    Task<BoatDto?> GetBoatByIdAsync(int id, CancellationToken ct = default);

    Task<BoatDto?> GetBoatByMakeModelAsync(string make, string model, CancellationToken ct = default);

    Task<List<BoatDto>> GetBoatsByMakeAsync(string make, CancellationToken ct = default);

    Task<FilterOptionsDto> GetFilterOptionsAsync(CancellationToken ct = default);
}
