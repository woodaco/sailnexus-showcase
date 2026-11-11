using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO representing a model configuration for an LLM server
/// </summary>
public class LlmServerModelConfigDto
{
    public int Id { get; set; }
    public int ServerId { get; set; }
    public string ModelName { get; set; } = string.Empty;
    public string ModelType { get; set; } = "Unknown";
    public string ListMode { get; set; } = "None";
    public bool IsEnabled { get; set; } = true;
    public int Priority { get; set; } = 10;
    public string? Notes { get; set; }

    // Per-model tuning overrides. Null = inherit the global
    // LlmConfiguration default at request time. These moved from
    // LlmServer in the model-level-tuning refactor.
    public int? ContextWindowOverride { get; set; }
    public int? NumPredictOverride { get; set; }
    public int? MaxTokensOverride { get; set; }
    public double? TemperatureOverride { get; set; }
    public int? TopKOverride { get; set; }
    public double? TopPOverride { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Request model for creating a new model configuration
/// </summary>
public class CreateModelConfigRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string ModelName { get; set; } = string.Empty;

    /// <summary>
    /// Model type: Unknown, TextGeneration, Embedding, Vision
    /// </summary>
    public string? ModelType { get; set; }

    /// <summary>
    /// List mode: None, Whitelist, Blacklist
    /// </summary>
    public string? ListMode { get; set; }

    /// <summary>
    /// Whether this model configuration is enabled
    /// </summary>
    public bool? IsEnabled { get; set; }

    /// <summary>
    /// Priority for model selection (lower = higher priority)
    /// </summary>
    [Range(1, 100)]
    public int? Priority { get; set; }

    /// <summary>
    /// Optional notes about this model configuration
    /// </summary>
    [StringLength(2000)]
    public string? Notes { get; set; }
}

/// <summary>
/// Request model for updating an existing model configuration
/// </summary>
public class UpdateModelConfigRequest
{
    [StringLength(200, MinimumLength = 1)]
    public string? ModelName { get; set; }

    /// <summary>
    /// Model type: Unknown, TextGeneration, Embedding, Vision
    /// </summary>
    public string? ModelType { get; set; }

    /// <summary>
    /// List mode: None, Whitelist, Blacklist
    /// </summary>
    public string? ListMode { get; set; }

    /// <summary>
    /// Whether this model configuration is enabled
    /// </summary>
    public bool? IsEnabled { get; set; }

    /// <summary>
    /// Priority for model selection (lower = higher priority)
    /// </summary>
    [Range(1, 100)]
    public int? Priority { get; set; }

    /// <summary>
    /// Optional notes about this model configuration
    /// </summary>
    [StringLength(2000)]
    public string? Notes { get; set; }
}

/// <summary>
/// Request model for syncing multiple models at once
/// </summary>
public class BulkModelConfigRequest
{
    /// <summary>
    /// List of model configurations to sync
    /// </summary>
    public List<CreateModelConfigRequest> Models { get; set; } = new();

    /// <summary>
    /// If true, remove model configs not in the list
    /// </summary>
    public bool RemoveUnlisted { get; set; } = false;
}

/// <summary>
/// Request model for updating server list mode settings
/// </summary>
public class UpdateServerListModeRequest
{
    /// <summary>
    /// When true, only whitelisted models can be used on this server
    /// </summary>
    public bool? UseModelWhitelist { get; set; }

    /// <summary>
    /// When true, blacklisted models are excluded from this server
    /// </summary>
    public bool? UseModelBlacklist { get; set; }
}

/// <summary>
/// Simplified model config DTO for Python service consumption
/// </summary>
public class ModelConfigForPythonDto
{
    public string ModelName { get; set; } = string.Empty;
    public int ModelType { get; set; }
    public int ListMode { get; set; }
    public bool IsEnabled { get; set; }
    public int Priority { get; set; }

    // Per-model tuning overrides — Python's server_config_resolver reads
    // these out of the server's modelConfigs list for the current request.
    public int? ContextWindowOverride { get; set; }
    public int? NumPredictOverride { get; set; }
    public int? MaxTokensOverride { get; set; }
    public double? TemperatureOverride { get; set; }
    public int? TopKOverride { get; set; }
    public double? TopPOverride { get; set; }
}

/// <summary>
/// Response from model sync operation
/// </summary>
public class ModelSyncResult
{
    public bool Success { get; set; }
    public int ModelsAdded { get; set; }
    public int ModelsUpdated { get; set; }
    public int ModelsRemoved { get; set; }
    public List<LlmServerModelConfigDto> Models { get; set; } = new();
    public string? Error { get; set; }
}
