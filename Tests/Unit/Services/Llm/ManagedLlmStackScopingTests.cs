using Docker.DotNet.Models;
using Microsoft.Extensions.Options;
using Moq;
using SailNexus.Infrastructure.Boot;
using SailNexus.Models.Configuration;
using SailNexus.Services.Llm.Managed;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Llm;

/// <summary>
/// Several stacks (dev <c>sailnexus</c>, <c>sailnexus-test</c>, each
/// <c>sailnexus-e2e-N</c> shard) share one Docker daemon and each numbers its
/// managed instances from 1. These tests pin the two properties that keep
/// them from fighting: stack-scoped container names, and a reconciler that
/// only ever touches its own stack's containers.
/// </summary>
public class ManagedLlmStackScopingTests : TestBase
{
    [Fact]
    public void Two_stacks_with_the_same_instance_id_get_different_container_names()
    {
        var dev = new ManagedLlmOptions { ComposeProjectLabel = "sailnexus" };
        var shard1 = new ManagedLlmOptions { ComposeProjectLabel = "sailnexus-e2e-1" };
        var shard2 = new ManagedLlmOptions { ComposeProjectLabel = "sailnexus-e2e-2" };

        var names = new[]
        {
            ManagedLlmHelpers.BuildContainerName(dev, 1, "qwen-text"),
            ManagedLlmHelpers.BuildContainerName(shard1, 1, "qwen-text"),
            ManagedLlmHelpers.BuildContainerName(shard2, 1, "qwen-text"),
        };

        Assert.Equal(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal("sailnexus-llama-sailnexus-e2e-1-1-qwen-text", names[1]);
        Assert.Equal("http://sailnexus-llama-sailnexus-e2e-2-1-qwen-text:8080",
            ManagedLlmHelpers.BuildManagedRoutingUrl(shard2, 1, "qwen-text"));
    }

    [Fact]
    public void StackId_overrides_compose_project_and_is_sanitized()
    {
        Assert.Equal("sailnexus-test", new ManagedLlmOptions { ComposeProjectLabel = "sailnexus-test" }.EffectiveStackId);
        Assert.Equal("ci-run-7", new ManagedLlmOptions { ComposeProjectLabel = "sailnexus", StackId = "CI run 7" }.EffectiveStackId);
        Assert.Equal("sailnexus", new ManagedLlmOptions { ComposeProjectLabel = "", StackId = " " }.EffectiveStackId);
    }

    [Theory]
    [InlineData("sailnexus-e2e-1", null, true)]           // own stack label
    [InlineData("sailnexus-e2e-2", null, false)]          // another shard's container
    [InlineData(null, "sailnexus-e2e-1", true)]           // pre-scoping container of this stack
    [InlineData(null, "sailnexus", false)]                // pre-scoping container of the dev stack
    [InlineData(null, null, false)]                       // bare managed label — every stack sets it
    [InlineData("sailnexus-e2e-2", "sailnexus-e2e-1", false)] // explicit stack label wins
    public void BelongsToStack_matches_only_this_stack(string? stackLabel, string? composeProject, bool expected)
    {
        var options = new ManagedLlmOptions { ComposeProjectLabel = "sailnexus-e2e-1" };
        var labels = new Dictionary<string, string> { [DockerEngineClient.ManagedLabel] = "true" };
        if (stackLabel is not null) labels[DockerEngineClient.StackLabel] = stackLabel;
        if (composeProject is not null) labels["com.docker.compose.project"] = composeProject;

        Assert.Equal(expected, ManagedLlmHelpers.BelongsToStack(labels, options));
    }

    [Fact]
    public async Task Reconciler_never_adopts_or_removes_another_stacks_containers()
    {
        // This stack's DB has instance #1, stopped.
        DbContext.ManagedLlmInstances.Add(new ManagedLlmInstance
        {
            Id = 1,
            Name = "qwen-text",
            LlmServerId = 1,
            LlmModelFileId = 1,
            HostPort = 8100,
            Status = ManagedInstanceStatus.Stopped,
        });
        await DbContext.SaveChangesAsync();

        var options = new ManagedLlmOptions { ComposeProjectLabel = "sailnexus-e2e-1" };

        // The daemon holds: shard 2's RUNNING instance #1 (same id as ours),
        // shard 2's instance #7 (no row in our DB), and our own exited #1
        // plus our own orphan #9.
        var foreignSameId = Container("foreign-1-aaaaaaaaaaaa", "sailnexus-e2e-2", 1, "running");
        var foreignOrphan = Container("foreign-7-bbbbbbbbbbbb", "sailnexus-e2e-2", 7, "running");
        var ownStale = Container("own-1-cccccccccccccccc", "sailnexus-e2e-1", 1, "exited");
        var ownOrphan = Container("own-9-dddddddddddddddd", "sailnexus-e2e-1", 9, "running");

        var setup = new Mock<IDockerSetup>();
        setup.Setup(s => s.IsAvailableAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var inventory = new Mock<IDockerContainerInventory>();
        inventory.Setup(i => i.ListManagedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ContainerListResponse> { foreignSameId, foreignOrphan, ownStale, ownOrphan });
        var lifecycle = new Mock<IDockerContainerLifecycle>();

        var factory = new Mock<IDockerRuntimeFactory>();
        factory.Setup(f => f.GetSetupAsync(It.IsAny<int?>(), It.IsAny<CancellationToken>())).ReturnsAsync(setup.Object);
        factory.Setup(f => f.GetContainerInventoryAsync(It.IsAny<int?>(), It.IsAny<CancellationToken>())).ReturnsAsync(inventory.Object);
        factory.Setup(f => f.GetContainerLifecycleAsync(It.IsAny<int?>(), It.IsAny<CancellationToken>())).ReturnsAsync(lifecycle.Object);

        var provider = new Mock<IServiceProvider>();
        provider.Setup(p => p.GetService(typeof(SailNexus.Data.SailboatNexusContext))).Returns(DbContext);
        var scope = new Mock<IServiceScope>();
        scope.Setup(s => s.ServiceProvider).Returns(provider.Object);
        var scopeFactory = new Mock<IServiceScopeFactory>();
        scopeFactory.Setup(f => f.CreateScope()).Returns(scope.Object);

        var sut = new ManagedLlmReconcilerHostedService(
            scopeFactory.Object,
            setup.Object,
            inventory.Object,
            lifecycle.Object,
            factory.Object,
            new Mock<IManagedLlmBroadcaster>().Object,
            new Mock<IBootGate>().Object,
            Options.Create(options),
            new Mock<IHttpClientFactory>().Object,
            CreateMockLogger<ManagedLlmReconcilerHostedService>().Object);

        await sut.AdoptOrphansAsync(CancellationToken.None);

        // Our own stale + orphan containers are cleaned up...
        lifecycle.Verify(l => l.RemoveAsync(ownStale.ID, true, It.IsAny<CancellationToken>()), Times.Once);
        lifecycle.Verify(l => l.RemoveAsync(ownOrphan.ID, true, It.IsAny<CancellationToken>()), Times.Once);
        // ...and the other shard's containers are never touched.
        lifecycle.Verify(l => l.RemoveAsync(foreignSameId.ID, It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        lifecycle.Verify(l => l.RemoveAsync(foreignOrphan.ID, It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);

        // Nor is the other shard's running #1 adopted into our #1.
        var row = await DbContext.ManagedLlmInstances.FindAsync(1);
        Assert.NotNull(row);
        Assert.NotEqual(foreignSameId.ID, row!.ContainerId);
        Assert.Equal(ManagedInstanceStatus.Stopped, row.Status);
    }

    private static ContainerListResponse Container(string id, string stack, int instanceId, string state) => new()
    {
        ID = id,
        State = state,
        Names = new List<string> { $"/sailnexus-llama-{stack}-{instanceId}-x" },
        Labels = new Dictionary<string, string>
        {
            [DockerEngineClient.ManagedLabel] = "true",
            [DockerEngineClient.InstanceIdLabel] = instanceId.ToString(),
            [DockerEngineClient.StackLabel] = stack,
            ["com.docker.compose.project"] = stack,
        },
    };
}
