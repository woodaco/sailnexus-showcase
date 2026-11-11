namespace SailNexus.DTOs.Boats;

public class ImageDto
{
    public int Id { get; set; }
    public string? Url { get; set; }
    public string? Caption { get; set; }
    public string? ImageType { get; set; }
    public bool IsPrimary { get; set; }
    public int DisplayOrder { get; set; }
}