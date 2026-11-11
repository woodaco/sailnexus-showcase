using SailNexus.DTOs.Boats;
using SailNexus.Extensions;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Search;

public class BoatSearchFilterService : IBoatSearchFilterService
{
    // Heuristic thresholds for the "blue water capable" flag — comfort ratio of
    // at least 25 and a capsize screening formula of at most 2.0 are widely cited
    // as the offshore-cruising rules of thumb (Brewer, Hinz).
    private const decimal BlueWaterMinComfortRatio = 25m;
    private const decimal BlueWaterMaxCapsizeScreening = 2.0m;

    public IQueryable<Boat> ApplyAllFilters(IQueryable<Boat> query, BoatSearchRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchTerm = request.Search.ToLower();
            query = query.Where(b =>
                b.Make.ToLower().Contains(searchTerm) ||
                b.Model.ToLower().Contains(searchTerm) ||
                (b.Designer != null && b.Designer.ToLower().Contains(searchTerm)) ||
                (b.DesignerFull != null && b.DesignerFull.ToLower().Contains(searchTerm)) ||
                (b.Builder != null && b.Builder.ToLower().Contains(searchTerm)) ||
                (b.Notes != null && b.Notes.ToLower().Contains(searchTerm)));
        }

        // Model is the only remaining singular text filter (no plural counterpart).
        if (!string.IsNullOrWhiteSpace(request.Model))
        {
            var v = request.Model.ToLower();
            query = query.Where(b => b.Model.ToLower().Contains(v));
        }

        // Multi-value contains via the shared helper
        query = query.WhereAnyContainsCi(request.Makes?.ToList(), b => b.Make);
        query = query.WhereAnyContainsCi(request.Designers?.ToList(), b => b.Designer, b => b.DesignerFull);
        query = query.WhereAnyContainsCi(request.Builders?.ToList(), b => b.Builder);
        query = query.WhereAnyContainsCi(request.HullTypes?.ToList(), b => b.HullTypeDetailed, b => b.HullType);
        query = query.WhereAnyContainsCi(request.HullMaterials?.ToList(), b => b.HullMaterial);
        query = query.WhereAnyContainsCi(request.RigTypes?.ToList(), b => b.RiggingTypeDetailed, b => b.RigType);
        query = query.WhereAnyContainsCi(request.KeelTypes?.ToList(), b => b.KeelType, b => b.KeelOptions);
        query = query.WhereAnyContainsCi(request.Categories?.ToList(), b => b.Category);
        query = query.WhereAnyContainsCi(request.BuildQualities?.ToList(), b => b.BuildQuality);
        query = query.WhereAnyContainsCi(request.CECategories?.ToList(), b => b.CECategory);
        query = query.WhereAnyContainsCi(request.FuelTypes?.ToList(), b => b.EngineFuelType);

        // Ranges via the shared helper
        query = query.WhereInRange(b => b.LengthOverall, request.MinLength, request.MaxLength);
        query = query.WhereInRange(b => b.Displacement, request.MinDisplacement, request.MaxDisplacement);
        query = query.WhereInRange(b => b.Beam, request.MinBeam, request.MaxBeam);
        query = query.WhereInRange(b => b.Draft, request.MinDraft, request.MaxDraft);
        query = query.WhereInRange(b => b.Ballast, request.MinBallast, request.MaxBallast);
        query = query.WhereInRange(b => b.ComfortRatio, request.MinComfortRatio, request.MaxComfortRatio);
        query = query.WhereInRange(b => b.CapsizeScreeningFormula, request.MinCapsizeScreening, request.MaxCapsizeScreening);
        query = query.WhereInRange(b => b.PHRFRating, request.MinPHRFRating, request.MaxPHRFRating);
        query = query.WhereInRange(b => b.HullSpeed, request.MinHullSpeed, request.MaxHullSpeed);
        query = query.WhereInRange(b => b.SailAreaTotal, request.MinSailAreaTotal, request.MaxSailAreaTotal);
        query = query.WhereInRange(b => b.SailAreaDisplacementRatio, request.MinSADisplacementRatio, request.MaxSADisplacementRatio);
        query = query.WhereInRange(b => b.DisplacementLengthRatio, request.MinDisplacementLengthRatio, request.MaxDisplacementLengthRatio);
        query = query.WhereInRange(b => b.BallastRatio, request.MinBallastRatio, request.MaxBallastRatio);
        query = query.WhereInRange(b => b.EngineHorsepowerStandard, request.MinEngineHP, request.MaxEngineHP);
        query = query.WhereInRange(b => b.FuelCapacity, request.MinFuelCapacity, request.MaxFuelCapacity);
        query = query.WhereInRange(b => b.WaterCapacity, request.MinWaterCapacity, request.MaxWaterCapacity);
        query = query.WhereInRange(b => b.UnitsBuilt, request.MinUnitsBuilt, request.MaxUnitsBuilt);

