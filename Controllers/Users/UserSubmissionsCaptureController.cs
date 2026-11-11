using System.IO.Compression;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Controllers;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Infrastructure;
using SailNexus.Services.Extraction;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Admin DOM-capture viewer surface for moderation review: serves the
/// original DOM capture, decompressed (gzip) annotated HTML, and the
/// extracted-element list for a scraped boat row. Mounted at
/// /api/submissions/admin/boats/{boatId}/* so the moderation SPA can
/// reuse one auth gate for everything under /api/submissions/admin/*.
/// Split out of the former UserSubmissionsController god-partial (T-0687
/// part 7/9). All actions Admin/SuperAdmin/Moderator only.
/// </summary>
[ApiController]
[Route("api/submissions")]
[Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
public class UserSubmissionsCaptureController : ApiControllerBase
{
    private readonly SailboatNexusContext _context;
    private readonly IHtmlAnnotator _htmlAnnotator;
    private readonly ILogger<UserSubmissionsCaptureController> _logger;

    public UserSubmissionsCaptureController(
        SailboatNexusContext context,
        IHtmlAnnotator htmlAnnotator,
        ILogger<UserSubmissionsCaptureController> logger)
    {
        _context = context;
        _htmlAnnotator = htmlAnnotator;
        _logger = logger;
    }

    [HttpGet("admin/boats/{boatId}/dom")]
    public async Task<ActionResult<ApiResponse<object>>> GetBoatDomCapture(int boatId)
    {
        try
        {
            var boat = await _context.Boats
                .Include(b => b.SourceMatch)
                    .ThenInclude(m => m!.DomCapture)
                .FirstOrDefaultAsync(b => b.Id == boatId);

            if (boat?.SourceMatch?.DomCapture == null)
            {
                return NotFound(ApiResponse<object>.NotFound("DOM capture not found for this boat"));
            }

            var capture = boat.SourceMatch.DomCapture;
            return Ok(ApiResponse<object>.Ok(new
            {
                Id = capture.Id,
                Url = capture.Url,
                PageTitle = capture.PageTitle,
                FullHtmlBase64 = capture.FullHtmlBase64,
                ScreenshotBase64 = capture.ScreenshotBase64,
                ViewportWidth = capture.ViewportWidth,
                ViewportHeight = capture.ViewportHeight,
                CompressionType = capture.CompressionType,
                OriginalSize = capture.OriginalSize,
                CompressedSize = capture.CompressedSize,
                CapturedAt = capture.CapturedAt
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting DOM capture for boat {BoatId}", boatId);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred"));
        }
    }

    [HttpGet("admin/boats/{boatId}/html")]
    public async Task<ActionResult> GetBoatDecompressedHtml(int boatId)
    {
        try
        {
            var boat = await _context.Boats
                .Include(b => b.SourceMatch)
                    .ThenInclude(m => m!.DomCapture)
                .FirstOrDefaultAsync(b => b.Id == boatId);

            if (boat?.SourceMatch?.DomCapture?.FullHtmlBase64 == null)
            {
                return NotFound("DOM capture not found for this boat");
            }

            // Decompress gzip base64
            var compressedBytes = Convert.FromBase64String(boat.SourceMatch.DomCapture.FullHtmlBase64);

            // Validate gzip magic bytes (0x1f, 0x8b) before decompression
            if (compressedBytes.Length < 2 || compressedBytes[0] != 0x1f || compressedBytes[1] != 0x8b)
            {
                _logger.LogWarning("DOM capture for boat {BoatId} is not gzip compressed (missing magic bytes)", boatId);
                // Try to return as plain text if not compressed
                try
                {
                    var plainHtml = System.Text.Encoding.UTF8.GetString(compressedBytes);
                    return this.SafeHtmlContent(plainHtml);
                }
                catch
                {
                    return BadRequest("DOM capture data is not in valid gzip format");
                }
            }

            using var compressedStream = new MemoryStream(compressedBytes);
            using var gzipStream = new GZipStream(compressedStream, CompressionMode.Decompress);
            using var reader = new StreamReader(gzipStream);
            var html = await reader.ReadToEndAsync();

            // Re-annotate at retrieval time: inject data-sdfi-field markers so the
            // viewer's fast path finds elements the scrape-time tracker missed.
            var elementsJson = boat.SourceMatch.DomCapture.ExtractedElementsJson;
            if (!string.IsNullOrEmpty(elementsJson))
            {
                try
                {
                    var elements = JsonSerializer.Deserialize<List<ExtractedElementDto>>(
                        elementsJson,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (elements is { Count: > 0 })
                    {
                        // Use negative scope to distinguish boat-level cache keys
                        // from capture-level ones in the shared memory cache.
                        html = _htmlAnnotator.Annotate(-boatId, html, elements);
                    }
                }
                catch (Exception annotEx)
                {
                    _logger.LogWarning(annotEx,
                        "Annotation failed for boat {BoatId}; serving unannotated HTML", boatId);
                }
            }

            return this.SafeHtmlContent(html);
        }
        catch (InvalidDataException ex)
        {
            _logger.LogWarning(ex, "Invalid gzip data for boat {BoatId}", boatId);
            return BadRequest("DOM capture data is corrupted or not in valid gzip format");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting decompressed HTML for boat {BoatId}", boatId);
            return StatusCode(500, "An error occurred");
        }
    }

    [HttpGet("admin/boats/{boatId}/elements")]
    public async Task<ActionResult<ApiResponse<PagedResult<ExtractedElementDto>>>> GetBoatExtractedElements(
        int boatId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100)
    {
        try
        {
            var boat = await _context.Boats
                .Include(b => b.SourceMatch)
                    .ThenInclude(m => m!.DomCapture)
                .FirstOrDefaultAsync(b => b.Id == boatId);

            if (boat?.SourceMatch?.DomCapture?.ExtractedElementsJson == null)
            {
                return Ok(ApiResponse<PagedResult<ExtractedElementDto>>.Ok(new List<ExtractedElementDto>().ToPagedResult(page, pageSize)));
            }

            // Parse the JSON array of elements
            var elements = JsonSerializer.Deserialize<List<ExtractedElementDto>>(
                boat.SourceMatch.DomCapture.ExtractedElementsJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
            );

            return Ok(ApiResponse<PagedResult<ExtractedElementDto>>.Ok((elements ?? new List<ExtractedElementDto>()).ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting extracted elements for boat {BoatId}", boatId);
            return StatusCode(500, ApiResponse<PagedResult<ExtractedElementDto>>.InternalError("An error occurred"));
        }
    }
}
