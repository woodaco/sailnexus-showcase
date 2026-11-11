using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;
using SailNexus.Models.Alerts;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Emits <see cref="JourneyEventType.PriceDropOnWatched"/> events whenever a
/// boat the user is watching drops in price within the trailing 30-day window.
///
/// Watched-set definition (union):
/// <list type="bullet">
///  <item><description>Every <c>UserFavorite</c> the user holds (any status).</description></item>
///  <item><description>Every active <see cref="AlertSubscriptionKind.BoatWatch"/> alert
///        the user holds, where <c>CriteriaJson.BoatListingId</c> resolves to a real
///        listing.</description></item>
/// </list>
///
/// A "drop" is a <c>PriceHistory</c> row whose <see cref="Models.Listings.PriceHistory.Price"/>
/// is strictly less than the price recorded on the previous chronological history
/// row for the same listing. The collector enforces a hard 30-day floor on top of
/// the caller-provided <c>since</c>/<c>until</c> window — older history is never
/// surfaced even if the caller asks for unbounded.
/// </summary>
public class PriceDropOnWatchedCollector : IJourneyEventCollector
{
    private static readonly TimeSpan WatchWindow = TimeSpan.FromDays(30);

    private readonly SailboatNexusContext _context;

    public PriceDropOnWatchedCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.PriceDropOnWatched,
    };

    public async Task<IReadOnlyList<JourneyEvent>> CollectAsync(
        int userId,
        string aspNetUserId,
        DateTime? since,
        DateTime? until,
        int limit,
        JourneyCollectorFilter filter,
        CancellationToken ct)
    {
        if (!JourneyCollectorFilterHelpers.IsCompatibleWithBoatThread(filter))
        {
            return Array.Empty<JourneyEvent>();
        }
        var targetBoatId = JourneyCollectorFilterHelpers.ResolveBoatListingId(filter);

        var nowUtc = DateTime.UtcNow;
        var hardFloor = nowUtc - WatchWindow;
        var lowerBound = since.HasValue && since.Value > hardFloor ? since.Value : hardFloor;
        var upperBound = until ?? nowUtc.AddSeconds(1);
        if (upperBound <= lowerBound)
        {
            return Array.Empty<JourneyEvent>();
        }

        // 1. Gather the watched listing ids: favorites ∪ active BoatWatch alerts.
        var favoriteBoatIds = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Select(f => f.BoatListingId)
            .ToListAsync(ct);

        var boatWatchCriteriaJson = await _context.AlertSubscriptions
            .AsNoTracking()
            .Where(s => s.UserId == userId
                     && s.Kind == AlertSubscriptionKind.BoatWatch
                     && s.IsActive
                     && s.DeletedAt == null)
            .Select(s => s.CriteriaJson)
            .ToListAsync(ct);

        var alertBoatIds = new List<int>(boatWatchCriteriaJson.Count);
        foreach (var json in boatWatchCriteriaJson)
        {
            if (string.IsNullOrWhiteSpace(json)) continue;
            if (TryReadBoatListingId(json, out var bid))
            {
                alertBoatIds.Add(bid);
            }
        }

        var watchedIds = favoriteBoatIds
            .Concat(alertBoatIds)
            .Distinct()
            .ToList();

        if (targetBoatId.HasValue)
        {
            // W8-1: caller asked for a specific boat. If it isn't actually watched,
            // there's nothing to report; otherwise constrain to that single id.
            watchedIds = watchedIds.Contains(targetBoatId.Value)
                ? new List<int> { targetBoatId.Value }
                : new List<int>();
        }

        if (watchedIds.Count == 0)
        {
            return Array.Empty<JourneyEvent>();
        }

        // 2. Pull price-history rows for those listings within the window, plus
        //    one row immediately preceding the window so we can compute the
        //    delta for the earliest in-window drop. We over-fetch by listing
        //    and trim per-listing in memory — PriceHistory is small per-boat.
        var rows = await _context.PriceHistories
            .AsNoTracking()
            .Where(p => watchedIds.Contains(p.BoatListingId)
                     && p.RecordedDate < upperBound)
            .OrderBy(p => p.BoatListingId)
            .ThenBy(p => p.RecordedDate)
            .Select(p => new HistoryRow
            {
                Id = p.Id,
                BoatListingId = p.BoatListingId,
                Price = p.Price,
                RecordedDate = p.RecordedDate,
                Notes = p.Notes,
            })
            .ToListAsync(ct);

        if (rows.Count == 0)
        {
            return Array.Empty<JourneyEvent>();
        }

        // 3. Sweep per-listing in chronological order; emit a drop whenever
        //    the current price is strictly less than the previous price AND
        //    the recorded date sits inside [lowerBound, upperBound).
        var drops = new List<DropRow>();
        decimal? previousPrice = null;
        int previousListingId = -1;
        foreach (var row in rows)
        {
            if (row.BoatListingId != previousListingId)
            {
                previousListingId = row.BoatListingId;
                previousPrice = null;
            }

            if (previousPrice is decimal prev
                && row.Price < prev
                && row.RecordedDate >= lowerBound
                && row.RecordedDate < upperBound)
            {
                drops.Add(new DropRow
                {
                    HistoryId = row.Id,
                    BoatListingId = row.BoatListingId,
                    OldPrice = prev,
                    NewPrice = row.Price,
                    RecordedDate = row.RecordedDate,
                    Notes = row.Notes,
                });
            }

            previousPrice = row.Price;
        }

        if (drops.Count == 0)
        {
            return Array.Empty<JourneyEvent>();
        }

        // Cap at limit, newest first.
        var trimmed = drops
            .OrderByDescending(d => d.RecordedDate)
            .Take(limit)
            .ToList();

        // 4. Hydrate listing context for the surviving boats.
        var boatIds = trimmed.Select(d => d.BoatListingId).Distinct().ToList();
        var listings = await _context.BoatListings
            .AsNoTracking()
            .Include(l => l.Marina)
            .Where(l => boatIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, ct);

        var alertedSet = alertBoatIds.ToHashSet();
        var favoritedSet = favoriteBoatIds.ToHashSet();

        var events = new List<JourneyEvent>(trimmed.Count);
        foreach (var drop in trimmed)
        {
            listings.TryGetValue(drop.BoatListingId, out var listing);
            var boat = JourneyContextFactory.BoatContextFrom(listing);
            var location = JourneyContextFactory.LocationFrom(listing);

            var deltaAbs = drop.OldPrice - drop.NewPrice;
            var deltaPct = drop.OldPrice > 0
                ? Math.Round(deltaAbs / drop.OldPrice * 100m, 1)
                : 0m;
            var symbol = boat?.Currency switch { "EUR" => "€", "GBP" => "£", _ => "$" };

            var watchSource = (favoritedSet.Contains(drop.BoatListingId), alertedSet.Contains(drop.BoatListingId)) switch
            {
                (true, true) => "favorite+alert",
                (true, false) => "favorite",
                (false, true) => "alert",
                _ => "watched",
            };

            var title = boat?.Title is { Length: > 0 } t
                ? $"Price dropped on {t}"
                : "Price dropped on a watched vessel";

            var subtitle = $"{symbol}{drop.OldPrice:N0} → {symbol}{drop.NewPrice:N0} ({deltaPct:0.#}% off)";

            var evt = new JourneyEvent
            {
                Id = $"price-drop-watched:{drop.HistoryId}",
                Type = JourneyEventType.PriceDropOnWatched,
                Timestamp = DateTime.SpecifyKind(drop.RecordedDate, DateTimeKind.Utc),
                Title = title,
                Subtitle = subtitle,
                Description = string.IsNullOrWhiteSpace(drop.Notes) ? null : drop.Notes,
                Boat = boat,
                Location = location,
                ThreadKey = boat is null ? null : $"boat:{boat.BoatListingId}",
                ActionUrl = boat is null ? null : $"/app/boat-listings/{boat.BoatListingId}",
                Metadata = new Dictionary<string, object?>
                {
                    ["oldPrice"] = drop.OldPrice,
                    ["newPrice"] = drop.NewPrice,
                    ["deltaAbs"] = deltaAbs,
                    ["deltaPct"] = deltaPct,
                    ["currency"] = boat?.Currency ?? "USD",
                    ["watchSource"] = watchSource,
                },
            };
            JourneyEventMetadata.Apply(evt);
            events.Add(evt);
        }

        return events;
    }

    /// <summary>
    /// Best-effort extraction of <c>BoatListingId</c> from a
    /// <see cref="AlertSubscriptionKind.BoatWatch"/> CriteriaJson document.
    /// Returns false on malformed JSON or a missing/non-numeric field rather
    /// than throwing — bad criteria rows must not poison the timeline.
    /// </summary>
    private static bool TryReadBoatListingId(string json, out int boatListingId)
    {
        boatListingId = 0;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
            // Property name is camelCase by default in our pipeline; accept both.
            if (doc.RootElement.TryGetProperty("boatListingId", out var camel)
                && camel.ValueKind == JsonValueKind.Number
                && camel.TryGetInt32(out var v1))
            {
                boatListingId = v1;
                return true;
            }
            if (doc.RootElement.TryGetProperty("BoatListingId", out var pascal)
                && pascal.ValueKind == JsonValueKind.Number
                && pascal.TryGetInt32(out var v2))
            {
                boatListingId = v2;
                return true;
            }
        }
        catch (JsonException)
        {
            // Swallow — see method doc.
        }
        return false;
    }

    private sealed class HistoryRow
    {
        public int Id { get; set; }
        public int BoatListingId { get; set; }
        public decimal Price { get; set; }
        public DateTime RecordedDate { get; set; }
        public string? Notes { get; set; }
    }

    private sealed class DropRow
    {
        public int HistoryId { get; set; }
        public int BoatListingId { get; set; }
        public decimal OldPrice { get; set; }
        public decimal NewPrice { get; set; }
        public DateTime RecordedDate { get; set; }
        public string? Notes { get; set; }
    }
}
