using System.Web;

namespace SailNexus.Services.Boats;

/// <summary>
/// Optimizes image URLs from boat marketplace CDNs to request full resolution
/// instead of thumbnails. Many CDNs serve resized images via query parameters
/// (e.g. ?w=175 for 175px thumbnails). This class detects those patterns and
/// upgrades them to request the highest available resolution.
/// </summary>
public static class ImageUrlOptimizer
{
    private const int FullResWidth = 1600;
    private const int SmallWidthThreshold = 800;

    private static readonly HashSet<string> ResizeParamHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "images.boattrader.com",
        "images.boatsgroup.com",
        "img.boatsgroup.com",
        "images.yachtworld.com",
        "img.yachtworld.com",
        "images.boats.com",
    };

    private static readonly HashSet<string> WidthParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "w", "width", "maxwidth", "max-width"
    };

    private static readonly HashSet<string> HeightParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "h", "height", "maxheight", "max-height"
    };

    /// <summary>
    /// Resolve a potentially-relative image URL against an absolute base URL
    /// (typically the listing page URL). Returns the URL unchanged if it's
    /// already absolute, or if no valid base URL is available for resolution.
    ///
    /// This is required when image URLs are extracted from HTML as root-relative
    /// paths (e.g. "/sailimg/m/104720/main.jpg") and must be combined with the
    /// listing page's origin (e.g. "https://www.sailboatlistings.com") before
    /// being handed to HttpClient, which only accepts absolute URIs.
    /// </summary>
    public static string ResolveAbsolute(string url, string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(url))
            return url;

        // Already absolute — nothing to do.
        if (Uri.TryCreate(url, UriKind.Absolute, out _))
            return url;

        // Cannot resolve without an absolute base.
        if (string.IsNullOrWhiteSpace(baseUrl) ||
            !Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
        {
            return url;
        }

        return Uri.TryCreate(baseUri, url, out var resolved)
            ? resolved.ToString()
            : url;
    }

    /// <summary>
    /// Optimize an image URL to request full resolution from CDNs that use
    /// query-parameter-based resizing. Returns the original URL unchanged if
    /// no optimization is applicable.
    /// </summary>
    public static string Optimize(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return url;

        try
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return url;

            var host = uri.Host;

            // Only optimize known CDN hosts or URLs with detected small resize params
            var isKnownCdn = ResizeParamHosts.Contains(host);
            if (!isKnownCdn && string.IsNullOrEmpty(uri.Query))
                return url;

            var queryParams = HttpUtility.ParseQueryString(uri.Query);
            if (queryParams.Count == 0)
                return url;

            bool modified = false;

            bool hasSmallWidth = false;
            foreach (string key in queryParams)
            {
                if (key != null && WidthParams.Contains(key) &&
                    int.TryParse(queryParams[key], out int currentWidth) &&
                    currentWidth < SmallWidthThreshold)
                {
                    hasSmallWidth = true;
                    break;
                }
            }

            if (!isKnownCdn && !hasSmallWidth)
                return url;

            // Upgrade width parameters
            foreach (string key in queryParams.AllKeys)
            {
                if (key != null && WidthParams.Contains(key) &&
                    int.TryParse(queryParams[key], out int currentWidth) &&
                    currentWidth < FullResWidth)
                {
                    queryParams[key] = FullResWidth.ToString();
                    modified = true;
                }
            }

            foreach (string key in queryParams.AllKeys.Where(k => k != null && HeightParams.Contains(k)).ToArray())
            {
                queryParams.Remove(key!);
                modified = true;
            }

            if (!modified)
                return url;

            var builder = new UriBuilder(uri)
            {
                Query = queryParams.ToString()
            };

            return builder.Uri.ToString();
        }
        catch
        {
            return url;
        }
    }
}
