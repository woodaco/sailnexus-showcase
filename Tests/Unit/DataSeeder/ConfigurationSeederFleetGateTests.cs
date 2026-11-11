using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Data;
using SailNexus.Models.Configuration;
using Xunit;

namespace SailNexus.Tests.Unit.DataSeeder;

/// <summary>
/// The estate topology: generation goes to the fleet gate (one "Local Llama"
/// row, model fleet-default), embeddings stay direct to the embedding node
/// ("Local Embed"), and no cross-machine fallback row is seeded.
/// </summary>
public class ConfigurationSeederFleetGateTests
{
    private const string GateUrl = "http://llm-gate.example.internal:1236";
    private const string EmbedUrl = "http://llm-embed.example.internal:1234";
    private const string EmbedModel = "text-embedding-nomic-embed-text-v1.5";

    private static SailboatNexusContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"FleetGateSeed_{Guid.NewGuid()}")
            .Options;
        var ctx = new SailboatNexusContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    private static IConfiguration GateConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ManagedLlm:Enabled"] = "false",
            ["Llm:LocalServer:Url"] = GateUrl,
            ["Llm:LocalServer:Model"] = "fleet-default",
            ["Llm:EmbeddingServer:Url"] = EmbedUrl,
            ["Llm:EmbeddingServer:Model"] = EmbedModel,
        })
        .Build();

    private static async Task SeedAsync(SailboatNexusContext ctx, IConfiguration config)
    {
        await ConfigurationSeeder.SeedLlmServersAsync(ctx, config, NullLogger.Instance);
        await ConfigurationSeeder.SeedModelTypeRoutesAsync(ctx, config, NullLogger.Instance);
    }

    [Fact]
    public async Task Fresh_install_routes_generation_to_the_gate_and_embeddings_to_the_embed_node()
    {
        await using var ctx = CreateContext();

        await SeedAsync(ctx, GateConfig());

        var servers = await ctx.LlmServers.ToListAsync();
        Assert.DoesNotContain(servers, s => s.Name == "BFG Ollama");

        var llama = Assert.Single(servers, s => s.Name == "Local Llama");
        Assert.Equal(GateUrl, llama.Url);
        Assert.Equal(LlmServerType.OpenAICompatible, llama.ServerType);
        Assert.Null(llama.ResourceGroup);

        var embed = Assert.Single(servers, s => s.Name == "Local Embed");
        Assert.Equal(EmbedUrl, embed.Url);

        var routes = await ctx.ModelTypeRoutes.ToListAsync();
        Assert.All(routes.Where(r => r.ModelType != LlmModelType.Embedding),
            r => Assert.Equal(llama.Id, r.ServerId));
        Assert.All(routes.Where(r => r.ModelType != LlmModelType.Embedding),
            r => Assert.Equal("fleet-default", r.ModelId));
        var embedRoute = Assert.Single(routes, r => r.ModelType == LlmModelType.Embedding);
        Assert.Equal(embed.Id, embedRoute.ServerId);
        Assert.Equal(EmbedModel, embedRoute.ModelId);
        Assert.Single(routes, r => r.ModelType == LlmModelType.Vision);
    }

    [Fact]
    public async Task Existing_direct_node_install_is_repointed_at_the_gate()
    {
        await using var ctx = CreateContext();
        var now = DateTime.UtcNow;
        var llama = new LlmServer
        {
            Name = "Local Llama",
            Url = "http://host.docker.internal:8082",
            ServerType = LlmServerType.LlamaCpp,
            Tags = "local,llamacpp,cpu",
            ResourceGroup = "host-cpu",
            ResourceGroupMaxConcurrent = 1,
            MaxConcurrentRequests = 1,
            IsEnabled = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var embed = new LlmServer
        {
            Name = "Local Embed",
            Url = "http://host.docker.internal:8082",
            ServerType = LlmServerType.OpenAICompatible,
            Tags = "local,embedding,cpu",
            ResourceGroup = "host-cpu",
            ResourceGroupMaxConcurrent = 1,
            IsEnabled = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var bfgSeed = new LlmServer
        {
            Name = "BFG Ollama",
            Url = "http://100.113.123.4:11434",
            ServerType = LlmServerType.Ollama,
            IsEnabled = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        ctx.LlmServers.AddRange(llama, embed, bfgSeed);
        await ctx.SaveChangesAsync();
        ctx.ModelTypeRoutes.AddRange(
            Route(LlmModelType.TextGeneration, llama.Id, "Qwen3.5-9B-Q4_K_M"),
            Route(LlmModelType.ToolCalling, llama.Id, "Qwen3.5-9B-Q4_K_M"),
            Route(LlmModelType.Vision, embed.Id, "InternVL3-8B-Instruct-Q4_K_M"),
            Route(LlmModelType.Embedding, embed.Id, "nomic-embed-text-v1.5.Q8_0"),
            Route(LlmModelType.TextGeneration, bfgSeed.Id, "qwen3.5:9b", priority: 3));
        await ctx.SaveChangesAsync();

        await SeedAsync(ctx, GateConfig());

        var servers = await ctx.LlmServers.AsNoTracking().ToDictionaryAsync(s => s.Name);
        Assert.Equal(GateUrl, servers["Local Llama"].Url);
        Assert.Equal(LlmServerType.OpenAICompatible, servers["Local Llama"].ServerType);
        Assert.Null(servers["Local Llama"].ResourceGroup);
        Assert.Equal(EmbedUrl, servers["Local Embed"].Url);
        Assert.Null(servers["Local Embed"].ResourceGroup);
        Assert.False(servers["BFG Ollama"].IsEnabled);

        var routes = await ctx.ModelTypeRoutes.AsNoTracking().ToListAsync();
        Assert.All(routes.Where(r => r.ServerId == llama.Id), r => Assert.Equal("fleet-default", r.ModelId));
        var vision = Assert.Single(routes, r => r.ModelType == LlmModelType.Vision);
        Assert.Equal(llama.Id, vision.ServerId);
        Assert.Equal(EmbedModel, Assert.Single(routes, r => r.ServerId == embed.Id).ModelId);
        Assert.All(routes.Where(r => r.ServerId == bfgSeed.Id), r => Assert.False(r.IsEnabled));
    }

    [Fact]
    public async Task Admin_repointed_BFG_Ollama_row_is_left_alone()
    {
        await using var ctx = CreateContext();
        var now = DateTime.UtcNow;
        ctx.LlmServers.Add(new LlmServer
        {
            Name = "BFG Ollama",
            Url = "http://10.0.0.9:11434",
            ServerType = LlmServerType.Ollama,
            IsEnabled = true,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await ctx.SaveChangesAsync();

        await SeedAsync(ctx, GateConfig());

        Assert.True((await ctx.LlmServers.SingleAsync(s => s.Name == "BFG Ollama")).IsEnabled);
    }

    private static ModelTypeRoute Route(LlmModelType type, int serverId, string modelId, int priority = 1) => new()
    {
        ModelType = type,
        TargetType = RouteTargetType.LocalServer,
        ServerId = serverId,
        ModelId = modelId,
        Priority = priority,
        IsEnabled = true,
    };
}
