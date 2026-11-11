using System.Globalization;
using System.Text.RegularExpressions;

namespace SailNexus.Utilities;

/// <summary>
/// Utility class for normalizing and cleaning scraped boat data
/// Handles inconsistent formatting, typos, abbreviations, and unit conversions
/// </summary>
public static class BoatDataNormalizer
{
    // Unit conversion constants
    private const decimal MetersToFeet = 3.28084m;
    private const decimal CentimetersToFeet = 30.48m;
    private const decimal InchesPerFoot = 12.0m;

    // Heuristic length thresholds (raw numeric value with unknown unit)
    private const decimal LikelyNonFeetThreshold = 100m;   // >100 with no unit ≈ centimeters
    private const decimal LikelyMetersMin = 8m;             // 8–15 ≈ meters
    private const decimal LikelyMetersMax = 15m;
    private const decimal LikelyFeetMin = 20m;              // 20–80 ≈ feet
    private const decimal LikelyFeetMax = 80m;

    // T-0425: Manufacturers whose canonical rendering preserves a non-title-case form.
    // ToTitleCase would otherwise force "BABA" -> "Baba", "C&C" -> "C&c", etc.
    // Keys are case-folded for OrdinalIgnoreCase lookup; values are canonical strings.
    private static readonly Dictionary<string, string> CanonicalCasePreservation = new(StringComparer.OrdinalIgnoreCase)
    {
        { "BABA", "BABA" },
        { "C&C", "C&C" },
        { "S2", "S2" },
        { "X", "X" },
        { "X-Yachts", "X-Yachts" },
        { "J/Boats", "J/Boats" },
        { "MJM", "MJM" },
        { "TPI", "TPI" },
        { "CNB", "CNB" },
    };

    // Known make aliases and abbreviations
    private static readonly Dictionary<string, string> MakeAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        // T-0425: collapse 'cal'/'Cal'/'CAL' to 'Cal' (dict is OrdinalIgnoreCase).
        { "cal", "Cal" },
        // Catalina variations
        { "cat", "Catalina" },
        { "catalina yachts", "Catalina" },
        { "catalina yacht", "Catalina" },
        
        // Beneteau variations
        { "bene", "Beneteau" },
        { "beneteaux", "Beneteau" },
        { "benetau", "Beneteau" },
        
        // Jeanneau variations  
        { "jean", "Jeanneau" },
        { "jenneau", "Jeanneau" },
        
        // Bavaria variations
        { "bav", "Bavaria" },
        { "bavaria yachts", "Bavaria" },
        
        // Hunter variations
        { "hunter marine", "Hunter" },
        
        // S2 variations
        { "s2 yachts", "S2" },

        // Precision variations
        { "precision boat works", "Precision" },

        // Pearson variations
        { "pearson yachts", "Pearson" },
        
        // C&C variations
        { "c and c", "C&C" },
        { "c & c", "C&C" },
        { "cc", "C&C" },
        
        // Island Packet variations
        { "ip", "Island Packet" },
        { "island packet yachts", "Island Packet" },
        
