namespace SailNexus.DTOs.Boats;

public class FavoriteAlertResponse
{
    public bool Success { get; set; }
    public int? AlertId { get; set; }
    public string? Message { get; set; }
}

public class AllFavoritesAlertRequest
{
    public decimal? SimilarityThreshold { get; set; }
}
