namespace SailNexus.DTOs.Boats;

public class ListingImageResponse
{
    public int Id { get; set; }
    public string? Url { get; set; }
    public string? AltText { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public long? SizeInBytes { get; set; }
    public bool IsPrimary { get; set; }
    public int DisplayOrder { get; set; }
    public DateTime LastUpdatedDate { get; set; }
    public ProcessedImageUrlsResponse? ProcessedSizes { get; set; }
}