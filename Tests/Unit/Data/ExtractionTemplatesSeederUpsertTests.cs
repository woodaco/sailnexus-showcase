using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Data;
using SailNexus.Models.Extractions.Templates;
using Xunit;

namespace SailNexus.Tests.Unit.DataSeeder;

public class ExtractionTemplatesSeederUpsertTests
{
    private static SailboatNexusContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"UpsertSeed_{Guid.NewGuid()}")
            .Options;
        var ctx = new SailboatNexusContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    [Fact]
    public async Task ContentTypes_DriftedDescription_UpdatesInPlace()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var ct = await ctx.ContentTypes.FirstAsync(c => c.Name == "boat_listing");
        var originalId = ct.Id;
        ct.Description = "STALE description from an older version";
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var rehydrated = await ctx.ContentTypes.FirstAsync(c => c.Name == "boat_listing");
        Assert.Equal(originalId, rehydrated.Id);
        Assert.DoesNotContain("STALE", rehydrated.Description);
    }

    [Fact]
    public async Task TruncationPolicy_DriftedRatios_UpdatesInPlace()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var pol = await ctx.TruncationPolicies.FirstAsync(p => p.Name == "boat_listing_default");
        var originalId = pol.Id;
        pol.BeginningRatio = 0.1m;
        pol.EndingRatio = 0.1m;
        pol.SafetyMarginTokens = 99999;
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var rehydrated = await ctx.TruncationPolicies.FirstAsync(p => p.Name == "boat_listing_default");
        Assert.Equal(originalId, rehydrated.Id);
        Assert.Equal(0.8m, rehydrated.BeginningRatio);
        Assert.Equal(0.2m, rehydrated.EndingRatio);
        Assert.Equal(256, rehydrated.SafetyMarginTokens);
    }

    [Fact]
    public async Task ExtractionTemplate_DriftedQualityWeights_UpdatesInPlace()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var tpl = await ctx.ExtractionTemplates.FirstAsync(t => t.Key == "boat_listing");
        var originalId = tpl.Id;
        tpl.QualityWeightsJson = "{\"completeness\": 0.01}";
        tpl.Description = "outdated description";
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var rehydrated = await ctx.ExtractionTemplates.FirstAsync(t => t.Key == "boat_listing");
        Assert.Equal(originalId, rehydrated.Id);
        Assert.Contains("completeness", rehydrated.QualityWeightsJson);
        Assert.DoesNotContain("0.01", rehydrated.QualityWeightsJson);
    }

    [Fact]
    public async Task ExtractionTemplate_SecondRun_IsNoOp()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);
        var before = ctx.ExtractionTemplates.Select(t => new { t.Id, t.Key, t.IsActive }).ToList();
        ctx.ChangeTracker.Clear();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var after = ctx.ExtractionTemplates.Select(t => new { t.Id, t.Key, t.IsActive }).ToList();
        Assert.Equal(before.Count, after.Count);
        Assert.Equal(before.Select(x => x.Id), after.Select(x => x.Id));
    }

    [Fact]
    public async Task CleaningRules_DriftedPattern_UpdatesInPlace()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var rule = await ctx.CleaningRules
            .FirstAsync(r => r.Name == "strip_footer_tag" && r.ExtractionTemplateId == null);
        var originalId = rule.Id;
        rule.Pattern = "STALE REGEX";
        rule.Priority = 9999;
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var rehydrated = await ctx.CleaningRules
            .FirstAsync(r => r.Name == "strip_footer_tag" && r.ExtractionTemplateId == null);
        Assert.Equal(originalId, rehydrated.Id);
        Assert.NotEqual("STALE REGEX", rehydrated.Pattern);
        Assert.Equal(10, rehydrated.Priority);
    }

    [Fact]
    public async Task CleaningRules_Orphan_IsDeleted()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        ctx.CleaningRules.Add(new CleaningRule
        {
            Name = "strip_removed_long_ago",
            Description = "pre-fix rule no longer in the manifest",
            Pattern = @"<legacy>.*?</legacy>",
            PatternType = "regex",
            Action = "remove",
            Priority = 9999,
            ExtractionTemplateId = null,
            IsActive = true,
        });
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        Assert.Contains(ctx.CleaningRules, r => r.Name == "strip_removed_long_ago");

        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        Assert.DoesNotContain(ctx.CleaningRules, r => r.Name == "strip_removed_long_ago");
        Assert.Contains(ctx.CleaningRules, r => r.Name == "strip_footer_tag");
    }

    [Fact]
    public async Task SiteProfile_DriftedHookPath_UpdatesInPlace()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var profile = await ctx.SiteProfiles.FirstAsync(p => p.Domain == "sailboatdata.com");
        var originalId = profile.Id;
        profile.PreExtractionHook = "services.stale_module.stale_hook";
        profile.Description = "outdated description";
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        var rehydrated = await ctx.SiteProfiles.FirstAsync(p => p.Domain == "sailboatdata.com");
        Assert.Equal(originalId, rehydrated.Id);
        Assert.Equal("services.site_hooks.sailboatdata.extract_spec_table",
                      rehydrated.PreExtractionHook);
        Assert.Contains("sailboat manufacturer", rehydrated.Description);
    }

    [Fact]
    public async Task ThreeConsecutiveRuns_ProduceIdenticalDbState()
    {
        using var ctx = CreateContext();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);

        int SignatureForRun()
        {
            ctx.ChangeTracker.Clear();
            var parts = new List<string>();
            parts.AddRange(ctx.ContentTypes.OrderBy(c => c.Id).Select(c => $"ct:{c.Name}:{c.Description}"));
            parts.AddRange(ctx.TruncationPolicies.OrderBy(p => p.Id).Select(p => $"tp:{p.Name}:{p.BeginningRatio}"));
            parts.AddRange(ctx.PromptTemplates.OrderBy(p => p.Id).Select(p => $"pt:{p.Name}:{p.Description}"));
            parts.AddRange(ctx.ExtractionTemplates.OrderBy(t => t.Id).Select(t => $"et:{t.Key}:{t.QualityWeightsJson}"));
            parts.AddRange(ctx.FieldSchemas.OrderBy(f => f.Id).Select(f => $"fs:{f.FieldName}:{f.DataType}"));
            parts.AddRange(ctx.CleaningRules.OrderBy(r => r.Id).Select(r => $"cr:{r.Name}:{r.Pattern}"));
            parts.AddRange(ctx.SiteProfiles.OrderBy(p => p.Id).Select(p => $"sp:{p.Domain}:{p.PreExtractionHook}"));
            return string.Join("|", parts).GetHashCode();
        }

        var sig1 = SignatureForRun();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);
        var sig2 = SignatureForRun();
        await ExtractionTemplatesSeeder.SeedAsync(ctx, NullLogger.Instance);
        var sig3 = SignatureForRun();

        Assert.Equal(sig1, sig2);
        Assert.Equal(sig2, sig3);
    }
}
