using Amazon.S3.Model;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Implementation of <see cref="ICloudStorageSync"/>. Lifted from
/// <c>ImageStorageService.SyncAndCleanup.cs</c> (sync + cleanup orchestration)
/// and <c>ImageStorageService.ProviderHelpers.cs</c> (FindOrphanedImagesAsync,
/// CleanupInactiveListingContainers) as part of T-0688.
/// </summary>
public sealed class CloudStorageSync : ICloudStorageSync
{
    private readonly SailboatNexusContext _context;
    private readonly ICloudStorageProviderClients _clients;
    private readonly ICloudImageUploader _uploader;
    private readonly ICloudImageReader _reader;
    private readonly ICloudImageDeleter _deleter;
    private readonly ILogger<CloudStorageSync> _logger;

    public CloudStorageSync(
        SailboatNexusContext context,
        ICloudStorageProviderClients clients,
        ICloudImageUploader uploader,
        ICloudImageReader reader,
        ICloudImageDeleter deleter,
        ILogger<CloudStorageSync> logger)
    {
        _context = context;
        _clients = clients;
        _uploader = uploader;
        _reader = reader;
        _deleter = deleter;
        _logger = logger;
    }

    public async Task<StorageSyncResult> SyncToCloudAsync()
    {
        var result = new StorageSyncResult();
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var config = await _clients.GetConfigAsync();

        try
        {
            if (config.StorageType.Equals("Local", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogInformation("Cloud storage not configured, skipping sync");
                return result;
            }

            _logger.LogInformation("Starting sync to cloud storage ({StorageType})", config.StorageType);

            var images = await _context.ListingImages
                .Where(img => !string.IsNullOrEmpty(img.StoragePath) && img.IsActive)
                .ToListAsync();

            var syncTasks = images.Select(async image =>
            {
                if (string.IsNullOrEmpty(image.StoragePath) || !File.Exists(image.StoragePath))
                {
                    return (success: false, error: "Local file not found", bytes: 0L);
                }

                var containerName = $"listing-{image.BoatListingId}";
                var blobName = $"image-{image.Id}{Path.GetExtension(image.StoragePath)}";

                if (await _reader.ImageExistsAsync(containerName, blobName))
                {
                    return (success: true, error: string.Empty, bytes: 0L);
                }

                var uploadResult = await _uploader.UploadImageAsync(image.StoragePath, containerName, blobName);
                return (
                    success: uploadResult.Success,
                    error: uploadResult.Error ?? string.Empty,
                    bytes: uploadResult.FileSizeBytes
                );
            });

            var syncResults = await Task.WhenAll(syncTasks);

            foreach (var (success, error, bytes) in syncResults)
            {
                if (success)
                {
                    if (bytes > 0)
                    {
                        result.UploadedFiles++;
                        result.TotalBytesTransferred += bytes;
                    }
                    else
                    {
                        result.SkippedFiles++;
                    }
                }
                else
                {
                    result.FailedFiles++;
                    if (!string.IsNullOrEmpty(error))
                    {
                        result.Errors.Add(error);
                    }
                }
            }

            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;

            _logger.LogInformation("Cloud sync completed: {Uploaded} uploaded, {Skipped} skipped, {Failed} failed, " +
                                   "{Bytes} bytes transferred in {Duration}ms",
                result.UploadedFiles, result.SkippedFiles, result.FailedFiles,
                result.TotalBytesTransferred, result.Duration.TotalMilliseconds);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during cloud sync");
            result.Errors.Add($"Sync error: {ex.Message}");
            result.Duration = stopwatch.Elapsed;
            return result;
        }
    }

    public async Task<StorageCleanupResult> CleanupStorageAsync()
    {
        var result = new StorageCleanupResult();
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var config = await _clients.GetConfigAsync();

        try
        {
            _logger.LogInformation("Starting storage cleanup for {StorageType}", config.StorageType);

            var orphanedImages = await FindOrphanedImagesAsync();

            foreach (var (containerName, blobName, estimatedSize) in orphanedImages)
            {
                try
                {
                    var deleted = await _deleter.DeleteImageAsync(containerName, blobName);
                    if (deleted)
                    {
                        result.DeletedFiles++;
                        result.BytesFreed += estimatedSize;
                    }
                    else
                    {
                        result.FailedDeletions++;
                    }
                }
                catch (Exception ex)
                {
                    result.FailedDeletions++;
                    result.Errors.Add($"Failed to delete {containerName}/{blobName}: {ex.Message}");
                }
            }

            await CleanupInactiveListingContainersAsync(result);

            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;

            _logger.LogInformation("Storage cleanup completed: {Deleted} deleted, {Failed} failed, " +
                                   "{BytesFreed} bytes freed in {Duration}ms",
                result.DeletedFiles, result.FailedDeletions,
                result.BytesFreed, result.Duration.TotalMilliseconds);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during storage cleanup");
            result.Errors.Add($"Cleanup error: {ex.Message}");
            result.Duration = stopwatch.Elapsed;
            return result;
        }
    }

    private async Task<List<(string containerName, string blobName, long estimatedSize)>> FindOrphanedImagesAsync()
    {
        var orphaned = new List<(string containerName, string blobName, long estimatedSize)>();
        var config = await _clients.GetConfigAsync();

        try
        {
            var activeImages = await _context.ListingImages
                .Where(img => img.IsActive)
                .Select(img => new { img.BoatListingId, img.Id, img.StoragePath })
                .ToListAsync();

            var expectedKeys = new HashSet<string>();
            foreach (var image in activeImages)
            {
                var containerName = $"listing-{image.BoatListingId}";
                var extension = !string.IsNullOrEmpty(image.StoragePath)
                    ? Path.GetExtension(image.StoragePath)
                    : ".jpg";
                var blobName = $"image-{image.Id}{extension}";
                expectedKeys.Add($"{containerName.ToLowerInvariant()}/{blobName}");
            }

            if (config.StorageType.Equals("Local", StringComparison.OrdinalIgnoreCase))
            {
                if (Directory.Exists(config.LocalImagePath))
                {
                    var directories = Directory.GetDirectories(config.LocalImagePath, "listing-*");
                    foreach (var dir in directories)
                    {
                        var containerName = Path.GetFileName(dir);
                        var files = Directory.GetFiles(dir);

                        foreach (var file in files)
                        {
                            var blobName = Path.GetFileName(file);
                            var key = $"{containerName.ToLowerInvariant()}/{blobName}";

                            if (!expectedKeys.Contains(key))
                            {
                                var fileInfo = new FileInfo(file);
                                orphaned.Add((containerName, blobName, fileInfo.Length));
                            }
                        }
                    }
                }
            }
            else if (config.StorageType.Equals("Azure", StringComparison.OrdinalIgnoreCase))
            {
                var client = await _clients.GetAzureClientAsync();
                if (client != null)
                {
                    await foreach (var container in client.GetBlobContainersAsync())
                    {
                        if (!container.Name.StartsWith("listing-")) continue;

                        var containerClient = client.GetBlobContainerClient(container.Name);
                        await foreach (var blob in containerClient.GetBlobsAsync())
                        {
                            var key = $"{container.Name}/{blob.Name}";
                            if (!expectedKeys.Contains(key))
                            {
                                orphaned.Add((container.Name, blob.Name, blob.Properties.ContentLength ?? 0));
                            }
                        }
                    }
                }
            }
            else if (config.StorageType.Equals("S3", StringComparison.OrdinalIgnoreCase))
            {
                var client = await _clients.GetS3ClientAsync();
                if (client != null && !string.IsNullOrEmpty(config.AwsBucketName))
                {
                    var request = new ListObjectsV2Request
                    {
                        BucketName = config.AwsBucketName,
                        Prefix = "listing-"
                    };

                    ListObjectsV2Response response;
                    do
                    {
                        response = await client.ListObjectsV2Async(request);
                        foreach (var obj in response.S3Objects)
                        {
                            var parts = obj.Key.Split('/', 2);
                            if (parts.Length == 2)
                            {
                                var key = obj.Key.ToLowerInvariant();
                                if (!expectedKeys.Contains(key))
                                {
                                    orphaned.Add((parts[0], parts[1], obj.Size));
                                }
                            }
                        }
                        request.ContinuationToken = response.NextContinuationToken;
                    } while (response.IsTruncated);
                }
            }
            else if (config.StorageType.Equals("GCS", StringComparison.OrdinalIgnoreCase))
            {
                var client = await _clients.GetGcsClientAsync();
                if (client != null && !string.IsNullOrEmpty(config.GcsBucketName))
                {
                    var objects = client.ListObjects(config.GcsBucketName, "listing-");
                    foreach (var obj in objects)
                    {
                        var parts = obj.Name.Split('/', 2);
                        if (parts.Length == 2)
                        {
                            var key = obj.Name.ToLowerInvariant();
                            if (!expectedKeys.Contains(key))
                            {
                                orphaned.Add((parts[0], parts[1], (long)(obj.Size ?? 0)));
                            }
                        }
                    }
                }
            }

            _logger.LogInformation("Found {Count} orphaned images in {StorageType} storage", orphaned.Count, config.StorageType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding orphaned images");
        }

        return orphaned;
    }

    private async Task CleanupInactiveListingContainersAsync(StorageCleanupResult result)
    {
        var config = await _clients.GetConfigAsync();

        try
        {
            var activeListingIds = await _context.BoatListings
                .Where(bl => bl.IsActive)
                .Select(bl => bl.Id)
                .ToHashSetAsync();

            if (config.StorageType.Equals("Local", StringComparison.OrdinalIgnoreCase))
            {
                if (Directory.Exists(config.LocalImagePath))
                {
                    var directories = Directory.GetDirectories(config.LocalImagePath, "listing-*");
                    foreach (var dir in directories)
                    {
                        var dirName = Path.GetFileName(dir);
                        if (int.TryParse(dirName.Replace("listing-", ""), out var listingId))
                        {
                            if (!activeListingIds.Contains(listingId))
                            {
                                try
                                {
                                    var files = Directory.GetFiles(dir);
                                    var totalSize = files.Sum(f => new FileInfo(f).Length);

                                    Directory.Delete(dir, true);
                                    result.DeletedFiles += files.Length;
                                    result.BytesFreed += totalSize;

                                    _logger.LogInformation("Deleted inactive listing container: {Container}", dirName);
                                }
                                catch (Exception ex)
                                {
                                    result.FailedDeletions++;
                                    result.Errors.Add($"Failed to delete container {dirName}: {ex.Message}");
                                }
                            }
                        }
                    }
                }
            }
            else if (config.StorageType.Equals("Azure", StringComparison.OrdinalIgnoreCase))
            {
                var client = await _clients.GetAzureClientAsync();
                if (client != null)
                {
                    await foreach (var container in client.GetBlobContainersAsync())
                    {
                        if (!container.Name.StartsWith("listing-")) continue;

                        if (int.TryParse(container.Name.Replace("listing-", ""), out var listingId))
                        {
                            if (!activeListingIds.Contains(listingId))
                            {
                                try
                                {
                                    var containerClient = client.GetBlobContainerClient(container.Name);
                                    long totalSize = 0;
                                    int fileCount = 0;

                                    await foreach (var blob in containerClient.GetBlobsAsync())
                                    {
                                        totalSize += blob.Properties.ContentLength ?? 0;
                                        fileCount++;
                                    }

                                    await containerClient.DeleteAsync();
                                    result.DeletedFiles += fileCount;
                                    result.BytesFreed += totalSize;

                                    _logger.LogInformation("Deleted inactive Azure container: {Container}", container.Name);
                                }
                                catch (Exception ex)
                                {
                                    result.FailedDeletions++;
                                    result.Errors.Add($"Failed to delete Azure container {container.Name}: {ex.Message}");
                                }
                            }
                        }
                    }
                }
            }
            else if (config.StorageType.Equals("S3", StringComparison.OrdinalIgnoreCase))
            {
                var client = await _clients.GetS3ClientAsync();
                if (client != null && !string.IsNullOrEmpty(config.AwsBucketName))
                {
                    var request = new ListObjectsV2Request
                    {
                        BucketName = config.AwsBucketName,
                        Prefix = "listing-"
                    };

                    var objectsToDelete = new List<KeyVersion>();
                    long totalSize = 0;

                    ListObjectsV2Response response;
                    do
                    {
                        response = await client.ListObjectsV2Async(request);
                        foreach (var obj in response.S3Objects)
                        {
                            var parts = obj.Key.Split('/');
                            if (parts.Length >= 1 && int.TryParse(parts[0].Replace("listing-", ""), out var listingId))
                            {
                                if (!activeListingIds.Contains(listingId))
                                {
                                    objectsToDelete.Add(new KeyVersion { Key = obj.Key });
                                    totalSize += obj.Size;
                                }
                            }
                        }
                        request.ContinuationToken = response.NextContinuationToken;
                    } while (response.IsTruncated);

                    for (int i = 0; i < objectsToDelete.Count; i += 1000)
                    {
                        var batch = objectsToDelete.Skip(i).Take(1000).ToList();
                        var deleteRequest = new DeleteObjectsRequest
                        {
                            BucketName = config.AwsBucketName,
                            Objects = batch
                        };

                        try
                        {
                            await client.DeleteObjectsAsync(deleteRequest);
                            result.DeletedFiles += batch.Count;
                        }
                        catch (Exception ex)
                        {
                            result.FailedDeletions += batch.Count;
                            result.Errors.Add($"Failed to delete S3 objects: {ex.Message}");
                        }
                    }

                    result.BytesFreed += totalSize;
                }
            }
            else if (config.StorageType.Equals("GCS", StringComparison.OrdinalIgnoreCase))
            {
                var client = await _clients.GetGcsClientAsync();
                if (client != null && !string.IsNullOrEmpty(config.GcsBucketName))
                {
                    var objects = client.ListObjects(config.GcsBucketName, "listing-");
                    long totalSize = 0;

                    foreach (var obj in objects)
                    {
                        var parts = obj.Name.Split('/');
                        if (parts.Length >= 1 && int.TryParse(parts[0].Replace("listing-", ""), out var listingId))
                        {
                            if (!activeListingIds.Contains(listingId))
                            {
                                try
                                {
                                    totalSize += (long)(obj.Size ?? 0);
                                    await client.DeleteObjectAsync(config.GcsBucketName, obj.Name);
                                    result.DeletedFiles++;
                                }
                                catch (Exception ex)
                                {
                                    result.FailedDeletions++;
                                    result.Errors.Add($"Failed to delete GCS object {obj.Name}: {ex.Message}");
                                }
                            }
                        }
                    }

                    result.BytesFreed += totalSize;
                }
            }

            _logger.LogInformation("Cleaned up containers for inactive listings in {StorageType} storage", config.StorageType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up inactive listing containers");
            result.Errors.Add($"Cleanup error: {ex.Message}");
        }
    }
}
