using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Configuration;

/// <summary>
/// Request DTO for importing configuration from JSON.
/// </summary>
public class ConfigurationImportRequest
{
    /// <summary>
    /// The configuration data to import.
    /// </summary>
    [Required]
    public ConfigurationExportDto Configuration { get; set; } = new();

    /// <summary>
    /// Whether to validate only without applying changes.
    /// When true, the import is validated and any issues are returned, but no changes are made.
    /// </summary>
    public bool ValidateOnly { get; set; } = false;

    /// <summary>
    /// Specific sections to import. If null or empty, all sections are imported.
    /// Valid values: SystemSettings, LlmConfiguration, ServiceUrlConfiguration,
    /// ScraperServiceConfiguration, ImageProcessingConfiguration, QualityThresholdsConfiguration,
    /// ResilienceConfiguration
    /// </summary>
    public List<string>? SectionsToImport { get; set; }
}

/// <summary>
/// Result of a configuration import operation.
/// </summary>
public class ConfigurationImportResult
{
    /// <summary>
    /// Whether the import was successful.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Human-readable message describing the result.
    /// </summary>
    public string Message { get; set; } = "";

    /// <summary>
    /// List of validation errors encountered during import.
    /// </summary>
    public List<ConfigurationValidationError> ValidationErrors { get; set; } = new();

    /// <summary>
    /// List of warnings that don't prevent import but should be reviewed.
    /// </summary>
    public List<string> Warnings { get; set; } = new();

    public List<string> ImportedSections { get; set; } = new();

    /// <summary>
    /// Sections that were skipped (either not requested or had errors).
    /// </summary>
    public List<string> SkippedSections { get; set; } = new();

    public int ChangedSettingsCount { get; set; }
}

/// <summary>
/// Represents a validation error for a specific configuration field.
/// </summary>
public class ConfigurationValidationError
{
    /// <summary>
    /// The section containing the error (e.g., "SystemSettings", "LlmConfiguration").
    /// </summary>
    public string Section { get; set; } = "";

    /// <summary>
    /// The field that has the error.
    /// </summary>
    public string Field { get; set; } = "";

    /// <summary>
    /// Description of the validation error.
    /// </summary>
    public string Error { get; set; } = "";

    /// <summary>
    /// The value that caused the error (for debugging).
    /// </summary>
    public string? ProvidedValue { get; set; }
}

/// <summary>
/// Options for exporting configuration.
/// </summary>
public class ConfigurationExportRequest
{
    /// <summary>
    /// Specific sections to export. If null or empty, all sections are exported.
    /// Valid values: SystemSettings, LlmConfiguration, ServiceUrlConfiguration,
    /// ScraperServiceConfiguration, ImageProcessingConfiguration, QualityThresholdsConfiguration,
    /// ResilienceConfiguration
    /// </summary>
    public List<string>? SectionsToExport { get; set; }

    /// <summary>
    /// Whether to include metadata (version, timestamp, source info).
    /// </summary>
    public bool IncludeMetadata { get; set; } = true;
}
