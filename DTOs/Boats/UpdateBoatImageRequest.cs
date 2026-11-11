namespace SailNexus.DTOs.Boats;

public class UpdateBoatImageRequest
{
    public string? AltText { get; set; }
    public string? ImageType { get; set; }
    public int? DisplayOrder { get; set; }
    public bool? IsPrimary { get; set; }
}