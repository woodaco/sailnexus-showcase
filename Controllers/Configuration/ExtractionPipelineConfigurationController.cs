using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Models.Configuration;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Admin CRUD for the single-row <see cref="ExtractionPipelineConfiguration"/>.
///
/// Mirrors <see cref="AntiBotConfigurationController"/>: one GET that returns
/// (or lazily creates) the single row and one PUT that upserts it. The Python
/// scraper reads these values via the batch <c>/api/config/bootstrap/python</c>
/// endpoint; direct Python access to this controller is not supported.
/// </summary>
[ApiController]
[Route("api/extraction-pipeline-configuration")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ExtractionPipelineConfigurationController : ApiControllerBase
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ExtractionPipelineConfigurationController> _logger;

    public ExtractionPipelineConfigurationController(
        SailboatNexusContext context,
        ILogger<ExtractionPipelineConfigurationController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ExtractionPipelineConfiguration>>> Get(CancellationToken ct)
    {
        try
        {
            var config = await GetOrCreateAsync(ct);
            return Ok(ApiResponse<ExtractionPipelineConfiguration>.Ok(config));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting extraction pipeline configuration");
            return StatusCode(500, ApiResponse<ExtractionPipelineConfiguration>.InternalError("Failed to get extraction pipeline configuration"));
        }
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<ExtractionPipelineConfiguration>>> Update(
        [FromBody] ExtractionPipelineConfiguration request,
        CancellationToken ct)
    {
        if (request is null)
        {
            return BadRequest(ApiResponse<ExtractionPipelineConfiguration>.ValidationError("Request body is required"));
        }

        try
        {
            var config = await _context.ExtractionPipelineConfigurations
                .SingleOrDefaultAsync(e => e.Id == 1, ct);

            var isNew = config is null;
            config ??= new ExtractionPipelineConfiguration { Id = 1 };

            config.ContextTokenBudget = request.ContextTokenBudget;
            config.OutputTokenBudget = request.OutputTokenBudget;
            config.PromptReservationTokens = request.PromptReservationTokens;
            config.MaxListingsPerExtraction = request.MaxListingsPerExtraction;
            config.QualityScoreAutoApprove = request.QualityScoreAutoApprove;
            config.ConfidenceScoreAutoApprove = request.ConfidenceScoreAutoApprove;
            config.UpdatedAt = DateTime.UtcNow;

            if (isNew)
            {
                _context.ExtractionPipelineConfigurations.Add(config);
            }

            await _context.SaveChangesAsync(ct);
            return Ok(ApiResponse<ExtractionPipelineConfiguration>.Ok(config));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating extraction pipeline configuration");
            return StatusCode(500, ApiResponse<ExtractionPipelineConfiguration>.InternalError("Failed to update extraction pipeline configuration"));
        }
    }

    private async Task<ExtractionPipelineConfiguration> GetOrCreateAsync(CancellationToken ct)
    {
        var config = await _context.ExtractionPipelineConfigurations
            .SingleOrDefaultAsync(e => e.Id == 1, ct);
        if (config is not null)
        {
            return config;
        }

        config = new ExtractionPipelineConfiguration { Id = 1 };
        _context.ExtractionPipelineConfigurations.Add(config);
        await _context.SaveChangesAsync(ct);
        return config;
    }
}
