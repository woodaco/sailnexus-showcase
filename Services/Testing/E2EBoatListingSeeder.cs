using SailNexus.Models.Listings;
using SailNexus.Testing.Contracts;

namespace SailNexus.Services.Testing;

/// <summary>
/// Order=200. Production-side migration of <c>SeedBoatListingsAsync</c>
/// (lines 1125-1352 of the legacy fixture). Constructs entities
/// directly — no <c>TestDataBuilder</c> dependency, no static state —
/// so the seeder works against real SQL Server.
///
/// Produces a deliberately diverse boat catalog (multiple makes,
/// year ranges, price bands, lengths, conditions, locations) so the
/// search/filter UI exercises every code path. Sized at ~12 boats by
/// default (down from the legacy ~50) — diverse but lean enough that
/// reset+seed stays fast in CI. Phase G can grow it back if scenarios
/// demand more rows.
///
/// SQL Server compatibility:
///   * Decimals declared via the EF mapping. <c>BoatListing.Price</c>
///     is <c>decimal</c> (not <c>double</c>) in the entity, so no cast
///     dance is needed.
///   * Timestamps frozen via <see cref="E2ETestDataBuilder.UtcNow"/>
///     (truncated to ms; SQL Server datetime2(7) accepts it cleanly).
///   * Identity column on <c>Id</c> — we let SQL assign IDs and read
///     them back via <c>SaveChanges</c>. Step files key boats by
///     attributes (make/model) not by literal ID, so this is safe.
/// </summary>
public sealed class E2EBoatListingSeeder : IE2EPartialSeeder
{
    public int Order => 200;

    public IReadOnlySet<E2ESeedScenario> Scenarios { get; } = new HashSet<E2ESeedScenario>
    {
        E2ESeedScenario.Default,
        E2ESeedScenario.SearchTesting,
        E2ESeedScenario.AdminAnalytics,
        E2ESeedScenario.Subscription,
        E2ESeedScenario.EnrichmentModeration,
        E2ESeedScenario.BoatAudit,
        E2ESeedScenario.ScraperManagement,
        E2ESeedScenario.Deals,
        E2ESeedScenario.Journey,
        E2ESeedScenario.UserFavoritesLimitTest,
    };

