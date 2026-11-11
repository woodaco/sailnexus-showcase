using Microsoft.EntityFrameworkCore;
using SailNexus.Models.Atlas;
using SailNexus.Services.Testing;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Testing;

/// <summary>
/// The E2E atlas-seed fixture re-applies the migration's HasData taxonomy
/// after a database wipe. These pin the contract: the design-time model
/// exposes the rows, ids are preserved, and a second pass is a no-op.
/// </summary>
public sealed class EfModelSeedApplierTests : TestBase
{
    [Fact]
    public async Task ApplyMissing_InsertsEveryPillarAndTopicWithSeededIds()
    {
        // TestBase's EnsureCreated already applied HasData; wipe the taxonomy
        // the way the E2E reset does before re-applying it.
        DbContext.AtlasTopics.RemoveRange(DbContext.AtlasTopics);
        DbContext.AtlasPillars.RemoveRange(DbContext.AtlasPillars);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();
        Assert.Equal(0, await DbContext.AtlasPillars.CountAsync());

        var pillars = await EfModelSeedApplier.ApplyMissingAsync<Pillar>(DbContext, CancellationToken.None);
        var topics = await EfModelSeedApplier.ApplyMissingAsync<Topic>(DbContext, CancellationToken.None);

        Assert.Equal(15, pillars);
        Assert.True(topics > 0);

        var pillarIds = await DbContext.AtlasPillars.Select(p => p.Id).ToListAsync();
        Assert.Equal(Enumerable.Range(1, 15), pillarIds.OrderBy(i => i));
        Assert.Equal("fundamentals", (await DbContext.AtlasPillars.SingleAsync(p => p.Id == 1)).Slug);

        var orphanTopics = await DbContext.AtlasTopics.Where(t => !pillarIds.Contains(t.PillarId)).CountAsync();
        Assert.Equal(0, orphanTopics);
    }

    [Fact]
    public async Task ApplyMissing_IsIdempotentAndFillsOnlyTheGaps()
    {
        await EfModelSeedApplier.ApplyMissingAsync<Pillar>(DbContext, CancellationToken.None);
        Assert.Equal(0, await EfModelSeedApplier.ApplyMissingAsync<Pillar>(DbContext, CancellationToken.None));

        var seamanship = await DbContext.AtlasPillars.SingleAsync(p => p.Slug == "seamanship");
        DbContext.AtlasPillars.Remove(seamanship);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        Assert.Equal(1, await EfModelSeedApplier.ApplyMissingAsync<Pillar>(DbContext, CancellationToken.None));
        Assert.Equal(3, (await DbContext.AtlasPillars.SingleAsync(p => p.Slug == "seamanship")).Id);
    }
}
