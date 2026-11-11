using SailNexus.Models.Listings;
using SailNexus.Testing.Contracts;
using static SailNexus.Services.Testing.E2ETestFixtureConstants;

namespace SailNexus.Services.Testing;

/// <summary>
/// Order=300. Production-side migration of <c>SeedUserFavoritesAsync</c>
/// (lines 1365-1417), <c>SeedUserBoatViewsAsync</c> (1423-1465), and
/// <c>SeedSavedSearchesAsync</c> (1471-1526) from the legacy fixture.
///
/// Reads the <c>AspNetUserId → User.Id</c> map and the boat list from
/// the carry-bag (populated by the identity + boat seeders earlier in
/// the pipeline). Skips silently if either is missing — the boat
/// seeder is scenario-conditional, so a scenario that opts in to
/// activity but not boats is a configuration bug we surface via a
/// loud warning, not a crash, so the rest of the suite still seeds.
/// </summary>
public sealed class E2EUserActivitySeeder : IE2EPartialSeeder
{
    public int Order => 300;

    public IReadOnlySet<E2ESeedScenario> Scenarios { get; } = new HashSet<E2ESeedScenario>
    {
        E2ESeedScenario.Default,
        E2ESeedScenario.AdminAnalytics,
        E2ESeedScenario.BoatAudit,
        E2ESeedScenario.Deals,
        E2ESeedScenario.Journey,
        E2ESeedScenario.UserFavoritesLimitTest,
    };

    private readonly ILogger<E2EUserActivitySeeder> _logger;

    public E2EUserActivitySeeder(ILogger<E2EUserActivitySeeder> logger)
    {
        _logger = logger;
    }

