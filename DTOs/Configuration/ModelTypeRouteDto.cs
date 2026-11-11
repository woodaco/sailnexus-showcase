using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Configuration;

public class ModelTypeRouteDto
{
    public int Id { get; set; }

    /// <summary>Model type: TextGeneration, Embedding, Vision</summary>
    public string ModelType { get; set; } = string.Empty;

    /// <summary>Target type: LocalServer or CloudProvider</summary>
    public string TargetType { get; set; } = string.Empty;

    // Local server details (when TargetType = LocalServer)
    public int? ServerId { get; set; }
    public string? ServerName { get; set; }
    public string? ServerUrl { get; set; }
    public string? ServerHealthStatus { get; set; }
    public bool? ServerIsEnabled { get; set; }

    // Cloud provider details (when TargetType = CloudProvider)
    public int? ProviderId { get; set; }
    public string? ProviderName { get; set; }
    public string? ProviderType { get; set; }
    public bool? ProviderIsEnabled { get; set; }

    /// <summary>Priority within the chain (1 = highest, tried first)</summary>
    public int Priority { get; set; }

    /// <summary>Whether this route entry is active</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Optional model to use at this route target. Null = use default.</summary>
    public string? ModelId { get; set; }
}

/// <summary>
/// Request to replace the entire routing chain for a model type
/// </summary>
public class UpdateModelTypeRoutesRequest
{
    /// <summary>Ordered list of route entries. Priority is assigned by list position (index + 1).</summary>
    public List<ModelTypeRouteEntry> Routes { get; set; } = new();
}

/// <summary>
/// A single entry in the route chain update request
/// </summary>
public class ModelTypeRouteEntry
{
    /// <summary>Target type: LocalServer or CloudProvider</summary>
    public string TargetType { get; set; } = string.Empty;

    /// <summary>Server ID (when TargetType = LocalServer)</summary>
    public int? ServerId { get; set; }

    /// <summary>Provider ID (when TargetType = CloudProvider)</summary>
    public int? ProviderId { get; set; }

    /// <summary>Whether this route entry is enabled (defaults to true)</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Model identifier to use at this target (required).</summary>
    [Required]
    public string ModelId { get; set; } = string.Empty;
}

/// <summary>
/// Simplified route DTO for Python service consumption (snake_case-friendly)
/// </summary>
public class ModelTypeRouteForPythonDto
{
    public int Id { get; set; }
    public string ModelType { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public int? ServerId { get; set; }
    public string? ServerUrl { get; set; }
    public int? ProviderId { get; set; }
    public int Priority { get; set; }
    public bool IsEnabled { get; set; }
    public string? ModelId { get; set; }
}
