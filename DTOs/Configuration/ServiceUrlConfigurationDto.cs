namespace SailNexus.DTOs.Configuration;

public class ServiceUrlConfigurationDto
{
    public int Id { get; set; }

    // Internal URLs (for Docker/Python service)
    public string QdrantUrl { get; set; } = string.Empty;
    public string FlareSolverrUrl { get; set; } = string.Empty;
    public string BackendUrl { get; set; } = string.Empty;
    public string RedisUrl { get; set; } = string.Empty;

    // External URLs (for ASP.NET/host machine)
    public string QdrantUrlExternal { get; set; } = string.Empty;
    public string FlareSolverrUrlExternal { get; set; } = string.Empty;
    public string RedisUrlExternal { get; set; } = string.Empty;

    // Service enable flags
    public bool QdrantEnabled { get; set; }
    public bool FlareSolverrEnabled { get; set; }
    public bool RedisEnabled { get; set; }

    // Timeout settings
    public int ConnectionTimeoutSeconds { get; set; }
    public int ReadTimeoutSeconds { get; set; }

    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class UpdateServiceUrlConfigurationRequest
{
    // Internal URLs (for Docker/Python service)
    public string? QdrantUrl { get; set; }
    public string? FlareSolverrUrl { get; set; }
    public string? BackendUrl { get; set; }
    public string? RedisUrl { get; set; }

    // External URLs (for ASP.NET/host machine)
    public string? QdrantUrlExternal { get; set; }
    public string? FlareSolverrUrlExternal { get; set; }
    public string? RedisUrlExternal { get; set; }

    // Service enable flags
    public bool? QdrantEnabled { get; set; }
    public bool? FlareSolverrEnabled { get; set; }
    public bool? RedisEnabled { get; set; }

    // Timeout settings
    public int? ConnectionTimeoutSeconds { get; set; }
    public int? ReadTimeoutSeconds { get; set; }
}
