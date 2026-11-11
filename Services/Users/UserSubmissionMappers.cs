using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Models;
using SailNexus.Models.Listings;
using SailNexus.Utilities;

namespace SailNexus.Services.Users;

/// <summary>
/// Shared entity → DTO mappers for the user-submission service family.
/// Lives at the namespace as an internal static helper rather than a
/// DI-registered service (T-0688 Wave A/B/C convention — pure-function
/// mappers stay static). All four submission services share these
/// projections so a listing returned by the listing-CRUD path and a
/// listing returned in a pending-moderation queue go through the same
/// shape.
/// </summary>
internal static class UserSubmissionMappers
{
    public static BoatListingDto MapToListingDto(BoatListing listing)
    {
        return new BoatListingDto
        {
            Id = listing.Id,
            Title = listing.Title,
            Price = listing.Price,
            Make = listing.Make,
            Model = listing.Model,
            Year = listing.Year,

            // Dimensions and specs
            LengthOverall = listing.LengthOverall,
            Beam = listing.Beam,
            Draft = listing.Draft,
            Displacement = listing.Displacement,
            HullMaterial = listing.HullMaterial,
            HullConfiguration = listing.HullConfiguration,
            RigType = listing.RigType,
            KeelType = listing.KeelType,

            // Engine
            EngineMake = listing.EngineMake,
            EngineModel = listing.EngineModel,
            EngineHorsepower = listing.EngineHorsepower,
            EngineYear = listing.EngineYear,
            EngineHours = listing.EngineHours,
            EngineType = listing.EngineType,

            // Accommodations
            Cabins = listing.Cabins,
            Berths = listing.Berths,
            Heads = listing.Heads,

            // Capacities
            FuelCapacity = listing.FuelCapacity,
            WaterCapacity = listing.WaterCapacity,
            HoldingCapacity = listing.HoldingTankCapacity,

            // Location
            City = listing.City,
            State = listing.State,
            Country = listing.Country,
            Latitude = listing.Latitude,
            Longitude = listing.Longitude,
            MarinaId = listing.MarinaId,

            // Equipment
            Equipment = listing.Equipment,
            Electronics = listing.Electronics,
            Safety = listing.Safety,

            // Contact/Seller
            ContactName = listing.ContactName,
            ContactEmail = listing.ContactEmail,
            ContactPhone = listing.ContactPhone,
            ShowContactPublicly = listing.ShowContactPublicly,
            SellerType = listing.SellerType?.ToString(),

            // Listing details
            MainImageUrl = listing.MainImageUrl,
            Description = listing.Description,
            Condition = listing.Condition,
            BoatId = listing.BoatId,
            DealScore = listing.DealScore,
            IsActive = listing.IsActive,
            Source = listing.Source ?? "User Submitted",
            SourceUrl = listing.SourceUrl ?? string.Empty,
            DateAdded = listing.FirstSeenDate,
            DateUpdated = listing.LastUpdatedDate,

            // Images
            Images = listing.Images?.Select(img => new BoatImageDto
            {
                Id = img.Id,
                BoatId = img.BoatListingId,
                Url = img.Url,
                ContentUrl = img.ContentUrl,
                LocalPath = img.StoragePath,
                IsPrimary = img.IsPrimary,
                DisplayOrder = img.DisplayOrder,
                AltText = img.AltText
            }).OrderBy(i => i.DisplayOrder).ToList() ?? new List<BoatImageDto>(),

            // Submission tracking
            SubmissionStatus = listing.SubmissionStatus,
            IsUserSubmitted = listing.IsUserSubmitted,
            ModerationNotes = listing.ModerationNotes
        };
    }

