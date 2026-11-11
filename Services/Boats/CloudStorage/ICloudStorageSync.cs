namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Bulk sync + cleanup surface for the cloud-storage abstraction layer.
/// Lifted from the old <c>IImageStorageService</c> god-interface as part
/// of the T-0688 image-trio split.
/// </summary>
public interface ICloudStorageSync
{
    /// <summary>
    /// Syncs local processed images to cloud storage. No-op when the
    /// effective storage type is Local.
    /// </summary>
    Task<StorageSyncResult> SyncToCloudAsync();

    /// <summary>
    /// Purges orphaned objects (in storage but not referenced by any active
    /// ListingImage) and removes containers for inactive listings.
    /// </summary>
    Task<StorageCleanupResult> CleanupStorageAsync();
}
