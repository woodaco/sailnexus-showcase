namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Implementation of <see cref="IContentAddressableImageWriter"/>. Lifted
/// from <c>ContentAddressableImageStorage.Storage.cs</c>'s
/// <c>StoreImageAsync</c> as part of T-0688.
/// </summary>
public sealed class ContentAddressableImageWriter : IContentAddressableImageWriter
{
    private readonly IContentAddressablePaths _paths;
    private readonly ILogger<ContentAddressableImageWriter> _logger;

    public ContentAddressableImageWriter(
        IContentAddressablePaths paths,
        ILogger<ContentAddressableImageWriter> logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public async Task<ImageStorageResult> StoreImageAsync(byte[] imageBytes, string mimeType, string? sourceUrl = null)
    {
        var result = new ImageStorageResult { SourceUrl = sourceUrl };

        try
        {
            var contentHash = _paths.ComputeContentHash(imageBytes);
            result.ContentHash = contentHash;

            // Check for existing image (deduplication)
            var existingPath = await _paths.FindExistingImageAsync(contentHash);
            if (!string.IsNullOrEmpty(existingPath))
            {
                _logger.LogDebug("Image already exists (dedup): {Hash} -> {Path}", contentHash, existingPath);
                result.StoragePath = existingPath;
                result.IsDuplicate = true;
                result.Success = true;

                var fullPath = _paths.GetFullPath(existingPath);
                if (File.Exists(fullPath))
                {
                    var fileInfo = new FileInfo(fullPath);
                    result.SizeBytes = fileInfo.Length;
                    result.FileFormat = Path.GetExtension(existingPath).TrimStart('.').ToUpperInvariant();
                }

                return result;
            }

            // Determine file extension from MIME type
            var extension = ContentAddressablePathUtils.GetExtensionFromMimeType(mimeType);
            var storagePath = _paths.GetStoragePath(contentHash, extension);
            var fullFilePath = _paths.GetFullPath(storagePath);

            var directory = Path.GetDirectoryName(fullFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Write the file
            await File.WriteAllBytesAsync(fullFilePath, imageBytes);

            try
            {
                using var image = SixLabors.ImageSharp.Image.Load(imageBytes);
                result.Width = image.Width;
                result.Height = image.Height;
            }
            catch (Exception ex)
            {
                _logger.LogDebug("Could not read image dimensions: {Error}", ex.Message);
            }

            result.StoragePath = storagePath;
            result.SizeBytes = imageBytes.Length;
            result.FileFormat = extension.TrimStart('.').ToUpperInvariant();
            result.MimeType = mimeType;
            result.Success = true;

            _logger.LogInformation("Stored image: {Hash} -> {Path} ({Size} bytes)",
                contentHash, storagePath, imageBytes.Length);

            return result;
        }
        catch (Exception ex)
        {
            result.Error = $"Storage failed: {ex.Message}";
            _logger.LogError(ex, "Error storing image");
            return result;
        }
    }
}
