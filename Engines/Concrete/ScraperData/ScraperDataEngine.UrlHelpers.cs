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

    public string NormalizeListingUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return url ?? string.Empty;

        var trimmed = url.Trim();

        // Relative URLs (starting with /) should be preserved as-is.
        // On Linux, Uri.TryCreate treats "/" paths as absolute file:// URIs.
        if (trimmed.StartsWith('/'))
            return trimmed;

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            return trimmed;

        try
        {
            var builder = new UriBuilder(uri)
            {
                Scheme = uri.Scheme.ToLowerInvariant(),
                Host = uri.Host.ToLowerInvariant(),
                Fragment = string.Empty
            };

            // Parse and filter query params
            var query = (builder.Query ?? string.Empty).TrimStart('?');
            if (!string.IsNullOrWhiteSpace(query))
            {
                var dropParams = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "fbclid", "gclid", "msclkid", "igshid", "_ga", "_gid",
                    "ref", "ref_", "source", "medium", "campaign"
                };

                var kept = new List<KeyValuePair<string, string>>();
                var pairs = query.Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                foreach (var pair in pairs)
                {
                    var idx = pair.IndexOf('=');
                    var key = idx >= 0 ? pair.Substring(0, idx) : pair;
                    var value = idx >= 0 ? pair.Substring(idx + 1) : string.Empty;

                    if (string.IsNullOrWhiteSpace(key))
                        continue;

                    var keyLower = key.ToLowerInvariant();
                    if (keyLower.StartsWith("utm_", StringComparison.Ordinal))
                        continue;
                    if (dropParams.Contains(key))
                        continue;

                    var decodedKey = Uri.UnescapeDataString(key);
                    var decodedValue = Uri.UnescapeDataString(value);
                    kept.Add(new KeyValuePair<string, string>(decodedKey, decodedValue));
                }

                kept = kept
                    .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(kv => kv.Value, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                builder.Query = string.Join("&",
                    kept.Select(kv =>
                        string.IsNullOrEmpty(kv.Value)
                            ? Uri.EscapeDataString(kv.Key)
                            : $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"
                    )
                );
            }
            else
            {
                builder.Query = string.Empty;
            }

            return builder.Uri.ToString().TrimEnd('/');
        }
        catch (UriFormatException)
        {
            return trimmed.TrimEnd('/');
        }
    }

    public string GetSourceNameFromUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return "Unknown";

        try
        {
            var uri = new Uri(url);
            var host = uri.Host.ToLowerInvariant();

            // Remove common prefixes
            if (host.StartsWith("www."))
                host = host.Substring(4);
            if (host.StartsWith("m."))
                host = host.Substring(2);

            // Look up known domain in static mapping
            if (DomainToSourceName.TryGetValue(host, out var friendlyName))
                return friendlyName;

            // Try matching root domain (for subdomains)
            foreach (var mapping in DomainToSourceName)
            {
                if (host.EndsWith("." + mapping.Key))
                    return mapping.Value;
            }

            // Fall back to cleaned domain name
            var domainParts = host.Split('.');
            var mainDomain = domainParts.Length > 1 ? domainParts[^2] : domainParts[0];

            var words = mainDomain.Split('-', '_')
                .Where(w => !string.IsNullOrWhiteSpace(w))
                .Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1).ToLowerInvariant());

            return string.Join(" ", words);
        }
        catch (UriFormatException)
        {
            return "Unknown";
        }
    }

    public bool IsValidImageUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;

        if (uri.Scheme != "http" && uri.Scheme != "https")
            return false;

        if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            return false;

        if (url.StartsWith("blob:", StringComparison.OrdinalIgnoreCase))
            return false;

        var lowerUrl = url.ToLowerInvariant();
        if (lowerUrl.Contains("pixel") ||
            lowerUrl.Contains("1x1") ||
            lowerUrl.Contains("spacer") ||
            lowerUrl.Contains("blank.gif") ||
            lowerUrl.Contains("transparent.png"))
            return false;

        var validExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".tiff", ".tif" };
        var hasValidExtension = validExtensions.Any(ext => lowerUrl.Contains(ext));

        var hasImageIndicator = lowerUrl.Contains("/image") ||
                                lowerUrl.Contains("/photo") ||
                                lowerUrl.Contains("/pic") ||
                                lowerUrl.Contains("/img") ||
                                lowerUrl.Contains("images/") ||
                                lowerUrl.Contains("photos/") ||
                                lowerUrl.Contains("media/") ||
                                lowerUrl.Contains("cdn") ||
                                lowerUrl.Contains("cloudinary") ||
                                lowerUrl.Contains("imgix");

        return hasValidExtension || hasImageIndicator || lowerUrl.Length > 20;
    }

}
