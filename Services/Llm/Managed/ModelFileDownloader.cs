using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class ModelFileDownloader : IModelFileDownloader
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IModelCatalog _catalog;
    private readonly ManagedLlmOptions _options;
    private readonly ModelFileDownloadEngine _engine;
    private readonly ILogger<ModelFileDownloader> _logger;

    public ModelFileDownloader(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpFactory,
        IModelCatalog catalog,
        IManagedLlmBroadcaster broadcaster,
        IOptions<ManagedLlmOptions> options,
        ILogger<ModelFileDownloader> logger)
    {
        _scopeFactory = scopeFactory;
        _catalog = catalog;
        _options = options.Value;
        _logger = logger;
        _engine = new ModelFileDownloadEngine(scopeFactory, httpFactory, broadcaster, _options, logger);
    }

    public async Task<LlmModelFile> DownloadFromCatalogAsync(string slug, CancellationToken ct = default)
    {
        var entry = _catalog.FindBySlug(slug)
            ?? throw new InvalidOperationException($"Catalog entry '{slug}' not found");

        // Every catalog entry MUST carry a sha256 — we verify after
        // download. Missing one means the curated catalog JSON has a code
        // bug; fail loud rather than ship an unverified GGUF.
        if (string.IsNullOrWhiteSpace(entry.Sha256))
        {
            throw new InvalidOperationException(
                $"Catalog entry '{slug}' is missing sha256 — every curated model must have a digest. " +
                "Fix the entry in Data/ModelCatalog/llm-models.json.");
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var existing = await db.LlmModelFiles.FirstOrDefaultAsync(f => f.CatalogSlug == slug, ct);
        if (existing is { Status: ModelDownloadStatus.Complete } && File.Exists(existing.LocalPath))
        {
            return existing;
        }
        if (existing is { Status: ModelDownloadStatus.Downloading }
            && ModelFileSharedState.ActiveDownloads.ContainsKey(existing.Id))
        {
            // A download is already running for this file; return the in-flight row.
            return existing;
        }

        var file = existing ?? new LlmModelFile
        {
            CatalogSlug = entry.Slug,
            DisplayName = entry.DisplayName,
            FileName = entry.FileName,
            LocalPath = Path.Combine(_options.ModelsPathOnBackend, entry.FileName),
            SourceUrl = entry.SourceUrl,
            Sha256 = entry.Sha256,
            SizeBytes = entry.SizeBytes,
            Architecture = entry.Architecture,
            Quantization = entry.Quantization,
            RecommendedContextSize = entry.RecommendedContextSize,
            SupportedCapabilities = entry.Capabilities,
            License = entry.License
        };

        if (existing is null)
        {
            file.Status = ModelDownloadStatus.NotStarted;
            file.ProgressPercent = 0;
            file.BytesDownloaded = 0;
            file.DownloadError = null;
            db.LlmModelFiles.Add(file);
        }
        else
        {
            file.Status = ModelDownloadStatus.NotStarted;
            file.ProgressPercent = 0;
            file.BytesDownloaded = 0;
            file.DownloadError = null;
            file.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);

        _ = Task.Run(() => _engine.ExecuteDownloadAsync(file.Id), CancellationToken.None);
        return file;
    }

    public async Task<LlmModelFile> DownloadFromUrlAsync(CustomModelImportRequest request, CancellationToken ct = default)
    {
        // SHA256 is REQUIRED for custom downloads. Any admin capable of
        // pasting a URL can compute the digest once; the cost of forcing
        // them is negligible vs. the risk of silently loading a tampered
        // or man-in-the-middled GGUF.
        if (string.IsNullOrWhiteSpace(request.Sha256))
        {
            throw new InvalidOperationException(
                "sha256 is required for custom URL downloads. Paste the expected digest " +
                "from the upstream source (or compute with `sha256sum` locally).");
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var existing = await db.LlmModelFiles.FirstOrDefaultAsync(f => f.FileName == request.FileName, ct);
        if (existing is not null)
        {
            if (existing.Status == ModelDownloadStatus.Complete && File.Exists(existing.LocalPath))
                throw new InvalidOperationException($"A model file named '{request.FileName}' already exists.");
            if (existing.Status == ModelDownloadStatus.Downloading
                && ModelFileSharedState.ActiveDownloads.ContainsKey(existing.Id))
                return existing;
        }

        var file = new LlmModelFile
        {
            DisplayName = request.DisplayName,
            FileName = request.FileName,
            LocalPath = Path.Combine(_options.ModelsPathOnBackend, request.FileName),
            SourceUrl = request.SourceUrl,
            Sha256 = request.Sha256,
            Architecture = request.Architecture,
            Quantization = request.Quantization,
            RecommendedContextSize = request.RecommendedContextSize,
            SupportedCapabilities = request.SupportedCapabilities,
            License = request.License,
            Status = ModelDownloadStatus.NotStarted,
            CatalogSlug = null
        };
        db.LlmModelFiles.Add(file);
        await db.SaveChangesAsync(ct);

        _ = Task.Run(() => _engine.ExecuteDownloadAsync(file.Id), CancellationToken.None);
        return file;
    }

    public Task CancelDownloadAsync(int modelFileId)
    {
        if (ModelFileSharedState.ActiveDownloads.TryRemove(modelFileId, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
        }
        return Task.CompletedTask;
    }
}
