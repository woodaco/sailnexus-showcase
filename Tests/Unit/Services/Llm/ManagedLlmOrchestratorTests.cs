using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using SailNexus.Models.Configuration;
using SailNexus.Services.Llm.Managed;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Llm;

/// <summary>
/// Tests for the four narrow services that replaced ManagedLlmOrchestrator
/// in T-0688 wave-0: IManagedLlmInstanceManager (DB transitions for
/// Create/Update) is the entry point for these tests because all the
/// validation/port-allocation logic lives there. Docker-side calls go
/// through IDockerContainerLifecycle / IDockerSetup which are fully mocked.
/// </summary>
public class ManagedLlmOrchestratorTests : TestBase
{
    private readonly Mock<IDockerRuntimeFactory> _runtimeFactory = new();
    private readonly ManagedLlmOptions _options = new();

    private ManagedLlmInstanceManager CreateInstanceManager()
    {
        var scopeFactory = new Mock<IServiceScopeFactory>();
        var scope = new Mock<IServiceScope>();
        var provider = new Mock<IServiceProvider>();
        provider.Setup(p => p.GetService(typeof(SailNexus.Data.SailboatNexusContext))).Returns(DbContext);
        scope.Setup(s => s.ServiceProvider).Returns(provider.Object);
        scopeFactory.Setup(f => f.CreateScope()).Returns(scope.Object);

        return new ManagedLlmInstanceManager(
            scopeFactory.Object,
            _runtimeFactory.Object,
            Options.Create(_options),
            CreateMockLogger<ManagedLlmInstanceManager>().Object);
    }

    [Fact]
    public async Task CreateAsync_throws_when_name_is_taken()
    {
        DbContext.ManagedLlmInstances.Add(new ManagedLlmInstance
        {
            Name = "dup",
            LlmServerId = 1,
            LlmModelFileId = 1,
            HostPort = 8100
        });
        await DbContext.SaveChangesAsync();

        var sut = CreateInstanceManager();
        var req = new ManagedInstanceCreateRequest(
            Name: "dup",
            ModelFileId: 1,
            Variant: LlmRuntimeVariant.Cpu,
            ContextSize: 8192, Parallel: 2, GpuLayers: 0,
            EmbeddingMode: false, RerankerMode: false,
            MainGpuIndex: null, AdditionalArgs: null,
            MemoryLimitBytes: 0, CpuLimit: 0,
            Capabilities: LlmModelType.TextGeneration);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateAsync(req));
    }

    [Fact]
    public async Task CreateAsync_requires_downloaded_model()
    {
        DbContext.LlmModelFiles.Add(new LlmModelFile
        {
            Id = 42,
            DisplayName = "x", FileName = "x.gguf", LocalPath = "/models/x.gguf",
            SourceUrl = "http://e", Architecture = "a", Quantization = "q", License = "MIT",
            Status = ModelDownloadStatus.Downloading
        });
        await DbContext.SaveChangesAsync();

        var sut = CreateInstanceManager();
        var req = new ManagedInstanceCreateRequest(
            Name: "x",
            ModelFileId: 42,
            Variant: LlmRuntimeVariant.Cpu,
            ContextSize: 8192, Parallel: 2, GpuLayers: 0,
            EmbeddingMode: false, RerankerMode: false,
            MainGpuIndex: null, AdditionalArgs: null,
            MemoryLimitBytes: 0, CpuLimit: 0,
            Capabilities: LlmModelType.TextGeneration);

        var exc = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateAsync(req));
        Assert.Contains("not fully downloaded", exc.Message);
    }

    [Fact]
    public async Task CreateAsync_allocates_port_from_configured_range()
    {
        _options.HostPortRangeStart = 8100;
        _options.HostPortRangeEnd = 8102;

        DbContext.LlmModelFiles.Add(new LlmModelFile
        {
            Id = 1,
            DisplayName = "nomic", FileName = "n.gguf", LocalPath = "/models/n.gguf",
            SourceUrl = "http://e", Architecture = "nomic", Quantization = "Q8", License = "Apache-2.0",
            Status = ModelDownloadStatus.Complete,
            SupportedCapabilities = LlmModelType.Embedding
        });

        // Pre-existing instance on 8100 & 8101 → expect new instance on 8102.
        DbContext.LlmServers.AddRange(
            new LlmServer { Id = 101, Name = "mgd:a", Url = "http://localhost:8100" },
            new LlmServer { Id = 102, Name = "mgd:b", Url = "http://localhost:8101" });
        DbContext.ManagedLlmInstances.AddRange(
            new ManagedLlmInstance { Name = "a", LlmServerId = 101, LlmModelFileId = 1, HostPort = 8100 },
            new ManagedLlmInstance { Name = "b", LlmServerId = 102, LlmModelFileId = 1, HostPort = 8101 });
        await DbContext.SaveChangesAsync();

        var sut = CreateInstanceManager();
        var req = new ManagedInstanceCreateRequest(
            Name: "c",
            ModelFileId: 1,
            Variant: LlmRuntimeVariant.Cpu,
            ContextSize: 8192, Parallel: 2, GpuLayers: 0,
            EmbeddingMode: true, RerankerMode: false,
            MainGpuIndex: null, AdditionalArgs: null,
            MemoryLimitBytes: 0, CpuLimit: 0,
            Capabilities: LlmModelType.Embedding);

        var instance = await sut.CreateAsync(req);
        Assert.Equal(8102, instance.HostPort);

        // Auto-created LlmServer should exist and carry "managed" tag.
        var server = await DbContext.LlmServers.FirstAsync(s => s.Id == instance.LlmServerId);
        Assert.Contains("managed", server.Tags);
    }

    [Fact]
    public async Task CreateAsync_throws_when_port_range_exhausted()
    {
        _options.HostPortRangeStart = 8100;
        _options.HostPortRangeEnd = 8100; // only one slot

        DbContext.LlmModelFiles.Add(new LlmModelFile
        {
            Id = 1,
            DisplayName = "x", FileName = "x.gguf", LocalPath = "/m/x.gguf",
            SourceUrl = "http://e", Architecture = "a", Quantization = "q", License = "MIT",
            Status = ModelDownloadStatus.Complete
        });
        DbContext.LlmServers.Add(new LlmServer { Id = 1, Name = "mgd", Url = "http://localhost:8100" });
        DbContext.ManagedLlmInstances.Add(new ManagedLlmInstance
        {
            Name = "taken", LlmServerId = 1, LlmModelFileId = 1, HostPort = 8100
        });
        await DbContext.SaveChangesAsync();

        var sut = CreateInstanceManager();
        var req = new ManagedInstanceCreateRequest(
            Name: "newone", ModelFileId: 1, Variant: LlmRuntimeVariant.Cpu,
            ContextSize: 8192, Parallel: 2, GpuLayers: 0,
            EmbeddingMode: false, RerankerMode: false,
            MainGpuIndex: null, AdditionalArgs: null,
            MemoryLimitBytes: 0, CpuLimit: 0,
            Capabilities: LlmModelType.TextGeneration);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateAsync(req));
    }
}
