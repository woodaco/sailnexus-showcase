using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Abstract;
using SailNexus.Models.Listings;
using BlueWaterRatingDto = SailNexus.DTOs.Boats.BlueWaterRatingDto;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// Shared mapping + pure scoring helpers for the BoatListing slice.
/// Extracted from <c>BoatListingsManager.Mapping.cs</c> as part of T-0688
/// (Wave G). The MapToDto family needs the deal-analysis + geospatial
/// engines (plus a logger for the score-fallback path); they are passed
/// in per-call so this class stays a pure helper with no DI surface.
/// </summary>
internal static class BoatListingMappingHelpers
{
    public static BoatDto? MapBoatToDto(SailNexus.Models.Listings.Boat? boat)
    {
        if (boat == null) return null;
        return new BoatDto
        {
            Id = boat.Id,
            Make = boat.Make,
            Model = boat.Model,
            AlternateName = boat.Title,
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
            HullTypeDetailed = boat.HullTypeDetailed,
            HullMaterial = boat.HullMaterial,
            RiggingTypeDetailed = boat.RiggingTypeDetailed,
            ConstructionMethod = boat.ConstructionMethod,
            KeelType = boat.KeelType,
            Designer = boat.Designer,
            DesignerFull = boat.DesignerFull,
            Builder = boat.Builder,
            BuilderHistory = boat.BuilderHistory,
            ComfortRatio = boat.ComfortRatio,
            CapsizeScreeningFormula = boat.CapsizeScreeningFormula,
            DisplacementLengthRatio = boat.DisplacementLengthRatio,
            SailAreaDisplacementRatio = boat.SailAreaDisplacementRatio,
            HullSpeed = boat.HullSpeed,
            Cabins = boat.Cabins,
            Berths = boat.Berths,
            Heads = boat.Heads,
            Showers = boat.Showers,
            GalleyType = boat.GalleyType,
            Engine = boat.Engine,
            EngineType = boat.EngineStandard,
            EngineHP = boat.EngineHP,
            FuelCapacity = boat.FuelCapacity,
            WaterCapacity = boat.WaterCapacity,
            HoldingCapacity = boat.HoldingCapacity,
            HistoricalNotes = boat.HistoricalNotes,
            Description = boat.Notes,
            UnitsBuilt = boat.UnitsBuilt,
            Category = boat.Category,
            IsActive = boat.IsActive,
            CreatedDate = boat.CreatedDate,
            LastUpdatedDate = boat.LastUpdatedDate
        };
    }

