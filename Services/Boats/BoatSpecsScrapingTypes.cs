namespace SailNexus.Services.Boats;

/// <summary>
/// Result of a boat-specifications scraping run against one or more sources.
/// </summary>
public class BoatSpecsScrapingResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public DateTime ScrapedAt { get; set; }
    public BoatSpecsData? Data { get; set; }
    public List<string> Warnings { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Structured boat-specifications data returned by the LLM extraction.
/// </summary>
public class BoatSpecsData
{
    public string Make { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int? YearIntroduced { get; set; }
    public int? YearDiscontinued { get; set; }
    public decimal? LengthOverall { get; set; }
    public decimal? LengthWaterline { get; set; }
    public decimal? Beam { get; set; }
    public decimal? Draft { get; set; }
    public decimal? DraftMinimum { get; set; }
    public decimal? DraftMaximum { get; set; }
    public decimal? Displacement { get; set; }
    public decimal? Ballast { get; set; }
    public string? BallastType { get; set; }
    public decimal? SailArea { get; set; }
    public decimal? SailAreaReported { get; set; }
    public decimal? MastHeight { get; set; }
    public string? HullTypeDetailed { get; set; }
    public string? RiggingTypeDetailed { get; set; }
    public string? ConstructionMethod { get; set; }
    public string? KeelType { get; set; }
    public string? Designer { get; set; }
    public string? DesignerFull { get; set; }
    public string? Builder { get; set; }
    public string? BuilderHistory { get; set; }
    public decimal? ComfortRatio { get; set; }
    public decimal? CapsizeScreeningFormula { get; set; }
    public decimal? DisplacementLengthRatio { get; set; }
    public decimal? SailAreaDisplacementRatio { get; set; }
    public decimal? HullSpeed { get; set; }
    public int? Cabins { get; set; }
    public int? Berths { get; set; }
    public int? Heads { get; set; }
    public int? Showers { get; set; }
    public string? GalleyType { get; set; }
    public string? Engine { get; set; }
    public int? EngineHP { get; set; }
    public decimal? FuelCapacity { get; set; }
    public decimal? WaterCapacity { get; set; }
    public decimal? HoldingCapacity { get; set; }
    public string? HistoricalNotes { get; set; }
    public int? UnitsBuilt { get; set; }
    public string? Category { get; set; }
    public List<string> Images { get; set; } = new();
    public Dictionary<string, object> AdditionalData { get; set; } = new();
}

/// <summary>
/// Per-field + overall validation result for scraped boat-specs data.
/// </summary>
public class ScrapingValidationResult
{
    public bool IsValid { get; set; }
    public decimal ConfidenceScore { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public Dictionary<string, FieldValidationDetails> FieldValidation { get; set; } = new();
}

/// <summary>
/// One field's validation outcome inside a <see cref="ScrapingValidationResult"/>.
/// </summary>
public class FieldValidationDetails
{
    public string FieldName { get; set; } = string.Empty;
    public object? ScrapedValue { get; set; }
    public object? ExistingValue { get; set; }
    public bool IsConflicting { get; set; }
    public decimal ConfidenceScore { get; set; }
    public string ValidationMessage { get; set; } = string.Empty;
}

/// <summary>
/// Status snapshot for one scraping job — Pending / Running / Completed /
/// Failed / Cancelled / Unknown.
/// </summary>
public class ScrapingJobProgressDto
{
    public int JobId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public decimal ProgressPercentage { get; set; }
    public string? ErrorMessage { get; set; }
    public BoatSpecsScrapingResult? Result { get; set; }
    public Dictionary<string, object> Metadata { get; set; } = new();
}
