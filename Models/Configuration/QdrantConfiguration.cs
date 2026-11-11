namespace SailNexus.Models.Configuration;

/// <summary>
/// Circuit breaker and operation-timeout knobs for Qdrant vector database
/// calls from the Python scraper. Replaces the hardcoded
/// <c>failure_threshold=5, recovery_timeout=60, QDRANT_OPERATION_TIMEOUT=30</c>
/// that previously lived in
/// <c>scraper_service/integrations/qdrant_integration_service.py</c>.
///
/// Consumed by the Python side as <c>config.schema.QdrantConfigSchema</c>.
/// Ships over the bootstrap wire as <c>qdrant</c>.
/// </summary>
public class QdrantConfiguration
{
    public int Id { get; set; }

    /// <summary>Consecutive Qdrant failures before the circuit opens. Default: 5.</summary>
    public int FailureThreshold { get; set; } = 5;

    /// <summary>Seconds the circuit stays open before a half-open probe. Default: 60s.</summary>
    public double RecoveryTimeout { get; set; } = 60.0;

    /// <summary>Per-operation timeout in seconds. Default: 30s, matches original QDRANT_OPERATION_TIMEOUT.</summary>
    public double OperationTimeout { get; set; } = 30.0;

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
