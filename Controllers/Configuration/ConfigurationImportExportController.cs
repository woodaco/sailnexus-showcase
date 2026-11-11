using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using System.Text;
using System.Text.Json;
using SailNexus.Managers.Abstract.Configuration;

namespace SailNexus.Controllers.Configuration;

[ApiController]
[Route("api/configuration")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ConfigurationImportExportController : ControllerBase
{
    private readonly IConfigurationImportExportManager _configManager;
    private readonly ILogger<ConfigurationImportExportController> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ConfigurationImportExportController(
        IConfigurationImportExportManager configManager,
        ILogger<ConfigurationImportExportController> logger)
    {
        _configManager = configManager;
        _logger = logger;
    }

    [HttpGet("export")]
    [ProducesResponseType(typeof(ApiResponse<ConfigurationExportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ApiResponse<ConfigurationExportDto>>> ExportConfiguration(
        [FromQuery] string? sections = null,
        [FromQuery] bool includeMetadata = true,
        CancellationToken cancellationToken = default)
    {
        try
        {
            List<string>? sectionsToExport = null;
            if (!string.IsNullOrEmpty(sections))
            {
                sectionsToExport = sections.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            }

            var export = await _configManager.ExportConfigurationAsync(sectionsToExport, includeMetadata, cancellationToken);

            _logger.LogInformation("Configuration exported by user {User}", User.Identity?.Name);

            return Ok(ApiResponse<ConfigurationExportDto>.Ok(export));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting configuration");
            return StatusCode(500, ApiResponse<ConfigurationExportDto>.InternalError("Failed to export configuration"));
        }
    }

    [HttpGet("export/download")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DownloadConfiguration([FromQuery] string? sections = null, CancellationToken cancellationToken = default)
    {
        try
        {
            List<string>? sectionsToExport = null;
            if (!string.IsNullOrEmpty(sections))
            {
                sectionsToExport = sections.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            }

            var export = await _configManager.ExportConfigurationAsync(sectionsToExport, includeMetadata: true, cancellationToken);
            var json = JsonSerializer.Serialize(export, JsonOptions);
            var bytes = Encoding.UTF8.GetBytes(json);

            var timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd-HHmmss");
            var filename = $"sailnexus-config-{timestamp}.json";

            _logger.LogInformation("Configuration downloaded by user {User}", User.Identity?.Name);

            return File(bytes, "application/json", filename);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading configuration");
            return StatusCode(500, new { error = "Failed to download configuration", details = "An internal error occurred." });
        }
    }

    [HttpPost("import")]
    [ProducesResponseType(typeof(ApiResponse<ConfigurationImportResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<ConfigurationImportResult>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ApiResponse<ConfigurationImportResult>>> ImportConfiguration([FromBody] ConfigurationImportRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            if (request.Configuration == null)
            {
                return BadRequest(ApiResponse<ConfigurationImportResult>.ValidationError("Configuration data is required."));
            }

            var result = await _configManager.ImportConfigurationAsync(
                request.Configuration,
                request.ValidateOnly,
                request.SectionsToImport,
                cancellationToken);

            if (result.Success)
            {
                _logger.LogInformation(
                    "Configuration imported by user {User}. Sections: {Sections}. Validate only: {ValidateOnly}",
                    User.Identity?.Name,
                    string.Join(", ", result.ImportedSections),
                    request.ValidateOnly);

                return Ok(ApiResponse<ConfigurationImportResult>.Ok(result));
            }
            else
            {
                _logger.LogWarning(
                    "Configuration import failed for user {User}. Errors: {ErrorCount}",
                    User.Identity?.Name,
                    result.ValidationErrors.Count);

                return BadRequest(ApiResponse<ConfigurationImportResult>.ValidationError("Configuration import failed.", result));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error importing configuration");
            return StatusCode(500, ApiResponse<ConfigurationImportResult>.InternalError("Failed to import configuration."));
        }
    }

    [HttpPost("validate")]
    [ProducesResponseType(typeof(ApiResponse<ConfigurationImportResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ApiResponse<ConfigurationImportResult>>> ValidateConfiguration([FromBody] ConfigurationExportDto configuration, CancellationToken cancellationToken = default)
    {
        try
        {
            if (configuration == null)
            {
                return BadRequest(ApiResponse<ConfigurationImportResult>.ValidationError("Configuration data is required."));
            }

            var result = await _configManager.ValidateConfigurationImportAsync(configuration, cancellationToken);

            return Ok(ApiResponse<ConfigurationImportResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating configuration");
            return StatusCode(500, ApiResponse<ConfigurationImportResult>.InternalError("Failed to validate configuration."));
        }
    }

    [HttpPost("import/upload")]
    [ProducesResponseType(typeof(ApiResponse<ConfigurationImportResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<ConfigurationImportResult>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ApiResponse<ConfigurationImportResult>>> UploadConfiguration(
        IFormFile file,
        [FromQuery] bool validateOnly = false,
        [FromQuery] string? sections = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(ApiResponse<ConfigurationImportResult>.ValidationError("No file uploaded."));
            }

            if (!file.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(ApiResponse<ConfigurationImportResult>.ValidationError("Only JSON files are supported."));
            }

            // Read file content
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream, cancellationToken);
            var json = Encoding.UTF8.GetString(stream.ToArray());

            // Parse JSON
            ConfigurationExportDto? configuration;
            try
            {
                configuration = JsonSerializer.Deserialize<ConfigurationExportDto>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (JsonException jsonEx)
            {
                return BadRequest(ApiResponse<ConfigurationImportResult>.ValidationError($"Invalid JSON format: {jsonEx.Message}"));
            }

            if (configuration == null)
            {
                return BadRequest(ApiResponse<ConfigurationImportResult>.ValidationError("Failed to parse configuration file."));
            }

            List<string>? sectionsToImport = null;
            if (!string.IsNullOrEmpty(sections))
            {
                sectionsToImport = sections.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            }

            var result = await _configManager.ImportConfigurationAsync(configuration, validateOnly, sectionsToImport, cancellationToken);

            if (result.Success)
            {
                _logger.LogInformation(
                    "Configuration uploaded and imported by user {User} from file {FileName}",
                    User.Identity?.Name,
                    file.FileName);
            }

            return result.Success
                ? Ok(ApiResponse<ConfigurationImportResult>.Ok(result))
                : BadRequest(ApiResponse<ConfigurationImportResult>.ValidationError("Configuration import failed.", result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading configuration");
            return StatusCode(500, ApiResponse<ConfigurationImportResult>.InternalError("Failed to upload configuration."));
        }
    }

    [HttpGet("sections")]
    [ProducesResponseType(typeof(ApiResponse<List<ConfigurationSectionInfo>>), StatusCodes.Status200OK)]
    public ActionResult<ApiResponse<List<ConfigurationSectionInfo>>> GetConfigurationSections()
    {
        var sections = new List<ConfigurationSectionInfo>
        {
            new() { Name = "SystemSettings", Description = "General system settings including application name, timezone, and scheduling" },
            new() { Name = "LlmConfiguration", Description = "LLM/AI configuration for model selection and parameters" },
            new() { Name = "ServiceUrlConfiguration", Description = "External service URLs (Qdrant, FlareSolverr, Redis)" },
            new() { Name = "ScraperServiceConfiguration", Description = "Python scraper service settings and behavior" },
            new() { Name = "ImageProcessingConfiguration", Description = "Image processing, storage, and vision analysis settings" },
            new() { Name = "QualityThresholdsConfiguration", Description = "Data quality thresholds and validation parameters" },
            new() { Name = "ResilienceConfiguration", Description = "Retry, circuit breaker, and timeout policies" }
        };

        return Ok(ApiResponse<List<ConfigurationSectionInfo>>.Ok(sections));
    }
}

public class ConfigurationSectionInfo
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
}
