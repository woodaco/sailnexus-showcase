using System.Security.Claims;
using SailNexus.DTOs.Scheduling;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Schedule template CRUD + job instantiation from a template. Talks to
/// <see cref="IScheduleJobCrudManager"/> to materialize the job — every
/// validation/conflict check the god class ran inside its private
/// <c>CreateScheduledJobAsync(ScheduledJob)</c> still runs because we go
/// through the same code path. (god-class split, T-0688 — formerly
/// <c>ScheduleManager.Templates.cs</c>.)
/// </summary>
public class ScheduleTemplateManager : IScheduleTemplateManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleEngine _scheduleEngine;
    private readonly IScheduleJobCrudManager _jobCrudManager;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IUserService _userService;
    private readonly ILogger<ScheduleTemplateManager> _logger;

    public ScheduleTemplateManager(
        IScheduleRepository scheduleRepository,
        IScheduleEngine scheduleEngine,
        IScheduleJobCrudManager jobCrudManager,
        IHttpContextAccessor httpContextAccessor,
        IUserService userService,
        ILogger<ScheduleTemplateManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _scheduleEngine = scheduleEngine;
        _jobCrudManager = jobCrudManager;
        _httpContextAccessor = httpContextAccessor;
        _userService = userService;
        _logger = logger;
    }

    public async Task<IEnumerable<ScheduleTemplateDto>> GetTemplatesAsync(bool includeSystem = true, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting templates, includeSystem={IncludeSystem}", includeSystem);

        IEnumerable<ScheduleTemplate> templates;
        if (includeSystem)
        {
            templates = await _scheduleRepository.GetTemplatesAsync();
        }
        else
        {
            var currentUserId = await GetCurrentUserIdAsync();
            var userTemplates = await _scheduleRepository.GetUserTemplatesAsync(currentUserId);
            templates = userTemplates;
        }

        return templates.Select(ScheduleMapping.MapTemplateToDto);
    }

    public async Task<ScheduleTemplateDto> GetTemplateAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting template {TemplateId}", id);
        var template = await _scheduleRepository.GetTemplateAsync(id);
        if (template == null)
        {
            throw new ArgumentException("Template not found");
        }

        return ScheduleMapping.MapTemplateToDto(template);
    }

    public async Task<ScheduleTemplateDto> CreateTemplateAsync(ScheduleTemplateDto templateDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating schedule template {TemplateName}", templateDto.Name);

        // Validate template using engine
        var template = ScheduleMapping.MapDtoToTemplate(templateDto);
        var isValid = await _scheduleEngine.ValidateTemplateConfigurationAsync(template);
        if (!isValid)
        {
            var errors = await _scheduleEngine.GetTemplateValidationErrorsAsync(template);
            throw new ArgumentException($"Template validation failed: {string.Join(", ", errors)}");
        }

        var createdTemplate = await _scheduleRepository.CreateTemplateAsync(template);

        _logger.LogInformation("Created template {TemplateId} - {TemplateName}", createdTemplate.Id, createdTemplate.Name);
        return ScheduleMapping.MapTemplateToDto(createdTemplate);
    }

    public async Task UpdateTemplateAsync(int id, ScheduleTemplateDto templateDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating template {TemplateId}", id);

        if (!await _scheduleRepository.TemplateExistsAsync(id))
        {
            throw new ArgumentException("Template not found");
        }

        var template = ScheduleMapping.MapDtoToTemplate(templateDto);
        template.Id = id;

        var isValid = await _scheduleEngine.ValidateTemplateConfigurationAsync(template);
        if (!isValid)
        {
            var errors = await _scheduleEngine.GetTemplateValidationErrorsAsync(template);
            throw new ArgumentException($"Template validation failed: {string.Join(", ", errors)}");
        }

        await _scheduleRepository.UpdateTemplateAsync(template);
        _logger.LogInformation("Updated template {TemplateId}", id);
    }

    public async Task DeleteTemplateAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Deleting template {TemplateId}", id);

        if (!await _scheduleRepository.TemplateExistsAsync(id))
        {
            throw new ArgumentException("Template not found");
        }

        await _scheduleRepository.DeleteTemplateAsync(id);
        _logger.LogInformation("Deleted template {TemplateId}", id);
    }

    public async Task<ScheduledJobDto> CreateJobFromTemplateAsync(int templateId, ScheduledJobCreateDto overrides, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating job from template {TemplateId}", templateId);

        var template = await _scheduleRepository.GetTemplateAsync(templateId);
        if (template == null)
        {
            throw new ArgumentException("Template not found");
        }

        // Generate job using engine
        var endTime = overrides.EndTime.HasValue ? overrides.EndTime.Value : overrides.StartTime.AddHours(1);
        var jobs = await _scheduleEngine.GenerateJobsFromTemplateAsync(template,
            overrides.StartTime, endTime,
            overrides.CreatedBy);

        var jobToCreate = jobs.FirstOrDefault();
        if (jobToCreate == null)
        {
            throw new InvalidOperationException("Failed to generate job from template");
        }

        // Apply overrides
        if (overrides.ScraperConfigurationId.HasValue)
            jobToCreate.ScraperConfigurationId = overrides.ScraperConfigurationId.Value;
        if (overrides.Priority.HasValue)
            jobToCreate.Priority = overrides.Priority.Value;
        if (!string.IsNullOrEmpty(overrides.Description))
            jobToCreate.Description = overrides.Description;

        var createdJob = await _jobCrudManager.CreateScheduledJobAsync(jobToCreate, cancellationToken);

        _logger.LogInformation("Created job {JobId} from template {TemplateId}", createdJob.Id, templateId);
        return ScheduleMapping.MapJobToDto(createdJob);
    }

    private async Task<int> GetCurrentUserIdAsync()
    {
        var aspNetUserId = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            return 0;
        }
        return await _userService.GetUserIdAsync(aspNetUserId);
    }
}
