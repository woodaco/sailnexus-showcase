using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Models.Configuration;

namespace SailNexus.Models.ModelLab;

/// <summary>
/// One model's extraction outcome within a <see cref="ModelComparisonRun"/>.
/// Contains extracted data, field-by-field scoring against ground truth,
/// and telemetry (tokens, latency, cost).
/// </summary>
public class ModelComparisonResult
{
    [Key]
    public int Id { get; set; }

    public int RunId { get; set; }

    /// <summary>FK to <see cref="LlmProvider"/>; nullable for pure local models.</summary>
    public int? LlmProviderId { get; set; }

    /// <summary>FK to <see cref="LlmServer"/>; nullable for cloud providers.</summary>
    public int? LlmServerId { get; set; }

    /// <summary>Model identifier as requested (e.g., "qwen3-30b-a3b-mlx").</summary>
    [Required]
    [MaxLength(200)]
    public string ModelId { get; set; } = default!;

    /// <summary>
    /// Display label override (e.g., "Qwen3 30B — local"). Falls back
    /// to ModelId in the UI when null.
    /// </summary>
    [MaxLength(200)]
    public string? Label { get; set; }

    /// <summary>Display order in the comparison grid.</summary>
    public int Ordinal { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    /// <summary>End-to-end wall-clock duration for this model.</summary>
    public int? DurationMs { get; set; }

    /// <summary>Just the transport.chat() call, excluding queue wait.</summary>
    public int? LlmLatencyMs { get; set; }

    /// <summary>
    /// Time spent waiting for a balancer slot. Non-zero when this
    /// model shared a local server with another selected model —
    /// surfaces balancer queueing as a distinct metric in the UI.
    /// </summary>
    public int? QueueWaitMs { get; set; }

    /// <summary>Full extracted field dict from the LLM — JSON.</summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ExtractedDataJson { get; set; }

    /// <summary>Per-field match matrix — JSON array of FieldScore.</summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? FieldScoresJson { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? OverallAccuracyPct { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? CriticalAccuracyPct { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? CompletenessPct { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? WeightedAccuracyPct { get; set; }

    [Column(TypeName = "decimal(5,4)")]
    public decimal? QualityScore { get; set; }

    public bool JsonValidity { get; set; } = true;

    [MaxLength(1000)]
    public string? Error { get; set; }

    /// <summary>
    /// Classified error kind for UI rendering:
    /// budget_exceeded | llm_call_failed | llm_call_raised |
    /// empty_response | pipeline_raised.
    /// </summary>
    [MaxLength(50)]
    public string? ErrorKind { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? RawLlmResponseJson { get; set; }

    /// <summary>
    /// Optional cross-reference to the audit-ledger <see cref="LlmUsageRecord"/>
    /// this model run produced. Lets cost dashboards join through to
    /// Model Lab runs without denormalizing cost data.
    /// </summary>
    public long? LlmUsageRecordId { get; set; }

    // ── Navigation ──

    [ForeignKey(nameof(RunId))]
    public virtual ModelComparisonRun Run { get; set; } = default!;

    [ForeignKey(nameof(LlmProviderId))]
    public virtual LlmProvider? LlmProvider { get; set; }

    [ForeignKey(nameof(LlmServerId))]
    public virtual LlmServer? LlmServer { get; set; }

    [ForeignKey(nameof(LlmUsageRecordId))]
    public virtual LlmUsageRecord? LlmUsageRecord { get; set; }
}
