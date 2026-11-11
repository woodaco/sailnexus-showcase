#nullable enable
using SailNexus.Models.Enrichment;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.Enrichment.Stages;

/// <summary>
/// Sanity-checks the enriched boat before it is persisted. First failing rule
/// becomes the reason — fail-fast so the first error is the surfaced one.
/// In addition to hard rules, performs a soft price-outlier check against
/// the make+model+year cohort. A listing whose price is more than 3 standard
/// deviations from the cohort mean is flagged for human moderation rather
/// than rejected outright (the underlying data may still be correct).
/// </summary>
public sealed class ValidationStage : IEnrichmentStage
{
    /// <summary>Minimum cohort size for the price-outlier check to run.</summary>
    public const int MinCohortSize = 10;

    /// <summary>Half-width of the year window used to define the cohort (years).</summary>
    public const int YearToleranceYears = 2;

    /// <summary>Absolute z-score above which a listing price is considered an outlier.</summary>
    public const double OutlierZThreshold = 3.0;

    private readonly IListingRepository _listings;

    public ValidationStage(IListingRepository listings)
    {
        _listings = listings;
    }

    public EnrichmentStage Stage => EnrichmentStage.Validation;

    public async Task<StageOutcome> ExecuteAsync(EnrichmentContext ctx, CancellationToken ct)
    {
        var b = ctx.WorkingBoat;

        if (string.IsNullOrWhiteSpace(b.Make)) return Fail("make is required");
        if (string.IsNullOrWhiteSpace(b.Model)) return Fail("model is required");

        if (b.LengthOverall is { } loa && loa <= 0) return Fail($"LengthOverall must be positive, got {loa}");
        if (b.Beam is { } beam && beam <= 0) return Fail($"Beam must be positive, got {beam}");
        if (b.LengthOverall is { } l && b.Beam is { } w && w >= l)
            return Fail($"Beam ({w}) must be less than LengthOverall ({l})");
        if (b.Displacement is { } disp && disp <= 0) return Fail($"Displacement must be positive, got {disp}");
        if (b.Draft is { } draft && draft <= 0) return Fail($"Draft must be positive, got {draft}");
        if (b.LengthOverall is { } loa2 && b.Draft is { } d2 && d2 >= loa2)
            return Fail($"Draft ({d2}) must be less than LengthOverall ({loa2})");
        if (b.Displacement is { } disp2 && b.Ballast is { } ballast)
        {
            if (ballast < 0) return Fail($"Ballast must be non-negative, got {ballast}");
            if (ballast > disp2)
                return Fail($"Ballast ({ballast}) must be less than or equal to Displacement ({disp2})");
        }

        if (b.DisplacementLengthRatio is { } dl && (dl < 30 || dl > 700))
            return Fail($"DisplacementLengthRatio {dl} is outside plausible range [30,700]");
        if (b.SailAreaDisplacementRatio is { } sad && (sad < 5 || sad > 40))
            return Fail($"SailAreaDisplacementRatio {sad} is outside plausible range [5,40]");
        if (b.CapsizeScreeningFormula is { } cs && (cs < 1 || cs > 4))
            return Fail($"CapsizeScreeningFormula {cs} is outside plausible range [1,4]");

        // Soft check: price outlier vs make+model+year cohort. Only meaningful
        // for Listing-scope jobs that carry a concrete listing with price+year.
        var listing = ctx.WorkingListing;
        if (listing is not null && listing.Year is { } listingYear && listing.Price > 0)
        {
            var make = listing.Make ?? b.Make;
            var model = listing.Model ?? b.Model;

            if (!string.IsNullOrWhiteSpace(make) && !string.IsNullOrWhiteSpace(model))
            {
                var (count, mean, stdDev) = await _listings.GetCohortPriceStatsAsync(
                    make, model, listingYear, YearToleranceYears, excludeListingId: listing.Id);

                if (count >= MinCohortSize && stdDev > 0)
                {
                    var z = (double)(listing.Price - mean) / (double)stdDev;
                    if (Math.Abs(z) > OutlierZThreshold)
                    {
                        var reason = $"PriceOutlier(z={z:0.00})";
                        return new StageOutcome.RequiresModeration(
                            Array.Empty<int>(),
                            Reason: reason);
                    }
                }
            }
        }

        return new StageOutcome.Continue(ctx);

        static StageOutcome Fail(string reason) =>
            new StageOutcome.Fail($"validation: {reason}", Retryable: false);
    }
}
