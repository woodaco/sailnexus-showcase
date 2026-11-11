using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Data;
using Xunit;

// Namespace deliberately avoids the "Data" segment — a
// `SailNexus.Tests.Unit.Data` namespace would shadow `SailNexus.Data`
// inside sibling test files and break compilation of unrelated tests.
namespace SailNexus.Tests.Unit.DataSeeder;

/// <summary>
/// Tests for the idempotent-upsert behavior of ExtractionTemplatesSeeder.
///
/// Historical context: the seeder used an INSERT-only pattern (AnyAsync +
/// skip) which meant editing the prompt / field-catalog constants in this
/// file did NOTHING on a re-run against an already-seeded DB. This was the
/// architectural debt that hid the raw_description runaway — editing the
/// wrong prompt source silently no-op'd. The upsert + orphan-DELETE
/// pattern is what makes editing the constants actually take effect.
/// </summary>
public class ExtractionTemplatesSeederTests
{
    private static SailboatNexusContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"SeederTest_{Guid.NewGuid()}")
            .Options;
        var ctx = new SailboatNexusContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    private static ILogger CreateLogger() => NullLogger.Instance;

    [Fact]
    public async Task Seed_FirstRun_PopulatesDatabase()
    {
        using var ctx = CreateContext();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, CreateLogger());

        Assert.NotEmpty(ctx.PromptTemplates);
        Assert.NotEmpty(ctx.FieldSchemas);
        Assert.Contains(ctx.PromptTemplates, p => p.Name == "boat_listing_v1");
        Assert.Contains(ctx.FieldSchemas, f => f.FieldName == "title");
    }

    [Fact]
    public async Task Seed_SecondRun_IsANoOp()
    {
        using var ctx = CreateContext();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, CreateLogger());
        var promptsAfterFirst = ctx.PromptTemplates.Select(p => p.Id).ToList();
        var fieldsAfterFirst = ctx.FieldSchemas.Select(f => f.Id).ToList();

        // Clear the change tracker so we don't accidentally count cached
        // entities as changes on the second run.
        ctx.ChangeTracker.Clear();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, CreateLogger());

        var promptsAfterSecond = ctx.PromptTemplates.Select(p => p.Id).ToList();
        var fieldsAfterSecond = ctx.FieldSchemas.Select(f => f.Id).ToList();

        // Row count identical, no new Ids minted — proves upsert found
        // existing rows and didn't double-insert.
        Assert.Equal(promptsAfterFirst.Count, promptsAfterSecond.Count);
        Assert.Equal(fieldsAfterFirst.Count, fieldsAfterSecond.Count);
        Assert.Equal(promptsAfterFirst, promptsAfterSecond);
        Assert.Equal(fieldsAfterFirst, fieldsAfterSecond);
    }

    [Fact]
    public async Task Seed_DriftedPromptTemplate_GetsUpdatedInPlace()
    {
        using var ctx = CreateContext();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, CreateLogger());
        var originalPrompt = await ctx.PromptTemplates.FirstAsync(p => p.Name == "boat_listing_v1");
        var originalId = originalPrompt.Id;

        // Simulate admin-UI edit (or a pre-upgrade DB state where the
        // seeded row was last written by an older version of the code).
        originalPrompt.UserPromptTemplate = "STALE TEXT that no longer matches the const";
        originalPrompt.Description = "outdated description";
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        // Re-seed — upsert should detect the drift and UPDATE, not insert.
        await ExtractionTemplatesSeeder.SeedAsync(ctx, CreateLogger());

        var rehydrated = await ctx.PromptTemplates.FirstAsync(p => p.Name == "boat_listing_v1");
        Assert.Equal(originalId, rehydrated.Id);  // Same row — no duplicate insert.
        Assert.NotEqual("STALE TEXT that no longer matches the const", rehydrated.UserPromptTemplate);
        Assert.NotEqual("outdated description", rehydrated.Description);
        Assert.Single(ctx.PromptTemplates.Where(p => p.Name == "boat_listing_v1"));
    }

    [Fact]
    public async Task Seed_OrphanFieldSchema_IsDeleted()
    {
        using var ctx = CreateContext();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, CreateLogger());
        var boatListing = await ctx.ExtractionTemplates.FirstAsync(t => t.Key == "boat_listing");

        // Inject an orphan — simulates a field name that was present in
        // a previous version of the seeder code but has since been
        // removed from the manifest (exactly the raw_description case).
        ctx.FieldSchemas.Add(new SailNexus.Models.Extractions.Templates.FieldSchema
        {
            ExtractionTemplateId = boatListing.Id,
            FieldName = "definitely_not_in_manifest",
            DataType = "string",
            Required = false,
            Description = "stale field from a previous seeder version",
            DisplayOrder = 999,
        });
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        Assert.Contains(ctx.FieldSchemas, f => f.FieldName == "definitely_not_in_manifest");

        // Re-seed — orphan cleanup should DELETE the stale row.
        await ExtractionTemplatesSeeder.SeedAsync(ctx, CreateLogger());

        Assert.DoesNotContain(ctx.FieldSchemas, f => f.FieldName == "definitely_not_in_manifest");
        // Real rows are still present.
        Assert.Contains(ctx.FieldSchemas, f => f.FieldName == "title");
    }

    [Fact]
    public async Task Seed_RawDescriptionField_IsOrphanedAndRemoved()
    {
        // Concrete regression for the real bug: a pre-fix DB contains a
        // raw_description FieldSchemas row. Post-fix, the manifest no
        // longer lists it; the orphan cleanup must remove it so the
        // rendered {{field_list}} no longer instructs the LLM to emit
        // that field.
        using var ctx = CreateContext();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, CreateLogger());
        var boatListing = await ctx.ExtractionTemplates.FirstAsync(t => t.Key == "boat_listing");

        ctx.FieldSchemas.Add(new SailNexus.Models.Extractions.Templates.FieldSchema
        {
            ExtractionTemplateId = boatListing.Id,
            FieldName = "raw_description",
            DataType = "string",
            Required = false,
            Description = "(legacy pre-fix seeded row)",
            DisplayOrder = 999,
        });
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, CreateLogger());

        Assert.DoesNotContain(ctx.FieldSchemas, f => f.FieldName == "raw_description");
    }
}
