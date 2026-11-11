using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SailNexus.Models.Listings;

namespace SailNexus.Utilities;

/// <summary>
/// Generates (site, fixtureName) pairs for fixtures promoted from approved
/// moderation. The site folder must match the directory layout under
/// <c>scraper_service/tests/integration/fixtures/{site}/</c> that
/// <c>capture_fixture.py</c> and <c>extract_fixtures.py</c> already use.
/// </summary>
public static class FixtureNameGenerator
{
    // DB column for FixtureName is nvarchar(300); soft cap leaves headroom
    // for collision suffixes and avoids ever hitting the hard limit.
    private const int MaxFixtureNameLength = 280;

    /// <summary>
    /// Map from URL host (with or without leading "www.") to the filesystem
    /// folder name used by the fixture pipeline. Only the four sites that
    /// <c>tools/capture_manifest.json</c> uses are mapped explicitly; unknown
    /// hosts fall back to a cleaned host name.
    /// </summary>
    private static readonly Dictionary<string, string> HostToSiteFolder = new(StringComparer.OrdinalIgnoreCase)
    {
        { "yachtworld.com", "yachtworld" },
        { "boattrader.com", "boattrader" },
        { "sailboatlistings.com", "sailboatlistings" },
        { "sailboatdata.com", "sailboatdata" },
    };

    /// <summary>
    /// Build the target site + fixture name for a listing.
    /// Pattern: <c>{year}-{make-slug}-{model-slug}-L{listingId}</c>.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when the listing is missing
    /// an Id or a valid source URL.</exception>
    public static (string Site, string FixtureName) Build(BoatListing listing)
    {
        if (listing is null) throw new ArgumentNullException(nameof(listing));
        if (listing.Id <= 0)
            throw new ArgumentException("Listing must be persisted before fixture naming", nameof(listing));

        var site = ResolveSite(listing.SourceUrl);

        var year = listing.Year is > 0 ? listing.Year.Value.ToString(CultureInfo.InvariantCulture) : "unknown-year";
        var make = Slug(listing.Make);
        var model = Slug(listing.Model);

        // Suffix guarantees uniqueness across promotions (the unique
        // (Site, FixtureName) index in the DB catches any bug in this helper).
        var name = $"{year}-{make}-{model}-L{listing.Id}";

        // Soft cap for DB column length (300) — realistically names stay
        // well under this, but a pathological model string could push it.
        if (name.Length > MaxFixtureNameLength)
            name = name[..MaxFixtureNameLength];

        return (site, name);
    }

    /// <summary>
    /// Map a source URL to the filesystem folder name. Exposed for tests.
    /// </summary>
    public static string ResolveSite(string? sourceUrl)
    {
        if (string.IsNullOrWhiteSpace(sourceUrl))
            return "unknown";

        string host;
        try
        {
            host = new Uri(sourceUrl).Host.ToLowerInvariant();
        }
        catch (UriFormatException)
        {
            return "unknown";
        }

        if (host.StartsWith("www.", StringComparison.Ordinal))
            host = host[4..];
        if (host.StartsWith("m.", StringComparison.Ordinal))
            host = host[2..];

        if (HostToSiteFolder.TryGetValue(host, out var folder))
            return folder;

        // Fallback: first label before the TLD, e.g. "example.co.uk" -> "example".
        var parts = host.Split('.');
        if (parts.Length >= 2)
            return Slug(parts[^2]);

        return Slug(host);
    }

    /// <summary>
    /// Lowercase, ASCII, hyphen-separated slug. Strips diacritics, apostrophes,
    /// and any non-alphanumeric character. Returns "unknown" for null/empty.
    /// </summary>
    public static string Slug(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "unknown";

        // Strip diacritics
        var normalized = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }
        var ascii = sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();

        // Replace any run of non [a-z0-9] with a single hyphen
        var slug = Regex.Replace(ascii, @"[^a-z0-9]+", "-").Trim('-');

        return string.IsNullOrEmpty(slug) ? "unknown" : slug;
    }
}
