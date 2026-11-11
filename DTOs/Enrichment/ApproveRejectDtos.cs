#nullable enable
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Enrichment;

public sealed record ApproveEnrichmentMatchRequest([Required] int MatchId, string? Notes);

public sealed record RejectEnrichmentJobRequest([Required, MaxLength(2000)] string Reason);
