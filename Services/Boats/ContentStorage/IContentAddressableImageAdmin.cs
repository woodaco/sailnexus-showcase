namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Admin / stats surface for the content-addressable image store. Lifted
/// from the old <c>IContentAddressableImageStorage</c> god-interface as
/// part of the T-0688 image-trio split.
///
/// Consumed by <c>ImagesController</c> (storage stats card),
/// <c>SystemJobExecutorService.ExecuteImageMaintenanceJobAsync</c> (stats
/// logging), and any future delete-by-hash callers.
/// </summary>
public interface IContentAddressableImageAdmin
{
    Task<bool> DeleteImageAsync(string contentHash);
    Task<ImageStorageStats> GetStorageStatsAsync();
}
