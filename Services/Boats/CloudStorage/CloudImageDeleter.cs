namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Implementation of <see cref="ICloudImageDeleter"/>. Lifted from
/// <c>ImageStorageService.CrudAndUrls.cs</c> as part of T-0688.
/// </summary>
public sealed class CloudImageDeleter : ICloudImageDeleter
{
    private readonly ICloudStorageProviderClients _clients;
    private readonly ILogger<CloudImageDeleter> _logger;

    public CloudImageDeleter(
        ICloudStorageProviderClients clients,
        ILogger<CloudImageDeleter> logger)
    {
        _clients = clients;
        _logger = logger;
    }

    public async Task<bool> DeleteImageAsync(string containerName, string blobName)
    {
        var config = await _clients.GetConfigAsync();

        try
        {
            return config.StorageType.ToUpperInvariant() switch
            {
                "AZURE" => await CloudStorageProviderHelpers.DeleteFromAzureAsync(
                    await _clients.GetAzureClientAsync(), containerName, blobName),
                "S3" => await CloudStorageProviderHelpers.DeleteFromS3Async(
                    await _clients.GetS3ClientAsync(), containerName, blobName, config),
                "GCS" => await CloudStorageProviderHelpers.DeleteFromGcsAsync(
                    await _clients.GetGcsClientAsync(), containerName, blobName, config),
                _ => await CloudStorageProviderHelpers.DeleteFromLocalAsync(containerName, blobName, config)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting image {Container}/{Blob}", containerName, blobName);
            return false;
        }
    }
}
