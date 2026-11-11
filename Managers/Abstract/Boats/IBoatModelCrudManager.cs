using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Create / update / soft-delete on the canonical boat-model catalog —
/// extracted from the IBoatsManager god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatModelCrudManager
{
    Task<BoatDto> CreateBoatAsync(CreateBoatRequest request, CancellationToken ct = default);

    Task<BoatDto> UpdateBoatAsync(int id, UpdateBoatRequest request, CancellationToken ct = default);

    Task DeleteBoatAsync(int id, CancellationToken ct = default);
}