    public static async Task<BoatListingDto> MapToDtoAsync(
        BoatListing boat,
        BoatListingSearchRequest? searchRequest,
        IDealAnalysisEngine dealAnalysisEngine,
        IGeoSpatialEngine geoSpatialEngine,
        ILogger logger)
    {
        var dto = new BoatListingDto
        {
            Id = boat.Id,
            Title = boat.Title,
            Make = boat.Make,
            Model = boat.Model,
            Year = boat.Year,
            Price = boat.Price,
            LengthOverall = boat.LengthOverall,
            Beam = boat.Beam,
            Draft = boat.Draft,
            City = boat.City,
            State = boat.State,
            Country = boat.Country,
            Latitude = boat.Latitude,
            Longitude = boat.Longitude,
            Source = boat.Source,
            SourceUrl = boat.SourceUrl,
            // Only use images that are stored locally or haven't failed download
            MainImageUrl = boat.Images?.FirstOrDefault(i => i.IsPrimary && i.IsStored)?.ContentUrl
                ?? boat.Images?.FirstOrDefault(i => i.IsStored)?.ContentUrl
                ?? boat.Images?.FirstOrDefault(i => i.IsPrimary && string.IsNullOrEmpty(i.StorageError))?.Url
                ?? boat.Images?.FirstOrDefault(i => string.IsNullOrEmpty(i.StorageError))?.Url,
            Images = boat.Images?.Where(i => i.IsActive && string.IsNullOrEmpty(i.StorageError))
                .OrderBy(i => i.DisplayOrder)
                .Select(img => new BoatImageDto
                {
                    Id = img.Id,
                    BoatId = boat.Id,
                    Url = img.ContentUrl ?? img.Url,
                    ThumbnailUrl = img.ThumbnailUrl ?? img.Url,
                    AltText = img.AltText,
                    IsPrimary = img.IsPrimary,
                    DisplayOrder = img.DisplayOrder,
                    ImageType = img.ImageType,
                    Width = img.Width,
                    Height = img.Height,
                    SizeInBytes = img.SizeInBytes,
                    FileFormat = img.FileFormat,
                    IsActive = img.IsActive,
                    CreatedDate = img.CreatedDate,
                    LastUpdatedDate = img.LastUpdatedDate,
                    FocalPointX = img.FocalPointX,
                    FocalPointY = img.FocalPointY
                }).ToList() ?? new List<BoatImageDto>(),
            BlueWaterRating = boat.BlueWaterRating != null ? new BlueWaterRatingDto
            {
                OverallScore = boat.BlueWaterRating.OverallScore,
                SeaworthinessScore = boat.BlueWaterRating.SeaworthinessScore,
                SelfSufficiencyScore = boat.BlueWaterRating.SelfSufficiencyScore,
                HandlingScore = boat.BlueWaterRating.HandlingScore,
                SafetyScore = boat.BlueWaterRating.SafetyScore,
                ComfortScore = boat.BlueWaterRating.ComfortScore,
                ReliabilityScore = boat.BlueWaterRating.ReliabilityScore,
                AnalysisNotes = boat.BlueWaterRating.AnalysisNotes,
                UpgradeRecommendations = boat.BlueWaterRating.UpgradeRecommendations,
                HasWatermaker = boat.BlueWaterRating.HasWatermaker,
                HasSSBRadio = boat.BlueWaterRating.HasSSBRadio,
                HasSolarPanels = boat.BlueWaterRating.HasSolarPanels,
                HasWindVane = boat.BlueWaterRating.HasWindVane,
                HasLiferaft = boat.BlueWaterRating.HasLiferaft,
                HasEPIRB = boat.BlueWaterRating.HasEPIRB
            } : null,
            LastUpdatedDate = boat.LastUpdatedDate,
            BrokerName = boat.BrokerName,
            BrokerCompany = boat.BrokerCompany,
            HullMaterial = boat.HullMaterial,
            RigType = boat.RigType,
            HasPriceReduction = boat.PriceHistories?.Any(p => p.Notes?.Contains("reduced", StringComparison.OrdinalIgnoreCase) == true) ?? false,
            BoatId = boat.BoatId,
            Boat = MapBoatToDto(boat.Boat)
        };

        // Calculate deal score with full attribution. On any computation failure
        // we surface null + InsufficientData rather than a misleading neutral
        // 50 — the frontend renders "—" with the basis tooltip when null.
        try
        {
            var (score, basis) = await dealAnalysisEngine.CalculateDealScoreAsync(boat);
            dto.DealScore = score;
            dto.DealScoreBasis = basis;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to calculate deal score for listing {ListingId}; returning null score with InsufficientData basis", boat.Id);
            dto.DealScore = null;
            dto.DealScoreBasis = new ScoreBasis
            {
                Status = "InsufficientData",
                StatusReason = "computation_failed",
                AsOfUtc = DateTime.UtcNow,
            };
        }

        // Calculate distance if search coordinates provided
        if (searchRequest?.Latitude.HasValue == true &&
            searchRequest?.Longitude.HasValue == true &&
            boat.Latitude.HasValue &&
            boat.Longitude.HasValue)
        {
            dto.DistanceFromSearch = (decimal?)geoSpatialEngine.CalculateDistance(
                (double)searchRequest.Latitude.Value,
                (double)searchRequest.Longitude.Value,
                (double)boat.Latitude.Value,
                (double)boat.Longitude.Value
            );
        }

        return dto;
    }

