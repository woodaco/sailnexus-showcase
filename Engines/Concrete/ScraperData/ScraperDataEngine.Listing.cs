using SailNexus.Engines.Abstract;
using SailNexus.DTOs.Scrapers;
using SailNexus.Infrastructure;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Services.Extraction;
using SailNexus.Utilities;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SailNexus.Engines.Concrete;

public partial class ScraperDataEngine
{

    public BoatMatchingInput BuildMatchingInputFromListing(BoatListing listing)
    {
        return new BoatMatchingInput
        {
            Make = listing.Make ?? "",
            Model = listing.Model ?? "",
            Year = listing.Year,
            LengthOverall = listing.LengthOverall > 0 ? listing.LengthOverall : null,
            Beam = listing.Beam > 0 ? listing.Beam : null,
            Draft = listing.Draft > 0 ? listing.Draft : null,
            Displacement = listing.Displacement > 0 ? listing.Displacement : null,
            HullMaterial = listing.HullMaterial,
            RigType = listing.RigType,
            KeelType = listing.KeelType,
            Description = listing.Description,
            SourceUrl = listing.SourceUrl,
            Source = listing.Source,
            OriginalMake = listing.Make,
            OriginalModel = listing.Model
        };
    }

    public void UpdateExistingListing(BoatListing existing, BoatListing updated)
    {
        // Always-update fields (may change between scrapes)
        existing.Price = updated.Price > 0 ? updated.Price : existing.Price;
        existing.Description = !string.IsNullOrEmpty(updated.Description) ? updated.Description : existing.Description;
        var normalizedCondition = BoatDataNormalizer.NormalizeCondition(updated.Condition);
        existing.Condition = normalizedCondition ?? existing.Condition;
        existing.BrokerName = !string.IsNullOrEmpty(updated.BrokerName) ? updated.BrokerName : existing.BrokerName;
        existing.BrokerPhone = !string.IsNullOrEmpty(updated.BrokerPhone) ? updated.BrokerPhone : existing.BrokerPhone;
        existing.BrokerEmail = !string.IsNullOrEmpty(updated.BrokerEmail) ? updated.BrokerEmail : existing.BrokerEmail;
        existing.MainImageUrl = !string.IsNullOrEmpty(updated.MainImageUrl) ? updated.MainImageUrl : existing.MainImageUrl;

        // Update images if the new scrape provides them
        if (updated.Images != null && updated.Images.Any())
        {
            if (existing.Images != null)
            {
                existing.Images.Clear();
            }
            else
            {
                existing.Images = new List<ListingImage>();
            }
            foreach (var image in updated.Images)
            {
                image.BoatListingId = existing.Id;
                existing.Images.Add(image);
            }
        }

        existing.Equipment = updated.Equipment is { Count: > 0 } ? updated.Equipment : existing.Equipment;
        existing.Electronics = updated.Electronics is { Count: > 0 } ? updated.Electronics : existing.Electronics;
        existing.Safety = updated.Safety is { Count: > 0 } ? updated.Safety : existing.Safety;

        // Engine hours always takes latest reading
        if (updated.EngineHours.HasValue)
            existing.EngineHours = updated.EngineHours;

        // Fill-in-gaps: only set if existing is null/empty
        // Location
        if (!string.IsNullOrEmpty(updated.City) && string.IsNullOrEmpty(existing.City))
            existing.City = updated.City;
        if (!string.IsNullOrEmpty(updated.State) && string.IsNullOrEmpty(existing.State))
            existing.State = updated.State;
        if (!string.IsNullOrEmpty(updated.Country) && string.IsNullOrEmpty(existing.Country))
            existing.Country = updated.Country;
        if (updated.Latitude.HasValue && !existing.Latitude.HasValue)
            existing.Latitude = updated.Latitude;
        if (updated.Longitude.HasValue && !existing.Longitude.HasValue)
            existing.Longitude = updated.Longitude;

        // Engine details
        if (!string.IsNullOrEmpty(updated.EngineType) && string.IsNullOrEmpty(existing.EngineType))
            existing.EngineType = updated.EngineType;
        if (!string.IsNullOrEmpty(updated.EngineMake) && string.IsNullOrEmpty(existing.EngineMake))
            existing.EngineMake = updated.EngineMake;
        if (!string.IsNullOrEmpty(updated.EngineModel) && string.IsNullOrEmpty(existing.EngineModel))
            existing.EngineModel = updated.EngineModel;
        if (updated.EngineHorsepower.HasValue && !existing.EngineHorsepower.HasValue)
            existing.EngineHorsepower = updated.EngineHorsepower;
        if (updated.EngineYear.HasValue && !existing.EngineYear.HasValue)
            existing.EngineYear = updated.EngineYear;

        // Construction
        if (!string.IsNullOrEmpty(updated.HullMaterial) && string.IsNullOrEmpty(existing.HullMaterial))
            existing.HullMaterial = updated.HullMaterial;
        if (!string.IsNullOrEmpty(updated.HullConfiguration) && string.IsNullOrEmpty(existing.HullConfiguration))
            existing.HullConfiguration = updated.HullConfiguration;
        if (!string.IsNullOrEmpty(updated.KeelType) && string.IsNullOrEmpty(existing.KeelType))
            existing.KeelType = updated.KeelType;
        if (!string.IsNullOrEmpty(updated.RigType) && string.IsNullOrEmpty(existing.RigType))
            existing.RigType = updated.RigType;

        // Accommodations
        if (updated.Berths.HasValue && !existing.Berths.HasValue)
            existing.Berths = updated.Berths;
        if (updated.Heads.HasValue && !existing.Heads.HasValue)
            existing.Heads = updated.Heads;
        if (updated.Cabins.HasValue && !existing.Cabins.HasValue)
            existing.Cabins = updated.Cabins;

        // Capacities
        if (updated.FuelCapacity.HasValue && !existing.FuelCapacity.HasValue)
            existing.FuelCapacity = updated.FuelCapacity;
        if (updated.WaterCapacity.HasValue && !existing.WaterCapacity.HasValue)
            existing.WaterCapacity = updated.WaterCapacity;
        if (updated.HoldingTankCapacity.HasValue && !existing.HoldingTankCapacity.HasValue)
            existing.HoldingTankCapacity = updated.HoldingTankCapacity;

        // Sail details
        if (updated.TotalSailArea.HasValue && !existing.TotalSailArea.HasValue)
            existing.TotalSailArea = updated.TotalSailArea;
        if (updated.MainsailArea.HasValue && !existing.MainsailArea.HasValue)
            existing.MainsailArea = updated.MainsailArea;
        if (updated.JibArea.HasValue && !existing.JibArea.HasValue)
            existing.JibArea = updated.JibArea;

        // Other fields
        if (!string.IsNullOrEmpty(updated.Designer) && string.IsNullOrEmpty(existing.Designer))
            existing.Designer = updated.Designer;
        if (!string.IsNullOrEmpty(updated.BrokerCompany) && string.IsNullOrEmpty(existing.BrokerCompany))
            existing.BrokerCompany = updated.BrokerCompany;
        if (!string.IsNullOrEmpty(updated.BoatType) && string.IsNullOrEmpty(existing.BoatType))
            existing.BoatType = updated.BoatType;
        if (updated.SellerType.HasValue && !existing.SellerType.HasValue)
            existing.SellerType = updated.SellerType;

        // Update confidence score if new data has higher confidence
        if (updated.ConfidenceScore > existing.ConfidenceScore)
        {
            existing.ConfidenceScore = updated.ConfidenceScore;
        }

        // Always mark as active since we just saw it and update last seen
        existing.IsActive = true;
        existing.LastSeenDate = DateTime.UtcNow;
        existing.LastUpdatedDate = DateTime.UtcNow;
    }
}
