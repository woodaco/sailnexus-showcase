using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Infrastructure;
using SailNexus.Models.Configuration;
using SailNexus.Services.UrlClassification;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Admin CRUD for <see cref="UrlExclusionRule"/> plus the Python-facing
/// bulk endpoint that loads the full rule set into the scraper's in-memory
/// cache at startup and every 5 minutes.
///
/// Admin endpoints require <see cref="RoleNames.AdminOrSuperAdmin"/>.
/// The Python-facing endpoint uses API key auth.
/// </summary>
[ApiController]
[Route("api/url-exclusion-rules")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class UrlExclusionRuleController : ApiControllerBase
{
    private readonly IUrlExclusionService _service;
    private readonly ILogger<UrlExclusionRuleController> _logger;

    public UrlExclusionRuleController(
        IUrlExclusionService service,
        ILogger<UrlExclusionRuleController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<UrlExclusionRuleDto>>>> List(
        [FromQuery] bool includeInactive = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var rules = await _service.ListAsync(includeInactive, cancellationToken);
        return Ok(ApiResponse<PagedResult<UrlExclusionRuleDto>>.Ok(rules.Select(MapToDto).ToPagedResult(page, pageSize)));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<UrlExclusionRuleDto>>> GetById(int id, CancellationToken cancellationToken)
    {
        var rule = await _service.GetByIdAsync(id, cancellationToken);
        return rule is null
            ? NotFound(ApiResponse<UrlExclusionRuleDto>.NotFound($"URL exclusion rule {id} not found."))
            : Ok(ApiResponse<UrlExclusionRuleDto>.Ok(MapToDto(rule)));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<UrlExclusionRuleDto>>> Create(
        [FromBody] CreateUrlExclusionRuleRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Pattern))
        {
            return BadRequest(ApiResponse<UrlExclusionRuleDto>.ValidationError("Pattern is required"));
        }

        var rule = new UrlExclusionRule
        {
            Domain = string.IsNullOrWhiteSpace(request.Domain) ? null : request.Domain,
            RuleType = request.RuleType ?? UrlClassificationDefaults.ExclusionRuleType.Keyword,
            Pattern = request.Pattern,
            Reason = request.Reason,
            IsActive = request.IsActive ?? true,
            Priority = request.Priority ?? 100,
        };

        var created = await _service.CreateAsync(rule, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, ApiResponse<UrlExclusionRuleDto>.Ok(MapToDto(created)));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<UrlExclusionRuleDto>>> Update(
        int id,
        [FromBody] UpdateUrlExclusionRuleRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _service.UpdateAsync(id, rule =>
            {
                if (request.Domain is not null)
                {
                    rule.Domain = string.IsNullOrWhiteSpace(request.Domain) ? null : request.Domain;
                }
                if (request.RuleType is not null)
                {
                    rule.RuleType = request.RuleType;
                }
                if (request.Pattern is not null)
                {
                    rule.Pattern = request.Pattern;
                }
                if (request.Reason is not null)
                {
                    rule.Reason = request.Reason;
                }
                if (request.IsActive.HasValue)
                {
                    rule.IsActive = request.IsActive.Value;
                }
                if (request.Priority.HasValue)
                {
                    rule.Priority = request.Priority.Value;
                }
            }, cancellationToken);
            return Ok(ApiResponse<UrlExclusionRuleDto>.Ok(MapToDto(updated)));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<UrlExclusionRuleDto>.NotFound($"URL exclusion rule {id} not found."));
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<ActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _service.DeleteAsync(id, cancellationToken);
        return deleted
            ? NoContent()
            : NotFound(ApiResponse<object>.NotFound($"URL exclusion rule {id} not found."));
    }

    /// <summary>
    /// Python-facing bulk fetch. Returns every active rule in a single
    /// response; the Python scraper caches this in-process and refreshes
    /// every 5 minutes.
    /// </summary>
    [HttpGet("python")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<List<UrlExclusionRuleDto>>> ListForPython(CancellationToken cancellationToken)
    {
        var rules = await _service.ListAsync(includeInactive: false, cancellationToken: cancellationToken);
        return Ok(rules.Select(MapToDto).ToList());
    }

    private static UrlExclusionRuleDto MapToDto(UrlExclusionRule rule) => new()
    {
        Id = rule.Id,
        Domain = rule.Domain,
        RuleType = rule.RuleType,
        Pattern = rule.Pattern,
        Reason = rule.Reason,
        IsActive = rule.IsActive,
        Priority = rule.Priority,
        CreatedAt = rule.CreatedAt,
        UpdatedAt = rule.UpdatedAt,
        CreatedByUserId = rule.CreatedByUserId,
    };
}
