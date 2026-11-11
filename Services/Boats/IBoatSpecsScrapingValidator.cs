using SailNexus.Models.Listings;

namespace SailNexus.Services.Boats;

/// <summary>
/// Narrow service for validating scraped boat-specs data against an optional
/// existing Boat row. Extracted from the former IBoatScrapingService god
/// interface in T-0688.
/// </summary>
public interface IBoatSpecsScrapingValidator
{
    /// <summary>
    /// Validate a scraped result against an optional existing Boat — returns
    /// per-field validation, errors, warnings, and an overall confidence score.
    /// </summary>
    Task<ScrapingValidationResult> ValidateScrapedDataAsync(BoatSpecsScrapingResult scrapedData, Boat? existingBoat = null);
}
