#nullable enable
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;
using SailNexus.Services.Enrichment;
using StackExchange.Redis;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment;

public class RedisEnrichmentTransportTests
{
    private static EnrichmentRequestPayload SamplePayload() => new(
        CorrelationId: "corr-1", JobId: 42, Scope: EnrichmentScope.SingleBoat,
        Make: "Catalina", Model: "27", Year: 1985, CaptureDom: false);

    [Fact]
    public async Task PublishRequestAsync_SerializesCamelCaseAndAddsToStream()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var redisDb = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase(It.IsAny<int>(), It.IsAny<object?>())).Returns(redisDb.Object);

        RedisValue capturedStream = default;
        NameValueEntry[]? capturedEntries = null;
        int? capturedMaxLen = null;

        redisDb.Setup(d => d.StreamAddAsync(
                It.IsAny<RedisKey>(), It.IsAny<NameValueEntry[]>(), It.IsAny<RedisValue?>(),
                It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .Callback<RedisKey, NameValueEntry[], RedisValue?, int?, bool, CommandFlags>(
                (key, entries, _, maxLen, _, _) =>
                {
                    capturedStream = key.ToString();
                    capturedEntries = entries;
                    capturedMaxLen = maxLen;
                })
            .ReturnsAsync((RedisValue)"1-0");

        var sut = new RedisEnrichmentTransport(multiplexer.Object, Mock.Of<ILogger<RedisEnrichmentTransport>>());
        await sut.PublishRequestAsync(SamplePayload(), CancellationToken.None);

        Assert.Equal("enrichment:requests", (string)capturedStream!);
        Assert.NotNull(capturedEntries);
        Assert.Single(capturedEntries!);
        Assert.Equal("payload", (string)capturedEntries![0].Name!);
        Assert.Equal(100_000, capturedMaxLen);

        var json = (string)capturedEntries[0].Value!;
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.TryGetProperty("correlationId", out _));
        Assert.True(doc.RootElement.TryGetProperty("jobId", out _));
        Assert.Equal(42, doc.RootElement.GetProperty("jobId").GetInt32());
    }

    [Fact]
    public async Task PublishRequestAsync_WhenRedisThrows_PropagatesException()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var redisDb = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase(It.IsAny<int>(), It.IsAny<object?>())).Returns(redisDb.Object);
        redisDb.Setup(d => d.StreamAddAsync(
                It.IsAny<RedisKey>(), It.IsAny<NameValueEntry[]>(), It.IsAny<RedisValue?>(),
                It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down"));

        var sut = new RedisEnrichmentTransport(multiplexer.Object, Mock.Of<ILogger<RedisEnrichmentTransport>>());

        await Assert.ThrowsAsync<RedisConnectionException>(() =>
            sut.PublishRequestAsync(SamplePayload(), CancellationToken.None));
    }

    [Fact]
    public async Task PublishRequestAsync_CancelledToken_Throws()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var sut = new RedisEnrichmentTransport(multiplexer.Object, Mock.Of<ILogger<RedisEnrichmentTransport>>());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            sut.PublishRequestAsync(SamplePayload(), cts.Token));
    }
}
