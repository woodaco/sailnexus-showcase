using System.Text.RegularExpressions;

namespace SailNexus.Services.Boats;

/// <summary>
/// Implementation of <see cref="IBoatUrlDiscoveryService"/>. Owns the HTTP
/// client used for candidate-URL probing and the static domain/variation
/// tables for known boat-spec sources. Behaviour is byte-for-byte the same
/// as the former BoatDataScrapingService.UrlDiscovery + .Specifications
/// partial methods this class replaces.
/// </summary>
public class BoatUrlDiscoveryService : IBoatUrlDiscoveryService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<BoatUrlDiscoveryService> _logger;

    public BoatUrlDiscoveryService(
        IHttpClientFactory httpClientFactory,
        ILogger<BoatUrlDiscoveryService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<List<string>> FindSpecificationUrlsAsync(
        string make,
        string model,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Finding specification URLs for {Make} {Model}", make, model);

        var urls = new List<string>();

        try
        {
            // Try sailboatdata.com first (most )
            var sailboatDataUrl = await FindSailboatDataUrlAsync(make, model, cancellationToken);
            if (!string.IsNullOrEmpty(sailboatDataUrl))
            {
                urls.Add(sailboatDataUrl);
            }

            // Try other sources
            var ybwUrl = await FindYBWUrlAsync(make, model, cancellationToken);
            if (!string.IsNullOrEmpty(ybwUrl))
            {
                urls.Add(ybwUrl);
            }

            // Try manufacturer website
            var manufacturerUrl = await FindManufacturerUrlAsync(make, model, cancellationToken);
            if (!string.IsNullOrEmpty(manufacturerUrl))
            {
                urls.Add(manufacturerUrl);
            }

            _logger.LogDebug("Found {UrlCount} potential specification URLs for {Make} {Model}",
                urls.Count, make, model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding specification URLs for {Make} {Model}", make, model);
        }

        return urls;
    }

    public async Task<bool> CanScrapeUrlAsync(string url)
    {
        try
        {
            var httpClient = _httpClientFactory.CreateClient();
            var response = await httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return false;

            var content = await response.Content.ReadAsStringAsync();

            var specIndicators = new[]
            {
                "length overall", "loa", "beam", "draft", "displacement",
                "specifications", "boat specs", "technical data",
                "dimensions", "rigging", "sail area", "designer"
            };

            return specIndicators.Any(indicator =>
                content.Contains(indicator, StringComparison.OrdinalIgnoreCase));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogDebug(ex, "HTTP request failed while checking if URL is scrapable: {Url}", url);
            return false;
        }
    }

    private async Task<string?> FindSailboatDataUrlAsync(string make, string model, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogDebug("Finding sailboatdata.com URL for {Make} {Model}", make, model);

            // Try multiple URL construction strategies for sailboatdata.com
            var candidateUrls = GenerateSailboatDataCandidateUrls(make, model);

            foreach (var url in candidateUrls)
            {
                try
                {
                    _logger.LogDebug("Trying candidate URL: {Url}", url);
                    var httpClient = _httpClientFactory.CreateClient();
                    var response = await httpClient.GetAsync(url, cancellationToken);

                    if (response.IsSuccessStatusCode)
                    {
                        var content = await response.Content.ReadAsStringAsync(cancellationToken);

                        // Verify this page contains boat specifications
                        if (IsSailboatDataBoatPage(content, make, model))
                        {
                            _logger.LogInformation("Found valid sailboatdata.com URL: {Url}", url);
                            return url;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Error checking candidate URL {Url}", url);
                }
            }

            // If direct URLs don't work, try search approach
            return await SearchSailboatDataAsync(make, model, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error finding sailboatdata.com URL for {Make} {Model}", make, model);
        }

        return null;
    }

    private static List<string> GenerateSailboatDataCandidateUrls(string make, string model)
    {
        var urls = new List<string>();

        // Clean up make and model for URL generation
        var cleanMake = CleanForUrl(make);
        var cleanModel = CleanForUrl(model);

        // Common sailboatdata.com URL patterns - uses /sailboat/ not /boat/
        urls.Add($"https://sailboatdata.com/sailboat/{cleanMake}-{cleanModel}");
        urls.Add($"https://sailboatdata.com/sailboat/{cleanMake}_{cleanModel}");
        urls.Add($"https://sailboatdata.com/viewrecord.php?boat={cleanMake}-{cleanModel}");
        urls.Add($"https://sailboatdata.com/viewrecord.php?boat={cleanMake}_{cleanModel}");

        // Try with model number variations
        var modelWithoutSpaces = model.Replace(" ", "");
        var modelWithDashes = model.Replace(" ", "-");

        urls.Add($"https://sailboatdata.com/sailboat/{cleanMake}-{CleanForUrl(modelWithoutSpaces)}");
        urls.Add($"https://sailboatdata.com/sailboat/{cleanMake}-{CleanForUrl(modelWithDashes)}");

        // Try common manufacturer name variations
        var makeVariations = GetMakeVariations(make);
        foreach (var makeVar in makeVariations)
        {
            var cleanMakeVar = CleanForUrl(makeVar);
            urls.Add($"https://sailboatdata.com/sailboat/{cleanMakeVar}-{cleanModel}");
            urls.Add($"https://sailboatdata.com/viewrecord.php?boat={cleanMakeVar}-{cleanModel}");
        }

        return urls.Distinct().ToList();
    }

    private static string CleanForUrl(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        return input.ToLowerInvariant()
            .Replace(" ", "-")
            .Replace(".", "")
            .Replace("'", "")
            .Replace("\"", "")
            .Replace("/", "-")
            .Replace("\\", "-")
            .Replace("&", "and")
            .Trim('-');
    }

    private static List<string> GetMakeVariations(string make)
    {
        var variations = new List<string> { make };

        // Common manufacturer name variations
        var makeVariations = new Dictionary<string, string[]>
        {
            ["Beneteau"] = new[] { "Beneteau", "Beneteaus" },
            ["Catalina"] = new[] { "Catalina", "Catalina Yachts" },
            ["Hunter"] = new[] { "Hunter", "Hunter Marine" },
            ["Jeanneau"] = new[] { "Jeanneau", "Jeanneaus" },
            ["Pearson"] = new[] { "Pearson", "Pearson Yachts" },
            ["C&C"] = new[] { "C&C", "C and C", "CandC", "CC" },
            ["J/Boats"] = new[] { "J/Boats", "J-Boats", "JBoats", "J Boats" },
            ["Bavaria"] = new[] { "Bavaria", "Bavaria Yachts" }
        };

        foreach (var kvp in makeVariations)
        {
            if (make.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
            {
                variations.AddRange(kvp.Value);
                break;
            }
        }

        return variations.Distinct().ToList();
    }

    private static bool IsSailboatDataBoatPage(string content, string make, string model)
    {
        var specIndicators = new[]
        {
            "LOA", "LWL", "Beam", "Draft", "Displacement", "Ballast",
            "Designer:", "Builder:", "Construction:", "Rigging:",
            "Sail Area", "Hull Type", "First Built", "Last Built"
        };

        var hasSpecs = specIndicators.Any(indicator =>
            content.Contains(indicator, StringComparison.OrdinalIgnoreCase));

        // Verify make and model are mentioned
        var hasMake = content.Contains(make, StringComparison.OrdinalIgnoreCase);
        var hasModel = content.Contains(model, StringComparison.OrdinalIgnoreCase);

        return hasSpecs && hasMake && hasModel;
    }

    private async Task<string?> SearchSailboatDataAsync(string make, string model, CancellationToken cancellationToken)
    {
        try
        {
            // Use sailboatdata.com search functionality
            var searchUrl = $"https://sailboatdata.com/search.php?maker={Uri.EscapeDataString(make)}&model={Uri.EscapeDataString(model)}";
            var httpClient = _httpClientFactory.CreateClient();
            var response = await httpClient.GetStringAsync(searchUrl, cancellationToken);

            // Look for boat page links in search results (sailboatdata.com uses /sailboat/ path)
            var linkPattern = @"<a[^>]+href=[""']([^""']*(?:viewrecord\.php|sailboat/|boat/)[^""']*)[""'][^>]*>";
            var matches = Regex.Matches(response, linkPattern, RegexOptions.IgnoreCase);

            foreach (Match match in matches)
            {
                var relativeUrl = match.Groups[1].Value;
                var fullUrl = relativeUrl.StartsWith("http") ? relativeUrl : $"https://sailboatdata.com/{relativeUrl.TrimStart('/')}";

                // Verify this URL contains the boat we're looking for
                if (await VerifyBoatUrl(fullUrl, make, model, cancellationToken))
                {
                    _logger.LogInformation("Found sailboatdata.com URL via search: {Url}", fullUrl);
                    return fullUrl;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error searching sailboatdata.com for {Make} {Model}", make, model);
        }

        return null;
    }

    private async Task<string?> FindYBWUrlAsync(string make, string model, CancellationToken cancellationToken)
    {
        try
        {
            // Search YBW for boat reviews
            var searchUrl = $"https://www.ybw.com/search?q={Uri.EscapeDataString($"{make} {model} review")}";
            var httpClient = _httpClientFactory.CreateClient();
            var response = await httpClient.GetStringAsync(searchUrl, cancellationToken);

            // Look for review page links
            var linkPattern = @"<a[^>]+href=[""']([^""']*boat-reviews/[^""']*)[""'][^>]*>";
            var matches = Regex.Matches(response, linkPattern, RegexOptions.IgnoreCase);

            return matches.Cast<Match>()
                .Select(m => m.Groups[1].Value)
                .Select(url => url.StartsWith("http") ? url : $"https://www.ybw.com{url}")
                .FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error finding YBW URL for {Make} {Model}", make, model);
        }

        return null;
    }

    /// <summary>
    /// Known manufacturer domains for direct URL lookup
    /// </summary>
    private static readonly Dictionary<string, string> ManufacturerDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        { "Beneteau", "beneteau.com" },
        { "Jeanneau", "jeanneau.com" },
        { "Bavaria", "bavaria-yachts.com" },
        { "Catalina", "catalinayachts.com" },
        { "Hunter", "marlow-hunter.com" },
        { "Hallberg-Rassy", "hallberg-rassy.com" },
        { "Hanse", "hansegroup.com" },
        { "Dufour", "dufour-yachts.com" },
        { "Lagoon", "catamarans-lagoon.com" },
        { "Fountaine Pajot", "fountaine-pajot.com" },
        { "Island Packet", "ipy.com" },
        { "Tartan", "tartanyachts.com" },
        { "J Boats", "jboats.com" },
        { "X-Yachts", "x-yachts.com" },
        { "Oyster", "oysteryachts.com" },
        { "Najad", "najad.se" },
        { "Swan", "nautor.fi" },
        { "Moody", "moodyboats.com" },
        { "Dehler", "dehler.com" },
        { "Contest", "contestyachts.com" }
    };

    private async Task<string?> FindManufacturerUrlAsync(string make, string model, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(make) || string.IsNullOrWhiteSpace(model))
            return null;

        if (!ManufacturerDomains.TryGetValue(make, out var domain))
        {
            _logger.LogDebug("No known manufacturer domain for {Make}", make);
            return null;
        }

        var normalizedModel = model.Replace(" ", "-").ToLowerInvariant();
        var normalizedModelNoSpaces = model.Replace(" ", "").ToLowerInvariant();

        // Try common URL patterns used by boat manufacturers
        var urlPatterns = new[]
        {
            $"https://www.{domain}/boats/{normalizedModel}",
            $"https://www.{domain}/models/{normalizedModel}",
            $"https://www.{domain}/sailboats/{normalizedModel}",
            $"https://www.{domain}/en/boats/{normalizedModel}",
            $"https://www.{domain}/yachts/{normalizedModel}",
            $"https://www.{domain}/{normalizedModel}",
            $"https://www.{domain}/boats/{normalizedModelNoSpaces}",
            $"https://www.{domain}/{normalizedModelNoSpaces}"
        };

        foreach (var url in urlPatterns)
        {
            if (await VerifyUrlExistsAsync(url, cancellationToken))
            {
                _logger.LogInformation("Found manufacturer URL for {Make} {Model}: {Url}", make, model, url);
                return url;
            }
        }

        _logger.LogDebug("Could not find manufacturer URL for {Make} {Model} on {Domain}", make, model, domain);
        return null;
    }

    private async Task<bool> VerifyUrlExistsAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            var httpClient = _httpClientFactory.CreateClient();
            httpClient.Timeout = TimeSpan.FromSeconds(10);

            var request = new HttpRequestMessage(HttpMethod.Head, url);
            var response = await httpClient.SendAsync(request, cancellationToken);

            // Accept 200 OK or redirects (301, 302, 307, 308)
            return response.IsSuccessStatusCode ||
                   (int)response.StatusCode >= 300 && (int)response.StatusCode < 400;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "URL verification failed for {Url}", url);
            return false;
        }
    }

    private async Task<bool> VerifyBoatUrl(string url, string make, string model, CancellationToken cancellationToken)
    {
        try
        {
            var httpClient = _httpClientFactory.CreateClient();
            var response = await httpClient.GetStringAsync(url, cancellationToken);

            return response.Contains(make, StringComparison.OrdinalIgnoreCase) &&
                   response.Contains(model, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
