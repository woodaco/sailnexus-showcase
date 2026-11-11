using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Shared HTTP-download + SHA-verify engine used by both
/// <see cref="ModelFileDownloader"/> (queue catalog/URL downloads) and
/// <see cref="ModelFileMaintenance"/> (verify stuck-Downloading rows on
/// boot). Centralized so the fast-path (file already on disk) and the
/// normal path (fresh download) share identical verify semantics.
/// </summary>
internal sealed class ModelFileDownloadEngine
{
    // Stall + retry knobs. A TCP stream can silently stop delivering bytes
    // (HF CDN issues, NAT timeouts, wedged proxies); with Timeout.InfiniteTimeSpan
    // on the HttpClient the read just hangs forever. StallTimeout fires a
    // cancel when no bytes have arrived for this long so the per-attempt CTS
    // aborts and the retry loop wakes up.
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan[] RetryBackoffs =
    {
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(10),
    };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpFactory;
    private readonly IManagedLlmBroadcaster _broadcaster;
    private readonly ManagedLlmOptions _options;
    private readonly ILogger _logger;

    public ModelFileDownloadEngine(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpFactory,
        IManagedLlmBroadcaster broadcaster,
        ManagedLlmOptions options,
        ILogger logger)
    {
        _scopeFactory = scopeFactory;
        _httpFactory = httpFactory;
        _broadcaster = broadcaster;
        _options = options;
        _logger = logger;
    }

    public async Task ExecuteDownloadAsync(int modelFileId)
    {
        var cts = new CancellationTokenSource();
        if (!ModelFileSharedState.ActiveDownloads.TryAdd(modelFileId, cts))
        {
            cts.Dispose();
            return;
        }

        try
        {
            // Mark Queued so the admin UI distinguishes "waiting in line"
            // from "actively pulling bytes". RunDownloadAsync will flip it
            // to Downloading as soon as it acquires the semaphore.
            await MarkQueuedAsync(modelFileId, cts.Token);
            await ModelFileSharedState.DownloadSemaphore.WaitAsync(cts.Token);
            try
            {
                await RunDownloadAsync(modelFileId, cts.Token);
            }
            finally
            {
                ModelFileSharedState.DownloadSemaphore.Release();
            }
        }
        catch (OperationCanceledException)
        {
            // Already marked Failed/Cancelled by RunDownloadAsync; nothing more to do.
        }
        finally
        {
            if (ModelFileSharedState.ActiveDownloads.TryRemove(modelFileId, out var stored)
                && !ReferenceEquals(stored, cts))
            {
                stored.Dispose();
            }
            cts.Dispose();
        }
    }

    private async Task MarkQueuedAsync(int modelFileId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var file = await db.LlmModelFiles.FindAsync(new object[] { modelFileId }, ct);
        if (file is null) return;
        if (file.Status == ModelDownloadStatus.Queued || file.Status == ModelDownloadStatus.Downloading)
            return;
        file.Status = ModelDownloadStatus.Queued;
        file.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await _broadcaster.ModelDownloadProgressAsync(file, ct: ct);
    }

    private async Task RunDownloadAsync(int modelFileId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var file = await db.LlmModelFiles.FindAsync(new object[] { modelFileId }, ct);
        if (file is null) return;

        // Ensure the file's OWN parent dir exists. The options root is a
        // default, but LocalPath can legitimately point elsewhere (stale row
        // from an earlier seed, admin-imported custom path, etc).
        var parentDir = Path.GetDirectoryName(file.LocalPath);
        if (!string.IsNullOrEmpty(parentDir)) Directory.CreateDirectory(parentDir);
        var tempPath = file.LocalPath + ".part";

        if (!await CheckDiskSpaceAsync(db, file, tempPath, ct)) return;

        Exception? lastError = null;
        for (var attempt = 0; attempt < RetryBackoffs.Length + 1; attempt++)
        {
            if (ct.IsCancellationRequested) break;

            try
            {
                await RunDownloadAttemptAsync(db, file, tempPath, attempt, ct);
                return; // success
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // External cancel (admin clicked Cancel, app shutting down).
                // Mark Failed and stop — do not retry.
                await MarkFailedAsync(db, file, tempPath, "Cancelled");
                return;
            }
            catch (InvalidOperationException exc) when (exc.Message.Contains("SHA256", StringComparison.OrdinalIgnoreCase))
            {
                // Checksum mismatch is deterministic — retrying the same URL
                // won't help. Fail terminally.
                _logger.LogError(exc, "SHA256 mismatch for {File} — not retrying", file.FileName);
                await MarkFailedAsync(db, file, tempPath, exc.Message);
                return;
            }
            catch (HttpRequestException exc) when (IsNonRetryableHttp(exc))
            {
                _logger.LogError(exc, "Non-retryable HTTP status for {File}", file.FileName);
                await MarkFailedAsync(db, file, tempPath, exc.Message);
                return;
            }
            catch (Exception exc)
            {
                lastError = exc;
                if (attempt >= RetryBackoffs.Length)
                {
                    _logger.LogError(exc,
                        "Download of {File} failed after {Attempts} attempts — giving up",
                        file.FileName, attempt + 1);
                    await MarkFailedAsync(db, file, tempPath, exc.Message);
                    return;
                }
                var wait = RetryBackoffs[attempt];
                _logger.LogWarning(exc,
                    "Download of {File} attempt {Attempt} failed ({Reason}); retrying in {Wait}",
                    file.FileName, attempt + 1, exc.Message, wait);
                try
                {
                    await Task.Delay(wait, ct);
                }
                catch (OperationCanceledException)
                {
                    await MarkFailedAsync(db, file, tempPath, "Cancelled");
                    return;
                }
            }
        }

        if (lastError is not null)
        {
            await MarkFailedAsync(db, file, tempPath, lastError.Message);
        }
    }

