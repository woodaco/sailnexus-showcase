namespace SailNexus.DTOs.Boats;

public class BoatComparisonDto
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal Price { get; set; }
    public decimal? LengthOverall { get; set; }
    public decimal? Beam { get; set; }
    public decimal? Draft { get; set; }
    public int? Displacement { get; set; }
    public string? Location { get; set; }
    public string? MainImageUrl { get; set; }
    public decimal? BlueWaterRating { get; set; }
    public decimal DealScore { get; set; }
    public string? HullMaterial { get; set; }
    public string? RigType { get; set; }
    public int? EngineHP { get; set; }
    public int? FuelCapacity { get; set; }
    public int? WaterCapacity { get; set; }
    public int? Berths { get; set; }
    public string? Source { get; set; }
    public string? SourceUrl { get; set; }
    public decimal EstimatedTravelCost { get; set; }
    public decimal TotalCostWithTravel { get; set; }
}