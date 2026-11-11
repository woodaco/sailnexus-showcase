using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Managers.Abstract;
using System.Security.Claims;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// Scraper template CRUD + scraper-from-template factory. Routes preserve
/// the historical <c>api/scrapers/templates/...</c> prefix.
/// </summary>
[ApiController]
[Route("api/scrapers/templates")]
[Authorize]
[EnableRateLimiting("ScraperPolicy")]
public class ScraperTemplateController : ControllerBase
{
    private readonly IScraperTemplateManager _templateManager;
    private readonly ILogger<ScraperTemplateController> _logger;

    public ScraperTemplateController(
        IScraperTemplateManager templateManager,
        ILogger<ScraperTemplateController> logger)
    {
        _templateManager = templateManager ?? throw new ArgumentNullException(nameof(templateManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpPost("search")]
    [Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
    public async Task<ActionResult<ApiResponse<TemplateSearchResultDto>>> SearchTemplates(
        [FromBody] TemplateSearchRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _templateManager.SearchTemplatesAsync(request, ct);
            return Ok(ApiResponse<TemplateSearchResultDto>.Ok(result, "Templates retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching templates");
            return Ok(ApiResponse<TemplateSearchResultDto>.Fail("Error searching templates", "SEARCH_ERROR"));
        }
    }

    [HttpGet]
    [Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
    public async Task<ActionResult<ApiResponse<TemplateSearchResultDto>>> GetTemplates(
        [FromQuery] string? scraperType = null,
        [FromQuery] bool? isBuiltIn = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        try
        {
            var request = new TemplateSearchRequest
            {
                Query = scraperType,
                IsBuiltIn = isBuiltIn,
                Page = page,
                PageSize = pageSize,
            };
            var result = await _templateManager.SearchTemplatesAsync(request, ct);
            return Ok(ApiResponse<TemplateSearchResultDto>.Ok(result, "Templates retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving templates");
            return Ok(ApiResponse<TemplateSearchResultDto>.Fail("Error retrieving templates", "RETRIEVAL_ERROR"));
        }
    }

    [HttpGet("{id}")]
    [Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
    public async Task<ActionResult<ApiResponse<ScraperTemplateDto>>> GetTemplate(int id, CancellationToken ct = default)
    {
        try
        {
            var template = await _templateManager.GetTemplateAsync(id, ct);
            return Ok(ApiResponse<ScraperTemplateDto>.Ok(template, "Template retrieved successfully"));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Template {TemplateId} not found", id);
            return Ok(ApiResponse<ScraperTemplateDto>.Fail($"Template not found (correlationId: {HttpContext.TraceIdentifier})", "NOT_FOUND"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving template {TemplateId}", id);
            return Ok(ApiResponse<ScraperTemplateDto>.Fail($"Error retrieving template (correlationId: {HttpContext.TraceIdentifier})", "RETRIEVAL_ERROR"));
        }
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ScraperTemplateDto>>> CreateTemplate(
        [FromBody] CreateScraperTemplateRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            var template = await _templateManager.CreateTemplateAsync(request, userId, ct);
            _logger.LogInformation("Created template {TemplateName} by user {UserId}", template.Name, userId);
            return Ok(ApiResponse<ScraperTemplateDto>.Ok(template, "Template created successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating template");
            return Ok(ApiResponse<ScraperTemplateDto>.Fail("Error creating template", "CREATION_ERROR"));
        }
    }

    [HttpPut("{id}")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ScraperTemplateDto>>> UpdateTemplate(
        int id,
        [FromBody] UpdateScraperTemplateRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            var template = await _templateManager.UpdateTemplateAsync(id, request, userId, ct);
            _logger.LogInformation("Updated template {TemplateId} by user {UserId}", id, userId);
            return Ok(ApiResponse<ScraperTemplateDto>.Ok(template, "Template updated successfully"));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Template {TemplateId} not found for update", id);
            return Ok(ApiResponse<ScraperTemplateDto>.Fail($"Template not found (correlationId: {HttpContext.TraceIdentifier})", "NOT_FOUND"));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid operation updating template {TemplateId}", id);
            return Ok(ApiResponse<ScraperTemplateDto>.Fail($"Invalid template update operation (correlationId: {HttpContext.TraceIdentifier})", "INVALID_OPERATION"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating template {TemplateId}", id);
            return Ok(ApiResponse<ScraperTemplateDto>.Fail("Error updating template", "UPDATE_ERROR"));
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteTemplate(int id, CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            var success = await _templateManager.DeleteTemplateAsync(id, ct);
            if (success)
            {
                _logger.LogInformation("Deleted template {TemplateId} by user {UserId}", id, userId);
                return Ok(ApiResponse<bool>.Ok(true, "Template deleted successfully"));
            }
            return Ok(ApiResponse<bool>.Fail("Template not found", "NOT_FOUND"));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid operation deleting template {TemplateId}", id);
            return Ok(ApiResponse<bool>.Fail($"Invalid template delete operation (correlationId: {HttpContext.TraceIdentifier})", "INVALID_OPERATION"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting template {TemplateId}", id);
            return Ok(ApiResponse<bool>.Fail("Error deleting template", "DELETE_ERROR"));
        }
    }

    /// <summary>
    /// Create scraper from template.
    /// SUBSCRIPTION ENFORCED: Only Enterprise users can create scrapers.
    /// </summary>
    [HttpPost("{templateId}/create-scraper")]
    [Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
    [RequireSubscriptionFeature(SubscriptionFeatures.CreateScraper)]
    public async Task<ActionResult<ApiResponse<int>>> CreateScraperFromTemplate(
        int templateId,
        [FromBody] CreateScraperFromTemplateRequest request,
        CancellationToken ct = default)
    {
        try
        {
            request.TemplateId = templateId;
            var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";

            var scraper = await _templateManager.CreateScraperFromTemplateAsync(request, aspNetUserId, ct);

            _logger.LogInformation("Created scraper {ScraperConfigurationId} from template {TemplateId} by user {UserId}",
                scraper.Id, templateId, aspNetUserId);

            return Ok(ApiResponse<int>.Ok(scraper.Id, "Scraper created from template successfully"));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Validation error creating scraper from template {TemplateId}", templateId);
            return Ok(ApiResponse<int>.Fail($"Invalid create-from-template request (correlationId: {HttpContext.TraceIdentifier})", "VALIDATION_ERROR"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating scraper from template {TemplateId}", templateId);
            return Ok(ApiResponse<int>.Fail("Error creating scraper from template", "CREATION_ERROR"));
        }
    }
}
