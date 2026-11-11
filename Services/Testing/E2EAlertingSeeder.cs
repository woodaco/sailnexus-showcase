using SailNexus.Models.Alerts;
using SailNexus.Models.Listings;
using SailNexus.Testing.Contracts;
using static SailNexus.Services.Testing.E2ETestFixtureConstants;

namespace SailNexus.Services.Testing;

/// <summary>
/// Order=400. Migration of <c>SeedPriceAlertsAsync</c> (lines 1532-1606)
/// + <c>SeedPriceHistoriesAsync</c> (1607-1672) from the legacy fixture.
///
/// Produces a small, deterministic set of alert subscriptions and
/// per-boat price-history snapshots so the alerts page + price-trend
/// chart have data to render. The legacy fixture used a fluent
/// <c>AlertSubscription</c> builder and produced ~10 alerts with
/// elaborate JSON criteria; this seeder uses the same entity rows
/// directly with simplified <c>CriteriaJson</c>. Step files that
/// validate alert criteria specifics will surface as Phase F failures
/// and we tune individual alerts then.
///
/// SQL Server compatibility:
///   * <c>AlertSubscription.CriteriaJson</c> is unconstrained string —
///     we set valid JSON literals, not <c>null</c>, to avoid any
///     downstream consumer's <c>JsonDocument.Parse</c> NRE.
///   * <c>PriceHistory.Price</c> is decimal; values cast explicitly
///     from int literals to avoid implicit-conversion warnings under
///     <c>TreatWarningsAsErrors</c> if it's flipped on.
///   * <c>RecordedDate</c> uses <see cref="E2ETestDataBuilder.UtcNow"/>
///     (truncated to ms) so re-runs produce identical timestamps.
/// </summary>
public sealed class E2EAlertingSeeder : IE2EPartialSeeder
{
    public int Order => 400;

    public IReadOnlySet<E2ESeedScenario> Scenarios { get; } = new HashSet<E2ESeedScenario>
    {
        E2ESeedScenario.Default,
        E2ESeedScenario.AdminAnalytics,
        E2ESeedScenario.Deals,
        E2ESeedScenario.Journey,
    };

    private readonly ILogger<E2EAlertingSeeder> _logger;

    public E2EAlertingSeeder(ILogger<E2EAlertingSeeder> logger)
    {
        _logger = logger;
    }