    public static BoatListingDetailDto MapToDetailDto(BoatListing boat, string? userLocation)
    {
        var dto = new BoatListingDetailDto
        {
            Id = boat.Id,
            Title = boat.Title,
            Description = boat.Description,
            Make = boat.Make,
            Model = boat.Model,
            Year = boat.Year,
            Price = boat.Price,
            LengthOverall = boat.LengthOverall,
            Beam = boat.Beam,
            Draft = boat.Draft,
            Displacement = (int?)boat.Displacement,
            City = boat.City,
            State = boat.State,
            Country = boat.Country,
            Latitude = boat.Latitude,
            Longitude = boat.Longitude,
            Source = boat.Source,
            SourceUrl = boat.SourceUrl,
            HullMaterial = boat.HullMaterial,
            HullConfiguration = boat.HullConfiguration,
            KeelType = boat.KeelType,
            RigType = boat.RigType,
            EngineType = boat.EngineType,
            EngineHP = boat.EngineHorsepower.HasValue ? boat.EngineHorsepower.Value : null,
            EngineHours = boat.EngineHours,
            EngineYear = boat.EngineYear,
            FuelCapacity = boat.FuelCapacity.HasValue ? (int)boat.FuelCapacity.Value : null,
            WaterCapacity = boat.WaterCapacity.HasValue ? (int)boat.WaterCapacity.Value : null,
            HoldingCapacity = boat.HoldingTankCapacity.HasValue ? (int)boat.HoldingTankCapacity.Value : null,
            Berths = boat.Berths,
            Heads = boat.Heads,
            Cabins = boat.Cabins,
            Equipment = boat.Equipment,
            Electronics = boat.Electronics,
            Safety = boat.Safety,
            BrokerName = boat.BrokerName,
            BrokerCompany = boat.BrokerCompany,
            BrokerPhone = boat.BrokerPhone,
            BrokerEmail = boat.BrokerEmail,
            FirstSeenDate = boat.FirstSeenDate,
            LastSeenDate = boat.LastSeenDate,
            LastUpdatedDate = boat.LastUpdatedDate,

            MainImageUrl = boat.Images?.FirstOrDefault(i => i.IsPrimary && i.IsStored)?.ContentUrl
                ?? boat.Images?.FirstOrDefault(i => i.IsStored)?.ContentUrl
                ?? boat.Images?.FirstOrDefault(i => i.IsPrimary && string.IsNullOrEmpty(i.StorageError))?.Url
                ?? boat.Images?.FirstOrDefault(i => string.IsNullOrEmpty(i.StorageError))?.Url
                ?? boat.MainImageUrl,

            Images = boat.Images?.Where(i => i.IsActive && string.IsNullOrEmpty(i.StorageError)).OrderBy(i => i.DisplayOrder).Select(i => new BoatImageDto
            {
                Id = i.Id,
                Url = i.ContentUrl ?? i.Url,
                ThumbnailUrl = i.ThumbnailUrl ?? i.Url,
                AltText = i.AltText,
                Caption = i.AltText,
                ImageType = i.ImageType,
                IsPrimary = i.IsPrimary,
                DisplayOrder = i.DisplayOrder,
                Width = i.Width,
                Height = i.Height,
                SizeInBytes = i.SizeInBytes,
                FileFormat = i.FileFormat,
                IsActive = i.IsActive,
                CreatedDate = i.CreatedDate,
                LastUpdatedDate = i.LastUpdatedDate,
                FocalPointX = i.FocalPointX,
                FocalPointY = i.FocalPointY
            }).ToList() ?? new List<BoatImageDto>(),

            BlueWaterRating = boat.BlueWaterRating != null ? new BlueWaterRatingDto
            {
                OverallScore = boat.BlueWaterRating.OverallScore,
                SeaworthinessScore = boat.BlueWaterRating.SeaworthinessScore,
                SelfSufficiencyScore = boat.BlueWaterRating.SelfSufficiencyScore,
                HandlingScore = boat.BlueWaterRating.HandlingScore,
                SafetyScore = boat.BlueWaterRating.SafetyScore,
                ComfortScore = boat.BlueWaterRating.ComfortScore,
                ReliabilityScore = boat.BlueWaterRating.ReliabilityScore,
                AnalysisNotes = boat.BlueWaterRating.AnalysisNotes,
                UpgradeRecommendations = boat.BlueWaterRating.UpgradeRecommendations,
                HasWatermaker = boat.BlueWaterRating.HasWatermaker,
                HasSSBRadio = boat.BlueWaterRating.HasSSBRadio,
                HasSolarPanels = boat.BlueWaterRating.HasSolarPanels,
                HasWindVane = boat.BlueWaterRating.HasWindVane,
                HasLiferaft = boat.BlueWaterRating.HasLiferaft,
                HasEPIRB = boat.BlueWaterRating.HasEPIRB
            } : null,

            PriceHistory = boat.PriceHistories?.OrderByDescending(p => p.RecordedDate).Select(p => new PriceHistoryDto
            {
                Price = p.Price,
                Date = p.RecordedDate,
                Notes = p.Notes
            }).ToList() ?? new List<PriceHistoryDto>(),

            BoatId = boat.BoatId,
            Boat = MapBoatToDto(boat.Boat)
        };

        // NOTE: Do NOT generate DealAnalysis here.
        // Generating deal analysis may invoke the LLM and can take up to ~30s (timeout),
        // which would make the listing details page feel "stuck" while waiting.
        // Use the dedicated endpoint `/api/listings/{id}/deal-analysis` instead.

        return dto;
    }

