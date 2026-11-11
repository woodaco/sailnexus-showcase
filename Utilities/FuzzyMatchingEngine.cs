using System.Text.RegularExpressions;

namespace SailNexus.Utilities;

/// <summary>
/// Fuzzy matching engine for boat name and specification matching
/// Uses multiple algorithms to handle typos, abbreviations, and variations
/// </summary>
public static class FuzzyMatchingEngine
{
    /// <summary>
    /// Calculate similarity score between two boat names.
    /// Combines multiple matching algorithms with weighted scoring.
    /// </summary>
    public static decimal CalculateNameSimilarity(string name1, string name2)
    {
        if (string.IsNullOrWhiteSpace(name1) && string.IsNullOrWhiteSpace(name2))
            return 1.0m;

        if (string.IsNullOrWhiteSpace(name1) || string.IsNullOrWhiteSpace(name2))
            return 0.0m;

        var clean1 = CleanForMatching(name1);
        var clean2 = CleanForMatching(name2);

        // Exact match after cleaning
        if (string.Equals(clean1, clean2, StringComparison.OrdinalIgnoreCase))
            return 1.0m;

        // Calculate various similarity scores
        var levenshteinScore = BoatDataNormalizer.CalculateStringSimilarity(clean1, clean2);
        var jaccardScore = CalculateJaccardSimilarity(clean1, clean2);
        var longestCommonSubstring = CalculateLongestCommonSubstring(clean1, clean2);
        var phoneticScore = CalculatePhoneticSimilarity(clean1, clean2);
        var numericSimilarity = CalculateNumericSimilarity(clean1, clean2);

        // Weighted combination of scores
        var combinedScore =
            (levenshteinScore * 0.3m) +      // Edit distance
            (jaccardScore * 0.25m) +         // Set similarity
            (longestCommonSubstring * 0.2m) + // Common substring
            (phoneticScore * 0.15m) +        // Sounds-like
            (numericSimilarity * 0.1m);      // Numeric parts

        return Math.Min(1.0m, combinedScore);
    }

    /// <summary>
    /// Calculate similarity between boat specifications (length, beam, etc.)
    /// Returns higher scores for closer numerical matches with tolerance
    /// </summary>
    public static decimal CalculateSpecificationSimilarity(decimal? value1, decimal? value2, decimal tolerance = 0.1m)
    {
        if (!value1.HasValue && !value2.HasValue)
            return 1.0m;

        if (!value1.HasValue || !value2.HasValue)
            return 0.0m;

        var difference = Math.Abs(value1.Value - value2.Value);
        var average = (value1.Value + value2.Value) / 2;

        if (average == 0)
            return difference == 0 ? 1.0m : 0.0m;

        var percentageDifference = difference / average;

        if (percentageDifference <= tolerance)
            return 1.0m;

        // Gradual decrease in similarity as difference increases
        return Math.Max(0.0m, 1.0m - (percentageDifference / (tolerance * 5)));
    }

    /// <summary>
    /// Calculate year range compatibility
    /// Accounts for model production years vs individual boat years
    /// </summary>
    public static decimal CalculateYearCompatibility(int? boatYear, int? modelYearIntroduced, int? modelYearDiscontinued)
    {
        if (!boatYear.HasValue)
            return 0.5m; // Neutral if no year data

        // If we have model production range
        if (modelYearIntroduced.HasValue || modelYearDiscontinued.HasValue)
        {
            var startYear = modelYearIntroduced ?? 1900;
            var endYear = modelYearDiscontinued ?? DateTime.Now.Year + 2;

            if (boatYear >= startYear && boatYear <= endYear)
                return 1.0m;

            // Calculate how far outside the range
            var distanceOutside = Math.Min(
                boatYear < startYear ? startYear - boatYear.Value : 0,
                boatYear > endYear ? boatYear.Value - endYear : 0);

            // Gradual decrease for years outside range
            return Math.Max(0.0m, 1.0m - (distanceOutside * 0.1m));
        }

        // No model year data available
        return 0.5m;
    }

    /// <summary>
    /// Calculate Jaccard similarity coefficient for set-based comparison
    /// Good for comparing word sets in boat names
    /// </summary>
    private static decimal CalculateJaccardSimilarity(string str1, string str2)
    {
        var words1 = ExtractWords(str1);
        var words2 = ExtractWords(str2);

        if (words1.Count == 0 && words2.Count == 0)
            return 1.0m;

        if (words1.Count == 0 || words2.Count == 0)
            return 0.0m;

        var intersection = words1.Intersect(words2, StringComparer.OrdinalIgnoreCase).Count();
        var union = words1.Union(words2, StringComparer.OrdinalIgnoreCase).Count();

        return union == 0 ? 0.0m : (decimal)intersection / union;
    }

    /// <summary>
    /// Calculate longest common substring ratio
    /// Good for detecting partial matches and abbreviations
    /// </summary>
    private static decimal CalculateLongestCommonSubstring(string str1, string str2)
    {
        if (string.IsNullOrEmpty(str1) || string.IsNullOrEmpty(str2))
            return 0.0m;

        var len1 = str1.Length;
        var len2 = str2.Length;
        var maxLength = 0;

        var dp = new int[len1 + 1, len2 + 1];

        for (var i = 1; i <= len1; i++)
        {
            for (var j = 1; j <= len2; j++)
            {
                if (char.ToLowerInvariant(str1[i - 1]) == char.ToLowerInvariant(str2[j - 1]))
                {
                    dp[i, j] = dp[i - 1, j - 1] + 1;
                    maxLength = Math.Max(maxLength, dp[i, j]);
                }
            }
        }

        var averageLength = (len1 + len2) / 2.0m;
        return averageLength == 0 ? 0.0m : maxLength / averageLength;
    }