    public async Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct)
    {
        if (!ctx.TryGetCarry<Dictionary<string, int>>(E2EIdentitySeeder.CarryUserIdMap, out var userIdMap)
            || !ctx.TryGetCarry<BoatListing[]>(E2EBoatListingSeeder.CarryBoatList, out var boats))
        {
            _logger.LogWarning(
                "E2EAlertingSeeder: missing identity or boat carry data; " +
                "scenario {Scenario} skipping alerts/price-history.", ctx.Scenario);
            return;
        }

        var standardUserId = userIdMap[StandardUserId];
        var proUserId = userIdMap[ProUserId];
        var now = ctx.Builder.UtcNow;

        var beneteau = boats.FirstOrDefault(b => b.Make == "Beneteau" && b.Model == "Oceanis 40.1");
        var jeanneau = boats.FirstOrDefault(b => b.Make == "Jeanneau" && b.Model == "Sun Odyssey 490");

        var alerts = new List<AlertSubscription>();

        if (beneteau is not null)
        {
            alerts.Add(new AlertSubscription
            {
                UserId = standardUserId,
                Kind = AlertSubscriptionKind.BoatWatch,
                Name = "Beneteau 40.1 Price Drop",
                Description = "Notify me when this listing drops below threshold.",
                IsActive = true,
                CriteriaJson = $$"""{"boatListingId":{{beneteau.Id}},"thresholdPrice":260000.00}""",
                CriteriaHash = $"boat:{beneteau.Id}:260000",
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        // SavedSearchWatch backed by the broader Bluewater Cruisers
        // saved search the activity seeder produced (~Pro user). The
        // saved-search FK isn't enforced on the entity (it's encoded
        // in CriteriaJson), so we don't need a lookup here.
        alerts.Add(new AlertSubscription
        {
            UserId = proUserId,
            Kind = AlertSubscriptionKind.SavedSearchWatch,
            Name = "Bluewater Cruisers — new listings",
            Description = "Anything new matching my Bluewater Cruisers search.",
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = """{"savedSearchName":"Bluewater Cruisers"}""",
            CriteriaHash = "saved-search:Bluewater Cruisers",
            CreatedAt = now,
            UpdatedAt = now,
        });

        if (jeanneau is not null)
        {
            alerts.Add(new AlertSubscription
            {
                UserId = proUserId,
                Kind = AlertSubscriptionKind.BoatWatch,
                Name = "Jeanneau Sun Odyssey 490 watch",
                Description = "Track this listing for any change.",
                IsActive = true,
                CriteriaJson = $$"""{"boatListingId":{{jeanneau.Id}}}""",
                CriteriaHash = $"boat:{jeanneau.Id}",
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        ctx.Db.AlertSubscriptions.AddRange(alerts);

        // ── Price histories ─────────────────────────────────────────
        // Two snapshots per boat: an "old" reading 60 days back at a
        // 5-7% higher price, and the current reading. The price-trend
        // chart needs at least two data points; this gives every boat
        // a downward trend that the UI can highlight.
        var histories = new List<PriceHistory>();
        foreach (var boat in boats)
        {
            var oldPrice = decimal.Round(boat.Price * 1.06m, 2);
            histories.Add(new PriceHistory
            {
                BoatListingId = boat.Id,
                Price = oldPrice,
                RecordedDate = now.AddDays(-60),
                OldPrice = 0m,
            });
            histories.Add(new PriceHistory
            {
                BoatListingId = boat.Id,
                Price = boat.Price,
                RecordedDate = now,
                OldPrice = oldPrice,
                Notes = "Owner reduced asking price",
            });
        }
        ctx.Db.PriceHistories.AddRange(histories);

        await ctx.Db.SaveChangesAsync(ct);

        // ── Project to snapshot ──
        foreach (var a in alerts)
        {
            // Snapshot DTO captures only the surface fields step files
            // typically check (id / user / target / threshold / channel
            // / enabled). Channel mirrors the DefaultChannel concept
            // — Email is the convention for seed alerts.
            decimal? threshold = ExtractThreshold(a.CriteriaJson);
            int? boatId = ExtractBoatId(a.CriteriaJson);
            snapshot.Alerts.Add(new E2ESeededAlert(
                Id: a.Id,
                UserId: AspNetUserIdFor(a.UserId, userIdMap),
                BoatListingId: boatId,
                AlertType: a.Kind.ToString(),
                Threshold: threshold,
                Channel: "Email",
                IsEnabled: a.IsActive));
        }
        foreach (var h in histories)
        {
            snapshot.PriceHistories.Add(new E2ESeededPriceHistory(
                Id: h.Id,
                BoatListingId: h.BoatListingId,
                Price: h.Price,
                Currency: "USD",
                RecordedDate: h.RecordedDate));
        }
    }

    private static string AspNetUserIdFor(int userId, Dictionary<string, int> map)
        => map.FirstOrDefault(kvp => kvp.Value == userId).Key ?? string.Empty;

    private static decimal? ExtractThreshold(string criteriaJson)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(criteriaJson);
            return doc.RootElement.TryGetProperty("thresholdPrice", out var p) && p.TryGetDecimal(out var d)
                ? d : null;
        }
        catch (Exception) { return null; }
    }

    private static int? ExtractBoatId(string criteriaJson)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(criteriaJson);
            return doc.RootElement.TryGetProperty("boatListingId", out var p) && p.TryGetInt32(out var i)
                ? i : null;
        }
        catch (Exception) { return null; }
    }
}
