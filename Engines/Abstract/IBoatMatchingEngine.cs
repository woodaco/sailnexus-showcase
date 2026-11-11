using SailNexus.Models.Listings;

namespace SailNexus.Engines.Abstract;

/// <summary>
/// Matches scraped boat data against existing <see cref="Boat"/> entities
/// (production, designer, and custom boats). Pure business logic — callers
/// must fetch and supply the candidate data.
/// </summary>
public interface IBoatMatchingEngine
{
    /// <summary>Finds the best matching boat across all matching stages.</summary>
    BoatMatchingResult FindBestMatch(BoatMatchingInput input, BoatMatchingCandidateData candidateData);

    /// <summary>Cleans typos, expands abbreviations, and applies unit conversions.</summary>
    BoatMatchingInput NormalizeBoatData(BoatMatchingInput input);

    /// <summary>Exact Make/Model/LOA matches, with known alias expansion.</summary>
    List<BoatMatchCandidate> FindExactMatches(BoatMatchingInput input, IReadOnlyList<Boat> boats);

    /// <summary>Handles typos, abbreviations, and string variations.</summary>
    List<BoatMatchCandidate> FindFuzzyMatches(BoatMatchingInput input, IReadOnlyList<Boat> boats);

    List<BoatMatchCandidate> FindDesignerMatches(BoatMatchingInput input, IReadOnlyList<Boat> boats);

    /// <summary>Matches on LOA, beam, displacement, and year range.</summary>
    List<BoatMatchCandidate> FindSpecificationMatches(BoatMatchingInput input, IReadOnlyList<Boat> boats);

    /// <returns>Confidence score between 0.0 and 1.0.</returns>
    decimal CalculateConfidenceScore(BoatMatchingInput input, Boat candidate, BoatMatchingMethod matchMethod);

    /// <summary>
    /// Constructs a new <see cref="Boat"/> from the input without persisting it. The
    /// caller (manager layer) is responsible for duplicate checks and writes.
    /// </summary>
    /// <param name="qualityScore">Defaults to 0.6 for auto-created boats.</param>
    Boat BuildNewBoat(BoatMatchingInput input, decimal qualityScore = 0.6m);

    bool IsLikelyCustomBoat(BoatMatchingInput input);
}

/// <summary>
/// Pre-fetched candidate boat data for each matching stage. Populated by
/// the caller (manager/service) from the repository and handed to the
/// engine for pure matching logic.
/// </summary>
public class BoatMatchingCandidateData
{
    public IReadOnlyList<Boat> ExactMatchBoats { get; set; } = Array.Empty<Boat>();
    public IReadOnlyList<Boat> FuzzyMatchBoats { get; set; } = Array.Empty<Boat>();
    public IReadOnlyList<Boat> DesignerMatchBoats { get; set; } = Array.Empty<Boat>();
    public IReadOnlyList<Boat> SpecificationMatchBoats { get; set; } = Array.Empty<Boat>();
}

public class BoatMatchingInput
{
    public required string Make { get; set; }
    public required string Model { get; set; }
    public int? Year { get; set; }
    public decimal? LengthOverall { get; set; }
    public decimal? Beam { get; set; }
    public decimal? Draft { get; set; }
    public decimal? Displacement { get; set; }
    public string? Designer { get; set; }
    public string? Builder { get; set; }
    public string? HullMaterial { get; set; }
    public string? RigType { get; set; }
    public string? KeelType { get; set; }
    public string? Description { get; set; }
    public string? SourceUrl { get; set; }
    public string? Source { get; set; }

    // Enhanced specs for better matching
    public decimal? LengthWaterline { get; set; }
    public decimal? Ballast { get; set; }
    public decimal? SailAreaTotal { get; set; }
    public decimal? SailAreaReported { get; set; }
    public string? HullTypeDetailed { get; set; }
    public string? RiggingTypeDetailed { get; set; }
    public string? ConstructionMethod { get; set; }
    public string? BallastType { get; set; }
    public int? YearIntroduced { get; set; }
    public int? YearDiscontinued { get; set; }
    public int? UnitsBuilt { get; set; }
    public string? BuilderHistory { get; set; }
    public string? DesignerFull { get; set; }
    public string? ClassApprovals { get; set; }
    public string? LastKnownBuilder { get; set; }
    public string? AssociationLinks { get; set; }
    public string? HistoricalNotes { get; set; }

    // Performance calculations
    public decimal? ComfortRatio { get; set; }
    public decimal? CapsizeScreeningFormula { get; set; }
    public decimal? BalanceDisplacementRatio { get; set; }
    public decimal? DisplacementLengthRatio { get; set; }
    public decimal? SailAreaDisplacementRatio { get; set; }
    public decimal? HullSpeed { get; set; }
    public decimal? PoundsPerInchImmersion { get; set; }

    // Original raw values before normalization (audit)
    public string? OriginalMake { get; set; }
    public string? OriginalModel { get; set; }
}

public class BoatMatchingResult
{
    public Boat? MatchedBoat { get; set; }
    public decimal ConfidenceScore { get; set; }
    public BoatMatchingMethod MatchMethod { get; set; }
    public string? MatchReason { get; set; }
    public List<BoatMatchCandidate> AlternativeCandidates { get; set; } = new();
    public bool RequiresManualReview { get; set; }
    public string? Notes { get; set; }
    public bool IsCustomBoat { get; set; }
}

public class BoatMatchCandidate
{
    public required Boat Boat { get; set; }
    public decimal ConfidenceScore { get; set; }
    public BoatMatchingMethod MatchMethod { get; set; }
    public Dictionary<string, decimal> ScoreBreakdown { get; set; } = new();
    public string? MatchReason { get; set; }
}

public enum BoatMatchingMethod
{
    ExactMatch,
    AliasMatch,
    FuzzyMatch,
    PhoneticMatch,
    DesignerMatch,
    SpecificationMatch,
    HybridMatch,
    CustomCreated,
    ManualReview,
    NoMatch
}
