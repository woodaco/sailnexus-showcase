using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scheduling;
using SailNexus.Managers.Abstract.Schedule;

namespace SailNexus.Controllers.Scheduling;

/// <summary>
/// Reusable scheduling templates and template-to-job instantiation.
/// Bulk import-from-template lives in <see cref="ScheduleBulkController"/>.
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/schedule/templates")]
public class ScheduleTemplatesController : ControllerBase
{
    private readonly IScheduleTemplateManager _templateManager;
    private readonly ILogger<ScheduleTemplatesController> _logger;

    public ScheduleTemplatesController(
        IScheduleTemplateManager templateManager,
        ILogger<ScheduleTemplatesController> logger)
    {
        _templateManager = templateManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IEnumerable<ScheduleTemplateDto>>>> GetTemplates([FromQuery] bool includeSystem = true,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var templates = await _templateManager.GetTemplatesAsync(includeSystem, cancellationToken);
            return Ok(ApiResponse<IEnumerable<ScheduleTemplateDto>>.Ok(templates));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting templates");
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while retrieving templates.", "TEMPLATES_FAILED"));
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ApiResponse<ScheduleTemplateDto>>> GetTemplate(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var template = await _templateManager.GetTemplateAsync(id, cancellationToken);
            return Ok(ApiResponse<ScheduleTemplateDto>.Ok(template));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<ScheduleTemplateDto>.NotFound($"Template {id} not found."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting template {TemplateId}", id);
            return StatusCode(500, ApiResponse<ScheduleTemplateDto>.InternalError("An error occurred while retrieving the template."));
        }
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ScheduleTemplateDto>>> CreateTemplate([FromBody] ScheduleTemplateDto template,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var createdTemplate = await _templateManager.CreateTemplateAsync(template, cancellationToken);
            return CreatedAtAction(nameof(GetTemplate), new { id = createdTemplate.Id }, ApiResponse<ScheduleTemplateDto>.Ok(createdTemplate));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<ScheduleTemplateDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating template");
            return StatusCode(500, ApiResponse<ScheduleTemplateDto>.InternalError("An error occurred while creating the template."));
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateTemplate(int id, [FromBody] ScheduleTemplateDto template,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _templateManager.UpdateTemplateAsync(id, template, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating template {TemplateId}", id);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while updating the template."));
        }
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteTemplate(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _templateManager.DeleteTemplateAsync(id, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<object>.NotFound($"Template {id} not found."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting template {TemplateId}", id);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while deleting the template."));
        }
    }

    [HttpPost("{templateId}/create-job")]
    public async Task<ActionResult<ApiResponse<ScheduledJobDto>>> CreateJobFromTemplate(int templateId,
        [FromBody] ScheduledJobCreateDto overrides,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var createdJob = await _templateManager.CreateJobFromTemplateAsync(templateId, overrides, cancellationToken);
            // The created-job lookup lives on ScheduleJobsController — cross-controller CreatedAtAction
            // needs the controller name (without the "Controller" suffix) so MVC can resolve the route.
            return CreatedAtAction(
                nameof(ScheduleJobsController.GetScheduledJobById),
                controllerName: "ScheduleJobs",
                routeValues: new { id = createdJob.Id },
                value: ApiResponse<ScheduledJobDto>.Ok(createdJob));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<ScheduledJobDto>.NotFound($"Template {templateId} not found."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<ScheduledJobDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating job from template {TemplateId}", templateId);
            return StatusCode(500, ApiResponse<ScheduledJobDto>.InternalError("An error occurred while creating job from template."));
        }
    }
}
