#nullable enable
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using SailNexus.Services.Enrichment;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment;

public class EnrichmentJobStoreTests
{
    [Fact]
    public async Task LoadAsync_IncludesMatchesAndBoatAndListing()
    {
        using var db = EnrichmentTestFactory.NewInMemoryDb();
        var boat = new Boat { Make = "Catalina", Model = "27" };
        db.Boats.Add(boat);
        var listing = new BoatListing { Title = "x", SourceUrl = "https://example.com/x", Source = "test", Make = "Catalina", Model = "27" };
        db.BoatListings.Add(listing);
        await db.SaveChangesAsync();

        var job = new BoatEnrichmentJob { BoatId = boat.Id, BoatListingId = listing.Id };
        job.Matches.Add(new SailboatDataMatch { BoatName = "Catalina 27", Rank = 1 });
        db.BoatEnrichmentJobs.Add(job);
        await db.SaveChangesAsync();

        var store = new EnrichmentJobStore(db);
        var loaded = await store.LoadAsync(job.Id, CancellationToken.None);

        loaded.Should().NotBeNull("LoadAsync should return the persisted job by id");
        loaded!.Matches.Should().ContainSingle("the job has exactly one SailboatDataMatch eager-loaded via Include")
            .Which.BoatName.Should().Be("Catalina 27");
        loaded.Boat.Should().NotBeNull("LoadAsync must Include the navigation to Boat so callers can access make/model without a second query");
        loaded.Boat!.Id.Should().Be(boat.Id, "the included Boat should be the one referenced by BoatId");
        loaded.BoatListing.Should().NotBeNull("LoadAsync must Include the navigation to BoatListing");
        loaded.BoatListing!.Id.Should().Be(listing.Id, "the included BoatListing should match BoatListingId");
    }

    [Fact]
    public async Task LoadByCorrelationIdAsync_FindsJob()
    {
        using var db = EnrichmentTestFactory.NewInMemoryDb();
        var job = new BoatEnrichmentJob { CorrelationId = "abc123" };
        db.BoatEnrichmentJobs.Add(job);
        await db.SaveChangesAsync();

        var store = new EnrichmentJobStore(db);
        var loaded = await store.LoadByCorrelationIdAsync("abc123", CancellationToken.None);
        loaded.Should().NotBeNull("a job with CorrelationId 'abc123' was just persisted");
        loaded!.Id.Should().Be(job.Id, "the loaded job should be the one we just inserted, identified by CorrelationId");
        loaded.CorrelationId.Should().Be("abc123", "round-tripping must preserve the CorrelationId used for lookup");
    }

    [Fact]
    public async Task LoadByCorrelationIdAsync_Missing_ReturnsNull()
    {
        using var db = EnrichmentTestFactory.NewInMemoryDb();
        var store = new EnrichmentJobStore(db);
        var loaded = await store.LoadByCorrelationIdAsync("nope", CancellationToken.None);
        loaded.Should().BeNull("no job with CorrelationId 'nope' exists; the store must return null rather than throw");
    }

    [Fact]
    public async Task FindDuplicateAsync_MatchesOnAllFields()
    {
        using var db = EnrichmentTestFactory.NewInMemoryDb();
        var job = new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            Status = EnrichmentStatus.Running,
            Make = "Catalina", Model = "27", Year = 1985,
            CreatedUtc = DateTime.UtcNow,
        };
        db.BoatEnrichmentJobs.Add(job);
        await db.SaveChangesAsync();

        var store = new EnrichmentJobStore(db);
        var req = new StartEnrichmentRunRequest(EnrichmentScope.SingleBoat, "Catalina", "27", 1985, null, null);
        var dup = await store.FindDuplicateAsync(req, CancellationToken.None);

        dup.Should().NotBeNull("a Running job with identical scope/make/model/year exists and should be considered a duplicate");
        dup!.Id.Should().Be(job.Id, "the duplicate detected must be the existing Running job, not a newly-created one");
        dup.Status.Should().Be(EnrichmentStatus.Running, "only non-terminal jobs should be returned as duplicates");
    }

    [Fact]
    public async Task FindDuplicateAsync_IgnoresCompleted()
    {
        using var db = EnrichmentTestFactory.NewInMemoryDb();
        db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            Status = EnrichmentStatus.Completed,
            Make = "Catalina", Model = "27", Year = 1985,
        });
        await db.SaveChangesAsync();

        var store = new EnrichmentJobStore(db);
        var dup = await store.FindDuplicateAsync(
            new StartEnrichmentRunRequest(EnrichmentScope.SingleBoat, "Catalina", "27", 1985, null, null),
            CancellationToken.None);
        dup.Should().BeNull("Completed jobs are terminal and must NOT block a fresh enrichment run from being enqueued");
    }

    [Fact]
    public async Task QueryAsync_FiltersAndPages()
    {
        using var db = EnrichmentTestFactory.NewInMemoryDb();
        var now = DateTime.UtcNow;
        for (int i = 0; i < 25; i++)
        {
            db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
            {
                Scope = EnrichmentScope.SingleBoat,
                Status = i % 2 == 0 ? EnrichmentStatus.Completed : EnrichmentStatus.Failed,
                CreatedUtc = now.AddMinutes(-i),
            });
        }
        await db.SaveChangesAsync();

        var store = new EnrichmentJobStore(db);
        var (items, total) = await store.QueryAsync(
            new EnrichmentJobFilter(Status: EnrichmentStatus.Completed, Page: 2, PageSize: 5),
            CancellationToken.None);

        total.Should().Be(13, "of 25 seeded jobs, indices 0,2,4,...,24 (13 jobs) have Status=Completed and the total must reflect filter, not page");
        items.Should().HaveCount(5, "page size is 5 and there are at least 5 completed jobs remaining on page 2 (jobs 6..10 of 13)");
        items.Should().OnlyContain(j => j.Status == EnrichmentStatus.Completed,
            "QueryAsync must apply the Status filter — no Failed jobs should leak through");
    }

    [Fact]
    public async Task SaveAsync_RoundTripUpdatesStatus()
    {
        using var db = EnrichmentTestFactory.NewInMemoryDb();
        var job = new BoatEnrichmentJob { Status = EnrichmentStatus.Pending };
        db.BoatEnrichmentJobs.Add(job);
        await db.SaveChangesAsync();

        var store = new EnrichmentJobStore(db);
        job.Status = EnrichmentStatus.Running;
        await store.SaveAsync(job, CancellationToken.None);

        var reloaded = await db.BoatEnrichmentJobs.AsNoTracking().FirstAsync(j => j.Id == job.Id);
        reloaded.Status.Should().Be(EnrichmentStatus.Running,
            "SaveAsync must persist the in-memory status mutation (Pending -> Running) so a fresh AsNoTracking read sees it");
    }

    [Fact]
    public async Task CreateAsync_PersistsAndReturnsJob()
    {
        using var db = EnrichmentTestFactory.NewInMemoryDb();
        var store = new EnrichmentJobStore(db);
        var job = new BoatEnrichmentJob { Make = "X", Model = "Y" };

        var created = await store.CreateAsync(job, CancellationToken.None);
        created.Should().NotBeNull("CreateAsync must return the persisted entity, never null");
        created.Id.Should().NotBe(0, "EF should assign a database-generated identity after SaveChanges; an Id of 0 means the row was never inserted");
        db.BoatEnrichmentJobs.Count().Should().Be(1, "exactly one job was created and the store must not silently insert duplicates");
        db.BoatEnrichmentJobs.Single().Id.Should().Be(created.Id, "the row in the DbSet must be the same one returned by CreateAsync");
    }
}
