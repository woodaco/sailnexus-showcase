using System.Text.RegularExpressions;
using System.Web;
using SailNexus.Utilities;

namespace SailNexus.Services.DataQuality;
public class DeduplicationService : IDeduplicationService
{
    // Similarity scoring weights — must sum to 1.0 across all signals when present.
    private const decimal HinWeight = 0.25m;
    private const decimal TitleWeight = 0.18m;
    private const decimal PriceWeight = 0.15m;
    private const decimal YearWeight = 0.12m;
    private const decimal MakeWeight = 0.10m;
    private const decimal ModelWeight = 0.10m;
    private const decimal LengthWeight = 0.10m;

    // Year-difference scoring tiers
    private const int MinValidYear = 1900;

    // HIN minimum length (regex enforces upper bound + alphanumeric)
    private const int HinMinLength = 12;

    private const string UnknownSource = "Unknown";
    private const string WwwPrefix = "www.";

    // Exact-HIN match short-circuits to perfect score.
    private const decimal ExactHinScore = 1.0m;

    // Price-similarity bands — diff% thresholds and the score awarded at each tier.
    private const decimal PriceBand1Diff = 0.05m;
    private const decimal PriceBand2Diff = 0.10m;
    private const decimal PriceBand3Diff = 0.15m;
    private const decimal PriceBand4Diff = 0.25m;
    private const decimal PriceBand1Score = 1.0m;
    private const decimal PriceBand2Score = 0.8m;
    private const decimal PriceBand3Score = 0.6m;
    private const decimal PriceBand4Score = 0.4m;
    private const decimal PriceFallbackScore = 0.2m;

    // Year-similarity bands — absolute year-difference thresholds.
    private const decimal YearExactScore = 1.0m;
    private const decimal YearOneOffScore = 0.8m;
    private const decimal YearTwoOffScore = 0.5m;
    private const decimal YearFallbackScore = 0.2m;

    // Length-similarity bands — diff% thresholds.
    private const decimal LengthBand1Diff = 0.02m;
    private const decimal LengthBand2Diff = 0.05m;
    private const decimal LengthBand3Diff = 0.10m;
    private const decimal LengthBand1Score = 1.0m;
    private const decimal LengthBand2Score = 0.8m;
    private const decimal LengthBand3Score = 0.6m;
    private const decimal LengthFallbackScore = 0.3m;

    private readonly ILogger<DeduplicationService> _logger;

    // Mapping of source variations to canonical names
    private static readonly Dictionary<string, string> SourceMappings = new(StringComparer.OrdinalIgnoreCase)
    {
        // YachtWorld variations
        { "yachtworld.com", "YachtWorld" },
        { "www.yachtworld.com", "YachtWorld" },
        { "yachtworld", "YachtWorld" },
        { "yacht world", "YachtWorld" },
        { "yacht-world", "YachtWorld" },

        // BoatTrader variations
        { "boattrader.com", "BoatTrader" },
        { "www.boattrader.com", "BoatTrader" },
        { "boattrader", "BoatTrader" },
        { "boat trader", "BoatTrader" },
        { "boat-trader", "BoatTrader" },

        // Boats.com variations
        { "boats.com", "Boats.com" },
        { "www.boats.com", "Boats.com" },
        { "boats", "Boats.com" },

        // SailboatListings variations
        { "sailboatlistings.com", "SailboatListings" },
        { "www.sailboatlistings.com", "SailboatListings" },
        { "sailboatlistings", "SailboatListings" },
        { "sailboat listings", "SailboatListings" },

        // SailboatData variations (for boat specs)
        { "sailboatdata.com", "SailboatData" },
        { "www.sailboatdata.com", "SailboatData" },
        { "sailboatdata", "SailboatData" },
        { "sailboat data", "SailboatData" },
    };

