#nullable enable
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Monitoring;
using SailNexus.Services.Enrichment;
using StackExchange.Redis;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment;

/// <summary>
/// Coverage for <see cref="EnrichmentResultsConsumer"/> lifecycle. The bulk of
/// dispatch logic (malformed payload, null payload, ack/DLQ semantics, retry
/// counting) is validated end-to-end in the <c>Category=Integration</c> suite
/// because those paths flow through StackExchange.Redis extension methods that
/// cannot be mocked in isolation. Here we lock down the happy lifecycle hooks.
/// </summary>
public class EnrichmentResultsConsumerTests
{
    private static (EnrichmentResultsConsumer sut,
                    Mock<IConnectionMultiplexer> mux,
                    Mock<IDatabase> db)
        Build()
    {
        var mux = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        mux.Setup(m => m.GetDatabase(It.IsAny<int>(), It.IsAny<object?>())).Returns(db.Object);

        // StreamCreateConsumerGroupAsync used in EnsureConsumerGroupAsync
        db.Setup(d => d.StreamCreateConsumerGroupAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue?>(),
                It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);

        // Default: empty read so the loop is idle.
        db.Setup(d => d.StreamReadGroupAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<RedisValue?>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(Array.Empty<StreamEntry>());

        var services = new ServiceCollection();
        services.AddSingleton(Mock.Of<IBoatEnrichmentPipeline>());
        var scopes = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        var sut = new EnrichmentResultsConsumer(mux.Object, scopes,
            Mock.Of<IMetricsService>(),
            Mock.Of<ILogger<EnrichmentResultsConsumer>>());
        return (sut, mux, db);
    }

    [Fact]
    public async Task StartStop_CleanLifecycle()
    {
        var (sut, _, _) = Build();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        await sut.StartAsync(cts.Token);
        await sut.StopAsync(CancellationToken.None);
        sut.Dispose();
    }

    [Fact]
    public async Task CreatesConsumerGroupOnStartup()
    {
        var (sut, _, db) = Build();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await sut.StartAsync(cts.Token);
        await Task.Delay(50);
        await sut.StopAsync(CancellationToken.None);

        db.Verify(d => d.StreamCreateConsumerGroupAsync(
            It.Is<RedisKey>(k => k.ToString() == "enrichment:results"),
            It.Is<RedisValue>(v => v.ToString() == "dotnet-enrichment"),
            It.IsAny<RedisValue?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()),
            Times.AtLeastOnce());

        sut.Dispose();
    }

    [Fact]
    public async Task BusyGroupException_DoesNotCrash()
    {
        var mux = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        mux.Setup(m => m.GetDatabase(It.IsAny<int>(), It.IsAny<object?>())).Returns(db.Object);
        db.Setup(d => d.StreamCreateConsumerGroupAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue?>(),
                It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisServerException("BUSYGROUP consumer group already exists"));
        db.Setup(d => d.StreamReadGroupAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<RedisValue>(),
                It.IsAny<RedisValue?>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(Array.Empty<StreamEntry>());

        var services = new ServiceCollection();
        services.AddSingleton(Mock.Of<IBoatEnrichmentPipeline>());
        var scopes = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        var sut = new EnrichmentResultsConsumer(mux.Object, scopes,
            Mock.Of<IMetricsService>(),
            Mock.Of<ILogger<EnrichmentResultsConsumer>>());

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await sut.StartAsync(cts.Token);
        await Task.Delay(50);
        await sut.StopAsync(CancellationToken.None);
        sut.Dispose();
    }
}
