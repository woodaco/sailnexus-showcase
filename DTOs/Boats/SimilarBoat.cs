namespace SailNexus.DTOs.Boats;

public class SimilarBoat
{
    public int BoatId { get; set; }
    public string Title { get; set; } = "";
    public decimal Price { get; set; }
    public decimal SimilarityScore { get; set; } // 0-100
    public List<string> SimilarityReasons { get; set; } = new();
    public decimal PriceDifference { get; set; }
    public string Recommendation { get; set; } = "";
}