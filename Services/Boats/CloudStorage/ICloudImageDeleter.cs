namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Narrow delete surface for the cloud-storage abstraction layer. Lifted
/// from the old <c>IImageStorageService</c> god-interface as part of the
/// T-0688 image-trio split. Consumed by <see cref="ICloudStorageSync"/>
/// during orphan cleanup.
/// </summary>
public interface ICloudImageDeleter
{
    Task<bool> DeleteImageAsync(string containerName, string blobName);
}
