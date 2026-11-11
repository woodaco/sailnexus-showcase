using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Data;
using Xunit;

namespace SailNexus.Tests.Unit.MigrationSchema;

public class MigrationSchemaTests
{
    private static SailboatNexusContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"MigSchema_{Guid.NewGuid()}")
            .Options;
        var ctx = new SailboatNexusContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    [Fact]
    public void Context_Builds_And_EnsureCreated_Succeeds()
    {
        using var ctx = CreateContext();
        Assert.True(
            ctx is not null,
            "SailboatNexusContext should construct and EnsureCreated() should succeed against the in-memory provider; got null context.");
    }

    [Fact]
    public async Task Extraction_Tables_All_Reachable_After_Create()
    {
        using var ctx = CreateContext();

        var contentTypes = await ctx.ContentTypes.AsNoTracking().ToListAsync();
        var truncationPolicies = await ctx.TruncationPolicies.AsNoTracking().ToListAsync();
        var promptTemplates = await ctx.PromptTemplates.AsNoTracking().ToListAsync();
        var extractionTemplates = await ctx.ExtractionTemplates.AsNoTracking().ToListAsync();
        var fieldSchemas = await ctx.FieldSchemas.AsNoTracking().ToListAsync();
        var enumMappingGroups = await ctx.EnumMappingGroups.AsNoTracking().ToListAsync();
        var enumMappings = await ctx.EnumMappings.AsNoTracking().ToListAsync();
        var cleaningRules = await ctx.CleaningRules.AsNoTracking().ToListAsync();
        var siteProfiles = await ctx.SiteProfiles.AsNoTracking().ToListAsync();
        var boatListings = await ctx.BoatListings.AsNoTracking().ToListAsync();

        // Contract: an unseeded freshly-created context exposes every extraction-related
        // DbSet and every set is empty (i.e. mapped + reachable, with no leaked seed data).
        Assert.True(contentTypes.Count == 0, $"ContentTypes should be empty after EnsureCreated, got {contentTypes.Count} rows.");
        Assert.True(truncationPolicies.Count == 0, $"TruncationPolicies should be empty after EnsureCreated, got {truncationPolicies.Count} rows.");
        Assert.True(promptTemplates.Count == 0, $"PromptTemplates should be empty after EnsureCreated, got {promptTemplates.Count} rows.");
        Assert.True(extractionTemplates.Count == 0, $"ExtractionTemplates should be empty after EnsureCreated, got {extractionTemplates.Count} rows.");
        Assert.True(fieldSchemas.Count == 0, $"FieldSchemas should be empty after EnsureCreated, got {fieldSchemas.Count} rows.");
        Assert.True(enumMappingGroups.Count == 0, $"EnumMappingGroups should be empty after EnsureCreated, got {enumMappingGroups.Count} rows.");
        Assert.True(enumMappings.Count == 0, $"EnumMappings should be empty after EnsureCreated, got {enumMappings.Count} rows.");
        Assert.True(cleaningRules.Count == 0, $"CleaningRules should be empty after EnsureCreated, got {cleaningRules.Count} rows.");
        Assert.True(siteProfiles.Count == 0, $"SiteProfiles should be empty after EnsureCreated, got {siteProfiles.Count} rows.");
        Assert.True(boatListings.Count == 0, $"BoatListings should be empty after EnsureCreated, got {boatListings.Count} rows.");
    }

    [Fact]
    public async Task Full_Seeder_Run_Exercises_All_Extraction_Tables()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var contentTypeCount = ctx.ContentTypes.Count();
        var truncationPolicyCount = ctx.TruncationPolicies.Count();
        var promptTemplateCount = ctx.PromptTemplates.Count();
        var extractionTemplateCount = ctx.ExtractionTemplates.Count();
        var fieldSchemaCount = ctx.FieldSchemas.Count();
        var enumMappingGroupCount = ctx.EnumMappingGroups.Count();
        var enumMappingCount = ctx.EnumMappings.Count();
        var cleaningRuleCount = ctx.CleaningRules.Count();
        var siteProfileCount = ctx.SiteProfiles.Count();

        // Contract: SeedAsync must populate every extraction-related table at least once,
        // proving the seeder touches every dependency in the schema graph.
        Assert.True(contentTypeCount > 0, $"Seeder should populate ContentTypes (>=1), got {contentTypeCount}.");
        Assert.True(truncationPolicyCount > 0, $"Seeder should populate TruncationPolicies (>=1), got {truncationPolicyCount}.");
        Assert.True(promptTemplateCount > 0, $"Seeder should populate PromptTemplates (>=1), got {promptTemplateCount}.");
        Assert.True(extractionTemplateCount > 0, $"Seeder should populate ExtractionTemplates (>=1), got {extractionTemplateCount}.");
        Assert.True(fieldSchemaCount > 0, $"Seeder should populate FieldSchemas (>=1), got {fieldSchemaCount}.");
        Assert.True(enumMappingGroupCount > 0, $"Seeder should populate EnumMappingGroups (>=1), got {enumMappingGroupCount}.");
        Assert.True(enumMappingCount > 0, $"Seeder should populate EnumMappings (>=1), got {enumMappingCount}.");
        Assert.True(cleaningRuleCount > 0, $"Seeder should populate CleaningRules (>=1), got {cleaningRuleCount}.");
        Assert.True(siteProfileCount > 0, $"Seeder should populate SiteProfiles (>=1), got {siteProfileCount}.");
    }

    [Fact]
    public async Task FieldSchemas_Link_To_ExtractionTemplate_By_FK()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var boatListing = await ctx.ExtractionTemplates
            .Include(t => t.FieldSchemas)
            .FirstAsync(t => t.Key == "boat_listing");

        Assert.True(
            boatListing.FieldSchemas.Count > 0,
            $"ExtractionTemplate 'boat_listing' (id={boatListing.Id}) should have at least one FieldSchema after seeding; got 0.");

        foreach (var fs in boatListing.FieldSchemas)
        {
            Assert.True(
                fs.ExtractionTemplateId == boatListing.Id,
                $"FieldSchema(id={fs.Id}, name={fs.FieldName}) should link to ExtractionTemplate 'boat_listing' (id={boatListing.Id}); got ExtractionTemplateId={fs.ExtractionTemplateId}.");
        }
    }

    [Fact]
    public async Task EnumMappingGroups_Link_To_EnumMappings_By_FK()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var hullMaterial = await ctx.EnumMappingGroups
            .Include(g => g.Mappings)
            .FirstAsync(g => g.Name == "hull_material");

        Assert.True(
            hullMaterial.Mappings.Count > 0,
            $"EnumMappingGroup 'hull_material' (id={hullMaterial.Id}) should have at least one mapping after seeding; got 0.");

        foreach (var m in hullMaterial.Mappings)
        {
            Assert.True(
                m.GroupId == hullMaterial.Id,
                $"EnumMapping(id={m.Id}, raw={m.RawValue}) should link to group 'hull_material' (id={hullMaterial.Id}); got GroupId={m.GroupId}.");
        }
    }
}
