namespace SailNexus.DTOs.Boats;

public class ImageRetryResponse
{
    public int ImagesCleared { get; set; }
    public int ListingsQueued { get; set; }
    public string Message { get; set; } = string.Empty;
}
