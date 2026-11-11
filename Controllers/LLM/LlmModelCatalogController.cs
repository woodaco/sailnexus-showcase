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
[Route("api/llm/model-catalog")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmModelCatalogController : ApiControllerBase
{
    private readonly IModelCatalog _catalog;
    private readonly SailboatNexusContext _db;

    public LlmModelCatalogController(IModelCatalog catalog, SailboatNexusContext db)
    {
        _catalog = catalog;
        _db = db;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<CatalogEntryDto>>), 200)]
    public async Task<ActionResult<ApiResponse<PagedResult<CatalogEntryDto>>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        var known = await _db.LlmModelFiles
            .Where(f => f.CatalogSlug != null)
            .Select(f => new { f.CatalogSlug, f.Status, f.Id })
            .ToListAsync(cancellationToken);

        var knownBySlug = known
            .Where(x => x.CatalogSlug != null)
            .ToDictionary(x => x.CatalogSlug!, x => x);

        var dtos = _catalog.GetAll().Select(entry =>
        {
            knownBySlug.TryGetValue(entry.Slug, out var match);
            return new CatalogEntryDto(
                Slug: entry.Slug,
                DisplayName: entry.DisplayName,
                Architecture: entry.Architecture,
                Quantization: entry.Quantization,
                Capabilities: entry.Capabilities.ToString(),
                License: entry.License,
                SizeBytes: entry.SizeBytes,
                RecommendedContextSize: entry.RecommendedContextSize,
                SourceUrl: entry.SourceUrl,
                FileName: entry.FileName,
                Description: entry.Description,
                ExistingModelFileId: match?.Id,
                DownloadStatus: match?.Status.ToString()
            );
        }).ToList();

        return Ok(ApiResponse<PagedResult<CatalogEntryDto>>.Ok(dtos.ToPagedResult(page, pageSize)));
    }
}

public record CatalogEntryDto(
    string Slug,
    string DisplayName,
    string Architecture,
    string Quantization,
    string Capabilities,
    string License,
    long SizeBytes,
    int? RecommendedContextSize,
    string SourceUrl,
    string FileName,
    string? Description,
    int? ExistingModelFileId,
    string? DownloadStatus);