        // Common abbreviations
        { "j", "J/Boats" },
        { "j boats", "J/Boats" },
        { "j-boats", "J/Boats" },
        { "swan", "Nautor Swan" },
        { "nautor", "Nautor Swan" }
    };

    // Model number patterns and normalizations
    private static readonly Dictionary<string, string> ModelNormalizations = new(StringComparer.OrdinalIgnoreCase)
    {
        // Remove common suffixes that don't affect the base model
        { " mk ii", " MkII" },
        { " mk2", " MkII" },
        { " mark 2", " MkII" },
        { " mark ii", " MkII" },
        { " mkii", " MkII" }
    };

    // Common unit conversion patterns
    private static readonly Regex MetersPattern = new(@"(\d+(?:\.\d+)?)\s*m(?:eters?)?", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex FeetInchesPattern = new(@"(\d+)'\s*(\d+)""?", RegexOptions.Compiled);
    private static readonly Regex FeetOnlyPattern = new(@"(\d+(?:\.\d+)?)\s*(?:ft|feet|')", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Designer name patterns for extraction from descriptions
    private static readonly Dictionary<string, string> DesignerAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        { "bruce king", "Bruce King" },
        { "b. king", "Bruce King" },
        { "doug peterson", "Doug Peterson" },
        { "d. peterson", "Doug Peterson" },
        { "bill tripp", "Bill Tripp" },
        { "w. tripp", "Bill Tripp" },
        { "chuck paine", "Chuck Paine" },
        { "c. paine", "Chuck Paine" },
        { "ted hood", "Ted Hood" },
        { "sparkman stephens", "Sparkman & Stephens" },
        { "sparkman & stephens", "Sparkman & Stephens" },
        { "s&s", "Sparkman & Stephens" },
        { "olin stephens", "Sparkman & Stephens" },
        { "robert perry", "Robert Perry" },
        { "r. perry", "Robert Perry" },
        { "german frers", "German Frers" },
        { "g. frers", "German Frers" },
        { "ron holland", "Ron Holland" },
        { "r. holland", "Ron Holland" }
    };

    /// <summary>
    /// Normalize boat make name using known aliases and cleaning
    /// </summary>
    public static string NormalizeMake(string? make)
    {
        if (string.IsNullOrWhiteSpace(make))
            return "";

        var normalized = CleanString(make);

        // Check for known aliases
        if (MakeAliases.TryGetValue(normalized, out var standardMake))
            return standardMake;

        // T-0425: preserve canonical casing for manufacturers whose brand is not title-case.
        if (CanonicalCasePreservation.TryGetValue(normalized, out var canonical))
            return canonical;

        // Apply title case for consistency
        return ToTitleCase(normalized);
    }

    /// <summary>
    /// Normalize boat model name with number and suffix handling
    /// </summary>
    public static string NormalizeModel(string? model)
    {
        if (string.IsNullOrWhiteSpace(model))
            return "";

        var normalized = CleanString(model);

        // Apply known normalizations
        foreach (var kvp in ModelNormalizations)
        {
            if (normalized.EndsWith(kvp.Key, StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized[..^kvp.Key.Length] + kvp.Value;
                break;
            }
        }

        return normalized.Trim();
    }

    /// <summary>
    /// Convert length measurements to feet (standardized unit)
    /// </summary>
    public static decimal? NormalizeLength(string? lengthText, decimal? numericLength = null)
    {
        // If we have a clean numeric value, use it
        if (numericLength.HasValue && numericLength > 0)
        {
            // Assume feet if reasonable range, otherwise convert from meters
            return numericLength.Value > LikelyNonFeetThreshold ? numericLength.Value * MetersToFeet : numericLength.Value;
        }

        if (string.IsNullOrWhiteSpace(lengthText))
            return null;

        // Try to extract from text
        // Check for meters first
        var metersMatch = MetersPattern.Match(lengthText);
        if (metersMatch.Success && decimal.TryParse(metersMatch.Groups[1].Value, out var meters))
        {
            return meters * MetersToFeet;
        }

        // Check for feet and inches
        var feetInchesMatch = FeetInchesPattern.Match(lengthText);
        if (feetInchesMatch.Success)
        {
            if (int.TryParse(feetInchesMatch.Groups[1].Value, out var feet) &&
                int.TryParse(feetInchesMatch.Groups[2].Value, out var inches))
            {
                return feet + (inches / InchesPerFoot);
            }
        }

        // Check for feet only
        var feetMatch = FeetOnlyPattern.Match(lengthText);
        if (feetMatch.Success && decimal.TryParse(feetMatch.Groups[1].Value, out var feetOnly))
        {
            return feetOnly;
        }

        // Try to extract any decimal number and make reasonable assumption
        var numberMatch = Regex.Match(lengthText, @"(\d+(?:\.\d+)?)");
        if (numberMatch.Success && decimal.TryParse(numberMatch.Groups[1].Value, out var number))
        {
            // If > 100, likely centimeters or weird unit, if 8-15 likely meters, otherwise feet
            if (number > LikelyNonFeetThreshold)
                return number / CentimetersToFeet; // Assume centimeters
            if (number >= LikelyMetersMin && number <= LikelyMetersMax)
                return number * MetersToFeet; // Assume meters
            if (number >= LikelyFeetMin && number <= LikelyFeetMax)
                return number; // Assume feet
        }

        return null;
    }

    public static string? ExtractDesignerName(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var cleanText = text.ToLowerInvariant();

        // Look for designer patterns
        var designerPatterns = new[]
        {
            @"designed?\s+by\s+([^,.]+)",
            @"designer:?\s*([^,.]+)",
            @"naval architect:?\s*([^,.]+)",
            @"architect:?\s*([^,.]+)"
        };

        foreach (var pattern in designerPatterns)
        {
            var match = Regex.Match(cleanText, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                var designer = CleanString(match.Groups[1].Value);

                // Check against known aliases
                if (DesignerAliases.TryGetValue(designer, out var standardDesigner))
                    return standardDesigner;

                return ToTitleCase(designer);
            }
        }

        // Check if any known designer names appear in the text
        foreach (var kvp in DesignerAliases)
        {
            if (cleanText.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
                return kvp.Value;
        }

        return null;
    }

    /// <summary>
    /// Normalize boat condition to canonical categories: New, Excellent, Good, Fair, Poor.
    /// Listing statuses (used, brokerage, pre-owned) return null since they aren't condition grades.
    /// Long descriptive text is scanned for keywords; unmappable values return null.
    /// </summary>
    public static string? NormalizeCondition(string? condition)
    {
        if (string.IsNullOrWhiteSpace(condition))
            return null;

        var trimmed = condition.Trim();
        var lower = trimmed.ToLowerInvariant();

        // Listing statuses are NOT condition grades
        if (lower is "used" or "brokerage" or "pre-owned" or "preowned" or "pre owned"
            or "second hand" or "secondhand" or "second-hand")
            return null;

        // Direct/exact matches first (short values)
        var directMatch = lower switch
        {
            "new" or "brand new" or "never used" or "unused" or "factory fresh" => "New",
            "excellent" or "pristine" or "perfect" or "mint" or "like new" or "immaculate"
                or "superb" or "outstanding" or "very good" or "fantastic" or "great"
                or "bristol" or "turnkey" or "turn key" or "ready to sail" or "cruise ready"
                or "show condition" => "Excellent",
            "good" or "solid" or "well maintained" or "well-maintained" or "clean"
                or "above average" or "nice" or "cared for" or "no issues" => "Good",
            "fair" or "okay" or "ok" or "decent" or "average" or "functional" or "usable"
                or "weathered" or "tired" or "showing age" => "Fair",
            "poor" or "project" or "fixer" or "rough" or "damaged" or "derelict"
                or "restoration" or "restore" or "salvage" or "fixer upper"
                or "as-is" or "as is" or "parts boat" => "Poor",
            _ => (string?)null
        };

        if (directMatch != null)
            return directMatch;

        // Special case: "new" as a word but not part of "renew", "renewed", etc.
        if (Regex.IsMatch(lower, @"\bnew\b") && !lower.Contains("renew"))
            return "New";

        // Substring keyword scanning for longer descriptive text
        // Check Poor first (more specific/urgent keywords) to avoid "good" matching "no good"
        string[][] poorKeywords = [
            ["needs work"], ["needs major"], ["significant work"], ["hull damage"],
            ["fixer upper"], ["parts boat"], ["as-is"], ["as is"],
            ["project"], ["fixer"], ["rough"], ["damaged"], ["derelict"],
            ["restoration"], ["restore"], ["salvage"], ["poor"]
        ];
        foreach (var keywords in poorKeywords)
        {
            if (keywords.All(k => lower.Contains(k)))
                return "Poor";
        }

        string[][] fairKeywords = [
            ["needs cosmetic"], ["some work"], ["minor repair"], ["needs tlc"],
            ["needs attention"], ["showing age"],
            ["fair"], ["weathered"], ["tired"], ["functional"], ["usable"]
        ];
        foreach (var keywords in fairKeywords)
        {
            if (keywords.All(k => lower.Contains(k)))
                return "Fair";
        }

        string[][] excellentKeywords = [
            ["recently refit"], ["recent refit"], ["like new"], ["ready to sail"],
            ["cruise ready"], ["turn key"], ["turnkey"], ["show condition"],
            ["bristol"], ["excellent"], ["pristine"], ["perfect"], ["mint"],
            ["immaculate"], ["superb"], ["outstanding"], ["very good"],
            ["fantastic"], ["great"]
        ];
        foreach (var keywords in excellentKeywords)
        {
            if (keywords.All(k => lower.Contains(k)))
                return "Excellent";
        }

        string[][] goodKeywords = [
            ["well maintained"], ["well-maintained"], ["above average"],
            ["cared for"], ["no issues"],
            ["good"], ["solid"], ["clean"], ["nice"]
        ];
        foreach (var keywords in goodKeywords)
        {
            if (keywords.All(k => lower.Contains(k)))
                return "Good";
        }

        // Unmappable - return null rather than storing garbage
        return null;
    }

    public static string? NormalizeHullMaterial(string? material)
    {
        if (string.IsNullOrWhiteSpace(material))
            return null;

        var normalized = CleanString(material).ToLowerInvariant();

        return normalized switch
        {
            "frp" or "grp" or "fiber glass" or "fibreglass" => "Fiberglass",
            "steel" or "stl" => "Steel",
            "aluminum" or "aluminium" or "alu" => "Aluminum",
            "wood" or "wooden" or "timber" => "Wood",
            "ferro" or "ferrocement" or "ferro-cement" => "Ferrocement",
            "composite" or "carbon" or "carbon fiber" => "Composite",
            _ => ToTitleCase(normalized)
        };
    }

    public static string? NormalizeRigType(string? rigType)
    {
        if (string.IsNullOrWhiteSpace(rigType))
            return null;

        var normalized = CleanString(rigType).ToLowerInvariant();

        return normalized switch
        {
            "sloop" or "slp" => "Sloop",
            "cutter" or "cut" => "Cutter",
            "ketch" or "ktch" => "Ketch",
            "yawl" => "Yawl",
            "schooner" or "schoo" => "Schooner",
            "cat rig" or "catrig" or "cat-rig" => "Cat Rig",
            _ => ToTitleCase(normalized)
        };
    }

    private static string CleanString(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        // Remove extra whitespace and normalize
        var cleaned = Regex.Replace(input.Trim(), @"\s+", " ");

        // Remove common prefixes/suffixes that don't add value
        cleaned = Regex.Replace(cleaned, @"^(the\s+|yacht\s+|boat\s+)", "", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"\s+(yacht|boat|sailboat)s?$", "", RegexOptions.IgnoreCase);

        return cleaned.Trim();
    }

    private static string ToTitleCase(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        var textInfo = CultureInfo.CurrentCulture.TextInfo;
        return textInfo.ToTitleCase(input.ToLowerInvariant());
    }

    /// <summary>
    /// Calculate string similarity using Levenshtein distance
    /// Returns value from 0.0 (no similarity) to 1.0 (identical)
    /// </summary>
    public static decimal CalculateStringSimilarity(string str1, string str2)
    {
        if (string.IsNullOrEmpty(str1) && string.IsNullOrEmpty(str2))
            return 1.0m;

        if (string.IsNullOrEmpty(str1) || string.IsNullOrEmpty(str2))
            return 0.0m;

        var distance = CalculateLevenshteinDistance(str1.ToLowerInvariant(), str2.ToLowerInvariant());
        var maxLength = Math.Max(str1.Length, str2.Length);

        return maxLength == 0 ? 1.0m : 1.0m - ((decimal)distance / maxLength);
    }

    /// <summary>
    /// Calculate Levenshtein distance between two strings
    /// </summary>
    private static int CalculateLevenshteinDistance(string str1, string str2)
    {
        var len1 = str1.Length;
        var len2 = str2.Length;
        var matrix = new int[len1 + 1, len2 + 1];

        // Initialize first row and column
        for (var i = 0; i <= len1; i++)
            matrix[i, 0] = i;
        for (var j = 0; j <= len2; j++)
            matrix[0, j] = j;

        // Fill the matrix
        for (var i = 1; i <= len1; i++)
        {
            for (var j = 1; j <= len2; j++)
            {
                var cost = str1[i - 1] == str2[j - 1] ? 0 : 1;
                matrix[i, j] = Math.Min(
                    Math.Min(matrix[i - 1, j] + 1, matrix[i, j - 1] + 1),
                    matrix[i - 1, j - 1] + cost);
            }
        }

        return matrix[len1, len2];
    }

    public static decimal? ExtractNumericValue(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var match = Regex.Match(text, @"(\d+(?:\.\d+)?)");
        if (match.Success && decimal.TryParse(match.Groups[1].Value, out var value))
            return value;

        return null;
    }

    /// <summary>
    /// Determine if a boat name suggests it's a custom build
    /// </summary>
    public static bool SuggestsCustomBuild(string? make, string? model, string? description)
    {
        var customIndicators = new[]
        {
            "custom", "one-off", "one off", "unique", "bespoke", "commissioned",
            "built by", "yard built", "custom design", "owner's version",
            "modified", "prototype", "experimental", "semi-custom"
        };

        var allText = $"{make} {model} {description}".ToLowerInvariant();

        // allText is already lowercased — plain Contains avoids redundant case folding per indicator.
        return customIndicators.Any(allText.Contains);
    }
}