    public async Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct)
    {
        var seeds = BuildSeeds(ctx).ToArray();

        // Seed Boat (model/design) rows derived from the listings BEFORE the
        // listings save, so each BoatListing can link to its Boat via FK.
        // Without this step /api/boats, /api/boats/{id}, /app/boats and
        // /app/specifications all return empty even though listings exist —
        // boat-design pages are keyed by Boat.Id, not BoatListing.Id.
        // Dedupe by (Make, Model) — Boat represents the design lineage, so
        // multiple production years of the same model share one Boat row
        // (Boat.YearIntroduced spans the lineage; specific Year lives on
        // BoatListing).
        static string KeyOf(string? make, string? model) =>
            $"{(make ?? string.Empty).Trim().ToLowerInvariant()}|{(model ?? string.Empty).Trim().ToLowerInvariant()}";

        var boatModels = seeds
            .Where(l => !string.IsNullOrWhiteSpace(l.Make) && !string.IsNullOrWhiteSpace(l.Model))
            .GroupBy(l => KeyOf(l.Make, l.Model))
            .Select(g =>
            {
                var rep = g.OrderBy(l => l.Year).First();
                return new Boat
                {
                    Make = rep.Make!,
                    Model = rep.Model!,
                    Title = $"{rep.Make} {rep.Model}",
                    YearIntroduced = g.Min(l => l.Year),
                    LengthOverall = rep.LengthOverall,
                    Beam = rep.Beam,
                    Draft = rep.Draft,
                    HullMaterial = rep.HullMaterial,
                    RigType = rep.RigType,
                    BoatType = rep.BoatType,
                    CreatedDate = ctx.Builder.UtcNow,
                    LastUpdatedDate = ctx.Builder.UtcNow,
                };
            })
            .ToArray();
        ctx.Db.Boats.AddRange(boatModels);
        await ctx.Db.SaveChangesAsync(ct);

        // Now link each BoatListing to its Boat (model) row by case-insensitive
        // (Make, Model) match.
        var boatIdByKey = boatModels.ToDictionary(b => KeyOf(b.Make, b.Model), b => b.Id);
        foreach (var l in seeds)
        {
            if (!string.IsNullOrWhiteSpace(l.Make) && !string.IsNullOrWhiteSpace(l.Model)
                && boatIdByKey.TryGetValue(KeyOf(l.Make, l.Model), out var boatId))
            {
                l.BoatId = boatId;
            }
        }

        ctx.Db.BoatListings.AddRange(seeds);
        await ctx.Db.SaveChangesAsync(ct);

        // Seed ListingImage rows so the boat-detail gallery, similar-boats
        // scroller, and audit features have multi-image coverage. Five
        // images per boat — one primary + four secondary — is enough for
        // the gallery keyboard-navigation scenarios (which need ≥5 images)
        // without bloating the DB.
        var images = new List<ListingImage>();
        foreach (var b in seeds)
        {
            for (var i = 0; i < 5; i++)
            {
                images.Add(new ListingImage
                {
                    BoatListingId = b.Id,
                    BoatListing = b,
                    Url = $"https://e2e.test/images/{b.Id}/{i}.jpg",
                    DisplayOrder = i,
                    IsPrimary = i == 0,
                    AltText = $"{b.Title} photo {i + 1}",
                    ImageType = i == 0 ? "Exterior" : (i % 2 == 0 ? "Interior" : "Engine"),
                    Width = 1600,
                    Height = 1067,
                });
            }
            // Ensure MainImageUrl is set for list cards that read it directly.
            b.MainImageUrl ??= $"https://e2e.test/images/{b.Id}/0.jpg";
        }
        ctx.Db.ListingImages.AddRange(images);
        await ctx.Db.SaveChangesAsync(ct);

        // Project to wire DTOs after SaveChanges so the auto-generated
        // IDs are present.
        foreach (var b in seeds)
        {
            snapshot.Boats.Add(new E2ESeededBoat(
                Id: b.Id,
                Title: b.Title,
                Make: b.Make ?? string.Empty,
                Model: b.Model ?? string.Empty,
                Year: b.Year ?? 0,
                Price: b.Price,
                Currency: b.Currency ?? "USD",
                LengthOverall: (double)(b.LengthOverall ?? 0m),
                City: b.City ?? string.Empty,
                State: b.State ?? string.Empty,
                Country: b.Country ?? "US",
                Source: b.Source,
                SourceUrl: b.SourceUrl,
                HullMaterial: b.HullMaterial,
                RigType: b.RigType,
                Condition: b.Condition ?? "Used",
                IsActive: b.IsActive));
        }

        // Carry the boats list for downstream seeders (favorites,
        // alerts, price histories) to FK against without re-querying.
        ctx.Carry[CarryBoatList] = seeds;
    }

    /// <summary>
    /// Carry-bag key for the array of <c>BoatListing</c> entities the
    /// activity / alerting / price-history seeders FK against.
    /// </summary>
    public const string CarryBoatList = "E2E:BoatList";

    private static IEnumerable<BoatListing> BuildSeeds(E2ESeedContext ctx)
    {
        var now = ctx.Builder.UtcNow;

        // Beneteau — high-end cruiser, recent, top condition
        yield return New(now,
            title: "2022 Beneteau Oceanis 40.1",
            make: "Beneteau", model: "Oceanis 40.1", year: 2022,
            price: 285_000m, length: 39.5m, beam: 13.0m, draft: 6.8m,
            city: "San Diego", state: "CA",
            condition: "Excellent", dealScore: 72m);

        yield return New(now,
            title: "2019 Beneteau First 45",
            make: "Beneteau", model: "First 45", year: 2019,
            price: 325_000m, length: 45.2m, beam: 14.2m, draft: 7.5m,
            city: "Newport", state: "RI",
            condition: "Excellent", dealScore: 68m);

        // Catalina — broad mid-market spread
        yield return New(now,
            title: "2015 Catalina 34",
            make: "Catalina", model: "34", year: 2015,
            price: 95_000m, length: 34.0m, beam: 11.5m, draft: 5.0m,
            city: "San Francisco", state: "CA",
            condition: "Good", dealScore: 82m);

        yield return New(now,
            title: "2018 Catalina 385",
            make: "Catalina", model: "385", year: 2018,
            price: 175_000m, length: 38.5m, beam: 12.5m, draft: 5.8m,
            city: "Seattle", state: "WA",
            condition: "Good", dealScore: 78m);

        yield return New(now,
            title: "2021 Catalina 445",
            make: "Catalina", model: "445", year: 2021,
            price: 425_000m, length: 44.5m, beam: 13.8m, draft: 6.5m,
            city: "Miami", state: "FL",
            condition: "Excellent", dealScore: 70m);

        // Hunter — entry-level + mid budget
        yield return New(now,
            title: "2012 Hunter 33",
            make: "Hunter", model: "33", year: 2012,
            price: 65_000m, length: 33.0m, beam: 11.0m, draft: 4.8m,
            city: "Charleston", state: "SC",
            condition: "Fair", dealScore: 88m);

        yield return New(now,
            title: "2016 Hunter 410",
            make: "Hunter", model: "410", year: 2016,
            price: 145_000m, length: 41.0m, beam: 13.2m, draft: 6.0m,
            city: "Annapolis", state: "MD",
            condition: "Good", dealScore: 75m);

        // Jeanneau — premium long-range cruiser
        yield return New(now,
            title: "2020 Jeanneau Sun Odyssey 490",
            make: "Jeanneau", model: "Sun Odyssey 490", year: 2020,
            price: 380_000m, length: 49.0m, beam: 15.0m, draft: 7.0m,
            city: "St. Augustine", state: "FL",
            condition: "Excellent", dealScore: 71m);

        // Bavaria — recent, moderate-spec
        yield return New(now,
            title: "2017 Bavaria Cruiser 41",
            make: "Bavaria", model: "Cruiser 41", year: 2017,
            price: 165_000m, length: 41.5m, beam: 13.5m, draft: 6.6m,
            city: "Seattle", state: "WA",
            condition: "Good", dealScore: 80m);

        // Tartan — bluewater specialist
        yield return New(now,
            title: "2014 Tartan 4000",
            make: "Tartan", model: "4000", year: 2014,
            price: 295_000m, length: 40.0m, beam: 13.5m, draft: 5.5m,
            city: "Newport", state: "RI",
            condition: "Excellent", dealScore: 65m);

        // Island Packet — bluewater cruiser, older but high-spec
        yield return New(now,
            title: "2010 Island Packet 460",
            make: "Island Packet", model: "460", year: 2010,
            price: 245_000m, length: 46.0m, beam: 14.5m, draft: 5.0m,
            city: "Annapolis", state: "MD",
            condition: "Excellent", dealScore: 78m);

        // Pearson — vintage classic, lowest price band
        yield return New(now,
            title: "1985 Pearson 36",
            make: "Pearson", model: "36", year: 1985,
            price: 45_000m, length: 36.0m, beam: 11.5m, draft: 5.0m,
            city: "Boston", state: "MA",
            condition: "Fair", dealScore: 90m);

        // Admin analytics covers the make/model normalization page, whose
        // preview counts listings BoatDataNormalizer would change. Every
        // other seed is already canonical, so give that scenario two rows
        // written the way scrapers actually deliver them: shouting caps
        // and a brand alias. Kept out of Default so search/detail
        // scenarios keep asserting on canonical names.
        if (ctx.Scenario == E2ESeedScenario.AdminAnalytics)
        {
            yield return New(now,
                title: "2019 BENETEAU Oceanis 38.1",
                make: "BENETEAU", model: "Oceanis 38.1", year: 2019,
                price: 215_000m, length: 38.1m, beam: 12.8m, draft: 6.2m,
                city: "Sausalito", state: "CA",
                condition: "Excellent", dealScore: 72m);

            yield return New(now,
                title: "2016 Catalina Yachts 355",
                make: "catalina yachts", model: "355", year: 2016,
                price: 155_000m, length: 35.5m, beam: 12.0m, draft: 4.5m,
                city: "Kemah", state: "TX",
                condition: "Good", dealScore: 68m);
        }

        // Favorites-limit test scenario needs ≥50 boats so the activity
        // seeder can pre-favorite up to MaxFavorites=50. Append synthetic
        // filler boats; their attributes are uniform — these scenarios
        // assert on counts and counter UI, not boat content.
        if (ctx.Scenario == E2ESeedScenario.UserFavoritesLimitTest)
        {
            for (var i = 0; i < 60; i++)
            {
                yield return New(now,
                    title: $"E2E Test Boat {i + 1:00}",
                    make: "TestMake", model: $"TM-{i + 1:00}", year: 2018 + (i % 6),
                    price: 50_000m + i * 1_000m, length: 30m + (i % 15),
                    beam: 10m + (i % 5), draft: 5m,
                    city: "Test Harbor", state: "CA",
                    condition: "Good", dealScore: 75m);
            }
        }
    }

    private static BoatListing New(
        DateTime now,
        string title,
        string make, string model, int year,
        decimal price, decimal length, decimal beam, decimal draft,
        string city, string state,
        string condition, decimal dealScore)
    {
        // SourceUrl needs to be unique-ish so any uniqueness constraint
        // on (Source, ExternalListingId) doesn't trip on duplicates.
        var slug = $"{make}-{model}-{year}".ToLowerInvariant().Replace(' ', '-');
        return new BoatListing
        {
            Title = title,
            Source = "E2ETestSeeder",
            SourceUrl = $"https://e2e.test/listings/{slug}",
            ExternalListingId = slug,
            Make = make,
            Model = model,
            Year = year,
            Price = price,
            Currency = "USD",
            LengthOverall = length,
            Beam = beam,
            Draft = draft,
            BoatType = "Sailboat",
            City = city,
            State = state,
            Country = "US",
            HullMaterial = "Fiberglass",
            RigType = "Sloop",
            Condition = condition,
            DealScore = dealScore,
            IsActive = true,
            FirstSeenDate = now.AddDays(-30),
            LastSeenDate = now,
            LastUpdatedDate = now,
        };
    }
}