        // Year — special case: MinYear filters introduction; MaxYear matches either intro OR discontinued
        if (request.MinYear.HasValue)
        {
            var min = request.MinYear.Value;
            query = query.Where(b => b.YearIntroduced.HasValue && b.YearIntroduced.Value >= min);
        }
        if (request.MaxYear.HasValue)
        {
            var max = request.MaxYear.Value;
            query = query.Where(b =>
                (b.YearIntroduced.HasValue && b.YearIntroduced.Value <= max) ||
                (b.YearDiscontinued.HasValue && b.YearDiscontinued.Value <= max));
        }

        // Legacy MaxCapsizeRatio alias
        if (request.MaxCapsizeRatio.HasValue)
        {
            var max = request.MaxCapsizeRatio.Value;
            query = query.Where(b => b.CapsizeScreeningFormula.HasValue && b.CapsizeScreeningFormula.Value <= max);
        }

        // Blue water heuristic
        if (request.BlueWaterCapable == true)
            query = query.Where(b =>
                b.ComfortRatio.HasValue && b.ComfortRatio >= BlueWaterMinComfortRatio &&
                b.CapsizeScreeningFormula.HasValue && b.CapsizeScreeningFormula <= BlueWaterMaxCapsizeScreening);

        if (request.MinBluewaterRating.HasValue)
            query = query.Where(b => b.ComfortRatio.HasValue && b.ComfortRatio >= request.MinBluewaterRating.Value);

        // Accommodation min-only ranges
        query = query.WhereInRange(b => b.Berths, request.MinBerths, null);
        query = query.WhereInRange(b => b.Cabins, request.MinCabins, null);
        query = query.WhereInRange(b => b.Heads, request.MinHeads, null);

        return query;
    }

    public IQueryable<Boat> ApplySorting(IQueryable<Boat> query, string? sortBy, string? sortDirection)
    {
        var ascending = sortDirection?.ToLower() != "desc";

        return sortBy?.ToLower() switch
        {
            "make" => ascending ? query.OrderBy(b => b.Make) : query.OrderByDescending(b => b.Make),
            "model" => ascending ? query.OrderBy(b => b.Model) : query.OrderByDescending(b => b.Model),
            "length" => ascending ? query.OrderBy(b => b.LengthOverall) : query.OrderByDescending(b => b.LengthOverall),
            "year" => ascending ? query.OrderBy(b => b.YearIntroduced) : query.OrderByDescending(b => b.YearIntroduced),
            "displacement" => ascending ? query.OrderBy(b => b.Displacement) : query.OrderByDescending(b => b.Displacement),
            "comfort" or "comfortratio" => ascending ? query.OrderBy(b => b.ComfortRatio) : query.OrderByDescending(b => b.ComfortRatio),
            "capsize" or "capsizescreening" => ascending ? query.OrderBy(b => b.CapsizeScreeningFormula) : query.OrderByDescending(b => b.CapsizeScreeningFormula),
            "phrf" => ascending ? query.OrderBy(b => b.PHRFRating) : query.OrderByDescending(b => b.PHRFRating),
            "hullspeed" => ascending ? query.OrderBy(b => b.HullSpeed) : query.OrderByDescending(b => b.HullSpeed),
            "sailarea" => ascending ? query.OrderBy(b => b.SailAreaTotal) : query.OrderByDescending(b => b.SailAreaTotal),
            "sadisplacementratio" => ascending ? query.OrderBy(b => b.SailAreaDisplacementRatio) : query.OrderByDescending(b => b.SailAreaDisplacementRatio),
            "beam" => ascending ? query.OrderBy(b => b.Beam) : query.OrderByDescending(b => b.Beam),
            "draft" => ascending ? query.OrderBy(b => b.Draft) : query.OrderByDescending(b => b.Draft),
            "unitsbuilt" => ascending ? query.OrderBy(b => b.UnitsBuilt) : query.OrderByDescending(b => b.UnitsBuilt),
            "created" => ascending ? query.OrderBy(b => b.CreatedDate) : query.OrderByDescending(b => b.CreatedDate),
            "listingcount" => ascending
                ? query.OrderBy(b => b.Listings.Count(l => l.IsActive))
                : query.OrderByDescending(b => b.Listings.Count(l => l.IsActive)),
            "averagelistingprice" or "avgprice" => ascending
                ? query.OrderBy(b => b.Listings.Where(l => l.IsActive).Average(l => (decimal?)l.Price))
                : query.OrderByDescending(b => b.Listings.Where(l => l.IsActive).Average(l => (decimal?)l.Price)),
            _ => query.OrderBy(b => b.Make).ThenBy(b => b.Model)
        };
    }
}
