using SailNexus.Models.Fixtures;
using SailNexus.Models.Listings;
using SailNexus.Testing.Contracts;

namespace SailNexus.Services.Testing;

/// <summary>
/// Order=800. Seeds <see cref="PromotedFixture"/> rows in each lifecycle
/// state so the admin promoted-fixtures page
/// (<c>/admin/scrapers/promoted-fixtures</c>) has one row per status
/// filter to render. Without this the table is empty on a fresh reset
/// and every scenario that clicks a row action (invalidate on a
/// Captured row, retry on a Failed/Pending row) has nothing to click.
///
/// Rows point at seeded boats so the listing back-reference resolves
/// in the UI; only the DB row is seeded — the fixture files that the
/// Python service would have written are never read by the page.
/// </summary>
public sealed class E2EPromotedFixtureSeeder : IE2EPartialSeeder
{
    public int Order => 800;

    public IReadOnlySet<E2ESeedScenario> Scenarios { get; } = new HashSet<E2ESeedScenario>
    {
        E2ESeedScenario.Default,
        E2ESeedScenario.AdminAnalytics,
        E2ESeedScenario.ScraperManagement,
    };

    private readonly ILogger<E2EPromotedFixtureSeeder> _logger;

    public E2EPromotedFixtureSeeder(ILogger<E2EPromotedFixtureSeeder> logger)
    {
        _logger = logger;
    }

    public async Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct)
    {
        if (!ctx.TryGetCarry<BoatListing[]>(E2EBoatListingSeeder.CarryBoatList, out var boats) || boats.Length == 0)
        {
            _logger.LogWarning(
                "E2EPromotedFixtureSeeder: boat list missing; scenario {Scenario} skipping promoted-fixture seed.",
                ctx.Scenario);
            return;
        }

        int? adminUserId = null;
        if (ctx.TryGetCarry<Dictionary<string, int>>(E2EIdentitySeeder.CarryUserIdMap, out var userIdMap)
            && userIdMap.TryGetValue(E2ETestFixtureConstants.AdminUserId, out var adminId))
        {
            adminUserId = adminId;
        }

        var now = ctx.Builder.UtcNow;
        var statuses = new[]
        {
            PromotedFixtureStatus.Captured,
            PromotedFixtureStatus.Failed,
            PromotedFixtureStatus.Pending,
            PromotedFixtureStatus.Invalidated,
        };

        var rows = new List<PromotedFixture>(statuses.Length);
        for (var i = 0; i < statuses.Length; i++)
        {
            var boat = boats[i % boats.Length];
            var status = statuses[i];
            var slug = $"{boat.Year ?? 2020}-{Slug(boat.Make)}-{Slug(boat.Model)}-L{boat.Id}";
            rows.Add(new PromotedFixture
            {
                BoatListingId = boat.Id,
                Site = "e2etestseeder",
                FixtureName = slug,
                SourceUrl = boat.SourceUrl,
                Status = status,
                HtmlSizeBytes = status == PromotedFixtureStatus.Captured || status == PromotedFixtureStatus.Invalidated ? 48_213 : 0,
                PromotedAt = now.AddHours(-(i + 1)),
                PromotedByUserId = adminUserId,
                InvalidatedAt = status == PromotedFixtureStatus.Invalidated ? now.AddMinutes(-30) : null,
                InvalidationReason = status == PromotedFixtureStatus.Invalidated ? "stale_listing_sweep" : null,
                LastCaptureError = status == PromotedFixtureStatus.Failed ? "Python capture timed out after 60s" : null,
                CreatedAt = now.AddHours(-(i + 1)),
                UpdatedAt = now.AddMinutes(-30),
            });
        }

        ctx.Db.PromotedFixtures.AddRange(rows);
        await ctx.Db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "E2EPromotedFixtureSeeder: seeded {Count} promoted fixtures ({Statuses}).",
            rows.Count,
            string.Join(",", statuses));
    }

    private static string Slug(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "unknown";
        var chars = value.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        return new string(chars).Trim('-');
    }
}
