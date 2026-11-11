namespace SailNexus.DTOs.Boats;

/// <summary>
/// Request DTO for creating a new boat model
/// </summary>
public class CreateBoatRequest
{
    public required string Make { get; set; }
    public required string Model { get; set; }

    // Optional specifications
    public int? YearIntroduced { get; set; }
    public int? YearDiscontinued { get; set; }
    public decimal? LengthOverall { get; set; }
    public decimal? LengthWaterline { get; set; }
    public decimal? Beam { get; set; }
    public decimal? Draft { get; set; }
    public decimal? Displacement { get; set; }
    public decimal? Ballast { get; set; }
    public string? BallastType { get; set; }
    public decimal? SailArea { get; set; }
    public string? HullTypeDetailed { get; set; }
    public string? RiggingTypeDetailed { get; set; }
    public string? Designer { get; set; }
    public string? Builder { get; set; }
    public string? Category { get; set; }
}