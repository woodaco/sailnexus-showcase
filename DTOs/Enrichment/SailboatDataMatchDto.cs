#nullable enable
namespace SailNexus.DTOs.Enrichment;

public sealed record SailboatDataMatchDto(
    int Id,
    string CanonicalName,
    string SourceUrl,
    string SourceSlug,
    double Confidence,
    int Rank,
    SailboatDataSpecs Specs,
    int? DomCaptureId);
