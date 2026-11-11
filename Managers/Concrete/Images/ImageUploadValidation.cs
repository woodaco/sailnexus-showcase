namespace SailNexus.Managers.Concrete.Images;

/// <summary>
/// Static upload validation helpers shared between the listing and boat
/// upload paths. Lifted from the old <c>ImageManager</c> base partial as
/// part of the T-0688 image-trio split. Keeping these in one place so the
/// two image-upload entry points (boat + listing) can't drift on limits.
/// </summary>
internal static class ImageUploadValidation
{
    public const int MaxImagesPerUpload = 20;
    public const int MaxImageFileSizeBytes = 5 * 1024 * 1024; // 5MB

    public static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    public static void ValidateUploadBatch(List<IFormFile> images)
    {
        if (images == null || images.Count == 0) throw new ArgumentException("No images provided");
        if (images.Count > MaxImagesPerUpload)
            throw new ArgumentException($"Maximum {MaxImagesPerUpload} images allowed");
    }

    public static string ValidateUploadFile(IFormFile imageFile)
    {
        var extension = Path.GetExtension(imageFile.FileName).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(extension))
            throw new ArgumentException($"Invalid file type: {imageFile.FileName}");
        if (imageFile.Length > MaxImageFileSizeBytes)
            throw new ArgumentException($"File size too large: {imageFile.FileName}");
        return extension;
    }

    public static string ResolveMimeType(string extension) => extension switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "application/octet-stream"
    };
}
