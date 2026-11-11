namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Implementation of <see cref="ICloudImageReader"/>. Lifted from
/// <c>ImageStorageService.CrudAndUrls.cs</c> as part of T-0688.
/// </summary>
public sealed class CloudImageReader : ICloudImageReader
{
    private readonly ICloudStorageProviderClients _clients;
    private readonly ILogger<CloudImageReader> _logger;

    public CloudImageReader(
        ICloudStorageProviderClients clients,
        ILogger<CloudImageReader> logger)
    {
        _clients = clients;
        _logger = logger;
    }

    public async Task<string?> GetImageUrlAsync(string containerName, string blobName)
    {
        var config = await _clients.GetConfigAsync();

        try
        {
            return config.StorageType.ToUpperInvariant() switch
            {
                "AZURE" => await CloudStorageProviderHelpers.GetAzureUrlAsync(
                    await _clients.GetAzureClientAsync(), containerName, blobName),
                "S3" => await CloudStorageProviderHelpers.GetS3UrlAsync(containerName, blobName, config),
                "GCS" => await CloudStorageProviderHelpers.GetGcsUrlAsync(containerName, blobName, config),
                _ => CloudStorageProviderHelpers.GetLocalUrl(containerName, blobName, config)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting image URL for {Container}/{Blob}", containerName, blobName);
            return null;
        }
    }

    public async Task<string?> GetCdnUrlAsync(string containerName, string blobName)
    {
        var config = await _clients.GetConfigAsync();

        if (string.IsNullOrEmpty(config.CdnBaseUrl))
        {
            return await GetImageUrlAsync(containerName, blobName);
        }

        return $"{config.CdnBaseUrl.TrimEnd('/')}/{containerName}/{blobName}";
    }

    public async Task<bool> ImageExistsAsync(string containerName, string blobName)
    {
        var config = await _clients.GetConfigAsync();

        try
        {
            return config.StorageType.ToUpperInvariant() switch
            {
                "AZURE" => await CloudStorageProviderHelpers.ImageExistsInAzureAsync(
                    await _clients.GetAzureClientAsync(), containerName, blobName),
                "S3" => await CloudStorageProviderHelpers.ImageExistsInS3Async(
                    await _clients.GetS3ClientAsync(), containerName, blobName, config),
                "GCS" => await CloudStorageProviderHelpers.ImageExistsInGcsAsync(
                    await _clients.GetGcsClientAsync(), containerName, blobName, config),
                _ => CloudStorageProviderHelpers.ImageExistsLocally(containerName, blobName, config)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if image exists {Container}/{Blob}", containerName, blobName);
            return false;
        }
    }
}