    public async Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct)
    {
        if (!ctx.TryGetCarry<Dictionary<string, int>>(E2EIdentitySeeder.CarryUserIdMap, out var userIdMap))
        {
            _logger.LogWarning(
                "E2EUserActivitySeeder: identity seeder didn't populate user-id map; " +
                "scenario {Scenario} skipping favorites/views/searches.", ctx.Scenario);
            return;
        }

        if (!ctx.TryGetCarry<BoatListing[]>(E2EBoatListingSeeder.CarryBoatList, out var boats))
        {
            _logger.LogWarning(
                "E2EUserActivitySeeder: boat seeder didn't populate boat list; " +
                "scenario {Scenario} skipping favorites/views/searches.", ctx.Scenario);
            return;
        }

        var standardUserId = userIdMap[StandardUserId];
        var proUserId = userIdMap[ProUserId];
        var now = ctx.Builder.UtcNow;

        // Favorites-limit scenario: seed exactly 50 UserFavorite rows for
        // the standard user (matches MaxFavorites on the test plan), then
        // skip the rest of the per-user activity. The Given step trims
        // down to the per-scenario target via the favorites API.
        if (ctx.Scenario == E2ESeedScenario.UserFavoritesLimitTest)
        {
            var fillerBoats = boats
                .Where(b => b.Make == "TestMake")
                .OrderBy(b => b.Id)
                .Take(50)
                .ToArray();

            var limitFavorites = new List<UserFavorite>();
            for (var i = 0; i < fillerBoats.Length; i++)
            {
                limitFavorites.Add(new UserFavorite
                {
                    UserId = standardUserId,
                    BoatListingId = fillerBoats[i].Id,
                    Notes = null,
                    // Stagger CreatedDate so date-sort scenarios that may run
                    // alongside have monotonic ordering.
                    CreatedDate = now.AddSeconds(-i * 60),
                });
            }
            ctx.Db.UserFavorites.AddRange(limitFavorites);
            await ctx.Db.SaveChangesAsync(ct);

            foreach (var f in limitFavorites)
            {
                snapshot.Favorites.Add(new E2ESeededFavorite(
                    Id: f.Id,
                    UserId: AspNetUserIdFor(f.UserId, userIdMap),
                    BoatListingId: f.BoatListingId,
                    CreatedAt: f.CreatedDate));
            }
            return;
        }

        // ── Favorites ────────────────────────────────────────────────
        // Standard user: 3 mid-market boats they've flagged for
        // follow-up (Beneteau 40.1, Catalina 34, Hunter 33). Pro user:
        // 3 premium picks (Jeanneau, Tartan, Island Packet). The
        // legacy fixture used different makes (Lagoon/Swan) that
        // aren't in the slimmed boat catalog — Phase G can broaden
        // the catalog if step files reach for those specifically.
        var favoritePicks = new (int UserId, string Make, string Model, string? Notes)[]
        {
            (standardUserId, "Beneteau",      "Oceanis 40.1",       "Great boat, need to schedule showing"),
            (standardUserId, "Catalina",      "34",                 "Budget-friendly option"),
            (standardUserId, "Hunter",        "33",                 "Affordable cruiser worth considering"),
            (proUserId,      "Jeanneau",      "Sun Odyssey 490",    "Top long-range cruiser"),
            (proUserId,      "Tartan",        "4000",               "Bluewater specialist — short list"),
            (proUserId,      "Island Packet", "460",                "Dream-boat tier"),
        };

        var favorites = new List<UserFavorite>();
        foreach (var (userId, make, model, notes) in favoritePicks)
        {
            var boat = boats.FirstOrDefault(b => b.Make == make && b.Model == model);
            if (boat is null) continue;
            favorites.Add(new UserFavorite
            {
                UserId = userId,
                BoatListingId = boat.Id,
                Notes = notes,
                CreatedDate = now,
            });
        }
        ctx.Db.UserFavorites.AddRange(favorites);

        // ── Boat views ────────────────────────────────────────────
        // Staggered timestamps so the recently-viewed widget orders
        // consistently. Standard: 5 most-recent active boats. Pro:
        // next 3 (Skip(3).Take(3)) — same window the legacy fixture
        // produced.
        var activeBoats = boats.Where(b => b.IsActive).ToArray();
        var standardViews = activeBoats.Take(5).ToArray();
        var proViews = activeBoats.Skip(3).Take(3).ToArray();

        var views = new List<UserBoatView>();
        for (var i = 0; i < standardViews.Length; i++)
        {
            views.Add(new UserBoatView
            {
                UserId = standardUserId,
                BoatListingId = standardViews[i].Id,
                ViewedAt = now.AddHours(-(i * 3)),
            });
        }
        for (var i = 0; i < proViews.Length; i++)
        {
            views.Add(new UserBoatView
            {
                UserId = proUserId,
                BoatListingId = proViews[i].Id,
                ViewedAt = now.AddHours(-(i * 4)),
            });
        }
        ctx.Db.UserBoatViews.AddRange(views);

        // ── Saved searches ────────────────────────────────────────
        var searches = new List<SavedSearch>
        {
            new()
            {
                UserId = standardUserId,
                Name = "San Diego Sailboats",
                Location = "San Diego, CA",
                MaxDistanceFromLocation = 50,
                MinPrice = 50_000m, MaxPrice = 200_000m,
                MinLength = 30m, MaxLength = 45m,
                EnableAlerts = true, AlertFrequency = 24,
                ResultCount = 5,
                LastRunDate = now.AddHours(-2),
                CreatedDate = now,
            },
            new()
            {
                UserId = standardUserId,
                Name = "Budget Catalinas",
                Make = "Catalina",
                MaxPrice = 100_000m,
                MinYear = 2005,
                EnableAlerts = true, AlertFrequency = 48,
                CreatedDate = now,
            },
            new()
            {
                UserId = proUserId,
                Name = "Bluewater Cruisers",
                MinPrice = 200_000m, MaxPrice = 500_000m,
                EnableAlerts = true, AlertFrequency = 1,
                ResultCount = 8,
                CreatedDate = now,
            },
            new()
            {
                UserId = proUserId,
                Name = "East Coast Options",
                Location = "Annapolis, MD",
                MaxDistanceFromLocation = 100,
                MinLength = 40m, MaxLength = 55m,
                CreatedDate = now,
            },
        };
        ctx.Db.SavedSearches.AddRange(searches);

        await ctx.Db.SaveChangesAsync(ct);

        // ── Project to snapshot ──
        foreach (var f in favorites)
        {
            snapshot.Favorites.Add(new E2ESeededFavorite(
                Id: f.Id,
                UserId: AspNetUserIdFor(f.UserId, userIdMap),
                BoatListingId: f.BoatListingId,
                CreatedAt: f.CreatedDate));
        }
        foreach (var v in views)
        {
            snapshot.BoatViews.Add(new E2ESeededBoatView(
                Id: v.Id,
                UserId: AspNetUserIdFor(v.UserId, userIdMap),
                BoatListingId: v.BoatListingId,
                ViewedAt: v.ViewedAt,
                DurationSeconds: 0));
        }
        foreach (var s in searches)
        {
            snapshot.SavedSearches.Add(new E2ESeededSavedSearch(
                Id: s.Id,
                UserId: AspNetUserIdFor(s.UserId, userIdMap),
                Name: s.Name,
                FiltersJson: System.Text.Json.JsonSerializer.Serialize(new
                {
                    s.Make, s.Model, s.MinPrice, s.MaxPrice,
                    s.MinLength, s.MaxLength, s.MinYear, s.MaxYear,
                    s.Location, s.MaxDistanceFromLocation,
                }),
                CreatedAt: s.CreatedDate));
        }
    }

    /// <summary>
    /// Reverse-lookup: given a User.Id int, return the matching
    /// AspNetUserId string. Linear scan over a 6-entry dictionary —
    /// fine for seed projection.
    /// </summary>
    private static string AspNetUserIdFor(int userId, Dictionary<string, int> map)
        => map.FirstOrDefault(kvp => kvp.Value == userId).Key ?? string.Empty;
}
