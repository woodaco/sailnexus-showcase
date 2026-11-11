#nullable enable
using SailNexus.Models.Enrichment;

namespace SailNexus.DTOs.Enrichment;

public sealed record EnrichmentJobFilter(
    EnrichmentScope? Scope = null,
    EnrichmentStatus? Status = null,
    ModerationStatus? Moderation = null,
    int? BoatId = null,
    int? BoatListingId = null,
    DateTime? From = null,
    DateTime? To = null,
    int Page = 1,
    int PageSize = 50);
