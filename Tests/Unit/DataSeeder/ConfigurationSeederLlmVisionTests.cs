using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Data;
using Xunit;

namespace SailNexus.Tests.Unit.DataSeeder;

/// <summary>
/// Tests for ConfigurationSeeder.SeedLlmConfigurationAsync — specifically the
/// VisionModelName decoupling from ModelName (the text model).
///
/// Historical context: gpt-oss (text main) has no mmproj, so image requests
/// must route to a multimodal model (e.g. InternVL3-8B). The seeder reads
/// Llm:LocalServer:VisionModel from config; when unset it falls back to the
/// text model so prod/BFG is unchanged.
/// </summary>
public class ConfigurationSeederLlmVisionTests
{
    private static SailboatNexusContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"VisionSeed_{Guid.NewGuid()}")
            .Options;
        var ctx = new SailboatNexusContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    private static IConfiguration BuildConfig(params (string Key, string Value)[] entries)
    {
        var dict = new Dictionary<string, string?>();
        foreach (var (k, v) in entries) dict[k] = v;
        return new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
    }

    [Fact]
    public async Task Seed_Fresh_NoVisionModelPin_UsesTextModelAsFallback()
    {
        var config = BuildConfig(("Llm:LocalServer:Model", "gpt-oss:latest"));
        ConfigurationSeeder.SetConfiguration(config);
        using var ctx = CreateContext();

        await ConfigurationSeeder.SeedLlmConfigurationAsync(ctx, NullLogger.Instance);

        var rec = await ctx.LlmConfigurations.FirstAsync();
        Assert.Equal("gpt-oss:latest", rec.ModelName);
        // Vision pin unset → falls back to the text model
        Assert.Equal("gpt-oss:latest", rec.VisionModelName);
    }

    [Fact]
    public async Task Seed_Fresh_VisionModelPin_DecouplesFromTextModel()
    {
        var config = BuildConfig(
            ("Llm:LocalServer:Model", "gpt-oss:latest"),
            ("Llm:LocalServer:VisionModel", "internvl3-8b:latest"));
        ConfigurationSeeder.SetConfiguration(config);
        using var ctx = CreateContext();

        await ConfigurationSeeder.SeedLlmConfigurationAsync(ctx, NullLogger.Instance);

        var rec = await ctx.LlmConfigurations.FirstAsync();
        Assert.Equal("gpt-oss:latest", rec.ModelName);
        Assert.Equal("internvl3-8b:latest", rec.VisionModelName);
        Assert.NotEqual(rec.ModelName, rec.VisionModelName);
    }

    [Fact]
    public async Task Seed_Update_VisionPin_RealignsVisionModel()
    {
        // First seed has NO vision pin → vision falls back to the text model.
        // A later seed that adds the pin must realign VisionModelName to it.
        using var ctx = CreateContext();
        var baseConfig = BuildConfig(("Llm:LocalServer:Model", "gpt-oss:latest"));
        ConfigurationSeeder.SetConfiguration(baseConfig);
        await ConfigurationSeeder.SeedLlmConfigurationAsync(ctx, NullLogger.Instance);
        var before = (await ctx.LlmConfigurations.FirstAsync()).VisionModelName;
        Assert.Equal("gpt-oss:latest", before);

        // Re-seed with the pin present: the realign branch must flip VisionModelName.
        var pinnedConfig = BuildConfig(
            ("Llm:LocalServer:Model", "gpt-oss:latest"),
            ("Llm:LocalServer:VisionModel", "new-vision-model:latest"));
        ConfigurationSeeder.SetConfiguration(pinnedConfig);
        await ConfigurationSeeder.SeedLlmConfigurationAsync(ctx, NullLogger.Instance);

        var after = (await ctx.LlmConfigurations.FirstAsync()).VisionModelName;
        Assert.Equal("new-vision-model:latest", after);
    }

    [Fact]
    public async Task Seed_Update_EmptyVisionPin_LeavesVisionModelUntouched()
    {
        // Vision pin is whitespace → treated as unset → no realign write,
        // the existing VisionModelName survives.
        var config = BuildConfig(
            ("Llm:LocalServer:Model", "gpt-oss:latest"),
            ("Llm:LocalServer:VisionModel", "   "));
        ConfigurationSeeder.SetConfiguration(config);
        using var ctx = CreateContext();

        // Seed with a real pin first...
        var pinned = BuildConfig(
            ("Llm:LocalServer:Model", "gpt-oss:latest"),
            ("Llm:LocalServer:VisionModel", "internvl3-8b:latest"));
        ConfigurationSeeder.SetConfiguration(pinned);
        await ConfigurationSeeder.SeedLlmConfigurationAsync(ctx, NullLogger.Instance);
        Assert.Equal("internvl3-8b:latest", (await ctx.LlmConfigurations.FirstAsync()).VisionModelName);
        ctx.ChangeTracker.Clear();

        // ...then re-seed with the pin cleared. Vision must stay as-is.
        ConfigurationSeeder.SetConfiguration(config);
        await ConfigurationSeeder.SeedLlmConfigurationAsync(ctx, NullLogger.Instance);

        Assert.Equal("internvl3-8b:latest", (await ctx.LlmConfigurations.FirstAsync()).VisionModelName);
    }

    [Fact]
    public async Task Seed_Update_TextPin_OnlyVisionUntouched()
    {
        // Regression guard: changing the text pin must not touch the vision model.
        var config = BuildConfig(
            ("Llm:LocalServer:Model", "text-v2:latest"),
            ("Llm:LocalServer:VisionModel", "internvl3-8b:latest"));
        ConfigurationSeeder.SetConfiguration(config);
        using var ctx = CreateContext();

        // Seed with v1 text + pinned vision.
        var v1 = BuildConfig(
            ("Llm:LocalServer:Model", "text-v1:latest"),
            ("Llm:LocalServer:VisionModel", "internvl3-8b:latest"));
        ConfigurationSeeder.SetConfiguration(v1);
        await ConfigurationSeeder.SeedLlmConfigurationAsync(ctx, NullLogger.Instance);
        var rec = await ctx.LlmConfigurations.FirstAsync();
        Assert.Equal("text-v1:latest", rec.ModelName);
        Assert.Equal("internvl3-8b:latest", rec.VisionModelName);
        ctx.ChangeTracker.Clear();

        // Bump the text pin only.
        ConfigurationSeeder.SetConfiguration(config);
        await ConfigurationSeeder.SeedLlmConfigurationAsync(ctx, NullLogger.Instance);

        var updated = await ctx.LlmConfigurations.FirstAsync();
        Assert.Equal("text-v2:latest", updated.ModelName);
        Assert.Equal("internvl3-8b:latest", updated.VisionModelName);
    }

    [Fact]
    public async Task Seed_EmbeddingPin_IndependentOfTextAndVision()
    {
        var config = BuildConfig(
            ("Llm:LocalServer:Model", "gpt-oss:latest"),
            ("Llm:LocalServer:VisionModel", "internvl3-8b:latest"),
            ("Llm:EmbeddingServer:Model", "nomic-embed-text-v1.5.Q8_0"));
        ConfigurationSeeder.SetConfiguration(config);
        using var ctx = CreateContext();

        await ConfigurationSeeder.SeedLlmConfigurationAsync(ctx, NullLogger.Instance);

        var rec = await ctx.LlmConfigurations.FirstAsync();
        Assert.Equal("gpt-oss:latest", rec.ModelName);
        Assert.Equal("internvl3-8b:latest", rec.VisionModelName);
        Assert.Equal("nomic-embed-text-v1.5.Q8_0", rec.EmbeddingModelName);
    }

    [Fact]
    public async Task Seed_NoPinsAtAll_UsesCanonicalDefaults()
    {
        ConfigurationSeeder.SetConfiguration(BuildConfig());
        using var ctx = CreateContext();

        await ConfigurationSeeder.SeedLlmConfigurationAsync(ctx, NullLogger.Instance);

        var rec = await ctx.LlmConfigurations.FirstAsync();
        // No pins: values come straight from LlmDefaults.CreateDefault().
        Assert.Equal(SailNexus.Constants.LlmDefaults.ModelName, rec.ModelName);
        Assert.Equal(SailNexus.Constants.LlmDefaults.VisionModelName, rec.VisionModelName);
    }
}
