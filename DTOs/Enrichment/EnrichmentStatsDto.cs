#nullable enable
using SailNexus.Models.Enrichment;

namespace SailNexus.DTOs.Enrichment;

public sealed record EnrichmentStatsDto(
    DateTime From,
    DateTime To,
    int TotalJobs,
    IReadOnlyDictionary<EnrichmentStatus, int> ByStatus,
    IReadOnlyDictionary<EnrichmentScope, int> ByScope,
    double SuccessRate,
    double AverageDurationSeconds,
    int DeadLetterCount);