    public static decimal CalculateSimpleDealScore(BoatListing boat)
    {
        // SQL-translatable deal score calculation for projection queries
        var score = 50m;

        if (boat.LengthOverall > 0)
        {
            var pricePerFoot = boat.Price / boat.LengthOverall;
            if (pricePerFoot < 5000) score += 20;
            else if (pricePerFoot < 8000) score += 10;
            else if (pricePerFoot > 15000) score -= 10;
        }

        if (boat.Year.HasValue)
        {
            var currentYear = DateTime.UtcNow.Year;
            var age = currentYear - boat.Year.Value;
            if (age < 10) score += 15;
            else if (age < 20) score += 5;
            else if (age > 30) score -= 10;
        }

        if (boat.BlueWaterRating?.OverallScore > 0)
        {
            score += boat.BlueWaterRating.OverallScore / 10m * 15;
        }

        return Math.Max(0, Math.Min(100, score));
    }

    public static ComfortRatingDto CalculateComfortRating(BoatListing boat)
    {
        var rating = new ComfortRatingDto();

        if (boat.LengthOverall.HasValue && boat.Beam.HasValue)
        {
            var volume = boat.LengthOverall.Value * boat.Beam.Value;
            rating.LivingSpace = volume > 400 ? 9 : volume > 300 ? 7 : volume > 200 ? 5 : 3;
        }
        else
        {
            rating.LivingSpace = 5;
        }

        rating.Storage = boat.LengthOverall > 40 ? 8 : boat.LengthOverall > 35 ? 6 : 4;

        var age = boat.Year.HasValue ? DateTime.UtcNow.Year - boat.Year.Value : 30;
        rating.Galley = age < 10 ? 8 : age < 20 ? 6 : 4;

        rating.Heads = boat.Heads.HasValue ? Math.Min(10, boat.Heads.Value * 3) : 5;
        rating.Ventilation = age < 15 ? 7 : 5;
        rating.Noise = age < 10 ? 8 : age < 20 ? 6 : 5;
        rating.Motion = boat.Displacement > 15000 ? 8 : boat.Displacement > 10000 ? 6 : 5;
        rating.Privacy = boat.Cabins.HasValue ? Math.Min(10, boat.Cabins.Value * 2.5m) : 5;

        rating.Overall = Math.Round((rating.LivingSpace + rating.Storage + rating.Galley +
                                    rating.Heads + rating.Ventilation + rating.Noise +
                                    rating.Motion + rating.Privacy) / 8, 1);

        return rating;
    }

