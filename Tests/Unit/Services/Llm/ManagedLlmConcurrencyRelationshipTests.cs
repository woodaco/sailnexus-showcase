using SailNexus.Models.Configuration;
using SailNexus.Services.Llm.Managed;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Llm;

/// <summary>
/// A managed instance's owned <see cref="LlmServer"/> must advertise exactly as
/// many concurrent requests as the llama-server has <c>--parallel</c> slots.
/// <see cref="ManagedLlmHelpers.SyncServerConcurrencyToParallel"/> is the single
/// place that ties the two together; these guard the invariant.
/// </summary>
public class ManagedLlmConcurrencyRelationshipTests
{
    [Fact]
    public void Sync_SetsCapToParallel_AndReportsChange()
    {
        var server = new LlmServer { MaxConcurrentRequests = 3 };
        var changed = ManagedLlmHelpers.SyncServerConcurrencyToParallel(server, 4);
        Assert.True(changed);
        Assert.Equal(4, server.MaxConcurrentRequests);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Sync_FloorsAtOne(int parallel)
    {
        var server = new LlmServer { MaxConcurrentRequests = 5 };
        ManagedLlmHelpers.SyncServerConcurrencyToParallel(server, parallel);
        Assert.Equal(1, server.MaxConcurrentRequests);
    }

    [Fact]
    public void Sync_NoOpWhenAlreadyAligned_ReturnsFalse()
    {
        var server = new LlmServer { MaxConcurrentRequests = 4 };
        Assert.False(ManagedLlmHelpers.SyncServerConcurrencyToParallel(server, 4));
        Assert.Equal(4, server.MaxConcurrentRequests);
    }
}
