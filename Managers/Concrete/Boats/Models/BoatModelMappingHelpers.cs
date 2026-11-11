using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Models.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Managers.Concrete.Boats.Models;

/// <summary>
/// Pure mapping helpers for the boat-model catalog — extracted from
/// the BoatsManager god-class as part of T-0688 (Wave G). Shared between
/// the narrow BoatModelQueryManager / BoatModelCrudManager /
/// BoatModelComparisonManager / BoatModelFavoritesManager impls so the
/// DTO shape stays byte-for-byte identical to the pre-split output.
/// </summary>
internal static class BoatModelMappingHelpers
{
    public static async Task<BoatDto> MapToDtoAsync(
        Boat boat,
        SailboatNexusContext context,
        CancellationToken ct = default)
    {
        return new BoatDto
        {
            Id = boat.Id,
            Make = boat.Make,
            Model = boat.Model,
            YearIntroduced = boat.YearIntroduced,
            YearDiscontinued = boat.YearDiscontinued,
            LengthOverall = boat.LengthOverall,
            LengthWaterline = boat.LengthWaterline,
            Beam = boat.Beam,
            Draft = boat.Draft,
            DraftMinimum = boat.DraftMinimum,
            DraftMaximum = boat.DraftMaximum,
            Displacement = boat.Displacement,
            Ballast = boat.Ballast,
            BallastType = boat.BallastType,
            SailArea = boat.SailArea,
            SailAreaReported = boat.SailAreaReported,
            SailAreaMain = boat.SailAreaMain,
            SailAreaJib = boat.SailAreaJib,
            SailAreaSpinnaker = boat.SailAreaSpinnaker,
            SailAreaTotal = boat.SailAreaTotal,
            MastHeight = boat.MastHeight,
            HullType = boat.HullType,
            HullTypeDetailed = boat.HullTypeDetailed,
            HullMaterial = boat.HullMaterial,
            HullConfiguration = boat.HullConfiguration,
            RigType = boat.RigType,
            RiggingTypeDetailed = boat.RiggingTypeDetailed,
            ConstructionMethod = boat.ConstructionMethod,
            KeelType = boat.KeelType,
            KeelOptions = boat.KeelOptions,
            Designer = boat.Designer,
            DesignerFull = boat.DesignerFull,
            Builder = boat.Builder,
            BuilderHistory = boat.BuilderHistory,
            ComfortRatio = boat.ComfortRatio,
            CapsizeScreeningFormula = boat.CapsizeScreeningFormula,
            DisplacementLengthRatio = boat.DisplacementLengthRatio,
            SailAreaDisplacementRatio = boat.SailAreaDisplacementRatio,
            PHRFRating = boat.PHRFRating,
            HullSpeed = boat.HullSpeed,
            Cabins = boat.Cabins,
            Berths = boat.Berths,
            Heads = boat.Heads,
            Showers = boat.Showers,
            GalleyType = boat.GalleyType,
            InteriorLayout = boat.InteriorLayout,
            Engine = boat.Engine,
            EngineMakeModel = boat.EngineMakeModel,
            EngineHP = boat.EngineHP,
            EngineStandard = boat.EngineStandard,
            EngineHorsepowerStandard = boat.EngineHorsepowerStandard,
            EngineFuelType = boat.EngineFuelType,
            EngineOptions = boat.EngineOptions,
            MaxSpeed = boat.MaxSpeed,
            CruisingSpeed = boat.CruisingSpeed,
            MotorRange = boat.MotorRange,
            FuelCapacity = boat.FuelCapacity,
            WaterCapacity = boat.WaterCapacity,
            HoldingCapacity = boat.HoldingCapacity,
            HoldingTankCapacity = boat.HoldingTankCapacity,
            HistoricalNotes = boat.HistoricalNotes,
            UnitsBuilt = boat.UnitsBuilt,
            Category = boat.Category,
            BoatType = boat.BoatType,
            IntendedUse = boat.IntendedUse,
            CECategory = boat.CECategory,
            BuildQuality = boat.BuildQuality,
            SailboatDataUrl = boat.SailboatDataUrl,
            WikipediaUrl = boat.WikipediaUrl,
            OfficialWebsite = boat.OfficialWebsite,
            SubmissionStatus = boat.SubmissionStatus,
            IsUserSubmitted = boat.IsUserSubmitted,
            ModerationNotes = boat.ModerationNotes,
            IsActive = boat.IsActive,
            CreatedDate = boat.CreatedDate,
            LastUpdatedDate = boat.LastUpdatedDate,
            ListingCount = await context.BoatListings.CountAsync(bl => bl.BoatId == boat.Id && bl.IsActive, ct),
            AverageListingPrice = await context.BoatListings
                .Where(bl => bl.BoatId == boat.Id && bl.IsActive)
                .AnyAsync(ct) ?
                (decimal?)await context.BoatListings
                    .Where(bl => bl.BoatId == boat.Id && bl.IsActive)
                    .AverageAsync(bl => (double)bl.Price, ct) : null,
            MedianListingPrice = (decimal?)await CalculateMedianPriceAsync(boat.Id, context, ct),
            Images = boat.Images?.Where(img => img.IsActive).Select(img => {
                var isStored = img.IsStored && !string.IsNullOrEmpty(img.ContentHash);
                var proxyFallback = $"/api/images/proxy/{img.Id}";
                return new BoatImageDto
                {
                    Id = img.Id,
                    BoatId = img.BoatId,
                    Url = ResolveBoatImageUrl(img),
                    LocalPath = img.LocalPath,
                    AltText = img.AltText,
                    DisplayOrder = img.DisplayOrder,
                    IsPrimary = img.IsPrimary,
                    ImageType = img.ImageType,
                    Width = img.Width,
                    Height = img.Height,
                    SizeInBytes = img.SizeInBytes,
                    FileFormat = img.FileFormat,
                    CreatedDate = img.CreatedDate,
                    LastUpdatedDate = img.LastUpdatedDate,
                    IsActive = img.IsActive,
                    ContentHash = img.ContentHash,
                    IsStored = img.IsStored,
                    ProcessedSizes = isStored ? new ProcessedImageUrlsResponse
                    {
                        Thumbnail = $"/api/images/{img.ContentHash}?size=thumbnail",
                        Small = $"/api/images/{img.ContentHash}?size=small",
                        Medium = $"/api/images/{img.ContentHash}?size=medium",
                        Large = $"/api/images/{img.ContentHash}?size=large",
                        Original = $"/api/images/{img.ContentHash}"
                    } : new ProcessedImageUrlsResponse
                    {
                        Thumbnail = proxyFallback,
                        Small = proxyFallback,
                        Medium = proxyFallback,
                        Large = proxyFallback,
                        Original = proxyFallback
                    },
                    QualityScore = img.QualityScore,
                    AiGeneratedAltText = img.AiGeneratedAltText,
                    IsPrimaryCandidate = img.IsPrimaryCandidate,
                    AnalysisConfidence = img.AnalysisConfidence,
                    IsAnalyzed = img.IsAnalyzed,
                    FocalPointX = img.FocalPointX,
                    FocalPointY = img.FocalPointY
                };
            }).OrderBy(img => img.IsPrimary ? 0 : 1).ThenBy(img => img.DisplayOrder).ToList() ?? new List<BoatImageDto>(),
            PrimaryImageUrl = ResolveBoatImageUrl(
                boat.Images?.FirstOrDefault(img => img.IsActive && img.IsPrimary) ??
                boat.Images?.FirstOrDefault(img => img.IsActive))
        };
    }

    /// <summary>
    /// Resolves the URL for a BoatImage: uses content-hash URL if stored,
    /// or proxy endpoint for undownloaded images.
    /// </summary>
    public static string? ResolveBoatImageUrl(BoatImage? img)
    {
        if (img == null) return null;
        if (img.IsStored && !string.IsNullOrEmpty(img.ContentHash))
            return $"/api/images/{img.ContentHash}";
        return $"/api/images/proxy/{img.Id}";
    }

    private static async Task<double?> CalculateMedianPriceAsync(int boatId, SailboatNexusContext context, CancellationToken ct = default)
    {
        var prices = await context.BoatListings
            .Where(bl => bl.BoatId == boatId && bl.IsActive)
            .Select(bl => (double)bl.Price)
            .OrderBy(p => p)
            .ToListAsync(ct);

        if (!prices.Any())
            return null;

        var count = prices.Count;
        if (count % 2 == 0)
        {
            // Even number of prices - average of two middle values
            return (double)(prices[count / 2 - 1] + prices[count / 2]) / 2;
        }
        else
        {
            // Odd number of prices - middle value
            return (double)prices[count / 2];
        }
    }
}
