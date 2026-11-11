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
    /// Parse a numeric value that may include units (e.g., "40ft", "12.5m", "1,500 lbs").
    /// Converts metric to imperial where detected.
    /// </summary>
    internal static decimal? ParseNumericWithUnits(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        var match = Regex.Match(value, @"([\d,.]+)");
        if (!match.Success) return null;

        var numStr = match.Groups[1].Value.Replace(",", "");
        if (!decimal.TryParse(numStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
            return null;

        // Check for metric conversions
        if (Regex.IsMatch(value, @"\b(?:m|meters?|metres?)\b", RegexOptions.IgnoreCase))
            result *= 3.28084m;
        else if (Regex.IsMatch(value, @"\b(?:kg|kilograms?|kilos?)\b", RegexOptions.IgnoreCase))
            result *= 2.20462m;
        else if (Regex.IsMatch(value, @"\b(?:l|liters?|litres?)\b", RegexOptions.IgnoreCase))
            result *= 0.264172m;

        return result;
    }

    /// <summary>
    /// Normalize raw seller type strings to canonical values that match the SellerType enum.
    /// </summary>
    internal static string? NormalizeSellerType(string? rawSellerType)
    {
        if (string.IsNullOrWhiteSpace(rawSellerType)) return null;
        var lower = rawSellerType.Trim().ToLowerInvariant();
        return lower switch
        {
            "private" or "private party" or "private seller" or "owner" or "individual" => "Private",
            "dealer" or "dealership" => "Dealer",
            "broker" or "brokerage" or "yacht broker" => "Broker",
            _ => rawSellerType
        };
    }

    /// <summary>
    /// Parse a combined location string (e.g., "Charleston, SC" or "Fort Lauderdale, FL, US")
    /// into City/State/Country fields on a listing. Only fills in fields that are null/empty.
    /// </summary>
    internal static void ParseLocationString(string location, BoatListing listing)
    {
        if (string.IsNullOrWhiteSpace(location)) return;

        // Strip zip codes
        var cleaned = Regex.Replace(location, @"\b\d{5}(-\d{4})?\b", "").Trim().TrimEnd(',').Trim();
        var parts = cleaned.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length >= 1 && string.IsNullOrEmpty(listing.City))
            listing.City = parts[0].Length <= 100 ? parts[0] : parts[0][..100];
        if (parts.Length >= 2 && string.IsNullOrEmpty(listing.State))
            listing.State = parts[1].Length <= 50 ? parts[1] : parts[1][..50];
        if (parts.Length >= 3 && string.IsNullOrEmpty(listing.Country))
            listing.Country = parts[2].Length <= 50 ? parts[2] : parts[2][..50];
    }

    /// <summary>
    /// Parse an engine description string into structured fields as a fallback.
    /// Only populates fields that are currently null/empty.
    /// Examples: "Yanmar 3GM30F 27HP diesel", "Volvo Penta D2-40 40hp"
    /// </summary>
    internal static void ParseEngineInfoFallback(string engineInfo, BoatListing listing)
    {
        if (string.IsNullOrWhiteSpace(engineInfo)) return;

        // Extract HP if EngineHorsepower is not set
        if (!listing.EngineHorsepower.HasValue)
        {
            var hpMatch = Regex.Match(engineInfo, @"(\d+)\s*(?:hp|HP|horsepower)", RegexOptions.IgnoreCase);
            if (hpMatch.Success && int.TryParse(hpMatch.Groups[1].Value, out var hp) && hp > 0 && hp < 10000)
                listing.EngineHorsepower = hp;
        }

        // Extract engine type (diesel/gas/electric) if not set
        if (string.IsNullOrEmpty(listing.EngineType))
        {
            if (Regex.IsMatch(engineInfo, @"\bdiesel\b", RegexOptions.IgnoreCase))
                listing.EngineType = "Diesel";
            else if (Regex.IsMatch(engineInfo, @"\b(?:gasoline|gas|petrol)\b", RegexOptions.IgnoreCase))
                listing.EngineType = "Gasoline";
            else if (Regex.IsMatch(engineInfo, @"\belectric\b", RegexOptions.IgnoreCase))
                listing.EngineType = "Electric";
        }
    }


}
