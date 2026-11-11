namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Pure static utilities for content-addressable image storage —
/// hash computation, storage-path layout, URL formatting, content-type
/// classification, and the CDN-prefix stripping used by both the direct
/// downloader (for Referer headers) and the FlareSolverr proxy path
/// (for cookie domain scoping).
///
/// Lifted from the old <c>ContentAddressableImageStorage</c> partial-class
/// god as part of the T-0688 image-trio split. None of these methods
/// touch I/O or DI services — keep them pure.
/// </summary>
internal static class ContentAddressablePathUtils
{
    /// <summary>
    /// Compute SHA256 hash of image bytes, returning the first 32 hex
    /// characters. Matches the layout of the legacy storage paths
    /// (<c>{hash[0:2]}/{hash[2:4]}/{fullhash}.{ext}</c>).
    /// </summary>
    public static string ComputeContentHash(byte[] imageBytes)
    {
        return SailNexus.Infrastructure.CryptoUtility.ComputeSha256(imageBytes)[..32];
    }

    /// <summary>
    /// Get the storage path for a content hash: "ab/cd/abcdef123456.jpg".
    /// </summary>
    public static string GetStoragePath(string contentHash, string extension)
    {
        var dir1 = contentHash[..2];
        var dir2 = contentHash[2..4];
        return Path.Combine(dir1, dir2, $"{contentHash}{extension}");
    }

    public static string GetImageUrl(string contentHash, string size = "original")
    {
        if (size == "original")
            return $"/api/images/{contentHash}";
        return $"/api/images/{contentHash}?size={size}";
    }

    public static string GetResizedPath(string originalPath, string size)
    {
        var dir = Path.GetDirectoryName(originalPath) ?? "";
        var hash = Path.GetFileNameWithoutExtension(originalPath);
        return Path.Combine(dir, $"{hash}_{size}.webp");
    }

    public static string GetExtensionFromMimeType(string? mimeType) => mimeType?.ToLowerInvariant() switch
    {
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        "image/webp" => ".webp",
        "image/gif" => ".gif",
        "image/bmp" => ".bmp",
        "image/tiff" => ".tiff",
        _ => ".jpg"
    };

    public static string GetMimeTypeFromExtension(string extension) => extension.ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".gif" => "image/gif",
        ".bmp" => "image/bmp",
        ".tiff" or ".tif" => "image/tiff",
        _ => "image/jpeg"
    };

    public static bool IsValidImageContentType(string? contentType)
    {
        if (string.IsNullOrEmpty(contentType))
            return false;

        var validTypes = new[]
        {
            "image/jpeg", "image/jpg", "image/png", "image/webp",
            "image/gif", "image/bmp", "image/tiff"
        };

        return validTypes.Any(t => contentType.StartsWith(t, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Extract the base (registrable) domain from a hostname by stripping
    /// common CDN prefixes. e.g. images.boattrader.com -> boattrader.com.
    /// </summary>
    public static string GetBaseDomain(string host)
    {
        string[] cdnPrefixes = ["images.", "img.", "cdn.", "static.", "media.", "assets."];
        foreach (var prefix in cdnPrefixes)
        {
            if (host.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var stripped = host[prefix.Length..];
                if (stripped.Contains('.'))
                    return stripped;
            }
        }
        return host;
    }

    /// <summary>
    /// Get the appropriate Referer host for a CDN URL. Strips common CDN
    /// prefixes (images., img., cdn., static.) to derive the parent site
    /// domain, then prepends www. to match typical Referer patterns CDNs
    /// expect.
    /// </summary>
    public static string? GetRefererHost(Uri? uri)
    {
        if (uri == null) return null;
        var host = uri.Host;

        var baseDomain = GetBaseDomain(host);

        if (host != baseDomain && !baseDomain.StartsWith("www."))
            return $"www.{baseDomain}";

        return host;
    }

    /// <summary>
    /// Get the site homepage URL to visit through FlareSolverr for cookie
    /// extraction. Derives the parent site from the CDN hostname so cookies
    /// scope correctly.
    /// </summary>
    public static string GetSiteHomepageUrl(string host)
    {
        var baseDomain = GetBaseDomain(host);
        return $"https://www.{baseDomain}/";
    }

    /// <summary>
    /// Recursively delete empty directories up to (but not including)
    /// <paramref name="rootPath"/>.
    /// </summary>
    public static void CleanupEmptyDirectories(string directory, string rootPath, ILogger logger)
    {
        try
        {
            while (!string.IsNullOrEmpty(directory) &&
                   directory != rootPath &&
                   Directory.Exists(directory) &&
                   !Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
                directory = Path.GetDirectoryName(directory) ?? "";
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug("Could not clean up empty directory: {Error}", ex.Message);
        }
    }
}
