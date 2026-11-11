namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Narrow read-side surface for the cloud-storage abstraction layer.
/// Lifted from the old <c>IImageStorageService</c> god-interface as part
/// of the T-0688 image-trio split. Consumed by <see cref="ICloudStorageSync"/>
/// to skip re-uploads of objects that already exist remotely.
/// </summary>
public interface ICloudImageReader
{
    Task<string?> GetImageUrlAsync(string containerName, string blobName);
    Task<string?> GetCdnUrlAsync(string containerName, string blobName);
    Task<bool> ImageExistsAsync(string containerName, string blobName);
}
