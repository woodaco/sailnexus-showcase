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

    public double CalculateExtractionQuality(ExtractedListingData data)
    {
        // Define required and optional fields with their weights
        double score = 0;

        // Required fields (65% of score)
        if (!string.IsNullOrWhiteSpace(data.Title) && data.Title != "Unknown") score += 0.15;
        if (data.Price.HasValue && data.Price > 0) score += 0.15;
        if (!string.IsNullOrWhiteSpace(data.Make) && data.Make != "Unknown") score += 0.10;
        if (!string.IsNullOrWhiteSpace(data.Model) && data.Model != "Unknown") score += 0.10;
        if (data.Year.HasValue && data.Year > 1900) score += 0.10;
        if (!string.IsNullOrWhiteSpace(data.SourceUrl)) score += 0.05;

        // Optional fields (35% of score)
        if (data.LengthOverall.HasValue && data.LengthOverall > 0) score += 0.05;
        if (!string.IsNullOrWhiteSpace(data.City) || !string.IsNullOrWhiteSpace(data.State)) score += 0.05;
        if (!string.IsNullOrWhiteSpace(data.Description)) score += 0.05;
        if (!string.IsNullOrWhiteSpace(data.Condition)) score += 0.05;
        if (!string.IsNullOrWhiteSpace(data.HullMaterial)) score += 0.03;
        if (!string.IsNullOrWhiteSpace(data.EngineType)) score += 0.03;
        if (data.Images != null && data.Images.Any()) score += 0.05;
        if (!string.IsNullOrWhiteSpace(data.Country)) score += 0.02;
        if (data.Beam.HasValue && data.Beam > 0) score += 0.02;
        if (!string.IsNullOrWhiteSpace(data.Designer)) score += 0.01;
        if (!string.IsNullOrWhiteSpace(data.EngineModel)) score += 0.01;
        if (data.Latitude.HasValue && data.Longitude.HasValue) score += 0.02;

        // Ensure score is in valid range
        return Math.Min(1.0, Math.Max(0.0, score));
    }

    public string GetQualityLevel(double qualityScore)
    {
        return qualityScore >= 0.9 ? "EXCELLENT"
            : qualityScore >= 0.7 ? "GOOD"
            : qualityScore >= 0.5 ? "ACCEPTABLE"
            : "POOR";
    }

    public List<ExtractedListingData> DeduplicateListingsByUrl(
        List<ExtractedListingData> listings,
        string sourceUrl)
    {
        var processedUrls = new HashSet<string>();
        var uniqueListings = new List<ExtractedListingData>();

        foreach (var listing in listings)
        {
            var listingUrlRaw = listing.GetEffectiveSourceUrl() ?? sourceUrl;
            var listingUrl = NormalizeListingUrl(listingUrlRaw);

            if (!processedUrls.Contains(listingUrl))
            {
                processedUrls.Add(listingUrl);
                uniqueListings.Add(listing);
            }
            else
            {
                _logger.LogDebug("Skipping duplicate URL: {Url}", listingUrl);
            }
        }

        _logger.LogInformation("After deduplication: {Original} -> {Unique} listings", listings.Count, uniqueListings.Count);
        return uniqueListings;
    }

}
