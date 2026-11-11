namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Narrow upload surface for the cloud-storage abstraction layer (Azure /
/// S3 / GCS / Local). Lifted from the old <c>IImageStorageService</c>
/// god-interface as part of the T-0688 image-trio split.
///
/// The only public consumer is <c>UserManager.UploadAvatarAsync</c>
/// (single-file profile avatar upload) plus
/// <see cref="ICloudStorageSync"/> for backfilling cloud copies of
/// locally-stored processed images.
/// </summary>
public interface ICloudImageUploader
{
    /// <summary>
    /// Uploads an image to the configured storage (local, Azure Blob, AWS S3, GCS).
    /// </summary>
    Task<ImageUploadResult> UploadImageAsync(string localPath, string containerName, string blobName);

    /// <summary>
    /// Uploads multiple images concurrently, bounded by
    /// <c>ImageProcessingConfiguration.MaxConcurrentUploads</c>.
    /// </summary>
    Task<List<ImageUploadResult>> UploadImagesAsync(Dictionary<string, (string containerName, string blobName)> uploads);
}
