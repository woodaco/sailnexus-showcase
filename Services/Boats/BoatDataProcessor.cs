using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Boats;

/// <summary>
/// Simple boat data processor - creates/updates Boat entities from scraped data
/// </summary>
public class BoatDataProcessor : IBoatDataProcessor
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatDataProcessor> _logger;

    public BoatDataProcessor(
        SailboatNexusContext context,
        ILogger<BoatDataProcessor> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<Boat> ProcessBoatDataAsync(
        Boat? existingBoat,
        BoatDto specData,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Processing boat data for {Make} {Model}", specData.Make, specData.Model);

        Boat boat;

        if (existingBoat != null)
        {
            boat = existingBoat;
            _logger.LogDebug("Updating existing boat ID {BoatId}", boat.Id);
        }
        else
        {
            boat = new Boat
            {
                Make = specData.Make,
                Model = specData.Model
            };
            _context.Boats.Add(boat);
            _logger.LogDebug("Creating new boat {Make} {Model}", specData.Make, specData.Model);
        }

        MapSpecDataToBoat(boat, specData);

        var performance = await CalculatePerformanceRatiosAsync(specData);
        MapPerformanceToBoat(boat, performance);

        // Use execution strategy to wrap transaction for SQL Server retry support
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        });

        _logger.LogInformation("Successfully processed boat data for {Make} {Model} (ID: {BoatId})",
            boat.Make, boat.Model, boat.Id);

        return boat;
    }

    public Task<PerformanceCalculations> CalculatePerformanceRatiosAsync(BoatDto specData)
    {
        var calculations = new PerformanceCalculations
        {
            AllRequiredDimensionsAvailable = true
        };

        // Use scraped values if available, otherwise calculate
        calculations.ComfortRatio = specData.ComfortRatio ?? CalculateComfortRatio(specData);
        calculations.CapsizeScreeningFormula = specData.CapsizeScreeningFormula ?? CalculateCapsizeScreening(specData);
        calculations.DisplacementLengthRatio = specData.DisplacementLengthRatio ?? CalculateDisplacementLengthRatio(specData);
        calculations.SailAreaDisplacementRatio = specData.SailAreaDisplacementRatio ?? CalculateSailAreaDisplacementRatio(specData);
        calculations.HullSpeed = specData.HullSpeed ?? CalculateHullSpeed(specData);

        return Task.FromResult(calculations);
    }

    public Task<BoatDataMergeResult> MergeBoatDataAsync(
        Boat existingBoat,
        BoatDto newSpecData,
        bool overwriteExisting = false)
    {
        var updatedFields = new List<string>();

        // Simple merge - update if field is empty or overwrite is true
        if (string.IsNullOrEmpty(existingBoat.HullTypeDetailed) || overwriteExisting)
        {
            if (!string.IsNullOrEmpty(newSpecData.HullTypeDetailed))
            {
                existingBoat.HullTypeDetailed = newSpecData.HullTypeDetailed;
                updatedFields.Add(nameof(existingBoat.HullTypeDetailed));
            }
        }

        if (string.IsNullOrEmpty(existingBoat.RiggingTypeDetailed) || overwriteExisting)
        {
            if (!string.IsNullOrEmpty(newSpecData.RiggingTypeDetailed))
            {
                existingBoat.RiggingTypeDetailed = newSpecData.RiggingTypeDetailed;
                updatedFields.Add(nameof(existingBoat.RiggingTypeDetailed));
            }
        }

        // Continue for other fields...
        MapSpecDataToBoat(existingBoat, newSpecData, overwriteExisting);

        return Task.FromResult(new BoatDataMergeResult
        {
            MergedBoat = existingBoat,
            UpdatedFields = updatedFields,
            HasSignificantChanges = updatedFields.Count > 0,
            ChangeScore = updatedFields.Count * ChangeScorePerField
        });
    }

    public Task<List<string>> ProcessBoatImagesAsync(
        Boat boat,
        List<string> imageUrls,
        CancellationToken cancellationToken = default)
    {
        var validUrls = new List<string>();

        foreach (var url in imageUrls)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                _logger.LogWarning("Skipping empty image URL for boat {Make} {Model} (ID: {BoatId})",
                    boat.Make, boat.Model, boat.Id);
                continue;
            }

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                validUrls.Add(url);
            }
            else
            {
                _logger.LogWarning("Skipping invalid image URL '{Url}' for boat {Make} {Model} (ID: {BoatId})",
                    url, boat.Make, boat.Model, boat.Id);
            }
        }

        if (validUrls.Count < imageUrls.Count)
        {
            _logger.LogInformation("Filtered {RemovedCount} invalid image URLs out of {TotalCount} for boat {Make} {Model} (ID: {BoatId})",
                imageUrls.Count - validUrls.Count, imageUrls.Count, boat.Make, boat.Model, boat.Id);
        }

        return Task.FromResult(validUrls);
    }

    public Task UpdateDataQualityMetricsAsync(Boat boat, BoatDataValidationResult validationResult)
    {
        // Simple implementation - could store quality metrics
        _logger.LogDebug("Data quality score for {Make} {Model}: {QualityScore}",
            boat.Make, boat.Model, validationResult.QualityScore);

        return Task.CompletedTask;
    }

    private void MapSpecDataToBoat(Boat boat, BoatDto specData, bool overwriteExisting = true)
    {
        // Basic dimensions
        if (specData.LengthOverall.HasValue && (!boat.LengthOverall.HasValue || overwriteExisting))
            boat.LengthOverall = specData.LengthOverall;

        if (specData.LengthWaterline.HasValue && (!boat.LengthWaterline.HasValue || overwriteExisting))
            boat.LengthWaterline = specData.LengthWaterline;

        if (specData.Beam.HasValue && (!boat.Beam.HasValue || overwriteExisting))
            boat.Beam = specData.Beam;

        if (specData.Draft.HasValue && (!boat.Draft.HasValue || overwriteExisting))
            boat.Draft = specData.Draft;

        if (specData.DraftMinimum.HasValue && (!boat.DraftMinimum.HasValue || overwriteExisting))
            boat.DraftMinimum = specData.DraftMinimum;

        if (specData.DraftMaximum.HasValue && (!boat.DraftMaximum.HasValue || overwriteExisting))
            boat.DraftMaximum = specData.DraftMaximum;

        // Weight and ballast
        if (specData.Displacement.HasValue && (!boat.Displacement.HasValue || overwriteExisting))
            boat.Displacement = specData.Displacement;

        if (specData.Ballast.HasValue && (!boat.Ballast.HasValue || overwriteExisting))
            boat.Ballast = specData.Ballast;

        if (!string.IsNullOrEmpty(specData.BallastType) && (string.IsNullOrEmpty(boat.BallastType) || overwriteExisting))
            boat.BallastType = specData.BallastType;

        // Hull details
        if (!string.IsNullOrEmpty(specData.HullTypeDetailed) && (string.IsNullOrEmpty(boat.HullTypeDetailed) || overwriteExisting))
            boat.HullTypeDetailed = specData.HullTypeDetailed;

        if (!string.IsNullOrEmpty(specData.HullMaterial) && (string.IsNullOrEmpty(boat.HullMaterial) || overwriteExisting))
            boat.HullMaterial = specData.HullMaterial;

        if (!string.IsNullOrEmpty(specData.ConstructionMethod) && (string.IsNullOrEmpty(boat.ConstructionMethod) || overwriteExisting))
            boat.ConstructionMethod = specData.ConstructionMethod;

        // Rigging
        if (!string.IsNullOrEmpty(specData.RiggingTypeDetailed) && (string.IsNullOrEmpty(boat.RiggingTypeDetailed) || overwriteExisting))
            boat.RiggingTypeDetailed = specData.RiggingTypeDetailed;

        if (specData.SailAreaReported.HasValue && (!boat.SailAreaReported.HasValue || overwriteExisting))
            boat.SailAreaReported = specData.SailAreaReported;

        // Design and production
        if (!string.IsNullOrEmpty(specData.DesignerFull) && (string.IsNullOrEmpty(boat.DesignerFull) || overwriteExisting))
            boat.DesignerFull = specData.DesignerFull;

        if (!string.IsNullOrEmpty(specData.BuilderHistory) && (string.IsNullOrEmpty(boat.BuilderHistory) || overwriteExisting))
            boat.BuilderHistory = specData.BuilderHistory;

        if (specData.YearIntroduced.HasValue && (!boat.YearIntroduced.HasValue || overwriteExisting))
            boat.YearIntroduced = specData.YearIntroduced;

        if (specData.YearDiscontinued.HasValue && (!boat.YearDiscontinued.HasValue || overwriteExisting))
            boat.YearDiscontinued = specData.YearDiscontinued;

        if (specData.UnitsBuilt.HasValue && (!boat.UnitsBuilt.HasValue || overwriteExisting))
            boat.UnitsBuilt = specData.UnitsBuilt;

        // Engine
        if (!string.IsNullOrEmpty(specData.EngineType) && (string.IsNullOrEmpty(boat.EngineStandard) || overwriteExisting))
            boat.EngineStandard = specData.EngineType;

        if (specData.EngineHP.HasValue && (!boat.EngineHorsepowerStandard.HasValue || overwriteExisting))
            boat.EngineHorsepowerStandard = specData.EngineHP;

        if (specData.FuelCapacity.HasValue && (!boat.FuelCapacity.HasValue || overwriteExisting))
            boat.FuelCapacity = specData.FuelCapacity;

        if (specData.WaterCapacity.HasValue && (!boat.WaterCapacity.HasValue || overwriteExisting))
            boat.WaterCapacity = specData.WaterCapacity;

        // Accommodations
        if (specData.Berths.HasValue && (!boat.Berths.HasValue || overwriteExisting))
            boat.Berths = specData.Berths;

        if (specData.Heads.HasValue && (!boat.Heads.HasValue || overwriteExisting))
            boat.Heads = specData.Heads;

        // Historical notes
        if (!string.IsNullOrEmpty(specData.HistoricalNotes) && (string.IsNullOrEmpty(boat.HistoricalNotes) || overwriteExisting))
            boat.HistoricalNotes = specData.HistoricalNotes;
    }

    private void MapPerformanceToBoat(Boat boat, PerformanceCalculations performance)
    {
        if (performance.ComfortRatio.HasValue)
            boat.ComfortRatio = performance.ComfortRatio;

        if (performance.CapsizeScreeningFormula.HasValue)
            boat.CapsizeScreeningFormula = performance.CapsizeScreeningFormula;

        if (performance.DisplacementLengthRatio.HasValue)
            boat.DisplacementLengthRatio = performance.DisplacementLengthRatio;

        if (performance.SailAreaDisplacementRatio.HasValue)
            boat.SailAreaDisplacementRatio = performance.SailAreaDisplacementRatio;

        if (performance.HullSpeed.HasValue)
            boat.HullSpeed = performance.HullSpeed;
    }

    private const int ChangeScorePerField = 10;

    // Naval-architecture formula constants. Named so the formulas are readable
    // and a single source of truth — duplicated `64.0` and `0.333` in multiple
    // calls obscured their meaning.
    private const double PoundsPerLongTon = 2240.0;
    private const double SeawaterCubicFeetPerLongTon = 64.0;          // 1 long ton of seawater ≈ 64 ft³
    private const double FeetToHundredths = 0.01;                     // (LWL/100) used in D/L
    private const double HullSpeedCoefficient = 1.34;                 // hull speed ≈ 1.34 × √LWL
    // Comfort Ratio = D / (0.65 × (0.7×LWL + 0.3×LOA) × Beam^1.33)
    private const double ComfortRatioBeamExponent = 1.33;
    private const double ComfortRatioConstant = 0.65;
    private const double ComfortRatioLwlWeight = 0.7;
    private const double ComfortRatioLoaWeight = 0.3;
    // Capsize Screening uses cube-root → exponent 1/3
    private const double CubeRootExponent = 1.0 / 3.0;
    // SA/D uses (D/64)^(2/3)
    private const double TwoThirdsExponent = 2.0 / 3.0;

    private decimal? CalculateComfortRatio(BoatDto specData)
    {
        if (specData.Displacement.HasValue && specData.LengthWaterline.HasValue &&
            specData.Beam.HasValue && specData.LengthWaterline > 0)
        {
            var lwl = (double)specData.LengthWaterline.Value;
            var loa = (double)(specData.LengthOverall ?? specData.LengthWaterline.Value);
            var beam = (double)specData.Beam.Value;
            var displacement = (double)specData.Displacement.Value;

            var denominator = ComfortRatioConstant
                * (ComfortRatioLwlWeight * lwl + ComfortRatioLoaWeight * loa)
                * Math.Pow(beam, ComfortRatioBeamExponent);
            if (denominator > 0)
            {
                return (decimal)(displacement / denominator);
            }
        }
        return null;
    }

    private decimal? CalculateCapsizeScreening(BoatDto specData)
    {
        if (specData.Beam.HasValue && specData.Displacement.HasValue &&
            specData.Beam > 0 && specData.Displacement > 0)
        {
            var beam = (double)specData.Beam.Value;
            var displacement = (double)specData.Displacement.Value;

            return (decimal)(beam / Math.Pow(displacement / SeawaterCubicFeetPerLongTon, CubeRootExponent));
        }
        return null;
    }

    private decimal? CalculateDisplacementLengthRatio(BoatDto specData)
    {
        if (specData.Displacement.HasValue && specData.LengthWaterline.HasValue &&
            specData.LengthWaterline > 0)
        {
            var displacement = (double)specData.Displacement.Value;
            var lwl = (double)specData.LengthWaterline.Value;

            return (decimal)((displacement / PoundsPerLongTon) / Math.Pow(FeetToHundredths * lwl, 3));
        }
        return null;
    }

    private decimal? CalculateSailAreaDisplacementRatio(BoatDto specData)
    {
        if (specData.SailAreaTotal.HasValue && specData.Displacement.HasValue &&
            specData.Displacement > 0)
        {
            var sailArea = (double)specData.SailAreaTotal.Value;
            var displacement = (double)specData.Displacement.Value;

            return (decimal)(sailArea / Math.Pow(displacement / SeawaterCubicFeetPerLongTon, TwoThirdsExponent));
        }
        return null;
    }

    private decimal? CalculateHullSpeed(BoatDto specData)
    {
        if (specData.LengthWaterline.HasValue && specData.LengthWaterline > 0)
        {
            var lwl = (double)specData.LengthWaterline.Value;
            return (decimal)(HullSpeedCoefficient * Math.Sqrt(lwl));
        }
        return null;
    }
}
