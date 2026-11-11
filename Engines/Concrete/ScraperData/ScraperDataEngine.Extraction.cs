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

    public ScraperDataExtractionResult ExtractListingsFromCrawlResult(CrawlResultDto crawlResult)
    {
        var result = new ScraperDataExtractionResult
        {
            MediaData = CrawlDataConverter.ToMediaCollection(crawlResult.Media),
            LinksData = CrawlDataConverter.ToLinksCollection(crawlResult.Links)
        };

        try
        {
            _logger.LogInformation("=== STARTING COMPREHENSIVE CRAWL4AI RESULT EXTRACTION ===");
            _logger.LogInformation("Source URL: {SourceUrl}", crawlResult.Url);
            _logger.LogInformation("Success: {Success}", crawlResult.Success);

            if (!crawlResult.Success)
            {
                result.Success = false;
                result.Errors.Add($"Crawl4AI reported failure: {crawlResult.ErrorMessage}");
                _logger.LogWarning("Crawl4AI reported failure: {Error}", crawlResult.ErrorMessage);
                return result;
            }

            // Log rich structured data availability
            _logger.LogInformation("STRUCTURED DATA ANALYSIS:");
            _logger.LogInformation("  Media Images: {ImageCount}", result.MediaData?.Images.Count ?? 0);
            _logger.LogInformation("  Media Videos: {VideoCount}", result.MediaData?.Videos.Count ?? 0);
            _logger.LogInformation("  Links Internal: {InternalCount}", result.LinksData?.Internal.Count ?? 0);
            _logger.LogInformation("  Links External: {ExternalCount}", result.LinksData?.External.Count ?? 0);
            _logger.LogInformation("  Has Metadata: {HasMetadata}", crawlResult.Metadata != null);
            _logger.LogInformation("  Raw LLM Content: {HasContent}", !string.IsNullOrEmpty(crawlResult.ExtractedContent));

            // Process structured data - prioritize parsed ExtractedContent JSON over raw string
            List<ExtractedListingData>? listingsData = null;

            // First try to parse ExtractedContent as JSON if it contains structured data
            if (!string.IsNullOrWhiteSpace(crawlResult.ExtractedContent))
            {
                _logger.LogInformation("RAW EXTRACTED CONTENT LENGTH: {Length} characters", crawlResult.ExtractedContent.Length);

                result.RawDataSample = crawlResult.ExtractedContent.Length > 500
                    ? crawlResult.ExtractedContent.Substring(0, 500) + "..."
                    : crawlResult.ExtractedContent;

                try
                {
                    // Try to parse ExtractedContent as JSON
                    var extractedJson = JsonSerializer.Deserialize<JsonElement>(crawlResult.ExtractedContent);
                    _logger.LogInformation("JSON PARSE SUCCESS - Type: {JsonType}", extractedJson.ValueKind);

                    if (extractedJson.ValueKind == JsonValueKind.Array)
                    {
                        _logger.LogInformation("PROCESSING JSON ARRAY with {ArrayLength} items", extractedJson.GetArrayLength());
                        listingsData = new List<ExtractedListingData>();

                        foreach (var item in extractedJson.EnumerateArray())
                        {
                            if (item.ValueKind == JsonValueKind.Object)
                            {
                                var listing = ConvertJsonElementToExtractedListing(item);
                                if (listing != null)
                                {
                                    listingsData.Add(listing);
                                }
                            }
                        }
                        _logger.LogInformation("Parsed ExtractedContent as JSON array with {Count} listings", listingsData.Count);
                    }
                    else if (extractedJson.ValueKind == JsonValueKind.Object)
                    {
                        // Object that might contain listings or be a single listing
                        var listing = ConvertJsonElementToExtractedListing(extractedJson);
                        if (listing != null && listing.HasMinimumRequiredData())
                        {
                            listingsData = new List<ExtractedListingData> { listing };
                            _logger.LogInformation("Parsed ExtractedContent as single boat listing");
                        }
                        else
                        {
                            // Check for container properties
                            foreach (var propName in new[] { "listings", "data", "results" })
                            {
                                if (extractedJson.TryGetProperty(propName, out var listingsProperty) &&
                                    listingsProperty.ValueKind == JsonValueKind.Array)
                                {
                                    listingsData = new List<ExtractedListingData>();
                                    foreach (var item in listingsProperty.EnumerateArray())
                                    {
                                        var itemListing = ConvertJsonElementToExtractedListing(item);
                                        if (itemListing != null)
                                        {
                                            listingsData.Add(itemListing);
                                        }
                                    }
                                    _logger.LogInformation("Parsed ExtractedContent with {Count} listings from '{Property}' property",
                                        listingsData.Count, propName);
                                    break;
                                }
                            }
                        }
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogDebug("ExtractedContent is not valid JSON, will process as raw text: {Error}", ex.Message);
                }
            }

            // Fallback to raw LLM content processing if no structured data found
            if (listingsData == null && !string.IsNullOrWhiteSpace(crawlResult.ExtractedContent))
            {
                _logger.LogInformation("Processing LLM extracted content with structured media/links support");
                listingsData = ExtractListingsFromRawLlmOutput(crawlResult.ExtractedContent);
            }

            if (listingsData == null || !listingsData.Any())
            {
                result.Success = false;
                result.Warnings.Add("No sailboat listings found in structured data or LLM output");
                _logger.LogWarning("No sailboat listings found in either structured data or LLM output");
                return result;
            }

            result.Success = true;
            result.ListingsData = listingsData;

            _logger.LogInformation("EXTRACTION COMPLETED: {Count} listings extracted", result.ListingsData.Count);

            return result;
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Errors.Add($"Error extracting from Crawl4AI result: {ex.Message}");
            _logger.LogError(ex, "Error extracting from Crawl4AI result");
            return result;
        }
    }

    public List<ExtractedListingData> ExtractListingsFromRawLlmOutput(string rawOutput)
    {
        _logger.LogInformation("STARTING EXTRACTION FROM RAW LLM OUTPUT");

        if (string.IsNullOrWhiteSpace(rawOutput))
        {
            _logger.LogWarning("Raw output is null or empty");
            return new List<ExtractedListingData>();
        }

        try
        {
            _logger.LogInformation("EXTRACTION STRATEGY 1: Direct JSON Array Parsing");
            // Strategy 1: Try parsing as direct JSON array
            try
            {
                var directArray = JsonSerializer.Deserialize<JsonElement>(rawOutput);
                if (directArray.ValueKind == JsonValueKind.Array && directArray.GetArrayLength() > 0)
                {
                    var result = new List<ExtractedListingData>();
                    foreach (var item in directArray.EnumerateArray())
                    {
                        var listing = ConvertJsonElementToExtractedListing(item);
                        if (listing != null)
                        {
                            result.Add(listing);
                        }
                    }
                    if (result.Any())
                    {
                        _logger.LogInformation("SUCCESS: Parsed as direct JSON array with {Count} items", result.Count);
                        LogExtractedData(result, "Direct JSON Array");
                        return result;
                    }
                }
            }
            catch (JsonException ex)
            {
                _logger.LogDebug("STRATEGY 1 FAILED: {Error}", ex.Message);
            }

            _logger.LogInformation("EXTRACTION STRATEGY 2: JSON Object with Listings Array");
            // Strategy 2: Try parsing as JSON object with listings array
            try
            {
                var jsonObject = JsonSerializer.Deserialize<JsonElement>(rawOutput);
                if (jsonObject.ValueKind == JsonValueKind.Object)
                {
                    _logger.LogInformation("Parsed as JSON object");

                    // Try common property names for listings array
                    string[] listingProperties = { "listings", "data", "results", "items", "sailboats", "boats" };

                    foreach (var prop in listingProperties)
                    {
                        if (jsonObject.TryGetProperty(prop, out var listingsElement) &&
                            listingsElement.ValueKind == JsonValueKind.Array)
                        {
                            var result = new List<ExtractedListingData>();
                            foreach (var item in listingsElement.EnumerateArray())
                            {
                                var listing = ConvertJsonElementToExtractedListing(item);
                                if (listing != null)
                                {
                                    result.Add(listing);
                                }
                            }
                            if (result.Any())
                            {
                                _logger.LogInformation("SUCCESS: Parsed as JSON object with '{Property}' array containing {Count} items", prop, result.Count);
                                LogExtractedData(result, $"JSON Object - {prop} array");
                                return result;
                            }
                        }
                    }
                }
            }
            catch (JsonException ex)
            {
                _logger.LogDebug("STRATEGY 2 FAILED: {Error}", ex.Message);
            }

            _logger.LogInformation("EXTRACTION STRATEGY 3: Extract JSON from Text (Balanced Bracket Extraction)");
            // Strategy 3: Extract JSON from text (LLM sometimes adds explanatory text)
            // Use balanced bracket extraction instead of greedy regex to handle multiple arrays correctly
            try
            {
                var extractedJson = ExtractFirstBalancedJsonArray(rawOutput);

                if (!string.IsNullOrEmpty(extractedJson))
                {
                    _logger.LogInformation("Found JSON array pattern in text, extracted {Length} characters", extractedJson.Length);

                    var extractedArray = JsonSerializer.Deserialize<JsonElement>(extractedJson);
                    if (extractedArray.ValueKind == JsonValueKind.Array && extractedArray.GetArrayLength() > 0)
                    {
                        var result = new List<ExtractedListingData>();
                        foreach (var item in extractedArray.EnumerateArray())
                        {
                            var listing = ConvertJsonElementToExtractedListing(item);
                            if (listing != null)
                            {
                                result.Add(listing);
                            }
                        }
                        if (result.Any())
                        {
                            _logger.LogInformation("SUCCESS: Extracted JSON array from text with {Count} items", result.Count);
                            LogExtractedData(result, "Balanced Bracket Extracted JSON");
                            return result;
                        }
                    }
                }
            }
            catch (JsonException ex)
            {
                _logger.LogDebug("STRATEGY 3 FAILED: {Error}", ex.Message);
            }

            _logger.LogInformation("EXTRACTION STRATEGY 4: Clean and Retry (Remove LLM Artifacts)");
            // Strategy 4: Clean and retry (remove common LLM artifacts)
            try
            {
                var cleaned = rawOutput
                    .Replace("```json", "")
                    .Replace("```", "")
                    .Replace("Here are the listings:", "")
                    .Replace("Here is the data:", "")
                    .Trim();

                var cleanedArray = JsonSerializer.Deserialize<JsonElement>(cleaned);
                if (cleanedArray.ValueKind == JsonValueKind.Array && cleanedArray.GetArrayLength() > 0)
                {
                    var result = new List<ExtractedListingData>();
                    foreach (var item in cleanedArray.EnumerateArray())
                    {
                        var listing = ConvertJsonElementToExtractedListing(item);
                        if (listing != null)
                        {
                            result.Add(listing);
                        }
                    }
                    if (result.Any())
                    {
                        _logger.LogInformation("SUCCESS: Parsed cleaned content as JSON array with {Count} items", result.Count);
                        LogExtractedData(result, "Cleaned JSON");
                        return result;
                    }
                }
            }
            catch (JsonException ex)
            {
                _logger.LogDebug("STRATEGY 4 FAILED: {Error}", ex.Message);
            }

            _logger.LogError("ALL EXTRACTION STRATEGIES FAILED - Could not parse raw LLM output");
            return new List<ExtractedListingData>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extracting listings from raw LLM output");
            return new List<ExtractedListingData>();
        }
    }

    /// <inheritdoc/>
}
