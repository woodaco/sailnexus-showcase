namespace SailNexus.DTOs.Boats;

/// <summary>
/// Request DTO for updating an existing boat model
/// </summary>
public class UpdateBoatRequest
{
    public string? Make { get; set; }
    public string? Model { get; set; }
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
    public bool? IsActive { get; set; }
}