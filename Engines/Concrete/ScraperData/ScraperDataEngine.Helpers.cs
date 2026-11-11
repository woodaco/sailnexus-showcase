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


    /// <summary>
    /// Extracts the first balanced JSON array from text using bracket counting.
    /// This properly handles nested brackets and avoids the greedy regex bug that would
    /// match from the first '[' to the LAST ']' in the entire string.
    /// </summary>
    /// <param name="text">The text potentially containing a JSON array</param>
    /// <returns>The first balanced JSON array string, or null if not found</returns>
    private static string? ExtractFirstBalancedJsonArray(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        int startIndex = text.IndexOf('[');
        if (startIndex < 0)
            return null;

        int bracketCount = 0;
        bool inString = false;
        bool escapeNext = false;

        for (int i = startIndex; i < text.Length; i++)
        {
            char c = text[i];

            if (escapeNext)
            {
                escapeNext = false;
                continue;
            }

            if (c == '\\' && inString)
            {
                escapeNext = true;
                continue;
            }

            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            // Only count brackets outside of strings
            if (!inString)
            {
                if (c == '[')
                {
                    bracketCount++;
                }
                else if (c == ']')
                {
                    bracketCount--;

                    // Found the matching closing bracket for the first '['
                    if (bracketCount == 0)
                    {
                        return text.Substring(startIndex, i - startIndex + 1);
                    }
                }
            }
        }

        // No balanced array found
        return null;
    }

    /// <summary>
    /// Convert a JsonElement to an ExtractedListingData object
    /// </summary>
    private ExtractedListingData? ConvertJsonElementToExtractedListing(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return null;

        try
        {
            var listing = new ExtractedListingData
            {
                Title = GetJsonStringProperty(element, "title"),
                Price = GetJsonDecimalProperty(element, "price"),
                Make = GetJsonStringProperty(element, "make", "manufacturer", "builder", "brand"),
                Model = GetJsonStringProperty(element, "model", "model_name", "boat_model"),
                Year = GetJsonIntProperty(element, "year"),
                LengthOverall = GetJsonDecimalProperty(element, "length_overall", "length_ft", "length", "loa"),
                SourceUrl = GetJsonStringProperty(element, "source_url", "url", "listing_url"),
                Source = GetJsonStringProperty(element, "source"),
                ExternalListingId = GetJsonStringProperty(element, "external_listing_id", "external_id", "listing_id"),
                BoatType = GetJsonStringProperty(element, "boat_type"),
                City = GetJsonStringProperty(element, "city"),
                State = GetJsonStringProperty(element, "state"),
                Country = GetJsonStringProperty(element, "country"),
                Latitude = GetJsonDecimalProperty(element, "latitude", "lat"),
                Longitude = GetJsonDecimalProperty(element, "longitude", "lng", "lon"),
                Beam = GetJsonDecimalProperty(element, "beam", "beam_ft", "width"),
                Draft = GetJsonDecimalProperty(element, "draft", "draft_ft", "draught"),
                Displacement = GetJsonDecimalProperty(element, "displacement", "weight"),
                HullMaterial = GetJsonStringProperty(element, "hull_material"),
                HullConfiguration = GetJsonStringProperty(element, "hull_configuration", "hull_type"),
                KeelType = GetJsonStringProperty(element, "keel_type"),
                RigType = GetJsonStringProperty(element, "rig_type"),
                MainsailArea = GetJsonDecimalProperty(element, "mainsail_area"),
                JibArea = GetJsonDecimalProperty(element, "jib_area"),
                TotalSailArea = GetJsonDecimalProperty(element, "total_sail_area", "sail_area"),
                EngineType = GetJsonStringProperty(element, "engine_type"),
                EngineMake = GetJsonStringProperty(element, "engine_make"),
                EngineHorsepower = GetJsonIntProperty(element, "engine_horsepower", "horsepower", "hp"),
                EngineYear = GetJsonIntProperty(element, "engine_year"),
                EngineHours = GetJsonIntProperty(element, "engine_hours"),
                Berths = GetJsonIntProperty(element, "berths"),
                Heads = GetJsonIntProperty(element, "heads"),
                Cabins = GetJsonIntProperty(element, "cabins"),
                FuelCapacity = GetJsonDecimalProperty(element, "fuel_capacity"),
                WaterCapacity = GetJsonDecimalProperty(element, "water_capacity"),
                HoldingTankCapacity = GetJsonDecimalProperty(element, "holding_tank_capacity", "holding_capacity", "holding_tank"),
                Condition = GetJsonStringProperty(element, "condition"),
                LastSurveyDate = GetJsonDateTimeProperty(element, "last_survey_date"),
                Surveyor = GetJsonStringProperty(element, "surveyor"),
                Equipment = GetJsonFeatureListProperty(element, "equipment"),
                Electronics = GetJsonFeatureListProperty(element, "electronics"),
                Safety = GetJsonFeatureListProperty(element, "safety"),
                BrokerName = GetJsonStringProperty(element, "broker_name"),
                BrokerCompany = GetJsonStringProperty(element, "broker_company"),
                BrokerPhone = GetJsonStringProperty(element, "broker_phone"),
                BrokerEmail = GetJsonStringProperty(element, "broker_email"),
                SellerType = GetJsonStringProperty(element, "seller_type"),

                // New fields from expanded extraction pipeline
                EngineModel = GetJsonStringProperty(element, "engine_model"),
                FuelType = GetJsonStringProperty(element, "fuel_type"),
                EngineInfo = GetJsonStringProperty(element, "engine_info"),
                TotalPower = GetJsonIntProperty(element, "total_power"),
                SellerName = GetJsonStringProperty(element, "seller_name"),
                PriceCurrency = GetJsonStringProperty(element, "price_currency", "currency"),
                PriceStatus = GetJsonStringProperty(element, "price_status"),
                CruisingSpeed = GetJsonDecimalProperty(element, "cruising_speed"),
                MaxSpeed = GetJsonDecimalProperty(element, "max_speed"),
                BridgeClearance = GetJsonDecimalProperty(element, "bridge_clearance"),
                BoatClass = GetJsonStringProperty(element, "boat_class"),
                Designer = GetJsonStringProperty(element, "designer"),
                Location = GetJsonStringProperty(element, "location"),
                SafetyEquipment = GetJsonFeatureListProperty(element, "safety_equipment"),
                ShortDescription = GetJsonStringProperty(element, "short_description"),
                RecentUpgrades = GetJsonStringProperty(element, "recent_upgrades"),

                MainImageUrl = GetJsonStringProperty(element, "main_image_url", "main_image", "image_url", "thumbnail"),
                Description = GetJsonStringProperty(element, "description"),
                ConfidenceScore = GetJsonDecimalProperty(element, "confidence_score"),
                DetailUrl = GetJsonStringProperty(element, "detail_url")
            };

            // Parse images array - Python schema uses "image_urls", LLM may return "images"
            if (element.TryGetProperty("images", out var imagesElement))
            {
                listing.Images = ParseJsonStringArray(imagesElement);
            }
            else if (element.TryGetProperty("image_urls", out var imageUrlsElement))
            {
                listing.Images = ParseJsonStringArray(imageUrlsElement);
            }

            return listing;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to convert JsonElement to ExtractedListingData");
            return null;
        }
    }

    private static string? GetJsonStringProperty(JsonElement element, params string[] propertyNames)
    {
        foreach (var propName in propertyNames)
        {
            if (element.TryGetProperty(propName, out var prop))
            {
                if (prop.ValueKind == JsonValueKind.String)
                {
                    var value = prop.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(value))
                        return CleanBoatDataString(value);
                }
                else if (prop.ValueKind == JsonValueKind.Number)
                {
                    return prop.GetDecimal().ToString();
                }
            }
            // Try case-insensitive
            foreach (var p in element.EnumerateObject())
            {
                if (string.Equals(p.Name, propName, StringComparison.OrdinalIgnoreCase))
                {
                    if (p.Value.ValueKind == JsonValueKind.String)
                    {
                        var value = p.Value.GetString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(value))
                            return CleanBoatDataString(value);
                    }
                    else if (p.Value.ValueKind == JsonValueKind.Number)
                    {
                        return p.Value.GetDecimal().ToString();
                    }
                }
            }
        }
        return null;
    }

    private static int? GetJsonIntProperty(JsonElement element, params string[] propertyNames)
    {
        foreach (var propName in propertyNames)
        {
            if (element.TryGetProperty(propName, out var prop) || TryGetPropertyCaseInsensitive(element, propName, out prop))
            {
                if (prop.ValueKind == JsonValueKind.Number)
                {
                    if (prop.TryGetInt32(out var intVal))
                        return intVal;
                    return Convert.ToInt32(prop.GetDecimal());
                }
                else if (prop.ValueKind == JsonValueKind.String)
                {
                    var strVal = prop.GetString()?.Trim();
                    if (int.TryParse(strVal, out var parsed))
                        return parsed;
                    // Fallback: extract leading digits from strings like "50hp", "997 hours"
                    var numericResult = ParseNumericWithUnits(strVal);
                    if (numericResult.HasValue)
                        return (int)numericResult.Value;
                }
            }
        }
        return null;
    }

    private static decimal? GetJsonDecimalProperty(JsonElement element, params string[] propertyNames)
    {
        foreach (var propName in propertyNames)
        {
            if (element.TryGetProperty(propName, out var prop) || TryGetPropertyCaseInsensitive(element, propName, out prop))
            {
                if (prop.ValueKind == JsonValueKind.Number)
                {
                    return prop.GetDecimal();
                }
                else if (prop.ValueKind == JsonValueKind.String)
                {
                    var stringVal = prop.GetString()?.Replace(",", "").Replace("$", "").Trim();
                    if (decimal.TryParse(stringVal, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                        return parsed;
                    // Fallback: try parsing with unit removal (e.g., "40ft", "12.5m")
                    return ParseNumericWithUnits(stringVal);
                }
            }
        }
        return null;
    }

    private static DateTime? GetJsonDateTimeProperty(JsonElement element, params string[] propertyNames)
    {
        foreach (var propName in propertyNames)
        {
            if (element.TryGetProperty(propName, out var prop) || TryGetPropertyCaseInsensitive(element, propName, out prop))
            {
                if (prop.ValueKind == JsonValueKind.String && prop.TryGetDateTime(out var dt))
                {
                    return dt;
                }
                else if (prop.ValueKind == JsonValueKind.String && DateTime.TryParse(prop.GetString(), out var parsed))
                {
                    return parsed;
                }
            }
        }
        return null;
    }

    private static bool TryGetPropertyCaseInsensitive(JsonElement element, string propName, out JsonElement prop)
    {
        foreach (var p in element.EnumerateObject())
        {
            if (string.Equals(p.Name, propName, StringComparison.OrdinalIgnoreCase))
            {
                prop = p.Value;
                return true;
            }
        }
        prop = default;
        return false;
    }

    /// <summary>
    /// Reads an equipment/electronics/safety-style property from a JsonElement,
    /// tolerating every shape the BoatFeatureListSerializer understands
    /// (clean array of strings, legacy {description:...} objects, CSV string, etc.).
    /// </summary>
    private static List<string>? GetJsonFeatureListProperty(JsonElement element, params string[] propertyNames)
    {
        foreach (var propName in propertyNames)
        {
            if (element.TryGetProperty(propName, out var prop) || TryGetPropertyCaseInsensitive(element, propName, out prop))
            {
                var raw = prop.ValueKind == JsonValueKind.String
                    ? prop.GetString()
                    : prop.GetRawText();
                var parsed = BoatFeatureListSerializer.Deserialize(raw);
                if (parsed is { Count: > 0 })
                {
                    return parsed;
                }
            }
        }
        return null;
    }

    private static List<string>? ParseJsonStringArray(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            return element.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString())
                .Where(url => !string.IsNullOrWhiteSpace(url))
                .Select(url => url!.Trim())
                .ToList();
        }
        else if (element.ValueKind == JsonValueKind.String)
        {
            var stringValue = element.GetString();
            if (!string.IsNullOrEmpty(stringValue))
            {
                // Try to parse as JSON array
                try
                {
                    var arrayFromString = JsonSerializer.Deserialize<string[]>(stringValue);
                    return arrayFromString?.Where(url => !string.IsNullOrWhiteSpace(url))
                                          .Select(url => url.Trim())
                                          .ToList();
                }
                catch (JsonException)
                {
                    // Split by comma/semicolon
                    return stringValue.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                                     .Select(url => url.Trim())
                                     .Where(url => !string.IsNullOrEmpty(url))
                                     .ToList();
                }
            }
        }
        return null;
    }

    private static string CleanBoatDataString(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";

        // Clean whitespace but preserve legitimate quotes in boat data
        // (e.g., "O'Brien", "Cap'n Jack's") - only strip leading/trailing quotes
        var cleaned = input
            .Trim()
            .Replace("  ", " ")
            .Replace("\n", " ")
            .Replace("\r", " ")
            .Replace("\t", " ")
            .Trim();

        // Strip surrounding quotes only (not internal ones which may be part of names)
        if (cleaned.Length >= 2 &&
            ((cleaned[0] == '"' && cleaned[^1] == '"') ||
             (cleaned[0] == '\'' && cleaned[^1] == '\'')))
        {
            cleaned = cleaned[1..^1].Trim();
        }

        return cleaned;
    }

    private void LogExtractedData(List<ExtractedListingData> extractedData, string extractionMethod)
    {
        _logger.LogInformation("EXTRACTED DATA ANALYSIS - Method: {Method}", extractionMethod);
        _logger.LogInformation("Total items extracted: {Count}", extractedData.Count);

        for (int i = 0; i < Math.Min(extractedData.Count, 3); i++)
        {
            var item = extractedData[i];
            _logger.LogDebug("ITEM {Index}: Title={Title}, Make={Make}, Model={Model}, Price={Price}",
                i + 1, item.Title, item.Make, item.Model, item.Price);
        }
    }

    private static string? TruncateString(string? input, int maxLength)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        return input.Length <= maxLength ? input : input.Substring(0, maxLength);
    }

    private static string? DetermineImageType(string? alt, string? title, string? desc)
    {
        var allText = $"{alt} {title} {desc}".ToLowerInvariant();

        if (allText.Contains("engine") || allText.Contains("motor"))
            return "Engine";
        else if (allText.Contains("interior") || allText.Contains("cabin") || allText.Contains("galley"))
            return "Interior";
        else if (allText.Contains("exterior") || allText.Contains("deck") || allText.Contains("cockpit"))
            return "Exterior";
        else if (allText.Contains("sail") || allText.Contains("mast") || allText.Contains("rigging"))
            return "Sailing";
        else
            return "General";
    }

    /// <summary>
    /// Extract boat length from title text. Handles various formats:
    /// - "1991 Tripp 36" -> 36
    /// - "Hunter 27 Tall Rig" -> 27
    /// - "Catalina 30" -> 30
    /// - "36' Sailboat" -> 36
    /// - "36 ft" -> 36
    /// </summary>
    private decimal? ExtractLengthFromText(string? title, string? model)
    {
        if (string.IsNullOrWhiteSpace(title))
            return null;

        // Pattern 1: Number followed by ' or ft/feet (e.g., "36'" or "36 ft" or "36ft")
        var feetPattern = new System.Text.RegularExpressions.Regex(
            @"(\d+(?:\.\d+)?)\s*(?:'|ft|feet)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var feetMatch = feetPattern.Match(title);
        if (feetMatch.Success && decimal.TryParse(feetMatch.Groups[1].Value, out var lengthFeet))
        {
            if (lengthFeet >= 10 && lengthFeet <= 200)
                return lengthFeet;
        }

        // Pattern 2: Meters (e.g., "11m" or "11 meters")
        var metersPattern = new System.Text.RegularExpressions.Regex(
            @"(\d+(?:\.\d+)?)\s*(?:m|meters?)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var metersMatch = metersPattern.Match(title);
        if (metersMatch.Success && decimal.TryParse(metersMatch.Groups[1].Value, out var lengthMeters))
        {
            // Convert meters to feet
            var inFeet = lengthMeters * 3.28084m;
            if (inFeet >= 10 && inFeet <= 200)
                return Math.Round(inFeet, 1);
        }

        // Pattern 3: Number at end of make/model (e.g., "Catalina 30", "Hunter 27")
        // Look for a pattern like "Brand Number" where number is reasonable boat length
        var modelNumberPattern = new System.Text.RegularExpressions.Regex(
            @"(?:^|\s)([A-Za-z]+)\s+(\d{2,3})\b(?!\d)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var modelMatch = modelNumberPattern.Match(title);
        if (modelMatch.Success && decimal.TryParse(modelMatch.Groups[2].Value, out var modelNumber))
        {
            // Reasonable boat length range (10-200 feet)
            if (modelNumber >= 10 && modelNumber <= 200)
                return modelNumber;
        }

        return null;
    }

    /// <summary>
    /// Extract length from model name (e.g., "36", "Catalina 30" -> 30)
    /// </summary>
    private decimal? ExtractLengthFromModel(string? model)
    {
        if (string.IsNullOrWhiteSpace(model))
            return null;

        // Try to find a number in the model name
        var numberPattern = new System.Text.RegularExpressions.Regex(@"(\d{2,3})(?!\d)");
        var match = numberPattern.Match(model);

        if (match.Success && decimal.TryParse(match.Groups[1].Value, out var length))
        {
            // Reasonable boat length range (10-200 feet)
            if (length >= 10 && length <= 200)
                return length;
        }

        return null;
    }

    /// <summary>
    /// Extract length from description text as last resort.
    /// Looks for patterns like "LOA: 36'" or "Length: 36 feet" or "36 foot"
    /// </summary>
    private decimal? ExtractLengthFromDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return null;

        // Only check the first 500 characters to avoid false positives
        var textToSearch = description.Length > 500 ? description.Substring(0, 500) : description;

        // Pattern: LOA, Length, Length Overall followed by number
        var loaPattern = new System.Text.RegularExpressions.Regex(
            @"(?:LOA|Length(?:\s+Overall)?)\s*[:=]?\s*(\d+(?:\.\d+)?)\s*(?:'|ft|feet)?",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var loaMatch = loaPattern.Match(textToSearch);
        if (loaMatch.Success && decimal.TryParse(loaMatch.Groups[1].Value, out var loaLength))
        {
            if (loaLength >= 10 && loaLength <= 200)
                return loaLength;
        }

        // Pattern: "X foot" or "X-foot" (e.g., "36 foot", "36-foot")
        var footPattern = new System.Text.RegularExpressions.Regex(
            @"(\d{2,3})[\s-]?foot",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var footMatch = footPattern.Match(textToSearch);
        if (footMatch.Success && decimal.TryParse(footMatch.Groups[1].Value, out var footLength))
        {
            if (footLength >= 10 && footLength <= 200)
                return footLength;
        }

        return null;
    }


}
