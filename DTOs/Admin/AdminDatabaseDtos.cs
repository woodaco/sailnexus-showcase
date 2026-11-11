namespace SailNexus.DTOs.Admin;

/// <summary>
/// Environment information for the admin database operations
/// </summary>
public class EnvironmentInfoDto
{
    public string Environment { get; set; } = string.Empty;
    public bool IsDevelopment { get; set; }
    public bool IsProduction { get; set; }
    public bool DestructiveOperationsAllowed { get; set; }
    public DataStoreStatusDto DataStores { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Status of all data stores (Python service, Redis, Qdrant)
/// </summary>
public class DataStoreStatusDto
{
    public bool PythonServiceConnected { get; set; }
    public string? PythonServiceError { get; set; }
    public string? PythonServiceHealthStatus { get; set; }
    public RedisStatusDto? Redis { get; set; }
    public QdrantStatusDto? Qdrant { get; set; }
}

/// <summary>
/// Redis connection and statistics status
/// </summary>
public class RedisStatusDto
{
    public bool Connected { get; set; }
    public long KeysCount { get; set; }
    public string UsedMemory { get; set; } = string.Empty;
    public string Version { get; set; } = "unknown";
    public string? Error { get; set; }
}

/// <summary>
/// Qdrant vector database status
/// </summary>
public class QdrantStatusDto
{
    public bool Connected { get; set; }
    public Dictionary<string, QdrantCollectionStatusDto> Collections { get; set; } = new();
    public long TotalPoints { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Status of a single Qdrant collection
/// </summary>
public class QdrantCollectionStatusDto
{
    public long PointsCount { get; set; }
    public string Status { get; set; } = "unknown";
}

/// <summary>
/// Result of a database reset operation
/// </summary>
public class DatabaseResetResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public Dictionary<string, ResetComponentResultDto> Details { get; set; } = new();
}

/// <summary>
/// Result of resetting a single component
/// </summary>
public class ResetComponentResultDto
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Result of boat reseed operation
/// </summary>
public class BoatReseedResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public Dictionary<string, int> ClearedCounts { get; set; } = new();
    public int NewBoatCount { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// database status for admin dashboard
/// </summary>
public class DatabaseStatusDto
{
    // Fields for DatabaseStatus component
    public int TotalListings { get; set; }
    public int ActiveListings { get; set; }
    public int ListingsToday { get; set; }
    public decimal AvgPrice { get; set; }
    public NewestListingDto? NewestListing { get; set; }

    // Main database details
    public MainDatabaseStatusDto MainDatabase { get; set; } = new();

    // Identity database details
    public IdentityDatabaseStatusDto IdentityDatabase { get; set; } = new();

    // Semantic intelligence
    public SemanticIntelligenceStatusDto SemanticIntelligence { get; set; } = new();

    // Alerts
    public AlertsStatusDto Alerts { get; set; } = new();

    // Scraper activity
    public ScraperActivityStatusDto ScraperActivity { get; set; } = new();

    // Enrichment pipeline
    public EnrichmentStatusDto Enrichment { get; set; } = new();

    // Data quality
    public DataQualityStatusDto DataQuality { get; set; } = new();

    // Analytics
    public AnalyticsStatusDto Analytics { get; set; } = new();

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class NewestListingDto
{
    public string Title { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class MainDatabaseStatusDto
{
    public bool Exists { get; set; }
    public int Boats { get; set; }
    public int Favorites { get; set; }
    public int Scrapers { get; set; }
    public int Images { get; set; }
    public int PriceHistory { get; set; }
}

public class IdentityDatabaseStatusDto
{
    public bool Exists { get; set; }
    public int Users { get; set; }
}

public class SemanticIntelligenceStatusDto
{
    public int AnalysisResults { get; set; }
    public int Clusters { get; set; }
}

public class AlertsStatusDto
{
    public int ActivePriceAlerts { get; set; }
}

public class ScraperActivityStatusDto
{
    public int RunsLast24h { get; set; }
    public int ActivityLogs { get; set; }
}

public class EnrichmentStatusDto
{
    public int Pending { get; set; }
    public int Completed { get; set; }
}

public class DataQualityStatusDto
{
    public int Issues { get; set; }
}

public class AnalyticsStatusDto
{
    public int ApiUsageLogs { get; set; }
    public int SearchActivities { get; set; }
}

/// <summary>
/// Result of clearing data operation (analytics, scraper data, etc.)
/// </summary>
public class ClearResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public Dictionary<string, int> ClearedCounts { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Result of Python service clear operations
/// </summary>
public class PythonServiceClearResultDto
{
    public bool Success { get; set; }
    public string? Details { get; set; }
    public string? Error { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Result of Redis cache clear operation
/// </summary>
public class RedisClearResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public Dictionary<string, ResetComponentResultDto> Details { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Post-reset verification snapshot — counts from every data store so the UI
/// can prove the clear actually emptied things.
/// </summary>
public class VerifyCleanResultDto
{
    public bool IsClean { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public long RedisKeyCount { get; set; }
    public int QdrantCollectionCount { get; set; }
    public long QdrantTotalPoints { get; set; }
    public int SqlBoats { get; set; }
    public int SqlScrapers { get; set; }
    public int SqlFavorites { get; set; }
    public int SqlUsers { get; set; }
    public List<string> NonEmptyReasons { get; set; } = new();
}

/// <summary>
/// Result of triggering geocoding operation
/// </summary>
public class GeocodingTriggerResultDto
{
    public string Message { get; set; } = string.Empty;
    public int ListingsNeedingCoordinates { get; set; }
    public int BatchSize { get; set; }
}

/// <summary>
/// Generic "operation done" payload returned by the admin database controller
/// for clears and updates that don't produce a richer typed result. SPA
/// consumers read <c>Message</c>, <c>Timestamp</c>, and optional
/// <c>Details</c>.
/// </summary>
public sealed record AdminOperationResultDto(
    string Message,
    DateTime Timestamp,
    Dictionary<string, ResetComponentResultDto>? Details = null);

/// <summary>
/// Result of the <c>update-scraper-configs</c> admin operation.
/// </summary>
public sealed record UpdateScraperConfigsResultDto(
    string Message,
    int ScrapersUpdated,
    DateTime Timestamp);