    /// <summary>
    /// Calculate phonetic similarity using simplified Soundex algorithm
    /// Good for catching pronunciation-based variations
    /// </summary>
    private static decimal CalculatePhoneticSimilarity(string str1, string str2)
    {
        var soundex1 = CalculateSoundex(str1);
        var soundex2 = CalculateSoundex(str2);

        if (string.IsNullOrEmpty(soundex1) || string.IsNullOrEmpty(soundex2))
            return 0.0m;

        return soundex1.Equals(soundex2, StringComparison.OrdinalIgnoreCase) ? 0.8m : 0.0m;
    }

    /// <summary>
    /// Calculate similarity of numeric parts in strings
    /// Important for boat model numbers (e.g., "380" in "Catalina 380")
    /// </summary>
    private static decimal CalculateNumericSimilarity(string str1, string str2)
    {
        var numbers1 = ExtractNumbers(str1);
        var numbers2 = ExtractNumbers(str2);

        if (numbers1.Count == 0 && numbers2.Count == 0)
            return 1.0m; // Both have no numbers

        if (numbers1.Count == 0 || numbers2.Count == 0)
            return 0.0m; // Only one has numbers

        // Find the best matching pairs
        var totalMatches = 0.0m;
        var maxPairs = Math.Max(numbers1.Count, numbers2.Count);

        foreach (var num1 in numbers1)
        {
            var bestMatch = numbers2.Select(num2 => CalculateNumericMatch(num1, num2)).Max();
            totalMatches += bestMatch;
        }

        return maxPairs == 0 ? 0.0m : totalMatches / maxPairs;
    }

    /// <summary>
    /// Calculate how well two numbers match with tolerance for minor variations
    /// </summary>
    private static decimal CalculateNumericMatch(decimal num1, decimal num2)
    {
        if (num1 == num2)
            return 1.0m;

        var difference = Math.Abs(num1 - num2);
        var average = (num1 + num2) / 2;

        if (average == 0)
            return difference == 0 ? 1.0m : 0.0m;

        var percentageDifference = difference / average;

        // High tolerance for small numbers (model variations)
        var tolerance = average < 50 ? 0.2m : 0.1m;

        if (percentageDifference <= tolerance)
            return 1.0m - percentageDifference;

        return 0.0m;
    }

    /// <summary>
    /// Clean string for matching by removing common noise
    /// </summary>
    private static string CleanForMatching(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        // Remove common noise words and characters
        var cleaned = Regex.Replace(input, @"[^\w\s]", " "); // Replace punctuation with spaces
        cleaned = Regex.Replace(cleaned, @"\b(the|and|or|of|for|yacht|boat|sailboat)\b", "", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"\s+", " "); // Normalize whitespace

        return cleaned.Trim();
    }

    /// <summary>
    /// Extract meaningful words from string for set-based comparison
    /// </summary>
    private static List<string> ExtractWords(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return new List<string>();

        return Regex.Split(input, @"\W+")
                   .Where(word => word.Length > 1) // Ignore single characters
                   .Select(word => word.ToLowerInvariant())
                   .Distinct()
                   .ToList();
    }

    /// <summary>
    /// Extract numeric values from string
    /// </summary>
    private static List<decimal> ExtractNumbers(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return new List<decimal>();

        var matches = Regex.Matches(input, @"\d+(?:\.\d+)?");
        return matches.Select(m => decimal.TryParse(m.Value, out var num) ? num : 0)
                     .Where(num => num > 0)
                     .ToList();
    }

    /// <summary>
    /// Calculate Soundex code for phonetic matching
    /// Simplified implementation for boat name matching
    /// </summary>
    private static string CalculateSoundex(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        input = input.ToUpperInvariant();
        var soundex = input[0].ToString();

        var previousCode = GetSoundexCode(input[0]);

        for (var i = 1; i < input.Length && soundex.Length < 4; i++)
        {
            var currentCode = GetSoundexCode(input[i]);

            if (currentCode != "0" && currentCode != previousCode)
            {
                soundex += currentCode;
            }

            if (currentCode != "0")
                previousCode = currentCode;
        }

        return soundex.PadRight(4, '0');
    }

    private static string GetSoundexCode(char c)
    {
        return c switch
        {
            'B' or 'F' or 'P' or 'V' => "1",
            'C' or 'G' or 'J' or 'K' or 'Q' or 'S' or 'X' or 'Z' => "2",
            'D' or 'T' => "3",
            'L' => "4",
            'M' or 'N' => "5",
            'R' => "6",
            _ => "0"
        };
    }

    /// <summary>
    /// Calculate overall match score combining multiple factors
    /// </summary>
    public static decimal CalculateOverallMatchScore(
        string inputMake, string inputModel, decimal? inputLength,
        string candidateMake, string candidateModel, decimal? candidateLength,
        Dictionary<string, decimal>? additionalFactors = null)
    {
        var makeScore = CalculateNameSimilarity(inputMake, candidateMake);
        var modelScore = CalculateNameSimilarity(inputModel, candidateModel);
        var lengthScore = CalculateSpecificationSimilarity(inputLength, candidateLength, 0.05m); // 5% tolerance

        // Base score from core attributes
        var baseScore = (makeScore * 0.4m) + (modelScore * 0.4m) + (lengthScore * 0.2m);

        // Apply additional factors if provided
        if (additionalFactors != null && additionalFactors.Any())
        {
            var additionalScore = additionalFactors.Values.Average();
            baseScore = (baseScore * 0.8m) + (additionalScore * 0.2m);
        }

        return Math.Min(1.0m, baseScore);
    }
}