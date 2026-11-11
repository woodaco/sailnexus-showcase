using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Boats.Models;

/// <summary>
/// Create / update / soft-delete on the canonical boat-model catalog —
/// behavior-preserving lift from <c>BoatsManager.{Crud,DeleteAndCompare}.cs</c>
/// as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatModelCrudManager : IBoatModelCrudManager
{
    private readonly IBoatRepository _boatRepository;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatModelCrudManager> _logger;

    public BoatModelCrudManager(
        IBoatRepository boatRepository,
        SailboatNexusContext context,
        ILogger<BoatModelCrudManager> logger)
    {
        _boatRepository = boatRepository;
        _context = context;
        _logger = logger;
    }

    public async Task<BoatDto> CreateBoatAsync(CreateBoatRequest request, CancellationToken ct = default)
    {
        try
        {
            // Check if boat already exists
            var existingBoat = await _boatRepository.GetByMakeAndModelAsync(request.Make, request.Model);
            if (existingBoat != null)
            {
                throw new ArgumentException($"Boat '{request.Make} {request.Model}' already exists.");
            }

            var boat = new Boat
            {
                Make = request.Make,
                Model = request.Model,
                YearIntroduced = request.YearIntroduced,
                YearDiscontinued = request.YearDiscontinued,
                LengthOverall = request.LengthOverall,
                LengthWaterline = request.LengthWaterline,
                Beam = request.Beam,
                Draft = request.Draft,
                Displacement = request.Displacement,
                Ballast = request.Ballast,
                BallastType = request.BallastType,
                SailArea = request.SailArea,
                HullTypeDetailed = request.HullTypeDetailed,
                RiggingTypeDetailed = request.RiggingTypeDetailed,
                Designer = request.Designer,
                Builder = request.Builder,
                Category = request.Category,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            var createdBoat = await _boatRepository.AddAsync(boat);
            await _boatRepository.SaveChangesAsync(ct);

            _logger.LogInformation("Created boat: {Make} {Model} (ID: {BoatId})",
                createdBoat.Make, createdBoat.Model, createdBoat.Id);

            return await BoatModelMappingHelpers.MapToDtoAsync(createdBoat, _context, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating boat: {@Request}", request);
            throw;
        }
    }

    public async Task<BoatDto> UpdateBoatAsync(int id, UpdateBoatRequest request, CancellationToken ct = default)
    {
        try
        {
            var boat = await _boatRepository.GetByIdAsync(id);
            if (boat == null)
            {
                throw new ArgumentException($"Boat with ID {id} not found.");
            }

            // Update properties if provided
            if (!string.IsNullOrWhiteSpace(request.Make))
                boat.Make = request.Make;
            if (!string.IsNullOrWhiteSpace(request.Model))
                boat.Model = request.Model;
            if (request.YearIntroduced.HasValue)
                boat.YearIntroduced = request.YearIntroduced;
            if (request.YearDiscontinued.HasValue)
                boat.YearDiscontinued = request.YearDiscontinued;
            if (request.LengthOverall.HasValue)
                boat.LengthOverall = request.LengthOverall;
            if (request.LengthWaterline.HasValue)
                boat.LengthWaterline = request.LengthWaterline;
            if (request.Beam.HasValue)
                boat.Beam = request.Beam;
            if (request.Draft.HasValue)
                boat.Draft = request.Draft;
            if (request.DraftMinimum.HasValue)
                boat.DraftMinimum = request.DraftMinimum;
            if (request.DraftMaximum.HasValue)
                boat.DraftMaximum = request.DraftMaximum;
            if (request.Displacement.HasValue)
                boat.Displacement = request.Displacement;
            if (request.Ballast.HasValue)
                boat.Ballast = request.Ballast;
            if (!string.IsNullOrWhiteSpace(request.BallastType))
                boat.BallastType = request.BallastType;
            if (request.SailArea.HasValue)
                boat.SailArea = request.SailArea;
            if (request.SailAreaReported.HasValue)
                boat.SailAreaReported = request.SailAreaReported;
            if (request.MastHeight.HasValue)
                boat.MastHeight = request.MastHeight;
            if (!string.IsNullOrWhiteSpace(request.HullTypeDetailed))
                boat.HullTypeDetailed = request.HullTypeDetailed;
            if (!string.IsNullOrWhiteSpace(request.RiggingTypeDetailed))
                boat.RiggingTypeDetailed = request.RiggingTypeDetailed;
            if (!string.IsNullOrWhiteSpace(request.ConstructionMethod))
                boat.ConstructionMethod = request.ConstructionMethod;
            if (!string.IsNullOrWhiteSpace(request.KeelType))
                boat.KeelType = request.KeelType;
            if (!string.IsNullOrWhiteSpace(request.Designer))
                boat.Designer = request.Designer;
            if (!string.IsNullOrWhiteSpace(request.DesignerFull))
                boat.DesignerFull = request.DesignerFull;
            if (!string.IsNullOrWhiteSpace(request.Builder))
                boat.Builder = request.Builder;
            if (!string.IsNullOrWhiteSpace(request.BuilderHistory))
                boat.BuilderHistory = request.BuilderHistory;
            if (request.ComfortRatio.HasValue)
                boat.ComfortRatio = request.ComfortRatio;
            if (request.CapsizeScreeningFormula.HasValue)
                boat.CapsizeScreeningFormula = request.CapsizeScreeningFormula;
            if (request.DisplacementLengthRatio.HasValue)
                boat.DisplacementLengthRatio = request.DisplacementLengthRatio;
            if (request.SailAreaDisplacementRatio.HasValue)
                boat.SailAreaDisplacementRatio = request.SailAreaDisplacementRatio;
            if (request.HullSpeed.HasValue)
                boat.HullSpeed = request.HullSpeed;
            if (request.Cabins.HasValue)
                boat.Cabins = request.Cabins;
            if (request.Berths.HasValue)
                boat.Berths = request.Berths;
            if (request.Heads.HasValue)
                boat.Heads = request.Heads;
            if (request.Showers.HasValue)
                boat.Showers = request.Showers;
            if (!string.IsNullOrWhiteSpace(request.GalleyType))
                boat.GalleyType = request.GalleyType;
            if (!string.IsNullOrWhiteSpace(request.Engine))
                boat.Engine = request.Engine;
            if (request.EngineHP.HasValue)
                boat.EngineHP = request.EngineHP;
            if (request.FuelCapacity.HasValue)
                boat.FuelCapacity = request.FuelCapacity;
            if (request.WaterCapacity.HasValue)
                boat.WaterCapacity = request.WaterCapacity;
            if (request.HoldingCapacity.HasValue)
                boat.HoldingCapacity = request.HoldingCapacity;
            if (!string.IsNullOrWhiteSpace(request.HistoricalNotes))
                boat.HistoricalNotes = request.HistoricalNotes;
            if (request.UnitsBuilt.HasValue)
                boat.UnitsBuilt = request.UnitsBuilt;
            if (!string.IsNullOrWhiteSpace(request.Category))
                boat.Category = request.Category;
            if (request.IsActive.HasValue)
                boat.IsActive = request.IsActive.Value;

            boat.LastUpdatedDate = DateTime.UtcNow;

            await _boatRepository.UpdateAsync(boat);
            await _boatRepository.SaveChangesAsync(ct);

            _logger.LogInformation("Updated boat: {Make} {Model} (ID: {BoatId})",
                boat.Make, boat.Model, boat.Id);

            return await BoatModelMappingHelpers.MapToDtoAsync(boat, _context, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating boat {BoatId}: {@Request}", id, request);
            throw;
        }
    }

    public async Task DeleteBoatAsync(int id, CancellationToken ct = default)
    {
        try
        {
            var boat = await _boatRepository.GetByIdAsync(id);
            if (boat == null)
            {
                throw new ArgumentException($"Boat with ID {id} not found.");
            }

            // Soft delete by setting IsActive = false
            boat.IsActive = false;
            boat.LastUpdatedDate = DateTime.UtcNow;

            await _boatRepository.UpdateAsync(boat);
            await _boatRepository.SaveChangesAsync(ct);

            _logger.LogInformation("Deleted (deactivated) boat: {Make} {Model} (ID: {BoatId})",
                boat.Make, boat.Model, boat.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting boat {BoatId}", id);
            throw;
        }
    }
}
