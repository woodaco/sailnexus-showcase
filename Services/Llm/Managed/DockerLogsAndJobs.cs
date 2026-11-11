using System.Runtime.CompilerServices;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class DockerLogsAndJobs : IDockerLogsAndJobs
{
    private readonly DockerEngineClient _client;
    private readonly IDockerSetup _setup;
    private readonly ILogger<DockerLogsAndJobs> _logger;

    public DockerLogsAndJobs(
        DockerEngineClient client,
        IDockerSetup setup,
        ILogger<DockerLogsAndJobs> logger)
    {
        _client = client;
        _setup = setup;
        _logger = logger;
    }

    public async IAsyncEnumerable<LogEntry> StreamLogsAsync(
        string containerId,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var client = _client.Require();
        using var stream = await client.Containers.GetContainerLogsAsync(
            containerId,
            tty: false,
            new ContainerLogsParameters
            {
                ShowStdout = true,
                ShowStderr = true,
                Follow = true,
                Timestamps = false,
                Tail = "200"
            },
            ct);

        var buffer = new byte[8192];
        while (!ct.IsCancellationRequested)
        {
            var read = await stream.ReadOutputAsync(buffer, 0, buffer.Length, ct);
            if (read.EOF) yield break;
            if (read.Count == 0) continue;

            var text = System.Text.Encoding.UTF8.GetString(buffer, 0, read.Count);
            var streamName = read.Target == MultiplexedStream.TargetStream.StandardError ? "stderr" : "stdout";
            foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                yield return new LogEntry(line.TrimEnd('\r'), streamName);
            }
        }
    }

    public async Task<(int ExitCode, string LogTail)> RunQuantizationJobAsync(
        QuantizationJobSpec spec,
        Action<string>? onLogLine = null,
        CancellationToken ct = default)
    {
        var client = _client.TryGetClient()
            ?? throw new InvalidOperationException("Docker client unavailable");

        // Ensure quantizer image present.
        await _setup.PullImageAsync(spec.Image, null, ct);

        // Resource + capability limits: quantization is admin-triggered but
        // runaway CPU/RAM would still DoS the host. Defaults sized for a
        // large (13B) quantize on a single-socket workstation. Override
        // via spec when needed for bigger boxes. Cap drops + NoNewPrivileges
        // mirror the inference container hardening.
        const long DefaultQuantMemoryBytes = 16L * 1024 * 1024 * 1024; // 16 GB
        const double DefaultQuantCpuCores = 4.0;

        long quantMemoryBytes = spec.MemoryLimitBytes > 0
            ? spec.MemoryLimitBytes
            : DefaultQuantMemoryBytes;
        double quantCpuLimit = spec.CpuLimit > 0 ? spec.CpuLimit : DefaultQuantCpuCores;

        // Build bind-mount / volume the same way the llama-server container
        // gets its /models mount — consistent with ContainerSpec. Models
        // must be RW here because llama-quantize writes its output file.
        HostConfig host;
        if (!string.IsNullOrWhiteSpace(spec.ModelsHostPath))
        {
            host = new HostConfig
            {
                AutoRemove = false,
                Binds = new List<string> { $"{spec.ModelsHostPath}:/models:rw" },
            };
        }
        else
        {
            host = new HostConfig
            {
                AutoRemove = false,
                Mounts = new List<Mount>
                {
                    new Mount
                    {
                        Type = "volume",
                        Source = spec.ModelsVolumeName,
                        Target = "/models",
                        ReadOnly = false,
                    },
                },
            };
        }

        host.Memory = quantMemoryBytes;
        host.NanoCPUs = (long)(quantCpuLimit * 1_000_000_000L);
        host.PidsLimit = 128;
        host.CapDrop = new List<string> { "ALL" };
        host.CapAdd = new List<string>();
        host.SecurityOpt = new List<string> { "no-new-privileges:true" };

        var createResp = await client.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Name = spec.Name,
            Image = spec.Image,
            Entrypoint = spec.Entrypoint,
            Cmd = spec.Args,
            HostConfig = host,
            Labels = new Dictionary<string, string>
            {
                [DockerEngineClient.ManagedLabel] = "true",
                [DockerEngineClient.StackLabel] = _client.Options.EffectiveStackId,
                ["com.sailnexus.quantization-job"] = "true",
            },
            AttachStdout = true,
            AttachStderr = true,
        }, ct);

        var containerId = createResp.ID;
        var tailBuf = new System.Collections.Generic.LinkedList<string>();
        const int TailMax = 40;

        try
        {
            await client.Containers.StartContainerAsync(containerId, null, ct);

            // Stream logs and feed `onLogLine` for progress parsing.
            try
            {
                await foreach (var entry in StreamLogsAsync(containerId, ct))
                {
                    onLogLine?.Invoke(entry.Line);
                    tailBuf.AddLast(entry.Line);
                    while (tailBuf.Count > TailMax) tailBuf.RemoveFirst();
                }
            }
            catch (OperationCanceledException) { /* container ended */ }
            catch (Exception exc)
            {
                _logger.LogDebug(exc, "Log stream ended for quantization job {Id}", containerId);
            }

            // Wait for the container to actually exit and read exit code.
            var waitResp = await client.Containers.WaitContainerAsync(containerId, ct);
            return ((int)waitResp.StatusCode, string.Join("\n", tailBuf));
        }
        finally
        {
            try
            {
                await client.Containers.RemoveContainerAsync(containerId,
                    new ContainerRemoveParameters { Force = true }, CancellationToken.None);
            }
            catch (Exception exc)
            {
                _logger.LogDebug(exc, "Failed to remove quantization container {Id}", containerId);
            }
        }
    }

    public async Task UploadFileToVolumeAsync(
        string volumeName,
        string destinationPathInVolume,
        string localFilePath,
        IProgress<(long BytesSent, long TotalBytes)>? progress = null,
        CancellationToken ct = default)
    {
        var client = _client.TryGetClient()
            ?? throw new InvalidOperationException("Docker client unavailable");

        if (!File.Exists(localFilePath))
            throw new FileNotFoundException($"Local file not found: {localFilePath}", localFilePath);

        await _setup.EnsureVolumeAsync(volumeName, ct);

        // Ensure busybox is on the target engine. Small image (~5 MB), used
        // as a throwaway helper so we can point ExtractArchiveToContainerAsync
        // at a container with the target volume mounted.
        const string HelperImage = "busybox:latest";
        try { await _setup.PullImageAsync(HelperImage, null, ct); }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "busybox image pull failed on this engine (may already be local)");
        }

        var helperName = $"sailnexus-upload-{Guid.NewGuid():N}";
        var createResp = await client.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Name = helperName,
            Image = HelperImage,
            // Container stays Created — never started — so the volume's
            // filesystem is mounted but nothing else runs on this engine.
            Cmd = new[] { "sh", "-c", "true" },
            HostConfig = new HostConfig
            {
                AutoRemove = false,
                Binds = new List<string> { $"{volumeName}:/target:rw" },
            },
            Labels = new Dictionary<string, string>
            {
                [DockerEngineClient.ManagedLabel] = "true",
                [DockerEngineClient.StackLabel] = _client.Options.EffectiveStackId,
                ["com.sailnexus.upload-helper"] = "true",
            },
        }, ct);

        try
        {
            var info = new FileInfo(localFilePath);
            var tarPath = Path.GetFileName(destinationPathInVolume);

            // Stream a USTAR tar — one entry — via a bounded Pipe so we don't
            // buffer multi-GB files in RAM. Docker's ExtractArchiveToContainer
            // endpoint rejects gzipped archives with "pipe is broken" (issue
            // dotnet/Docker.DotNet#415), so this is plain tar.
            var pipe = new System.IO.Pipelines.Pipe(
                new System.IO.Pipelines.PipeOptions(
                    pauseWriterThreshold: 4 * 1024 * 1024,
                    resumeWriterThreshold: 1 * 1024 * 1024));

            Exception? writeErr = null;
            var writeTask = Task.Run(async () =>
            {
                try
                {
                    await using var writerStream = pipe.Writer.AsStream();
                    await using var tar = new System.Formats.Tar.TarWriter(
                        writerStream, System.Formats.Tar.TarEntryFormat.Ustar, leaveOpen: false);

                    await using var src = File.OpenRead(localFilePath);
                    var entry = new System.Formats.Tar.UstarTarEntry(
                        System.Formats.Tar.TarEntryType.RegularFile, tarPath)
                    {
                        Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite
                               | UnixFileMode.GroupRead | UnixFileMode.OtherRead,
                        ModificationTime = info.LastWriteTimeUtc,
                        DataStream = new ProgressStream(src, info.Length, progress, ct),
                    };
                    await tar.WriteEntryAsync(entry, ct);
                }
                catch (Exception exc)
                {
                    writeErr = exc;
                    // Complete the pipe with the exception so the reader-side
                    // HTTP call aborts instead of hanging on backpressure.
                    await pipe.Writer.CompleteAsync(exc);
                }
            }, ct);

            try
            {
                await using var readerStream = pipe.Reader.AsStream();
                await client.Containers.ExtractArchiveToContainerAsync(
                    createResp.ID,
                    new ContainerPathStatParameters { Path = "/target", AllowOverwriteDirWithFile = false },
                    readerStream,
                    ct);
            }
            catch
            {
                // Upstream HTTP failed — tell the writer to abandon so the
                // producer task doesn't park forever behind backpressure.
                await pipe.Writer.CompleteAsync(new OperationCanceledException("upload aborted"));
                throw;
            }

            await writeTask;
            if (writeErr is not null)
            {
                throw new InvalidOperationException(
                    $"Tar stream failed mid-upload: {writeErr.Message}", writeErr);
            }
        }
        finally
        {
            try
            {
                await client.Containers.RemoveContainerAsync(createResp.ID,
                    new ContainerRemoveParameters { Force = true }, CancellationToken.None);
            }
            catch (Exception exc)
            {
                _logger.LogDebug(exc, "Failed to remove upload helper container {Id}", createResp.ID);
            }
        }
    }

    /// <summary>Pass-through stream that emits progress as bytes flow.</summary>
    private sealed class ProgressStream : Stream
    {
        private readonly Stream _inner;
        private readonly long _total;
        private readonly IProgress<(long, long)>? _progress;
        private readonly CancellationToken _ct;
        private long _sent;
        private DateTime _lastReport = DateTime.MinValue;

        public ProgressStream(Stream inner, long total, IProgress<(long, long)>? progress, CancellationToken ct)
        { _inner = inner; _total = total; _progress = progress; _ct = ct; }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _total;
        public override long Position { get => _sent; set => throw new NotSupportedException(); }
        public override void Flush() => _inner.Flush();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = _inner.Read(buffer, offset, count);
            Report(read);
            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await _inner.ReadAsync(buffer, cancellationToken);
            Report(read);
            return read;
        }

        private void Report(int read)
        {
            if (read <= 0) return;
            _sent += read;
            if (_progress is null) return;
            var now = DateTime.UtcNow;
            if ((now - _lastReport).TotalMilliseconds < 500 && _sent < _total) return;
            _lastReport = now;
            _progress.Report((_sent, _total));
        }
    }
}
