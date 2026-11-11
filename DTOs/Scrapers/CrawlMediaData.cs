using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Strongly-typed representation of image data from Crawl4AI.
/// Replaces Dictionary&lt;string, object&gt; for individual image entries.
/// </summary>
public class CrawlImageData
{
    /// <summary>Image source URL</summary>
    [JsonPropertyName("src")]
    public string Src { get; set; } = string.Empty;

    /// <summary>Image alt text</summary>
    [JsonPropertyName("alt")]
    public string? Alt { get; set; }

    /// <summary>Image title attribute</summary>
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    /// <summary>Image description</summary>
    [JsonPropertyName("desc")]
    public string? Desc { get; set; }

    /// <summary>Image width in pixels</summary>
    [JsonPropertyName("width")]
    public int? Width { get; set; }

    /// <summary>Image height in pixels</summary>
    [JsonPropertyName("height")]
    public int? Height { get; set; }

    /// <summary>Image file size in bytes</summary>
    [JsonPropertyName("size")]
    public long? Size { get; set; }

    /// <summary>Image file format (jpg, png, webp, etc.)</summary>
    [JsonPropertyName("format")]
    public string? Format { get; set; }

    /// <summary>Whether this is a lazy-loaded image</summary>
    [JsonPropertyName("lazy")]
    public bool? Lazy { get; set; }

    /// <summary>Data-src attribute for lazy-loaded images</summary>
    [JsonPropertyName("data_src")]
    public string? DataSrc { get; set; }
}

/// <summary>
/// Strongly-typed representation of video data from Crawl4AI.
/// </summary>
public class CrawlVideoData
{
    /// <summary>Video source URL</summary>
    [JsonPropertyName("src")]
    public string Src { get; set; } = string.Empty;

    /// <summary>Video poster/thumbnail URL</summary>
    [JsonPropertyName("poster")]
    public string? Poster { get; set; }

    /// <summary>Video type/format (e.g., video/mp4)</summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    /// <summary>Video width in pixels</summary>
    [JsonPropertyName("width")]
    public int? Width { get; set; }

    /// <summary>Video height in pixels</summary>
    [JsonPropertyName("height")]
    public int? Height { get; set; }

    /// <summary>Video duration in seconds</summary>
    [JsonPropertyName("duration")]
    public double? Duration { get; set; }
}

/// <summary>
/// Strongly-typed representation of link data from Crawl4AI.
/// Replaces Dictionary&lt;string, object&gt; for individual link entries.
/// </summary>
public class CrawlLinkData
{
    /// <summary>Link URL</summary>
    [JsonPropertyName("href")]
    public string Href { get; set; } = string.Empty;

    /// <summary>Link text content</summary>
    [JsonPropertyName("text")]
    public string? Text { get; set; }

    /// <summary>Link title attribute</summary>
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    /// <summary>Link rel attribute (e.g., nofollow, noopener)</summary>
    [JsonPropertyName("rel")]
    public string? Rel { get; set; }

    /// <summary>Link target attribute (e.g., _blank)</summary>
    [JsonPropertyName("target")]
    public string? Target { get; set; }

    /// <summary>Whether this link is internal to the site</summary>
    [JsonPropertyName("is_internal")]
    public bool? IsInternal { get; set; }
}

/// <summary>
/// Collection of media (images and videos) extracted from a crawl.
/// Replaces Dictionary&lt;string, List&lt;Dictionary&lt;string, object&gt;&gt;&gt; for media data.
/// </summary>
public class CrawlMediaCollection
{
    /// <summary>List of extracted images</summary>
    [JsonPropertyName("images")]
    public List<CrawlImageData> Images { get; set; } = new();

    /// <summary>List of extracted videos</summary>
    [JsonPropertyName("videos")]
    public List<CrawlVideoData> Videos { get; set; } = new();

    /// <summary>Total count of all media items</summary>
    public int TotalCount => Images.Count + Videos.Count;

    /// <summary>Checks if there are any media items</summary>
    public bool HasMedia => Images.Count > 0 || Videos.Count > 0;
}

/// <summary>
/// Collection of links extracted from a crawl.
/// Replaces Dictionary&lt;string, List&lt;Dictionary&lt;string, object&gt;&gt;&gt; for links data.
/// </summary>
public class CrawlLinksCollection
{
    /// <summary>Internal links (same domain)</summary>
    [JsonPropertyName("internal")]
    public List<CrawlLinkData> Internal { get; set; } = new();

    /// <summary>External links (different domains)</summary>
    [JsonPropertyName("external")]
    public List<CrawlLinkData> External { get; set; } = new();

    /// <summary>Total count of all links</summary>
    public int TotalCount => Internal.Count + External.Count;