    private async Task<bool> CheckDiskSpaceAsync(
        SailboatNexusContext db, LlmModelFile file, string tempPath, CancellationToken ct)
    {
        // Refuse to start a multi-GB download when there's not enough headroom
        // on the target drive — filling the disk takes down unrelated services
        // (logs, DB) along with us. 1.2× buffer covers partial downloads that
        // may coexist and filesystem overhead on near-full volumes.
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(file.LocalPath));
            if (!string.IsNullOrEmpty(root))
            {
                var drive = new DriveInfo(root);
                if (drive.IsReady && file.SizeBytes > 0)
                {
                    var required = (long)(file.SizeBytes * 1.2);
                    if (drive.AvailableFreeSpace < required)
                    {
                        var msg = $"Insufficient disk space on {root}: need ~{required:N0} bytes, " +
                                  $"only {drive.AvailableFreeSpace:N0} available. Free up space or " +
                                  $"point ManagedLlm.ModelsPathOnBackend at a larger volume.";
                        _logger.LogError(msg);
                        await MarkFailedAsync(db, file, tempPath, msg);
                        return false;
                    }
                }
            }
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "Disk-space check failed for {Path} — proceeding anyway", file.LocalPath);
        }
        return true;
    }

    private async Task MarkFailedAsync(SailboatNexusContext db, LlmModelFile file, string tempPath, string message)
    {
        file.Status = ModelDownloadStatus.Failed;
        file.DownloadError = message;
        file.UpdatedAt = DateTime.UtcNow;
        try { await db.SaveChangesAsync(CancellationToken.None); }
        catch (Exception exc) { _logger.LogWarning(exc, "Could not persist failure for {File}", file.FileName); }
        if (File.Exists(tempPath))
        {
            try { File.Delete(tempPath); } catch (Exception) { /* cleanup best-effort */ }
        }
        await _broadcaster.ModelDownloadFailedAsync(file, message, CancellationToken.None);
    }

    private static bool IsNonRetryableHttp(HttpRequestException exc)
    {
        // 4xx client errors (bad URL, auth failure, gated model, not-found)
        // won't resolve themselves by retrying the same request.
        if (exc.StatusCode is null) return false;
        var code = (int)exc.StatusCode.Value;
        return code >= 400 && code < 500 && code != 408 && code != 429;
    }

    private async Task RunDownloadAttemptAsync(
        SailboatNexusContext db,
        LlmModelFile file,
        string tempPath,
        int attemptIndex,
        CancellationToken outerCt)
    {
        // Fast-path: file already on disk at expected size. Happens when:
        //   1. A prior attempt finished the HTTP download, moved .part →
        //      LocalPath, then crashed / was hot-reloaded / got killed
        //      before the SHA verify + DB flip could complete. The row
        //      stays Downloading forever while the bytes are done.
        //   2. Admin copied a GGUF into place out-of-band and kicked a
        //      download of a catalog entry whose LocalPath matches.
        // In both cases we short-circuit to verify + mark-complete — no
        // HTTP, no .part dance. This is the primary mitigation for the
        // "file is being used by another process" loop that dotnet-watch
        // hot-reloads used to produce mid-verify.
        if (file.SizeBytes > 0 && File.Exists(file.LocalPath))
        {
            var onDisk = new FileInfo(file.LocalPath).Length;
            if (onDisk == file.SizeBytes)
            {
                _logger.LogInformation(
                    "File {FileName} already on disk at expected size {Size:N0} — skipping to verify",
                    file.FileName, onDisk);
                await VerifyAndCompleteAsync(db, file, onDisk, DateTime.UtcNow, outerCt);
                return;
            }
        }

        // Resume from partial .part if it exists. Important for multi-GB
        // downloads — a crash, reboot, or retry at 80% shouldn't force a full
        // restart from byte 0.
        long resumeFrom = 0;
        if (File.Exists(tempPath))
        {
            resumeFrom = new FileInfo(tempPath).Length;
            _logger.LogInformation(
                "Resuming download of {FileName} from byte {Resume:N0} (attempt {Attempt})",
                file.FileName, resumeFrom, attemptIndex + 1);
        }

        file.Status = ModelDownloadStatus.Downloading;
        file.DownloadError = null;
        file.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(outerCt);
        await _broadcaster.ModelDownloadProgressAsync(file, ct: outerCt);

        var client = _httpFactory.CreateClient("ModelDownloader");
        client.Timeout = Timeout.InfiniteTimeSpan; // we enforce our own watchdog

        // Per-attempt CTS that links the caller's cancel and our stall watchdog.
        // The watchdog cancels this when no bytes have flowed for StallTimeout,
        // which causes ReadAsync to throw OperationCanceledException — the
        // retry loop catches that as a retryable failure.
        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(outerCt);
        var lastProgressAt = DateTime.UtcNow;
        object progressLock = new();

        using var watchdog = new Timer(_ =>
        {
            DateTime last;
            lock (progressLock) { last = lastProgressAt; }
            if (DateTime.UtcNow - last > StallTimeout && !attemptCts.IsCancellationRequested)
            {
                _logger.LogWarning(
                    "Download {File} stalled: no bytes in {Elapsed:N0}s — cancelling attempt",
                    file.FileName, (DateTime.UtcNow - last).TotalSeconds);
                try { attemptCts.Cancel(); } catch (Exception) { /* CTS disposed */ }
            }
        }, null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));

        // Manual redirect follow with SSRF re-check on every hop. Auto-
        // redirect is disabled on the ModelDownloader client — without
        // this loop we'd silently follow a 302 to a private IP and defeat
        // the controller's SSRF guard. Max 5 hops mirrors common HTTP
        // defaults.
        HttpResponseMessage? response = null;
        var currentUrl = file.SourceUrl;
        for (var hop = 0; hop <= 5; hop++)
        {
            if (hop > 0)
            {
                if (!Uri.TryCreate(currentUrl, UriKind.Absolute, out var hopUri)
                    || hopUri.Scheme != Uri.UriSchemeHttps)
                {
                    response?.Dispose();
                    throw new InvalidOperationException(
                        $"Redirect #{hop} landed on a non-https URL ({currentUrl}); refusing.");
                }
                if (await Services.Security.PrivateIpGuard.IsDisallowedHostAsync(hopUri.Host, attemptCts.Token))
                {
                    response?.Dispose();
                    throw new InvalidOperationException(
                        $"Redirect #{hop} landed on disallowed host '{hopUri.Host}'; refusing (SSRF guard).");
                }
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, currentUrl);
            if (resumeFrom > 0)
            {
                request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(resumeFrom, null);
            }

            response?.Dispose();
            response = await client.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, attemptCts.Token);

            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } loc)
            {
                currentUrl = loc.IsAbsoluteUri
                    ? loc.ToString()
                    : new Uri(new Uri(currentUrl), loc).ToString();
                continue;
            }
            break;
        }

        if (response is null)
        {
            throw new InvalidOperationException("Download failed to produce a response.");
        }
        // Take ownership of response lifetime from here on.
        using var finalResponse = response;

        if ((int)finalResponse.StatusCode is >= 300 and < 400)
        {
            throw new InvalidOperationException("Too many redirects (>5) — refusing.");
        }

        var serverHonoredRange = finalResponse.StatusCode == System.Net.HttpStatusCode.PartialContent;
        if (resumeFrom > 0 && !serverHonoredRange)
        {
            _logger.LogWarning(
                "Range request rejected for {FileName} (status={Status}); restarting from byte 0",
                file.FileName, (int)finalResponse.StatusCode);
            resumeFrom = 0;
        }

        finalResponse.EnsureSuccessStatusCode();

        var contentLength = finalResponse.Content.Headers.ContentLength ?? 0;
        var total = serverHonoredRange
            ? resumeFrom + contentLength
            : (contentLength > 0 ? contentLength : file.SizeBytes);

        // Hard cap on total download size. 100 GB fits every published GGUF
        // we currently ship (largest in the catalog is Qwen3.5-9B Q4 at
        // ~5.6 GB). An admin importing a 100 GB+ GGUF should lift the cap
        // explicitly rather than inherit an unbounded default.
        const long MaxDownloadBytes = 100L * 1024 * 1024 * 1024;
        if (total > MaxDownloadBytes)
        {
            throw new InvalidOperationException(
                $"Declared Content-Length ({total:N0} bytes) exceeds {MaxDownloadBytes:N0} cap.");
        }

        if (total > 0 && total != file.SizeBytes)
        {
            file.SizeBytes = total;
        }

        await using var httpStream = await finalResponse.Content.ReadAsStreamAsync(attemptCts.Token);
        await using var fileStream = serverHonoredRange
            ? new FileStream(tempPath, FileMode.Append, FileAccess.Write, FileShare.None)
            : File.Create(tempPath);

        var buffer = new byte[81_920];
        long downloaded = serverHonoredRange ? resumeFrom : 0;

        var start = DateTime.UtcNow;
        var lastReport = DateTime.MinValue;
        long lastReportBytes = 0;

        while (true)
        {
            var read = await httpStream.ReadAsync(buffer.AsMemory(0, buffer.Length), attemptCts.Token);
            if (read == 0) break;

            // Runtime size enforcement — a lying server could send
            // Content-Length=1 then stream 100 TB. Abort if actual bytes
            // exceed the configured cap regardless of the declared header.
            if (downloaded + read > MaxDownloadBytes)
            {
                throw new InvalidOperationException(
                    $"Download exceeded {MaxDownloadBytes:N0}-byte cap at runtime — aborting.");
            }

            await fileStream.WriteAsync(buffer.AsMemory(0, read), attemptCts.Token);
            downloaded += read;
            lock (progressLock) { lastProgressAt = DateTime.UtcNow; }

            var percent = total > 0 ? (double)downloaded / total * 100 : 0;
            var now = DateTime.UtcNow;
            if ((now - lastReport).TotalMilliseconds >= 750)
            {
                var bps = (long)((downloaded - lastReportBytes) / Math.Max(0.1, (now - lastReport).TotalSeconds));
                int? eta = bps > 0 && total > 0 ? (int)((total - downloaded) / bps) : null;

                file.ProgressPercent = Math.Round(percent, 2);
                file.BytesDownloaded = downloaded;
                file.UpdatedAt = now;
                await db.SaveChangesAsync(attemptCts.Token);
                await _broadcaster.ModelDownloadProgressAsync(file, bps, eta, attemptCts.Token);

                lastReport = now;
                lastReportBytes = downloaded;
            }
        }

        await fileStream.FlushAsync(attemptCts.Token);

        if (File.Exists(file.LocalPath)) File.Delete(file.LocalPath);
        File.Move(tempPath, file.LocalPath);

        await VerifyAndCompleteAsync(db, file, downloaded, start, outerCt);
    }

    /// <summary>
    /// Hash the FINAL on-disk file against the row's expected SHA, then flip
    /// the DB row to Complete and broadcast. Shared between the download
    /// attempt path and <see cref="ModelFileMaintenance.ReconcileDownloadingStateAsync"/>.
    /// FileShare.ReadWrite|Delete is critical: under dotnet-watch a stale
    /// process may still hold a handle to the file briefly after reload,
    /// and the OS file-lock semantics would otherwise refuse our OpenRead
    /// with "being used by another process".
    /// </summary>
    public async Task VerifyAndCompleteAsync(
        SailboatNexusContext db,
        LlmModelFile file,
        long bytesOnDisk,
        DateTime start,
        CancellationToken outerCt)
    {
        var expectedSha = file.Sha256?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(expectedSha))
        {
            // File.Sha256 is required at this layer. Catalog + custom-URL
            // paths enforce non-null at submission; this is defense-in-depth.
            File.Delete(file.LocalPath);
            throw new InvalidOperationException(
                $"Download for '{file.FileName}' completed but the row has no SHA256 to verify against. " +
                "File deleted. Refusing to mark an unverified GGUF as Complete.");
        }

        string computedSha;
        await using (var verifyStream = new FileStream(
            file.LocalPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 1 << 20,
            useAsync: true))
        {
            var hashBytes = await SHA256.HashDataAsync(verifyStream, outerCt);
            computedSha = Convert.ToHexString(hashBytes).ToLowerInvariant();
        }
        if (!computedSha.Equals(expectedSha, StringComparison.Ordinal))
        {
            File.Delete(file.LocalPath);
            throw new InvalidOperationException(
                $"SHA256 mismatch for '{file.FileName}': expected {expectedSha}, got {computedSha}. File deleted.");
        }

        file.Status = ModelDownloadStatus.Complete;
        file.ProgressPercent = 100;
        file.BytesDownloaded = bytesOnDisk;
        file.SizeBytes = bytesOnDisk;
        file.DownloadError = null;
        file.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(outerCt);

        _logger.LogInformation(
            "Completed download {File} ({Bytes:N0} bytes in {Seconds:N1}s, SHA256 verified)",
            file.FileName, bytesOnDisk, (DateTime.UtcNow - start).TotalSeconds);
        await _broadcaster.ModelDownloadCompletedAsync(file, outerCt);
    }
}
