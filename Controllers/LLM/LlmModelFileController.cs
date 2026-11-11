using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Models.Configuration;
using SailNexus.Services.Llm.Managed;

namespace SailNexus.Controllers.Llm;

[ApiController]
[Route("api/llm/model-files")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmModelFileController : ApiControllerBase
{
    private readonly SailboatNexusContext _db;
    private readonly IModelFileDownloader _downloader;
    private readonly IModelFileLifecycle _lifecycle;
    private readonly IModelFileMaintenance _maintenance;
    private readonly ILogger<LlmModelFileController> _logger;

    public LlmModelFileController(
        SailboatNexusContext db,
        IModelFileDownloader downloader,
        IModelFileLifecycle lifecycle,
        IModelFileMaintenance maintenance,
        ILogger<LlmModelFileController> logger)
    {
        _db = db;
        _downloader = downloader;
        _lifecycle = lifecycle;
        _maintenance = maintenance;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<LlmModelFileDto>>), 200)]
    public async Task<ActionResult<ApiResponse<PagedResult<LlmModelFileDto>>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var files = await _db.LlmModelFiles
            .AsNoTracking()
            .OrderBy(f => f.DisplayName)
            .ToListAsync();
        return Ok(ApiResponse<PagedResult<LlmModelFileDto>>.Ok(files.Select(ToDto).ToPagedResult(page, pageSize)));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(LlmModelFileDto), 200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<LlmModelFileDto>> Get(int id)
    {
        var file = await _db.LlmModelFiles.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
        return file is null ? NotFound() : Ok(ToDto(file));
    }

    [HttpPost("from-catalog")]
    [ProducesResponseType(typeof(LlmModelFileDto), 202)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<LlmModelFileDto>> DownloadFromCatalog([FromBody] DownloadFromCatalogRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Slug))
            return BadRequest(new { error = "slug is required" });
        try
        {
            var file = await _downloader.DownloadFromCatalogAsync(request.Slug, HttpContext.RequestAborted);
            return Accepted(ToDto(file));
        }
        catch (InvalidOperationException exc)
        {
            return BadRequest(new { error = exc.Message });
        }
    }

    [HttpPost("from-url")]
    [ProducesResponseType(typeof(LlmModelFileDto), 202)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<LlmModelFileDto>> DownloadFromUrl([FromBody] DownloadFromUrlRequest request)
    {
        // https-only: never reach out over plaintext HTTP for model files.
        // MITM at a cafe wifi would silently swap a GGUF for something
        // else and (without S3's mandatory sha256 verify) we'd load it.
        // We enforce BOTH layers — belt and suspenders.
        if (!Uri.TryCreate(request.SourceUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return BadRequest(new { error = "sourceUrl must use https:// (http is refused)" });
        }

        // SSRF: block URLs that resolve to private / link-local / loopback.
        // Covers cloud metadata endpoints (169.254.169.254), LAN internal
        // services, and an attempt to smuggle a file off the host itself.
        if (await Services.Security.PrivateIpGuard.IsDisallowedHostAsync(uri.Host, HttpContext.RequestAborted))
        {
            return BadRequest(new { error = $"sourceUrl host '{uri.Host}' resolves to a private, loopback, or link-local address — refused (SSRF guard)" });
        }

        // Sha256 is required (caught again in the manager, but fail fast
        // before taking any additional load).
        if (string.IsNullOrWhiteSpace(request.Sha256))
        {
            return BadRequest(new { error = "sha256 is required" });
        }

        // Filename sanitization: no path separators, no leading dot (hidden),
        // no leading dash (could be parsed as a CLI flag somewhere), no
        // control chars. After normalization the resolved LocalPath must
        // remain under the configured models directory.
        if (string.IsNullOrWhiteSpace(request.FileName) ||
            request.FileName.Contains('/') || request.FileName.Contains('\\') ||
            request.FileName.Contains("..") ||
            request.FileName.StartsWith('.') || request.FileName.StartsWith('-') ||
            request.FileName.Any(c => c < 0x20 || c == 0x7f))
        {
            return BadRequest(new { error = "fileName must be a plain filename (no path separators, leading dot/dash, or control chars)" });
        }

        var caps = LlmModelType.Unknown;
        foreach (var c in request.Capabilities ?? Array.Empty<string>())
        {
            if (Enum.TryParse<LlmModelType>(c, ignoreCase: true, out var parsed)) caps |= parsed;
        }
        if (caps == LlmModelType.Unknown) caps = LlmModelType.TextGeneration;

        try
        {
            var file = await _downloader.DownloadFromUrlAsync(new CustomModelImportRequest(
                DisplayName: request.DisplayName,
                SourceUrl: request.SourceUrl,
                FileName: request.FileName,
                Architecture: request.Architecture ?? "unknown",
                Quantization: request.Quantization ?? "unknown",
                SupportedCapabilities: caps,
                License: request.License ?? "unknown",
                RecommendedContextSize: request.RecommendedContextSize,
                Sha256: request.Sha256),
                HttpContext.RequestAborted);
            return Accepted(ToDto(file));
        }
        catch (InvalidOperationException exc)
        {
            return BadRequest(new { error = exc.Message });
        }
    }

    [HttpPost("{id:int}/quantize")]
    [ProducesResponseType(typeof(LlmModelFileDto), 202)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<LlmModelFileDto>> Quantize(int id, [FromBody] QuantizeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.QuantizationType))
            return BadRequest(new { error = "quantizationType is required" });

        try
        {
            var file = await _lifecycle.QuantizeAsync(
                id, request.QuantizationType, request.OutputFileName,
                request.AllowRequantize, HttpContext.RequestAborted);
            return Accepted(ToDto(file));
        }
        catch (InvalidOperationException exc) when (exc.Message.Contains("not found"))
        {
            return NotFound(new { error = exc.Message });
        }
        catch (InvalidOperationException exc)
        {
            return BadRequest(new { error = exc.Message });
        }
    }

    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Cancel(int id)
    {
        await _downloader.CancelDownloadAsync(id);
        return NoContent();
    }

    [HttpPost("{id:int}/sync-to-engine/{engineId:int}")]
    [ProducesResponseType(202)]
    [ProducesResponseType(404)]
    [ProducesResponseType(400)]
    public IActionResult SyncToEngine(int id, int engineId)
    {
        // Fire-and-forget: the sync can take minutes for a multi-GB file.
        // UI listens to the usual progress broadcast keyed by file id. Use
        // GET /api/llm/model-files to observe the presence row status flip
        // Syncing → Present or Absent (on failure).
        _ = Task.Run(async () =>
        {
            try { await _lifecycle.PushModelToEngineAsync(id, engineId, CancellationToken.None); }
            catch (Exception exc)
            {
                _logger.LogWarning(exc,
                "Background sync of file {FileId} to engine {EngineId} failed", id, engineId);
            }
        });
        return Accepted();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _lifecycle.DeleteAsync(id, HttpContext.RequestAborted);
            return NoContent();
        }
        catch (InvalidOperationException exc) when (exc.Message.Contains("not found"))
        {
            return NotFound(new { error = exc.Message });
        }
        catch (InvalidOperationException exc)
        {
            return BadRequest(new { error = exc.Message });
        }
    }

    [HttpPost("refresh")]
    [ProducesResponseType(200)]
    public async Task<ActionResult<ApiResponse<RefreshModelsResponse>>> Refresh()
    {
        var added = await _maintenance.RefreshFromDiskAsync(HttpContext.RequestAborted);
        return Ok(ApiResponse<RefreshModelsResponse>.Ok(new RefreshModelsResponse(added)));
    }

    private static LlmModelFileDto ToDto(LlmModelFile f) => new(
        Id: f.Id,
        DisplayName: f.DisplayName,
        FileName: f.FileName,
        LocalPath: f.LocalPath,
        SourceUrl: f.SourceUrl,
        Sha256: f.Sha256,
        SizeBytes: f.SizeBytes,
        Architecture: f.Architecture,
        Quantization: f.Quantization,
        RecommendedContextSize: f.RecommendedContextSize,
        SupportedCapabilities: f.SupportedCapabilities.ToString(),
        License: f.License,
        CatalogSlug: f.CatalogSlug,
        Status: f.Status.ToString(),
        ProgressPercent: f.ProgressPercent,
        BytesDownloaded: f.BytesDownloaded,
        DownloadError: f.DownloadError,
        CreatedAt: f.CreatedAt,
        UpdatedAt: f.UpdatedAt);
}

public record DownloadFromCatalogRequest(string Slug);

public record DownloadFromUrlRequest(
    string DisplayName,
    string SourceUrl,
    string FileName,
    string? Architecture,
    string? Quantization,
    string[]? Capabilities,
    string? License,
    int? RecommendedContextSize,
    string? Sha256);

public record QuantizeRequest(string QuantizationType, string? OutputFileName, bool AllowRequantize = false);

public record LlmModelFileDto(
    int Id,
    string DisplayName,
    string FileName,
    string LocalPath,
    string SourceUrl,
    string? Sha256,
    long SizeBytes,
    string Architecture,
    string Quantization,
    int? RecommendedContextSize,
    string SupportedCapabilities,
    string License,
    string? CatalogSlug,
    string Status,
    double ProgressPercent,
    long BytesDownloaded,
    string? DownloadError,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record RefreshModelsResponse(int Added);