    public static ConditionAnalysisDto CalculateConditionAnalysis(BoatListing boat)
    {
        var analysis = new ConditionAnalysisDto();
        var age = boat.Year.HasValue ? DateTime.UtcNow.Year - boat.Year.Value : 30;

        var baseScore = boat.Condition switch
        {
            "New" => 10m,
            "Excellent" => 9m,
            "Good" => 7m,
            "Fair" => 5m,
            "Poor" => 3m,
            _ => 7m
        };

        var ageFactor = age < 5 ? 1.1m : age < 10 ? 1.0m : age < 20 ? 0.9m : age < 30 ? 0.7m : 0.5m;

        analysis.Hull = Math.Min(10, Math.Max(1, baseScore * ageFactor));
        analysis.Deck = Math.Min(10, Math.Max(1, baseScore * ageFactor * 0.9m));
        analysis.Rigging = Math.Min(10, Math.Max(1, baseScore * ageFactor * 0.85m));

        if (boat.EngineHours.HasValue)
        {
            var engineScore = boat.EngineHours.Value < 1000 ? 9m :
                            boat.EngineHours.Value < 3000 ? 7m :
                            boat.EngineHours.Value < 5000 ? 5m : 3m;
            analysis.Engine = Math.Min(10, engineScore * ageFactor);
        }
        else
        {
            analysis.Engine = baseScore * ageFactor * 0.8m;
        }

        analysis.Interior = baseScore * ageFactor * 0.95m;
        analysis.Electronics = age < 10 ? 8m : age < 20 ? 6m : 4m;
        analysis.Sails = age < 5 ? 8m : age < 10 ? 6m : 4m;

        analysis.Overall = Math.Round((analysis.Hull + analysis.Deck + analysis.Rigging +
                                      analysis.Engine + analysis.Interior + analysis.Electronics +
                                      analysis.Sails) / 7, 1);

        if (age > 30)
            analysis.Notes.Add("Older vessel - expect higher maintenance needs");
        if (boat.EngineHours > 5000)
            analysis.Notes.Add("High engine hours - consider engine survey");
        if (analysis.Overall > 7)
            analysis.Notes.Add("Good overall condition for age");
        else if (analysis.Overall < 5)
            analysis.Notes.Add("May require significant work");

        analysis.MaintenanceLevel = analysis.Overall > 7 ? "low" : analysis.Overall > 5 ? "medium" : "high";

        if (boat.LastSurveyDate.HasValue)
            analysis.LastSurvey = boat.LastSurveyDate.Value.ToString("MMM yyyy");

        return analysis;
    }

