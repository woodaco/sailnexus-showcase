using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class ModelFileLifecycle : IModelFileLifecycle
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IModelFileDownloader _downloader;
    private readonly IManagedLlmBroadcaster _broadcaster;
    private readonly ManagedLlmOptions _options;
    private readonly ILogger<ModelFileLifecycle> _logger;

    public ModelFileLifecycle(
        IServiceScopeFactory scopeFactory,
        IModelFileDownloader downloader,
        IManagedLlmBroadcaster broadcaster,
        IOptions<ManagedLlmOptions> options,
        ILogger<ModelFileLifecycle> logger)
    {
        _scopeFactory = scopeFactory;
        _downloader = downloader;
        _broadcaster = broadcaster;
        _options = options.Value;
        _logger = logger;
    }

    public async Task PushModelToEngineAsync(int modelFileId, int engineId, CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var factory = scope.ServiceProvider.GetRequiredService<IDockerRuntimeFactory>();

        var file = await db.LlmModelFiles.FindAsync(new object[] { modelFileId }, ct)
            ?? throw new InvalidOperationException($"Model file {modelFileId} not found");
        if (file.Status != ModelDownloadStatus.Complete || !File.Exists(file.LocalPath))
            throw new InvalidOperationException($"Model file {modelFileId} is not fully downloaded on the local engine");

        var engine = await db.DockerEngines.FindAsync(new object[] { engineId }, ct)
            ?? throw new InvalidOperationException($"Engine {engineId} not found");

        // Default-engine push is a no-op — the file is already on the volume
        // the default engine sees. Mark it Present for UI consistency.
        if (engine.IsDefault)
        {
            await ModelFilePresenceHelpers.UpsertPresenceAsync(db, modelFileId, engineId,
                ModelFilePresenceStatus.Present, file.SizeBytes, error: null, ct);
            return;
        }

        await ModelFilePresenceHelpers.UpsertPresenceAsync(db, modelFileId, engineId,
            ModelFilePresenceStatus.Syncing, 0, error: null, ct);

        try
        {
            var logsAndJobs = await factory.GetLogsAndJobsAsync(engineId, ct);
            var fileName = Path.GetFileName(file.LocalPath);

            var lastBroadcastPct = -1.0;
            var progress = new Progress<(long Sent, long Total)>(t =>
            {
                if (t.Total <= 0) return;
                var pct = Math.Round(100.0 * t.Sent / t.Total, 2);
                if (pct - lastBroadcastPct < 1.0 && t.Sent < t.Total) return;
                lastBroadcastPct = pct;
                // Reuse the existing ModelDownloadProgress broadcaster — the
                // UI already listens for it and the progress bar shape fits.
                file.ProgressPercent = pct;
                file.BytesDownloaded = t.Sent;
                _ = _broadcaster.ModelDownloadProgressAsync(file, ct: CancellationToken.None);
            });

            await logsAndJobs.UploadFileToVolumeAsync(
                _options.ModelsVolumeName,
                fileName,
                file.LocalPath,
                progress,
                ct);

            await ModelFilePresenceHelpers.UpsertPresenceAsync(db, modelFileId, engineId,
                ModelFilePresenceStatus.Present, file.SizeBytes, error: null, ct);
            _logger.LogInformation(
                "Synced model file {File} ({Bytes:N0} bytes) to engine {Engine}",
                file.FileName, file.SizeBytes, engine.Name);
        }
        catch (Exception exc)
        {
            _logger.LogError(exc, "Model file sync failed: file={File} engine={Engine}",
                file.FileName, engine.Name);
            await ModelFilePresenceHelpers.UpsertPresenceAsync(db, modelFileId, engineId,
                ModelFilePresenceStatus.Absent, 0, error: exc.Message, ct);
            throw;
        }
    }

    public Task<LlmModelFile> QuantizeAsync(
        int sourceModelFileId,
        string quantizationType,
        string? outputFileName = null,
        bool allowRequantize = false,
        CancellationToken ct = default)
        => QuantizeInternalAsync(sourceModelFileId, quantizationType, outputFileName, allowRequantize, ct);

    public async Task DeleteAsync(int modelFileId, CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var file = await db.LlmModelFiles.FindAsync(new object[] { modelFileId }, ct)
            ?? throw new InvalidOperationException($"Model file {modelFileId} not found");

        var inUse = await db.ManagedLlmInstances.AnyAsync(i => i.LlmModelFileId == modelFileId, ct);
        if (inUse)
        {
            throw new InvalidOperationException(
                "Cannot delete: at least one managed instance uses this model file. Delete the instance first.");
        }

        await _downloader.CancelDownloadAsync(modelFileId);

        if (!string.IsNullOrEmpty(file.LocalPath) && File.Exists(file.LocalPath))
        {
            try { File.Delete(file.LocalPath); }
            catch (Exception exc) { _logger.LogWarning(exc, "Could not delete {Path}", file.LocalPath); }
        }

        var partial = file.LocalPath + ".part";
        if (File.Exists(partial))
        {
            try { File.Delete(partial); } catch (Exception) { /* cleanup best-effort */ }
        }

        db.LlmModelFiles.Remove(file);
        await db.SaveChangesAsync(ct);

        await _broadcaster.ModelFileDeletedAsync(modelFileId, ct);
    }

    private async Task<LlmModelFile> QuantizeInternalAsync(
        int sourceModelFileId,
        string quantizationType,
        string? outputFileName,
        bool allowRequantize,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(quantizationType))
            throw new InvalidOperationException("quantizationType is required (e.g., 'q4_k_m')");
        var normalizedType = quantizationType.Trim().ToLowerInvariant().Replace('-', '_');

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var source = await db.LlmModelFiles.FindAsync(new object[] { sourceModelFileId }, ct)
            ?? throw new InvalidOperationException($"Source model file {sourceModelFileId} not found");
        if (source.Status != ModelDownloadStatus.Complete)
            throw new InvalidOperationException("Source model is not fully downloaded");
        if (!File.Exists(source.LocalPath))
            throw new InvalidOperationException($"Source file missing on disk: {source.LocalPath}");

        var baseName = Path.GetFileNameWithoutExtension(source.FileName);
        var ext = Path.GetExtension(source.FileName);
        var outName = string.IsNullOrWhiteSpace(outputFileName)
            ? $"{baseName}-{normalizedType.ToUpperInvariant()}{ext}"
            : outputFileName.Trim();
        if (!outName.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) outName += ext;

        // W1-13: filename validation + path-traversal guard (mirrors the
        // rules enforced on DownloadFromUrl). Admin-only, but consistency
        // matters and Path.Combine is not safe with attacker-influenced input.
        if (outName.IndexOfAny(new[] { '/', '\\' }) >= 0
            || outName.Contains("..")
            || outName.StartsWith('.')
            || outName.StartsWith('-')
            || outName.Any(char.IsControl))
        {
            throw new InvalidOperationException(
                $"Invalid output filename '{outName}': must not contain path separators, '..', leading '.'/'-', or control characters.");
        }

        var collision = await db.LlmModelFiles.FirstOrDefaultAsync(f => f.FileName == outName, ct);
        if (collision is not null)
        {
            if (collision.Status == ModelDownloadStatus.Complete)
                throw new InvalidOperationException(
                    $"A file named '{outName}' already exists. Choose a different output name.");
            if (collision.Status == ModelDownloadStatus.Downloading
                && ModelFileSharedState.ActiveDownloads.ContainsKey(collision.Id))
                return collision;
        }

        var outputPath = Path.Combine(_options.ModelsPathOnBackend, outName);

        // W1-13: ensure the resolved path stays under the models root.
        var modelsRoot = Path.GetFullPath(_options.ModelsPathOnBackend);
        var resolvedOutputPath = Path.GetFullPath(outputPath);
        if (!resolvedOutputPath.StartsWith(modelsRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !string.Equals(resolvedOutputPath, modelsRoot, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Resolved output path '{resolvedOutputPath}' escapes models root '{modelsRoot}'.");
        }
        var output = collision ?? new LlmModelFile
        {
            DisplayName = $"{source.DisplayName} ({normalizedType.ToUpperInvariant()})",
            FileName = outName,
            LocalPath = outputPath,
            Architecture = source.Architecture,
            Quantization = normalizedType.ToUpperInvariant(),
            RecommendedContextSize = source.RecommendedContextSize,
            SupportedCapabilities = source.SupportedCapabilities,
            License = source.License,
        };
        output.Source = ModelSource.Quantized;
        output.SourceRef = $"from:{sourceModelFileId}:{normalizedType}";
        output.SourceUrl = $"quantized:{sourceModelFileId}";
        output.Sha256 = null; // recomputed post-quant on next full-verify download
        output.Status = ModelDownloadStatus.Queued;
        output.ProgressPercent = 0;
        output.BytesDownloaded = 0;
        output.DownloadError = null;
        output.UpdatedAt = DateTime.UtcNow;
        if (collision is null) db.LlmModelFiles.Add(output);
        await db.SaveChangesAsync(ct);

        var id = output.Id;
        _ = Task.Run(() => RunQuantizationAsync(id, source.LocalPath, outputPath, normalizedType, allowRequantize),
                     CancellationToken.None);
        return output;
    }

    private async Task RunQuantizationAsync(
        int outputFileId, string sourceLocalPath, string outputLocalPath, string quantType, bool allowRequantize)
    {
        await ModelFileSharedState.QuantizeSemaphore.WaitAsync();
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var logsAndJobs = scope.ServiceProvider.GetRequiredService<IDockerLogsAndJobs>();
        var file = await db.LlmModelFiles.FindAsync(outputFileId);
        if (file is null)
        {
            ModelFileSharedState.QuantizeSemaphore.Release();
            return;
        }

        try
        {
            file.Status = ModelDownloadStatus.Downloading;
            file.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            await _broadcaster.ModelDownloadProgressAsync(file, ct: CancellationToken.None);

            // Container-side paths map the /models volume.
            var srcInContainer = "/models/" + Path.GetFileName(sourceLocalPath);
            var dstInContainer = "/models/" + Path.GetFileName(outputLocalPath);

            // The llama.cpp :full image's default ENTRYPOINT is /app/tools.sh,
            // a dispatcher that only recognizes --quantize / --convert / --run
            // etc. and silently falls through to a help message for anything
            // else (exit 0, no output file). We override the entrypoint to
            // invoke the quantize binary directly and pass plain positional
            // arguments. Confirmed against ggml-org/llama.cpp master (:full
            // tag exists, /app/llama-quantize is on PATH).
            // --allow-requantize is positional-flag order-sensitive in
            // llama-quantize: flags come first, then <src> <dst> <type>.
            var argsList = new List<string>();
            if (allowRequantize) argsList.Add("--allow-requantize");
            argsList.Add(srcInContainer);
            argsList.Add(dstInContainer);
            argsList.Add(quantType);

            var spec = new QuantizationJobSpec
            {
                Image = string.IsNullOrWhiteSpace(_options.CpuQuantizerImage)
                    ? "ghcr.io/ggml-org/llama.cpp:full"
                    : _options.CpuQuantizerImage,
                Entrypoint = new[] { "/app/llama-quantize" },
                Args = argsList.ToArray(),
                ModelsVolumeName = _options.ModelsVolumeName,
                ModelsHostPath = _options.ModelsPathOnBackend,
                Name = $"sailnexus-quant-{outputFileId}-{DateTime.UtcNow:yyyyMMddHHmmss}",
            };

            var (exitCode, tail) = await logsAndJobs.RunQuantizationJobAsync(spec, line =>
            {
                // llama-quantize emits per-tensor progress lines shaped
                //   "[  42/ 291] blk.0.attn_k.weight  - [ 2048, 1024], type = q4_K, ..."
                // (via LLAMA_LOG_INFO to stderr — StreamLogsAsync multiplexes
                // both streams). NO literal '%' character. Our earlier regex
                // matching "%" never fired. Compute percent from cur/total.
                var m = System.Text.RegularExpressions.Regex.Match(line, @"\[\s*(\d+)\s*/\s*(\d+)\s*\]");
                if (!m.Success) return;
                if (int.TryParse(m.Groups[1].Value, out var cur)
                    && int.TryParse(m.Groups[2].Value, out var total)
                    && total > 0)
                {
                    var pct = 100.0 * cur / total;
                    file.ProgressPercent = Math.Round(pct, 1);
                    file.UpdatedAt = DateTime.UtcNow;
                    _ = db.SaveChangesAsync();
                    _ = _broadcaster.ModelDownloadProgressAsync(file, ct: CancellationToken.None);
                }
            });

            if (exitCode != 0 || !File.Exists(outputLocalPath))
            {
                throw new InvalidOperationException(
                    $"llama-quantize exited with code {exitCode}. Last log lines:\n{tail}");
            }

            var info = new FileInfo(outputLocalPath);
            file.SizeBytes = info.Length;
            file.BytesDownloaded = info.Length;
            file.ProgressPercent = 100;
            file.Status = ModelDownloadStatus.Complete;
            file.DownloadError = null;
            file.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            await _broadcaster.ModelDownloadCompletedAsync(file, CancellationToken.None);
            _logger.LogInformation(
                "Quantization complete: {File} ({Bytes:N0} bytes)", file.FileName, info.Length);
        }
        catch (Exception exc)
        {
            _logger.LogError(exc, "Quantization of {File} failed", file.FileName);
            file.Status = ModelDownloadStatus.Failed;
            file.DownloadError = exc.Message;
            file.UpdatedAt = DateTime.UtcNow;
            try { await db.SaveChangesAsync(); } catch (Exception) { /* cleanup best-effort */ }
            try { if (File.Exists(outputLocalPath)) File.Delete(outputLocalPath); } catch (Exception) { /* cleanup best-effort */ }
            await _broadcaster.ModelDownloadFailedAsync(file, exc.Message, CancellationToken.None);
        }
        finally
        {
            ModelFileSharedState.QuantizeSemaphore.Release();
        }
    }
}
