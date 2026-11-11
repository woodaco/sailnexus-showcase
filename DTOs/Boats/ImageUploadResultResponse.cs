namespace SailNexus.DTOs.Boats;

public class ImageUploadResultResponse
{
    public int UploadedImages { get; set; }
    public int FailedUploads { get; set; }
    public long TotalBytesUploaded { get; set; }
}