    // Tracking parameters to remove from URLs
    private static readonly HashSet<string> TrackingParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content",
        "fbclid", "gclid", "msclkid", "dclid",
        "ref", "source", "medium", "campaign",
        "mc_cid", "mc_eid", // Mailchimp
        "oly_anon_id", "oly_enc_id", // Outbrain
        "vero_id", "vero_conv", // Vero
        "_ga", "_gl", // Google Analytics
        "affiliate", "aff", "partner", "referrer"
    };

    // Regex patterns for extracting listing IDs
    private static readonly Regex[] ListingIdPatterns = new[]
    {
        new Regex(@"/boat[s]?/(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new Regex(@"/listing[s]?/(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new Regex(@"/(\d{6,})", RegexOptions.Compiled), // 6+ digit IDs
        new Regex(@"[?&]id=(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new Regex(@"[?&]listing_id=(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled),
    };

    // HIN validation pattern (12-17 characters, alphanumeric)
    private static readonly Regex HinValidationPattern = new(@"^[A-Z0-9]{12,17}$", RegexOptions.Compiled);

    public DeduplicationService(ILogger<DeduplicationService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public string NormalizeSource(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return UnknownSource;

        var trimmed = source.Trim();

        if (SourceMappings.TryGetValue(trimmed, out var canonical))
            return canonical;

        // Try extracting domain from URL
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            var host = uri.Host.ToLowerInvariant();
            if (host.StartsWith(WwwPrefix))
                host = host[WwwPrefix.Length..];

            if (SourceMappings.TryGetValue(host, out canonical))
                return canonical;
        }

        _logger.LogDebug("No source mapping found for '{Source}', using as-is", source);
        return trimmed;
    }

    public string NormalizeUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return string.Empty;

        try
        {
            var uri = new Uri(url.Trim(), UriKind.Absolute);

            // Lowercase scheme and host
            var scheme = uri.Scheme.ToLowerInvariant();
            var host = uri.Host.ToLowerInvariant();

            if (host.StartsWith(WwwPrefix))
                host = host[WwwPrefix.Length..];

            var queryParams = HttpUtility.ParseQueryString(uri.Query);
            var filteredParams = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (string? key in queryParams.AllKeys)
            {
                if (key != null && !TrackingParams.Contains(key))
                {
                    var value = queryParams[key];
                    if (!string.IsNullOrEmpty(value))
                        filteredParams[key] = value;
                }
            }

            // Build normalized query string (sorted parameters)
            var queryString = filteredParams.Count > 0
                ? "?" + string.Join("&", filteredParams.Select(kvp => $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"))
                : string.Empty;

            var path = uri.AbsolutePath.TrimEnd('/');
            if (string.IsNullOrEmpty(path))
                path = "/";

            // Build normalized URL (no fragment)
            var normalizedUrl = $"{scheme}://{host}{path}{queryString}";

            return normalizedUrl;
        }
        catch (UriFormatException ex)
        {
            _logger.LogWarning(ex, "Failed to parse URL for normalization: {Url}", url);
            return url.Trim().ToLowerInvariant();
        }
    }

    public string? NormalizeHIN(string? hin)
    {
        if (string.IsNullOrWhiteSpace(hin))
            return null;

        // Uppercase and remove separators
        var normalized = hin.ToUpperInvariant()
            .Replace("-", "")
            .Replace(" ", "")
            .Replace(".", "")
            .Trim();

        // Validate format (HinMinLength to HinMaxLength alphanumeric characters)
        if (normalized.Length < HinMinLength)
        {
            _logger.LogDebug("HIN too short after normalization: {HIN}", hin);
            return null;
        }

        if (!HinValidationPattern.IsMatch(normalized))
        {
            _logger.LogDebug("HIN contains invalid characters: {HIN}", hin);
            return null;
        }

        return normalized;
    }

    public string? ExtractListingIdFromUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        foreach (var pattern in ListingIdPatterns)
        {
            var match = pattern.Match(url);
            if (match.Success && match.Groups.Count > 1)
            {
                return match.Groups[1].Value;
            }
        }

        return null;
    }

    public decimal CalculateSimilarityScore(
        string? hin1, string? hin2,
        string? title1, string? title2,
        decimal? price1, decimal? price2,
        int? year1, int? year2,
        string? make1, string? make2,
        string? model1, string? model2,
        decimal? length1, decimal? length2)
    {
        decimal totalScore = 0m;
        decimal totalWeight = 0m;

        // HIN match (weight: 0.25) - Instant match if exact
        if (!string.IsNullOrEmpty(hin1) && !string.IsNullOrEmpty(hin2))
        {
            var normalizedHin1 = NormalizeHIN(hin1);
            var normalizedHin2 = NormalizeHIN(hin2);

            if (!string.IsNullOrEmpty(normalizedHin1) && !string.IsNullOrEmpty(normalizedHin2))
            {
                if (normalizedHin1 == normalizedHin2)
                {
                    // Exact HIN match - this is the same physical boat
                    return ExactHinScore;
                }
                totalWeight += HinWeight;
            }
        }

        // Title similarity
        if (!string.IsNullOrEmpty(title1) && !string.IsNullOrEmpty(title2))
        {
            var titleScore = BoatDataNormalizer.CalculateStringSimilarity(title1.ToLowerInvariant(), title2.ToLowerInvariant());
            totalScore += titleScore * TitleWeight;
            totalWeight += TitleWeight;
        }

        // Price similarity with tolerance bands
        if (price1.HasValue && price2.HasValue && price1.Value > 0 && price2.Value > 0)
        {
            var priceDiffPercent = Math.Abs(price1.Value - price2.Value) / Math.Max(price1.Value, price2.Value);
            var priceScore = priceDiffPercent <= PriceBand1Diff ? PriceBand1Score
                           : priceDiffPercent <= PriceBand2Diff ? PriceBand2Score
                           : priceDiffPercent <= PriceBand3Diff ? PriceBand3Score
                           : priceDiffPercent <= PriceBand4Diff ? PriceBand4Score
                           : PriceFallbackScore;
            totalScore += priceScore * PriceWeight;
            totalWeight += PriceWeight;
        }

        // Year similarity with +/-1 tolerance
        if (year1.HasValue && year2.HasValue && year1.Value > MinValidYear && year2.Value > MinValidYear)
        {
            var yearDiff = Math.Abs(year1.Value - year2.Value);
            var yearScore = yearDiff == 0 ? YearExactScore
                          : yearDiff == 1 ? YearOneOffScore
                          : yearDiff == 2 ? YearTwoOffScore
                          : YearFallbackScore;
            totalScore += yearScore * YearWeight;
            totalWeight += YearWeight;
        }

        // Make similarity
        if (!string.IsNullOrEmpty(make1) && !string.IsNullOrEmpty(make2))
        {
            var makeScore = BoatDataNormalizer.CalculateStringSimilarity(make1.ToLowerInvariant(), make2.ToLowerInvariant());
            totalScore += makeScore * MakeWeight;
            totalWeight += MakeWeight;
        }

        // Model similarity
        if (!string.IsNullOrEmpty(model1) && !string.IsNullOrEmpty(model2))
        {
            var modelScore = BoatDataNormalizer.CalculateStringSimilarity(model1.ToLowerInvariant(), model2.ToLowerInvariant());
            totalScore += modelScore * ModelWeight;
            totalWeight += ModelWeight;
        }

        // Length similarity
        if (length1.HasValue && length2.HasValue && length1.Value > 0 && length2.Value > 0)
        {
            var lengthDiffPercent = Math.Abs(length1.Value - length2.Value) / Math.Max(length1.Value, length2.Value);
            var lengthScore = lengthDiffPercent <= LengthBand1Diff ? LengthBand1Score
                            : lengthDiffPercent <= LengthBand2Diff ? LengthBand2Score
                            : lengthDiffPercent <= LengthBand3Diff ? LengthBand3Score
                            : LengthFallbackScore;
            totalScore += lengthScore * LengthWeight;
            totalWeight += LengthWeight;
        }

        // Normalize by total weight used
        return totalWeight > 0 ? totalScore / totalWeight : 0m;
    }

}
