namespace SailNexus.DTOs.Boats;

public class PersonalizedRecommendation
{
    public int BoatId { get; set; }
    public float Score { get; set; }
    public string Reason { get; set; } = "";
    public string ConfidenceLevel { get; set; } = "";
    public BoatListingDto? Boat { get; set; }
}