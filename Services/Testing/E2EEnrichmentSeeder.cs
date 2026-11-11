using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using SailNexus.Testing.Contracts;

namespace SailNexus.Services.Testing;

/// <summary>
/// Order=700. Seeds <see cref="BoatEnrichmentJob"/> rows in the
/// <see cref="EnrichmentStatus.AwaitingModeration"/> state pointing
/// at known boats so the moderation flow has live data. The legacy
/// fixture had no equivalent — moderation scenarios manipulated
/// in-process state ad-hoc.
///
/// Two jobs by default:
///   1. A SingleBoat job awaiting moderation on the Beneteau 40.1
///      (the standard user's first favorite — easy to find in the UI).
///   2. A Listing-scope job in <see cref="EnrichmentStatus.Pending"/>
///      with no boat reference yet, so the queue page shows mixed
///      states.
/// </summary>
public sealed class E2EEnrichmentSeeder : IE2EPartialSeeder
{
    public int Order => 700;

    public IReadOnlySet<E2ESeedScenario> Scenarios { get; } = new HashSet<E2ESeedScenario>
    {
        E2ESeedScenario.EnrichmentModeration,
    };

    private readonly ILogger<E2EEnrichmentSeeder> _logger;

    public E2EEnrichmentSeeder(ILogger<E2EEnrichmentSeeder> logger)
    {
        _logger = logger;
    }

    public async Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct)
    {
        if (!ctx.TryGetCarry<BoatListing[]>(E2EBoatListingSeeder.CarryBoatList, out var boats))
        {
            _logger.LogWarning(
                "E2EEnrichmentSeeder: boat list missing; scenario {Scenario} skipping enrichment seed.",
                ctx.Scenario);
            return;
        }

        var now = ctx.Builder.UtcNow;
        var beneteau = boats.FirstOrDefault(b => b.Make == "Beneteau" && b.Model == "Oceanis 40.1");
        var jobs = new List<BoatEnrichmentJob>();

        if (beneteau is not null)
        {
            jobs.Add(new BoatEnrichmentJob
            {
                Scope = EnrichmentScope.SingleBoat,
                BoatListingId = beneteau.Id,
                Make = beneteau.Make,
                Model = beneteau.Model,
                Year = beneteau.Year,
                Status = EnrichmentStatus.AwaitingModeration,
                Priority = EnrichmentPriority.Normal,
                CurrentStage = EnrichmentStage.Validation,
                Moderation = ModerationStatus.Pending,
                CreatedUtc = now.AddMinutes(-15),
                StartedUtc = now.AddMinutes(-12),
                AttemptCount = 1,
                MaxAttempts = 3,
                IsRetryable = true,
            });
        }

        jobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.Listing,
            Make = "Catalina",
            Model = "445",
            Year = 2021,
            Status = EnrichmentStatus.Pending,
            Priority = EnrichmentPriority.Low,
            CreatedUtc = now.AddMinutes(-3),
            AttemptCount = 0,
            MaxAttempts = 3,
            IsRetryable = true,
        });

        ctx.Db.BoatEnrichmentJobs.AddRange(jobs);
        await ctx.Db.SaveChangesAsync(ct);

        // No DTO on the snapshot for enrichment jobs today — Phase G
        // adds one if a step file needs to read job IDs by index. The
        // moderation UI is HTTP-driven so step files navigate via
        // page actions rather than literal seed lookups.
    }
}
