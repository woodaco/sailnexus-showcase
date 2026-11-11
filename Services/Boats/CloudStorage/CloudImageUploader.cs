using SailNexus.Models.Configuration;

namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Implementation of <see cref="ICloudImageUploader"/>. Lifted from
/// <c>ImageStorageService.Upload.cs</c> as part of T-0688.
/// </summary>
public sealed class CloudImageUploader : ICloudImageUploader
{
    private readonly ICloudStorageProviderClients _clients;
    private readonly ILogger<CloudImageUploader> _logger;

    public CloudImageUploader(
        ICloudStorageProviderClients clients,
        ILogger<CloudImageUploader> logger)
    {
        _clients = clients;
        _logger = logger;
    }

    public async Task<ImageUploadResult> UploadImageAsync(string localPath, string containerName, string blobName)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var config = await _clients.GetConfigAsync();

        try
        {
            if (!File.Exists(localPath))
            {
                return new ImageUploadResult
                {
                    Success = false,
                    Error = "Local file not found"
                };
            }

            var fileInfo = new FileInfo(localPath);
            var result = new ImageUploadResult
            {
                ContainerName = containerName,
                BlobName = blobName,
                FileSizeBytes = fileInfo.Length
            };

            result = config.StorageType.ToUpperInvariant() switch
            {
                "AZURE" => await CloudStorageProviderHelpers.UploadToAzureAsync(
                    await _clients.GetAzureClientAsync(), localPath, containerName, blobName, result, config, _logger),
                "S3" => await CloudStorageProviderHelpers.UploadToS3Async(
                    await _clients.GetS3ClientAsync(), localPath, containerName, blobName, result, config, _logger),
                "GCS" => await CloudStorageProviderHelpers.UploadToGcsAsync(
                    await _clients.GetGcsClientAsync(), localPath, containerName, blobName, result, config, _logger),
                _ => await CloudStorageProviderHelpers.UploadToLocalAsync(
                    localPath, containerName, blobName, result, config)
            };

            result.UploadDuration = stopwatch.Elapsed;
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading image {LocalPath} to {Container}/{Blob}",
                localPath, containerName, blobName);

            return new ImageUploadResult
            {
                Success = false,
                Error = ex.Message,
                UploadDuration = stopwatch.Elapsed
            };
        }
    }

    public async Task<List<ImageUploadResult>> UploadImagesAsync(Dictionary<string, (string containerName, string blobName)> uploads)
    {
        var config = await _clients.GetConfigAsync();
        var results = new List<ImageUploadResult>();

        // Adjust semaphore based on config — kept for behavioural parity with
        // the old god-class (value was read but never wired into the existing
        // ctor-bounded semaphore there either; preserved as-is).
        var maxConcurrent = config.MaxConcurrentUploads;
        _ = maxConcurrent;

        var uploadTasks = uploads.Select(async kvp =>
        {
            await _clients.UploadSemaphore.WaitAsync();
            try
            {
                return await UploadImageAsync(kvp.Key, kvp.Value.containerName, kvp.Value.blobName);
            }
            finally
            {
                _clients.UploadSemaphore.Release();
            }
        });

        var uploadResults = await Task.WhenAll(uploadTasks);
        results.AddRange(uploadResults);

        var successCount = results.Count(r => r.Success);
        var failureCount = results.Count(r => !r.Success);

        _logger.LogInformation("Batch upload completed: {Success} successful, {Failed} failed",
            successCount, failureCount);

        return results;
    }
}
