#nullable enable
using System.ComponentModel.DataAnnotations;
using SailNexus.Models.Enrichment;

namespace SailNexus.DTOs.Enrichment;

public sealed record StartEnrichmentRunRequest(
    EnrichmentScope Scope,
    string? Make,
    string? Model,
    int? Year,
    int? BoatId,
    int? BoatListingId,
    EnrichmentPriority Priority = EnrichmentPriority.Normal,
    bool ForceRefresh = false);
