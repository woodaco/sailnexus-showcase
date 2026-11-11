using System.Text.Json;
using System.Text.Json.Serialization;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;

namespace SailNexus.Services.Alerts;

/// <summary>
/// Deserializes <see cref="AlertSubscription.CriteriaJson"/> into strongly-typed
/// records based on the subscription's <see cref="AlertSubscription.Kind"/>.
///
/// The stored JSON shape is determined by <see cref="AlertSubscription.Kind"/>
/// and validated at write time by the controller validator (Phase D). Read-side
/// deserialization must also validate — a subscription with malformed JSON is
/// logged and skipped by the matcher, not crash it.
///
/// Uses <see cref="JsonSerializerOptions"/> with case-insensitive property
/// names to tolerate both camelCase (frontend) and PascalCase (backend-written)
/// JSON.
/// </summary>
public static class CriteriaSerializer
{
    /// <summary>
    /// Canonical JSON options used by every write path that populates
    /// <c>AlertSubscription.CriteriaJson</c>. Lowercase field names and
    /// null-skipping are deliberate: the database's <c>CriteriaHash</c>
    /// computed column hashes this string verbatim, so two write paths that
    /// produce logically-equivalent criteria MUST produce byte-identical JSON
    /// or the filtered-unique dedup index can't detect duplicates across them.
    /// </summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    public static BoatWatchCriteria? DeserializeBoatWatch(string? json)
        => SafeDeserialize<BoatWatchCriteria>(json);

    public static SavedSearchWatchCriteria? DeserializeSavedSearchWatch(string? json)
        => SafeDeserialize<SavedSearchWatchCriteria>(json);

    public static SimilarBoatWatchCriteria? DeserializeSimilarBoatWatch(string? json)
        => SafeDeserialize<SimilarBoatWatchCriteria>(json);

    public static DealWatchCriteria? DeserializeDealWatch(string? json)
        => SafeDeserialize<DealWatchCriteria>(json);

    public static MarketWatchCriteria? DeserializeMarketWatch(string? json)
        => SafeDeserialize<MarketWatchCriteria>(json);

    public static DreamBoatWatchCriteria? DeserializeDreamBoatWatch(string? json)
        => SafeDeserialize<DreamBoatWatchCriteria>(json);

    public static PreferenceBlock? DeserializePreferenceBlock(string? json)
        => SafeDeserialize<PreferenceBlock>(json);

    public static Dictionary<AlertSubscriptionKind, PreferenceBlock>? DeserializePerKindPreferences(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var rawMap = JsonSerializer.Deserialize<Dictionary<string, PreferenceBlock>>(json, Options);
            if (rawMap is null) return null;
            var result = new Dictionary<AlertSubscriptionKind, PreferenceBlock>();
            foreach (var (key, value) in rawMap)
            {
                if (value is null) continue;
                if (byte.TryParse(key, out var numeric) && Enum.IsDefined(typeof(AlertSubscriptionKind), numeric))
                {
                    result[(AlertSubscriptionKind)numeric] = value;
                }
                else if (Enum.TryParse<AlertSubscriptionKind>(key, ignoreCase: true, out var parsed))
                {
                    result[parsed] = value;
                }
            }
            return result;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    private static T? SafeDeserialize<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
