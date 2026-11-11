using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Implementation of <see cref="IContentAddressableImageAdmin"/>. Lifted
/// from <c>ContentAddressableImageStorage.AdminAndStats.cs</c> as part of
/// T-0688.
/// </summary>
public sealed class ContentAddressableImageAdmin : IContentAddressableImageAdmin
{
    private readonly IContentAddressablePaths _paths;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ContentAddressableImageAdmin> _logger;

    public ContentAddressableImageAdmin(
        IContentAddressablePaths paths,
        SailboatNexusContext context,
        ILogger<ContentAddressableImageAdmin> logger)
    {
        _paths = paths;
        _context = context;
        _logger = logger;
    }

    public async Task<bool> DeleteImageAsync(string contentHash)
    {
        try
        {
            // Check if any other ListingImages reference this hash
            var referenceCount = await _context.ListingImages
                .CountAsync(li => li.ContentHash == contentHash);

            if (referenceCount > 1)
            {
                _logger.LogDebug("Image {Hash} still has {Count} references, not deleting file",
                    contentHash, referenceCount);
                return true;
            }

            var originalPath = await _paths.FindExistingImageAsync(contentHash);
            if (string.IsNullOrEmpty(originalPath))
            {
                return true; // Already deleted
            }

            var directory = Path.GetDirectoryName(_paths.GetFullPath(originalPath));
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                return true;
            }

            var filesToDelete = Directory.GetFiles(directory, $"{contentHash}*");
            foreach (var file in filesToDelete)
            {
                try
                {
                    File.Delete(file);
                    _logger.LogDebug("Deleted image file: {Path}", file);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to delete image file: {Path}", file);
                }
            }

            // Clean up empty directories up to the storage root
            ContentAddressablePathUtils.CleanupEmptyDirectories(directory, _paths.BasePath, _logger);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting image: {Hash}", contentHash);
            return false;
        }
    }

    public async Task<ImageStorageStats> GetStorageStatsAsync()
    {
        var stats = new ImageStorageStats();

        try
        {
            if (Directory.Exists(_paths.BasePath))
            {
                var files = Directory.GetFiles(_paths.BasePath, "*.*", SearchOption.AllDirectories);
                stats.TotalFiles = files.Length;
                stats.TotalSizeBytes = files.Sum(f => new FileInfo(f).Length);
            }

            stats.TotalImagesInDb = await _context.ListingImages.CountAsync();
            stats.StoredImagesInDb = await _context.ListingImages.CountAsync(li => li.IsStored);
            stats.UniqueHashes = await _context.ListingImages
                .Where(li => li.ContentHash != null)
                .Select(li => li.ContentHash)
                .Distinct()
                .CountAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting storage stats");
        }

        return stats;
    }
}
