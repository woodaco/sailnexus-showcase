namespace SailNexus.DTOs.Boats;

public class BulkProcessImagesRequest
{
    public List<int> ListingIds { get; set; } = new();
    public bool ForceReprocess { get; set; }
    public bool DownloadOnly { get; set; }
    public bool ProcessOnly { get; set; }
    public int MaxConcurrent { get; set; } = 5;
}