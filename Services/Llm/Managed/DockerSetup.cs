using Docker.DotNet.Models;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class DockerSetup : IDockerSetup
{
    private readonly DockerEngineClient _client;
    private readonly ILogger<DockerSetup> _logger;
    private ulong _cachedHostMemoryBytes;

    public DockerSetup(DockerEngineClient client, ILogger<DockerSetup> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<bool> IsAvailableAsync(CancellationToken ct = default)
    {
        var client = _client.TryGetClient();
        if (client is null) return false;
        try
        {
            await client.System.PingAsync(ct);
            return true;
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "Docker ping failed");
            return false;
        }
    }

    public async Task EnsureNetworkAsync(string name, CancellationToken ct = default)
    {
        var client = _client.Require();
        var existing = await client.Networks.ListNetworksAsync(
            new NetworksListParameters { Filters = new Dictionary<string, IDictionary<string, bool>> { ["name"] = new Dictionary<string, bool> { [name] = true } } },
            ct);

        if (existing.Any(n => string.Equals(n.Name, name, StringComparison.Ordinal))) return;

        await client.Networks.CreateNetworkAsync(
            new NetworksCreateParameters { Name = name, Driver = "bridge" },
            ct);
        _logger.LogInformation("Created Docker network {Name}", name);
    }

    public async Task EnsureVolumeAsync(string name, CancellationToken ct = default)
    {
        var client = _client.Require();
        var existing = await client.Volumes.ListAsync(ct);
        if (existing.Volumes?.Any(v => string.Equals(v.Name, name, StringComparison.Ordinal)) == true) return;

        await client.Volumes.CreateAsync(new VolumesCreateParameters { Name = name, Driver = "local" }, ct);
        _logger.LogInformation("Created Docker volume {Name}", name);
    }

    public async Task<bool> ImageExistsLocallyAsync(string image, CancellationToken ct = default)
    {
        try
        {
            var client = _client.Require();
            var (name, tag) = DockerImageTag.Split(image);
            var list = await client.Images.ListImagesAsync(
                new ImagesListParameters
                {
                    Filters = new Dictionary<string, IDictionary<string, bool>>
                    {
                        ["reference"] = new Dictionary<string, bool> { [$"{name}:{tag}"] = true }
                    }
                }, ct);
            return list.Count > 0;
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "ImageExistsLocallyAsync failed for {Image}", image);
            return false;
        }
    }

    public async Task<bool> HasNvidiaRuntimeAsync(CancellationToken ct = default)
    {
        try
        {
            var client = _client.Require();
            var info = await client.System.GetSystemInfoAsync(ct);
            return info?.Runtimes is not null && info.Runtimes.ContainsKey("nvidia");
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "HasNvidiaRuntimeAsync failed");
            return false;
        }
    }

    public async Task<ulong> GetHostMemoryBytesAsync(CancellationToken ct = default)
    {
        // Cache for the lifetime of the runtime — host RAM doesn't change
        // without a daemon restart and we'd be re-injecting the same
        // value into every system-metrics snapshot otherwise.
        if (_cachedHostMemoryBytes > 0) return _cachedHostMemoryBytes;
        try
        {
            var client = _client.Require();
            var info = await client.System.GetSystemInfoAsync(ct);
            var total = info?.MemTotal ?? 0L;
            if (total > 0)
            {
                _cachedHostMemoryBytes = (ulong)total;
            }
            return _cachedHostMemoryBytes;
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "GetHostMemoryBytesAsync failed");
            return 0UL;
        }
    }

    public async Task PullImageAsync(string image, IProgress<JSONMessage>? progress, CancellationToken ct = default)
    {
        var client = _client.Require();

        var (name, tag) = DockerImageTag.Split(image);
        var parameters = new ImagesCreateParameters { FromImage = name, Tag = tag };

        var progressSink = new Progress<JSONMessage>(msg =>
        {
            progress?.Report(msg);
            if (!string.IsNullOrWhiteSpace(msg.ErrorMessage))
            {
                _logger.LogWarning("Docker pull error: {Error}", msg.ErrorMessage);
            }
        });

        await client.Images.CreateImageAsync(parameters, authConfig: null, progress: progressSink, ct);
    }
}
