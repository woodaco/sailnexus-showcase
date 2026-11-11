using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class ModelFileMaintenance : IModelFileMaintenance
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ManagedLlmOptions _options;
    private readonly ModelFileDownloadEngine _engine;
    private readonly ILogger<ModelFileMaintenance> _logger;

    public ModelFileMaintenance(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpFactory,
        IManagedLlmBroadcaster broadcaster,
        IOptions<ManagedLlmOptions> options,
        ILogger<ModelFileMaintenance> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
        // Maintenance only invokes VerifyAndCompleteAsync — no HTTP work —
        // but the engine ctor needs httpFactory regardless. Fine: it's just
        // a stashed reference, no client allocated until ExecuteDownloadAsync.
        _engine = new ModelFileDownloadEngine(scopeFactory, httpFactory, broadcaster, _options, logger);
    }

    public async Task<int> RefreshFromDiskAsync(CancellationToken ct = default)
    {
        if (!Directory.Exists(_options.ModelsPathOnBackend))
        {
            _logger.LogWarning("Models directory {Path} does not exist", _options.ModelsPathOnBackend);
            return 0;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var onDisk = Directory.EnumerateFiles(_options.ModelsPathOnBackend, "*.gguf")
            .Select(p => new FileInfo(p))
            .ToList();

        var known = await db.LlmModelFiles.Select(f => f.FileName).ToListAsync(ct);
        var knownSet = new HashSet<string>(known, StringComparer.OrdinalIgnoreCase);

        var added = 0;
        foreach (var info in onDisk)
        {
            if (knownSet.Contains(info.Name)) continue;
            db.LlmModelFiles.Add(new LlmModelFile
            {
                DisplayName = info.Name,
                FileName = info.Name,
                LocalPath = info.FullName,
                SourceUrl = "local:disk",
                SizeBytes = info.Length,
                Architecture = "unknown",
                Quantization = "unknown",
                License = "unknown",
                SupportedCapabilities = LlmModelType.TextGeneration,
                Status = ModelDownloadStatus.Complete,
                ProgressPercent = 100,
                BytesDownloaded = info.Length
            });
            added++;
        }

        if (added > 0) await db.SaveChangesAsync(ct);
        return added;
    }

    public async Task ReconcileDownloadingStateAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var stuck = await db.LlmModelFiles
            .Where(f => f.Status == ModelDownloadStatus.Downloading
                     || f.Status == ModelDownloadStatus.Queued)
            .ToListAsync(ct);
        if (stuck.Count == 0) return;

        foreach (var file in stuck)
        {
            if (ct.IsCancellationRequested) return;
            // Only auto-complete if the bytes are fully there. A partial file
            // stays Downloading so ExecuteDownloadAsync will resume it.
            if (file.SizeBytes <= 0 || !File.Exists(file.LocalPath)) continue;
            var onDisk = new FileInfo(file.LocalPath).Length;
            if (onDisk != file.SizeBytes) continue;

            try
            {
                _logger.LogInformation(
                    "Startup reconcile: {File} appears complete on disk — verifying SHA256",
                    file.FileName);
                await _engine.VerifyAndCompleteAsync(db, file, onDisk, DateTime.UtcNow, ct);
            }
            catch (Exception exc)
            {
                _logger.LogWarning(exc,
                    "Startup reconcile failed for {File}; leaving row in {Status} for retry",
                    file.FileName, file.Status);
            }
        }
    }
}