    public static BoatDto MapToBoatDto(Boat boat)
    {
        var primaryImage = boat.Images?.FirstOrDefault(i => i.IsPrimary) ?? boat.Images?.FirstOrDefault();

        return new BoatDto
        {
            Id = boat.Id,
            Make = boat.Make,
            Model = boat.Model,
            YearIntroduced = boat.YearIntroduced,
            YearDiscontinued = boat.YearDiscontinued,

            // Dimensions
            LengthOverall = boat.LengthOverall,
            LengthWaterline = boat.LengthWaterline,
            Beam = boat.Beam,
            Draft = boat.Draft,
            DraftMinimum = boat.DraftMinimum,
            DraftMaximum = boat.DraftMaximum,

            // Weight
            Displacement = boat.Displacement,
            Ballast = boat.Ballast,
            BallastType = boat.BallastType,

            // Hull & Configuration
            HullType = boat.HullType,
            HullTypeDetailed = boat.HullTypeDetailed,
            HullMaterial = boat.HullMaterial,
            HullConfiguration = boat.HullConfiguration,
            ConstructionMethod = boat.ConstructionMethod,
            KeelType = boat.KeelType,
            KeelOptions = boat.KeelOptions,

            // Rig & Sail
            RigType = boat.RigType,
            RiggingTypeDetailed = boat.RiggingTypeDetailed,
            SailArea = boat.SailArea,
            SailAreaReported = boat.SailAreaReported,
            SailAreaMain = boat.SailAreaMain,
            SailAreaJib = boat.SailAreaJib,
            SailAreaTotal = boat.SailAreaTotal,
            SailAreaSpinnaker = boat.SailAreaSpinnaker,
            MastHeight = boat.MastHeight,

            // Engine
            Engine = boat.Engine,
            EngineType = boat.EngineStandard,
            EngineHP = boat.EngineHP,
            EngineStandard = boat.EngineStandard,
            EngineMakeModel = boat.EngineMakeModel,
            EngineHorsepowerStandard = boat.EngineHorsepowerStandard,
            EngineFuelType = boat.EngineFuelType,
            EngineOptions = boat.EngineOptions,

            // Accommodations
            Berths = boat.Berths,
            Cabins = boat.Cabins,
            Heads = boat.Heads,
            Showers = boat.Showers,
            GalleyType = boat.GalleyType,
            InteriorLayout = boat.InteriorLayout,

            // Capacities
            FuelCapacity = boat.FuelCapacity,
            WaterCapacity = boat.WaterCapacity,
            HoldingCapacity = boat.HoldingTankCapacity,
            HoldingTankCapacity = boat.HoldingTankCapacity,

            // Performance
            ComfortRatio = boat.ComfortRatio,
            CapsizeScreeningFormula = boat.CapsizeScreeningFormula,
            DisplacementLengthRatio = boat.DisplacementLengthRatio,
            SailAreaDisplacementRatio = boat.SailAreaDisplacementRatio,
            HullSpeed = boat.HullSpeed,
            MaxSpeed = boat.MaxSpeed,
            CruisingSpeed = boat.CruisingSpeed,
            MotorRange = boat.MotorRange,
            PHRFRating = boat.PHRFRating,

            // Design
            Designer = boat.Designer,
            DesignerFull = boat.DesignerFull,
            Builder = boat.Builder,
            BuilderHistory = boat.BuilderHistory,
            BuildQuality = boat.BuildQuality,
            UnitsBuilt = boat.UnitsBuilt,

            // Classification
            Category = boat.Category,
            BoatType = boat.BoatType,
            IntendedUse = boat.IntendedUse,
            CECategory = boat.CECategory,

            // External References
            SailboatDataUrl = boat.SailboatDataUrl,
            WikipediaUrl = boat.WikipediaUrl,
            OfficialWebsite = boat.OfficialWebsite,

            // Notes & History
            HistoricalNotes = boat.HistoricalNotes,
            Notes = boat.Notes,

            // Images
            PrimaryImageUrl = primaryImage?.Url,
            Images = boat.Images?.Select(img => new BoatImageDto
            {
                Id = img.Id,
                Url = img.Url,
                ContentUrl = img.ContentUrl,
                Caption = img.AltText,
                IsPrimary = img.IsPrimary,
                DisplayOrder = img.DisplayOrder
            }).OrderBy(i => i.DisplayOrder).ToList() ?? new List<BoatImageDto>(),

            // Metadata
            IsActive = boat.IsActive,
            CreatedDate = boat.CreatedDate,
            LastUpdatedDate = boat.LastUpdatedDate,
            SubmissionStatus = boat.SubmissionStatus,
            IsUserSubmitted = boat.IsUserSubmitted,
            ModerationNotes = boat.ModerationNotes
        };
    }

    public static BoatModelSuggestionDto MapToSuggestionDto(Boat boat, decimal confidence, string method, string? reason, BoatMatchingInput input)
    {
        var normalizedMake = BoatDataNormalizer.NormalizeMake(input.Make);
        var normalizationNote = !string.Equals(input.Make, normalizedMake, StringComparison.OrdinalIgnoreCase)
            ? $"'{input.Make}' → '{normalizedMake}'"
            : null;

        var primaryImage = boat.Images?.FirstOrDefault(i => i.IsPrimary) ?? boat.Images?.FirstOrDefault();

        return new BoatModelSuggestionDto
        {
            BoatId = boat.Id,
            Make = boat.Make,
            Model = boat.Model,
            FullName = boat.FullName,
            ConfidenceScore = confidence,
            MatchMethod = method,
            MatchReason = reason,
            NormalizationNote = normalizationNote,
            LengthOverall = boat.LengthOverall,
            YearIntroduced = boat.YearIntroduced,
            YearDiscontinued = boat.YearDiscontinued,
            Designer = boat.Designer ?? boat.DesignerFull,
            PrimaryImageUrl = primaryImage?.Url,
            RigType = boat.RigType,
            HullType = boat.HullType
        };
    }
}