    /// <summary>Checks if there are any links</summary>
    public bool HasLinks => Internal.Count > 0 || External.Count > 0;

    /// <summary>Gets all links regardless of type</summary>
    public IEnumerable<CrawlLinkData> AllLinks => Internal.Concat(External);
}

/// <summary>
/// Helper class to convert between Dictionary-based media/links data and strongly-typed collections.
/// </summary>
public static class CrawlDataConverter
{
    /// <summary>
    /// Converts a Dictionary-based media collection to CrawlMediaCollection.
    /// </summary>
    public static CrawlMediaCollection? ToMediaCollection(Dictionary<string, List<Dictionary<string, object>>>? mediaDict)
    {
        if (mediaDict == null)
            return null;

        var result = new CrawlMediaCollection();

        if (mediaDict.TryGetValue("images", out var images))
        {
            result.Images = images.Select(ToImageData).ToList();
        }

        if (mediaDict.TryGetValue("videos", out var videos))
        {
            result.Videos = videos.Select(ToVideoData).ToList();
        }

        return result;
    }

    /// <summary>
    /// Converts a Dictionary-based links collection to CrawlLinksCollection.
    /// </summary>
    public static CrawlLinksCollection? ToLinksCollection(Dictionary<string, List<Dictionary<string, object>>>? linksDict)
    {
        if (linksDict == null)
            return null;

        var result = new CrawlLinksCollection();

        if (linksDict.TryGetValue("internal", out var internalLinks))
        {
            result.Internal = internalLinks.Select(ToLinkData).ToList();
        }

        if (linksDict.TryGetValue("external", out var externalLinks))
        {
            result.External = externalLinks.Select(ToLinkData).ToList();
        }

        return result;
    }

    private static CrawlImageData ToImageData(Dictionary<string, object> dict)
    {
        return new CrawlImageData
        {
            Src = GetString(dict, "src") ?? string.Empty,
            Alt = GetString(dict, "alt"),
            Title = GetString(dict, "title"),
            Desc = GetString(dict, "desc"),
            Width = GetInt(dict, "width"),
            Height = GetInt(dict, "height"),
            Size = GetLong(dict, "size"),
            Format = GetString(dict, "format"),
            Lazy = GetBool(dict, "lazy"),
            DataSrc = GetString(dict, "data_src")
        };
    }

    private static CrawlVideoData ToVideoData(Dictionary<string, object> dict)
    {
        return new CrawlVideoData
        {
            Src = GetString(dict, "src") ?? string.Empty,
            Poster = GetString(dict, "poster"),
            Type = GetString(dict, "type"),
            Width = GetInt(dict, "width"),
            Height = GetInt(dict, "height"),
            Duration = GetDouble(dict, "duration")
        };
    }

    private static CrawlLinkData ToLinkData(Dictionary<string, object> dict)
    {
        return new CrawlLinkData
        {
            Href = GetString(dict, "href") ?? string.Empty,
            Text = GetString(dict, "text"),
            Title = GetString(dict, "title"),
            Rel = GetString(dict, "rel"),
            Target = GetString(dict, "target"),
            IsInternal = GetBool(dict, "is_internal")
        };
    }

    private static string? GetString(Dictionary<string, object> dict, string key)
    {
        if (dict.TryGetValue(key, out var value))
        {
            return value?.ToString();
        }
        return null;
    }

    private static int? GetInt(Dictionary<string, object> dict, string key)
    {
        if (dict.TryGetValue(key, out var value))
        {
            if (value is int i) return i;
            if (value is long l) return (int)l;
            if (value is double d) return (int)d;
            if (value is string s && int.TryParse(s, out var parsed)) return parsed;
        }
        return null;
    }

    private static long? GetLong(Dictionary<string, object> dict, string key)
    {
        if (dict.TryGetValue(key, out var value))
        {
            if (value is long l) return l;
            if (value is int i) return i;
            if (value is double d) return (long)d;
            if (value is string s && long.TryParse(s, out var parsed)) return parsed;
        }
        return null;
    }

    private static double? GetDouble(Dictionary<string, object> dict, string key)
    {
        if (dict.TryGetValue(key, out var value))
        {
            if (value is double d) return d;
            if (value is int i) return i;
            if (value is long l) return l;
            if (value is decimal dec) return (double)dec;
            if (value is string s && double.TryParse(s, out var parsed)) return parsed;
        }
        return null;
    }

    private static bool? GetBool(Dictionary<string, object> dict, string key)
    {
        if (dict.TryGetValue(key, out var value))
        {
            if (value is bool b) return b;
            if (value is string s) return s.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        return null;
    }
}