    public static bool CalculateIsBlueWaterCapable(BoatListing boat)
    {
        if (boat == null) return false;

        int blueWaterScore = 0;
        int totalPossibleScore = 0;

        if (boat.LengthOverall.HasValue)
        {
            totalPossibleScore += 30;
            if (boat.LengthOverall >= 40) blueWaterScore += 30;
            else if (boat.LengthOverall >= 35) blueWaterScore += 20;
            else if (boat.LengthOverall >= 30) blueWaterScore += 10;
        }

        if (boat.Displacement.HasValue)
        {
            totalPossibleScore += 15;
            var minDisplacement = (boat.LengthOverall ?? 0) * 300;
            if (boat.Displacement >= minDisplacement) blueWaterScore += 15;
            else if (boat.Displacement >= minDisplacement * 0.8m) blueWaterScore += 10;
        }

        if (boat.WaterCapacity.HasValue)
        {
            totalPossibleScore += 15;
            if (boat.WaterCapacity >= 100) blueWaterScore += 15;
            else if (boat.WaterCapacity >= 60) blueWaterScore += 10;
            else if (boat.WaterCapacity >= 40) blueWaterScore += 5;
        }

        if (boat.FuelCapacity.HasValue)
        {
            totalPossibleScore += 10;
            if (boat.FuelCapacity >= 50) blueWaterScore += 10;
            else if (boat.FuelCapacity >= 25) blueWaterScore += 7;
            else if (boat.FuelCapacity >= 15) blueWaterScore += 5;
        }

        if (!string.IsNullOrEmpty(boat.HullMaterial))
        {
            totalPossibleScore += 10;
            var material = boat.HullMaterial.ToLower();
            if (material.Contains("steel") || material.Contains("aluminum")) blueWaterScore += 10;
            else if (material.Contains("fiberglass") || material.Contains("composite")) blueWaterScore += 8;
            else if (material.Contains("wood")) blueWaterScore += 6;
        }

        if (!string.IsNullOrEmpty(boat.KeelType))
        {
            totalPossibleScore += 10;
            var keel = boat.KeelType.ToLower();
            if (keel.Contains("full")) blueWaterScore += 10;
            else if (keel.Contains("fin") && keel.Contains("skeg")) blueWaterScore += 9;
            else if (keel.Contains("fin")) blueWaterScore += 7;
            else if (keel.Contains("wing") || keel.Contains("bulb")) blueWaterScore += 8;
        }

        if (boat.EngineHorsepower.HasValue)
        {
            totalPossibleScore += 10;
            var hpPerFoot = boat.LengthOverall.HasValue && boat.LengthOverall > 0
                ? boat.EngineHorsepower.Value / boat.LengthOverall.Value
                : 0;

            if (hpPerFoot >= 2.5m) blueWaterScore += 10;
            else if (hpPerFoot >= 2.0m) blueWaterScore += 8;
            else if (hpPerFoot >= 1.5m) blueWaterScore += 6;
        }

        if (totalPossibleScore < 50) return false;

        var percentageScore = totalPossibleScore > 0 ? (double)blueWaterScore / totalPossibleScore : 0;
        return percentageScore >= 0.70;
    }

    public static string BuildBoatQueryText(BoatListing boat)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(boat.Make)) parts.Add($"Make: {boat.Make}");
        if (!string.IsNullOrEmpty(boat.Model)) parts.Add($"Model: {boat.Model}");
        if (boat.Year.HasValue && boat.Year > 0) parts.Add($"Year: {boat.Year}");
        if (!string.IsNullOrEmpty(boat.BoatType)) parts.Add($"Type: {boat.BoatType}");
        if (!string.IsNullOrEmpty(boat.City) || !string.IsNullOrEmpty(boat.State))
            parts.Add($"Location: {boat.City} {boat.State}");
        if (boat.LengthOverall.HasValue && boat.LengthOverall > 0) parts.Add($"Length: {boat.LengthOverall}ft");
        if (!string.IsNullOrEmpty(boat.HullMaterial)) parts.Add($"Hull: {boat.HullMaterial}");
        if (!string.IsNullOrEmpty(boat.RigType)) parts.Add($"Rig: {boat.RigType}");
        if (!string.IsNullOrEmpty(boat.Description))
            parts.Add($"Description: {boat.Description[..Math.Min(boat.Description.Length, 300)]}");
        return string.Join(" ", parts);
    }

    public static decimal GetMedian(List<decimal> values)
    {
        if (!values.Any()) return 0;

        var sorted = values.OrderBy(x => x).ToList();
        var count = sorted.Count;

        if (count % 2 == 0)
        {
            return (sorted[count / 2 - 1] + sorted[count / 2]) / 2;
        }
        else
        {
            return sorted[count / 2];
        }
    }
}
