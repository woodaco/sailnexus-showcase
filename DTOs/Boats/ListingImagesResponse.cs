namespace SailNexus.DTOs.Boats;

public class ListingImagesResponse
{
    public int ListingId { get; set; }
    public string ListingTitle { get; set; } = string.Empty;
    public List<ListingImageResponse> Images { get; set; } = new();
    public int TotalImages { get; set; }
    public int ProcessedImages { get; set; }
    public int FailedImages { get; set; }
    public DateTime? LastProcessedDate { get; set; }
    public string ProcessingStatus { get; set; } = string.Empty;
}