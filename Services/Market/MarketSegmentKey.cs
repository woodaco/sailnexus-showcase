using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SailNexus.DTOs.Market;

namespace SailNexus.Services.Market;

public static class MarketSegmentKey
{
    public static string Compute(MarketQuery query)
    {
        var priceBucket = BucketPrice(query.MinPrice, query.MaxPrice);
        var lengthBucket = BucketLength(query.MinLengthFt, query.MaxLengthFt);
        var region = NormalizeRegion(query.Locations);
        var make = Normalize(query.Make);
        var model = Normalize(query.Model);

        var canonical = string.Join(
            "|",
            $"p={priceBucket}",
            $"l={lengthBucket}",
            $"mk={make}",
            $"mo={model}",
            $"r={region}");

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes, 0, 12).ToLowerInvariant();
    }

    private static string BucketPrice(decimal? min, decimal? max)
    {
        if (!min.HasValue && !max.HasValue) return "any";
        var minBucket = min.HasValue ? ((int)(min.Value / 25_000)).ToString(CultureInfo.InvariantCulture) : "-";
        var maxBucket = max.HasValue ? ((int)(max.Value / 25_000)).ToString(CultureInfo.InvariantCulture) : "-";
        return $"{minBucket}_{maxBucket}";
    }

    private static string BucketLength(decimal? min, decimal? max)
    {
        if (!min.HasValue && !max.HasValue) return "any";
        var minBucket = min.HasValue ? ((int)(min.Value / 5)).ToString(CultureInfo.InvariantCulture) : "-";
        var maxBucket = max.HasValue ? ((int)(max.Value / 5)).ToString(CultureInfo.InvariantCulture) : "-";
        return $"{minBucket}_{maxBucket}";
    }

    private static string NormalizeRegion(IReadOnlyList<string> locations)
    {
        if (locations is null || locations.Count == 0) return "any";
        var normalized = locations
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l.Trim().ToLowerInvariant())
            .OrderBy(l => l, StringComparer.Ordinal);
        return string.Join(",", normalized);
    }

    private static string Normalize(string? value)
        => string.IsNullOrWhiteSpace(value) ? "any" : value.Trim().ToLowerInvariant();
}
