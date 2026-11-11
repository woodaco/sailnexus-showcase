#nullable enable
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using SailNexus.Services.Enrichment;
using SailNexus.Services.Enrichment.Stages;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment.Stages;

public class PersistenceStageTests
{
    // The PersistenceStage opens a transaction via BeginTransactionAsync which is
    // not supported by EF Core's InMemory provider. These tests therefore exercise
    // the control-flow branches that short-circuit BEFORE the transaction begins.
    // Full end-to-end persistence verification lives in the Integration suite
    // where a real SQLite/SQL Server provider is available.

    [Fact]
    public async Task Execute_JobNotFound_FailsNonRetryable()
    {
        using var db = EnrichmentTestFactory.NewInMemoryDb();
        var sut = new PersistenceStage(db, Mock.Of<ILogger<PersistenceStage>>());

        var ctx = new EnrichmentContext
        {
            JobId = 999,
            Scope = EnrichmentScope.SingleBoat,
            WorkingBoat = new Boat { Make = "Catalina", Model = "27" },
        };

        var outcome = await sut.ExecuteAsync(ctx, CancellationToken.None);

        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.False(fail.Retryable);
        Assert.Contains("not found", fail.Reason);
    }

    [Fact]
    public async Task Execute_ListingWithMultipleMatchesNoSelection_RequiresModeration()
    {
        using var db = EnrichmentTestFactory.NewInMemoryDb();
        var job = EnrichmentTestFactory.Job(scope: EnrichmentScope.Listing);
        db.BoatEnrichmentJobs.Add(job);
        await db.SaveChangesAsync();

        var ctx = new EnrichmentContext
        {
            JobId = job.Id,
            Scope = EnrichmentScope.Listing,
            WorkingBoat = new Boat { Make = "Catalina", Model = "27" },
            Matches = new[] { EnrichmentTestFactory.Match(id: 1), EnrichmentTestFactory.Match(id: 2) },
            SelectedMatchId = null,
        };

        var sut = new PersistenceStage(db, Mock.Of<ILogger<PersistenceStage>>());
        var outcome = await sut.ExecuteAsync(ctx, CancellationToken.None);

        var mod = Assert.IsType<StageOutcome.RequiresModeration>(outcome);
        Assert.Equal(2, mod.MatchIds.Count);
    }

    [Fact]
    public async Task Execute_ListingWithApprovedModeration_DoesNotRequireModeration()
    {
        using var db = EnrichmentTestFactory.NewSqliteDb();
        var job = EnrichmentTestFactory.Job(scope: EnrichmentScope.Listing);
        job.Moderation = ModerationStatus.Approved;
        db.BoatEnrichmentJobs.Add(job);
        await db.SaveChangesAsync();

        var ctx = new EnrichmentContext
        {
            JobId = job.Id,
            Scope = EnrichmentScope.Listing,
            WorkingBoat = new Boat { Make = "Catalina", Model = "27" },
            Matches = new[] { EnrichmentTestFactory.Match(id: 1), EnrichmentTestFactory.Match(id: 2) },
            SelectedMatchId = null,
        };

        var sut = new PersistenceStage(db, Mock.Of<ILogger<PersistenceStage>>());
        var outcome = await sut.ExecuteAsync(ctx, CancellationToken.None);

        // Approved moderation means the stage proceeds past the moderation gate
        // and should not return RequiresModeration.
        Assert.IsNotType<StageOutcome.RequiresModeration>(outcome);
    }

    [Fact]
    public async Task Execute_SingleMatchOnListing_DoesNotRequireModeration()
    {
        using var db = EnrichmentTestFactory.NewSqliteDb();
        var job = EnrichmentTestFactory.Job(scope: EnrichmentScope.Listing);
        db.BoatEnrichmentJobs.Add(job);
        await db.SaveChangesAsync();

        var ctx = new EnrichmentContext
        {
            JobId = job.Id,
            Scope = EnrichmentScope.Listing,
            WorkingBoat = new Boat { Make = "Catalina", Model = "27" },
            Matches = new[] { EnrichmentTestFactory.Match(id: 1) },
            SelectedMatchId = null,
        };

        var sut = new PersistenceStage(db, Mock.Of<ILogger<PersistenceStage>>());
        var outcome = await sut.ExecuteAsync(ctx, CancellationToken.None);

        Assert.IsNotType<StageOutcome.RequiresModeration>(outcome);
    }
}
