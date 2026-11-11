#nullable enable
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Enrichment;

/// <summary>
/// Immutable data passed between enrichment stages. Stages produce a new
/// context via <see cref="With(IReadOnlyList{SailboatDataMatchDto})"/> etc.
/// </summary>
public sealed record EnrichmentContext
{
    public required int JobId { get; init; }
    public required EnrichmentScope Scope { get; init; }
    public required Boat WorkingBoat { get; init; }
    public BoatListing? WorkingListing { get; init; }
    public IReadOnlyList<SailboatDataMatchDto> Matches { get; init; } = Array.Empty<SailboatDataMatchDto>();
    public int? SelectedMatchId { get; init; }
    public SailboatDataSpecs? ResolvedSpecs { get; init; }
    public string? GeneratedDescription { get; init; }

    public EnrichmentContext With(IReadOnlyList<SailboatDataMatchDto> matches) =>
        this with { Matches = matches };

    public EnrichmentContext WithSelectedMatch(int matchId, SailboatDataSpecs specs) =>
        this with { SelectedMatchId = matchId, ResolvedSpecs = specs };

    public EnrichmentContext WithBoat(Boat boat) => this with { WorkingBoat = boat };

    public EnrichmentContext WithDescription(string description) =>
        this with { GeneratedDescription = description };
}
