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

    public ExtractedListingData? ParseExtractedContent(Dictionary<string, object> extractedContent)
    {
        if (extractedContent == null || extractedContent.Count == 0)
        {
            _logger.LogWarning("Extracted content is null or empty");
            return null;
        }

        try
        {
            // Convert Dictionary<string, object> to JsonElement for reuse of existing conversion logic
            var jsonString = JsonSerializer.Serialize(extractedContent);
            var jsonElement = JsonSerializer.Deserialize<JsonElement>(jsonString);

            return ConvertJsonElementToExtractedListing(jsonElement);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse extracted content dictionary");
            return null;
        }
    }

    public BoatListing ConvertToBoatListing(
        ExtractedListingData data,
        string sourceUrl,
        CrawlMediaCollection? mediaData = null,
        CrawlLinksCollection? linksData = null)
    {
        _logger.LogInformation("Converting comprehensive data to BoatListing entity (PURE CONVERSION - no DB operations)");

        // Normalize URL early so URL-based duplicate checks are resilient to tracking params, fragments, etc.
        var normalizedSourceUrl = NormalizeListingUrl(data.GetEffectiveSourceUrl() ?? sourceUrl);

        var make = data.Make ?? "Unknown";
        var model = data.Model ?? "Unknown";

        // NOTE: Boat matching is NOT done here - this is PURE data conversion
        // Matching is performed separately in the manager during the save phase

        // Try to extract length from various sources if not provided directly
        var lengthOverall = data.LengthOverall ?? 0;
        if (lengthOverall == 0)
        {
            // Try to extract from title (e.g., "1991 Tripp 36", "Hunter 27", "Catalina 30 Tall Rig")
            lengthOverall = ExtractLengthFromText(data.Title, model) ?? 0;

            // If still not found, try the model name itself
            if (lengthOverall == 0)
            {
                lengthOverall = ExtractLengthFromModel(model) ?? 0;
            }

            // Last resort: try description
            if (lengthOverall == 0 && !string.IsNullOrWhiteSpace(data.Description))
            {
                lengthOverall = ExtractLengthFromDescription(data.Description) ?? 0;
            }

            if (lengthOverall > 0)
            {
                _logger.LogInformation("Extracted length {Length}ft from title/model/description for {Title}",
                    lengthOverall, data.Title);
            }
        }

        var listing = new BoatListing
        {
            // Required fields
            Title = data.Title ?? "Unknown",
            SourceUrl = normalizedSourceUrl,
            NormalizedSourceUrl = normalizedSourceUrl,
            Source = data.Source ?? GetSourceNameFromUrl(normalizedSourceUrl),
            Make = make,
            Model = model,

            // BoatId is NOT set here - matching happens in the manager
            BoatId = null,

            // Basic details
            ExternalListingId = data.ExternalListingId,
            Year = data.Year,
            Price = data.Price ?? 0,
            LengthOverall = lengthOverall,

            // Physical specifications
            Beam = data.Beam,
            Draft = data.Draft,
            Displacement = data.Displacement,

            // Engine details
            EngineType = data.EngineType,
            EngineMake = data.EngineMake,
            EngineModel = data.EngineModel,
            EngineHorsepower = data.EngineHorsepower,
            EngineYear = data.EngineYear,
            EngineHours = data.EngineHours,

            // Hull and construction details
            HullMaterial = data.HullMaterial,
            HullConfiguration = data.HullConfiguration,
            KeelType = data.KeelType,

            // Sail details
            RigType = data.RigType,
            TotalSailArea = data.TotalSailArea,
            MainsailArea = data.MainsailArea,
            JibArea = data.JibArea,

            // Accommodations
            Berths = data.Berths,
            Heads = data.Heads,
            Cabins = data.Cabins,

            // Capacities
            FuelCapacity = data.FuelCapacity,
            WaterCapacity = data.WaterCapacity,
            HoldingTankCapacity = data.HoldingTankCapacity,

            // Location details
            City = data.City,
            State = data.State,
            Country = data.Country,
            Latitude = data.Latitude,
            Longitude = data.Longitude,

            // Condition and features
            Condition = BoatDataNormalizer.NormalizeCondition(data.Condition),
            Equipment = data.Equipment,
            Electronics = data.Electronics,
            Safety = data.Safety,

            // Broker/seller information
            BrokerName = data.BrokerName,
            BrokerCompany = data.BrokerCompany,
            BrokerPhone = data.BrokerPhone,
            BrokerEmail = data.BrokerEmail,

            // Content and description
            Description = data.Description,
            MainImageUrl = data.MainImageUrl,

            // Additional fields
            BoatType = data.BoatType,
            SellerType = EnumExtensions.TryParseInsensitive<SellerType>(NormalizeSellerType(data.SellerType), out var sellerType) ? sellerType : null,
            Surveyor = data.Surveyor,
            LastSurveyDate = data.LastSurveyDate,
            Designer = data.Designer,

            // Metadata and system fields
            IsActive = true,
            IsDeleted = false,
            ConfidenceScore = data.ConfidenceScore ?? 0.8m,
            FirstSeenDate = DateTime.UtcNow,
            LastSeenDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow
        };

        // Fallback: SellerName -> BrokerName
        if (string.IsNullOrEmpty(listing.BrokerName) && !string.IsNullOrEmpty(data.SellerName))
            listing.BrokerName = data.SellerName;

        // Fallback: TotalPower -> EngineHorsepower
        if (!listing.EngineHorsepower.HasValue && data.TotalPower.HasValue)
            listing.EngineHorsepower = data.TotalPower;

        // Fallback: FuelType -> EngineType
        if (string.IsNullOrEmpty(listing.EngineType) && !string.IsNullOrEmpty(data.FuelType))
            listing.EngineType = data.FuelType;

        // Fallback: BoatClass -> HullConfiguration
        if (string.IsNullOrEmpty(listing.HullConfiguration) && !string.IsNullOrEmpty(data.BoatClass))
            listing.HullConfiguration = data.BoatClass;

        // Fallback: SafetyEquipment -> Safety
        if ((listing.Safety == null || listing.Safety.Count == 0) && data.SafetyEquipment is { Count: > 0 })
            listing.Safety = data.SafetyEquipment;

        // Parse combined location string into City/State if individual fields are empty
        if (string.IsNullOrEmpty(listing.City) && string.IsNullOrEmpty(listing.State)
            && !string.IsNullOrEmpty(data.Location))
        {
            ParseLocationString(data.Location, listing);
        }

        // Parse engine_info text into structured fields as fallback
        if (!string.IsNullOrEmpty(data.EngineInfo))
            ParseEngineInfoFallback(data.EngineInfo, listing);

        // Log mapped data for validation
        _logger.LogInformation("COMPREHENSIVE DATA MAPPING COMPLETED:");
        _logger.LogInformation("  Basic: {Title} - {Year} {Make} {Model}", listing.Title, listing.Year, listing.Make, listing.Model);
        _logger.LogInformation("  Price: ${Price:N2}", listing.Price);
        _logger.LogInformation("  Dimensions: {Length}' x {Beam}' x {Draft}' draft", listing.LengthOverall, listing.Beam, listing.Draft);

        // Handle images - prioritize structured Crawl4AI media data over data.Images
        if (mediaData != null && mediaData.Images.Any())
        {
            _logger.LogInformation("Using structured Crawl4AI media data: {ImageCount} images found", mediaData.Images.Count);

            var imagesList = new List<ListingImage>();

            for (int index = 0; index < mediaData.Images.Count; index++)
            {
                var imgData = mediaData.Images[index];

                if (!string.IsNullOrWhiteSpace(imgData.Src))
                {
                    var image = new ListingImage
                    {
                        Url = TruncateString(imgData.Src, 500) ?? string.Empty,
                        AltText = TruncateString(imgData.Alt, 200),
                        IsPrimary = index == 0,
                        DisplayOrder = index,
                        Width = imgData.Width,
                        Height = imgData.Height,
                        SizeInBytes = imgData.Size,
                        FileFormat = TruncateString(imgData.Format, 10),
                        ImageType = TruncateString(DetermineImageType(imgData.Alt, imgData.Title, imgData.Desc), 50),
                        BoatListing = listing,
                        CreatedDate = DateTime.UtcNow,
                        IsActive = true
                    };
                    imagesList.Add(image);
                }
            }

            listing.Images = imagesList;

            if (listing.Images.Any())
            {
                listing.MainImageUrl = listing.Images.First().Url;
            }
        }
        else if (data.Images != null && data.Images.Any())
        {
            _logger.LogDebug("Using images from ExtractedListingData: {ImageCount} images", data.Images.Count);

            listing.Images = data.Images.Select((url, index) => new ListingImage
            {
                Url = url,
                IsPrimary = index == 0,
                DisplayOrder = index,
                BoatListing = listing,
                CreatedDate = DateTime.UtcNow,
                IsActive = true
            }).ToList();

            if (listing.Images.Any())
            {
                listing.MainImageUrl = listing.Images.First().Url;
            }
        }

        _logger.LogInformation("Conversion complete for {Make} {Model} - BoatId will be set during save phase",
            listing.Make, listing.Model);

        return listing;
    }

    public ExtractedListingData? ValidateAndCleanListingData(ExtractedListingData data)
    {
        if (data == null)
            return null;

        // Basic validation - ensure we have required fields
        if (string.IsNullOrWhiteSpace(data.Title))
        {
            _logger.LogDebug("Skipping listing with missing title");
            return null;
        }

        // Validate for suspicious/fake listings
        // Check for unrealistic prices
        if (data.Price.HasValue && (data.Price.Value < 1000 || data.Price.Value > 50000000))
        {
            _logger.LogWarning("Suspicious price detected: ${Price} for {Title} - skipping", data.Price.Value, data.Title);
            return null;
        }

        // Check for unrealistic years
        if (data.Year.HasValue && (data.Year.Value < 1900 || data.Year.Value > DateTime.UtcNow.Year + 2))
        {
            _logger.LogWarning("Suspicious year detected: {Year} for {Title} - skipping", data.Year.Value, data.Title);
            return null;
        }

        // Check for unrealistic boat lengths
        if (data.LengthOverall.HasValue && (data.LengthOverall.Value < 10 || data.LengthOverall.Value > 500))
        {
            _logger.LogWarning("Suspicious length detected: {Length}ft for {Title} - skipping", data.LengthOverall.Value, data.Title);
            return null;
        }

        // Try to extract make/model from title if either is missing
        if ((string.IsNullOrWhiteSpace(data.Make) || string.IsNullOrWhiteSpace(data.Model))
            && !string.IsNullOrWhiteSpace(data.Title))
        {
            TryExtractMakeModelFromTitle(data);
        }

        // Only reject if BOTH make and model are missing
        if (string.IsNullOrWhiteSpace(data.Make) && string.IsNullOrWhiteSpace(data.Model))
        {
            _logger.LogWarning("Missing both make and model for {Title} - skipping", data.Title);
            return null;
        }

        // Create a cleaned copy of the data
        var cleanedData = data.Clone();

        // T-0425: normalize Make/Model case at extraction-time so 'CAL'/'Cal' collapse
        // into a single canonical manufacturer (curated alias map + title-case fallback).
        if (!string.IsNullOrWhiteSpace(cleanedData.Make))
            cleanedData.Make = BoatDataNormalizer.NormalizeMake(cleanedData.Make);
        if (!string.IsNullOrWhiteSpace(cleanedData.Model))
            cleanedData.Model = BoatDataNormalizer.NormalizeModel(cleanedData.Model);

        // Truncate suspiciously long titles
        if (cleanedData.Title != null && cleanedData.Title.Length > 200)
        {
            _logger.LogWarning("Suspiciously long title for {Title} - truncating", cleanedData.Title);
            cleanedData.Title = cleanedData.Title.Substring(0, 200);
        }

        return cleanedData;
    }

}
