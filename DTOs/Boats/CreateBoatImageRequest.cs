namespace SailNexus.DTOs.Boats;

public class CreateBoatImageRequest
{
    public required string Url { get; set; }
    public string? AltText { get; set; }
    public string? ImageType { get; set; }
    public int? DisplayOrder { get; set; }
}