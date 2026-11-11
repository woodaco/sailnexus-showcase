#nullable enable
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Data;
using SailNexus.Jobs;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment;

public class AutoEnrichmentBackgroundJobTests
{
    private static (AutoEnrichmentBackgroundJob job, Mock<IBackgroundJobClient> hf, SailboatNexusContext db)
        Build()
    {
        var hf = new Mock<IBackgroundJobClient>();
        var db = EnrichmentTestFactory.NewInMemoryDb();
        var sut = new AutoEnrichmentBackgroundJob(db, hf.Object,
            Mock.Of<ILogger<AutoEnrichmentBackgroundJob>>());
        return (sut, hf, db);
    }

    [Fact]
    public async Task ExecuteAsync_NoStaleBoats_NoOp()
    {
        var (sut, hf, db) = Build();
        db.Boats.Add(new Boat { Make = "Catalina", Model = "27", LastEnriched = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await sut.ExecuteAsync(CancellationToken.None);

        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Never());
        db.Dispose();
    }

    [Fact]
    public async Task ExecuteAsync_FindsStaleBoats_EnqueuesJobs()
    {
        var (sut, hf, db) = Build();
        db.Boats.Add(new Boat { Make = "Catalina", Model = "27", LastEnriched = DateTime.UtcNow.AddDays(-60) });
        db.Boats.Add(new Boat { Make = "Beneteau", Model = "First", LastEnriched = null });
        await db.SaveChangesAsync();

        await sut.ExecuteAsync(CancellationToken.None);

        Assert.Equal(2, db.BoatEnrichmentJobs.Count());
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Exactly(2));
        db.Dispose();
    }

    [Fact]
    public async Task ExecuteAsync_SkipsBoatsAlreadyActive()
    {
        var (sut, hf, db) = Build();
        var boat = new Boat { Id = 1, Make = "Catalina", Model = "27", LastEnriched = DateTime.UtcNow.AddDays(-60) };
        db.Boats.Add(boat);
        db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat, BoatId = 1, Status = EnrichmentStatus.Queued,
        });
        await db.SaveChangesAsync();

        await sut.ExecuteAsync(CancellationToken.None);

        // Still just one job (the pre-existing queued one)
        Assert.Equal(1, db.BoatEnrichmentJobs.Count());
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Never());
        db.Dispose();
    }

    [Fact]
    public async Task ExecuteAsync_OrdersByOldestFirst()
    {
        var (sut, _, db) = Build();
        db.Boats.Add(new Boat { Id = 1, Make = "A", Model = "x", LastEnriched = DateTime.UtcNow.AddDays(-60) });
        db.Boats.Add(new Boat { Id = 2, Make = "B", Model = "y", LastEnriched = DateTime.UtcNow.AddDays(-365) });
        await db.SaveChangesAsync();

        await sut.ExecuteAsync(CancellationToken.None);

        var jobBoatIds = db.BoatEnrichmentJobs
            .OrderBy(j => j.Id)
            .Select(j => j.BoatId)
            .ToList();

        // The oldest-first order puts boat 2 (365 days) before boat 1 (60 days).
        Assert.Equal(new int?[] { 2, 1 }, jobBoatIds);
        db.Dispose();
    }

    [Fact]
    public async Task ExecuteAsync_CapsToBatchSize()
    {
        var (sut, _, db) = Build();
        for (int i = 0; i < 75; i++)
        {
            db.Boats.Add(new Boat { Make = $"m{i}", Model = "x", LastEnriched = null });
        }
        await db.SaveChangesAsync();

        await sut.ExecuteAsync(CancellationToken.None);

        Assert.Equal(50, db.BoatEnrichmentJobs.Count()); // BatchSize = 50
        db.Dispose();
    }

    [Fact]
    public async Task RunEnrichmentPipelineAsync_SkipsIfAlreadyActive()
    {
        var (sut, hf, db) = Build();
        db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.Listing, BoatListingId = 5, Status = EnrichmentStatus.Running,
        });
        await db.SaveChangesAsync();

        await sut.RunEnrichmentPipelineAsync(5, null);

        Assert.Equal(1, db.BoatEnrichmentJobs.Count());
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Never());
        db.Dispose();
    }

    [Fact]
    public async Task RunEnrichmentPipelineAsync_EnqueuesNew()
    {
        var (sut, hf, db) = Build();
        await sut.RunEnrichmentPipelineAsync(5, null);

        Assert.Equal(1, db.BoatEnrichmentJobs.Count());
        Assert.Equal(EnrichmentScope.Listing, db.BoatEnrichmentJobs.Single().Scope);
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once());
        db.Dispose();
    }

    [Fact]
    public async Task RunEnrichmentForBoatAsync_EnqueuesForBoat()
    {
        var (sut, hf, db) = Build();
        await sut.RunEnrichmentForBoatAsync(7, null);

        var job = Assert.Single(db.BoatEnrichmentJobs);
        Assert.Equal(EnrichmentScope.SingleBoat, job.Scope);
        Assert.Equal(7, job.BoatId);
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once());
        db.Dispose();
    }
}
