using Amazon;
using Amazon.S3;
using Azure.Storage.Blobs;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Internal scoped service that owns the lazily-initialized cloud-storage
/// SDK clients (Azure Blob, AWS S3, Google Cloud Storage) plus the in-memory
/// image-processing configuration cache.
///
/// Extracted from the old <c>ImageStorageService</c> partial-class god as
/// part of T-0688 — image trio split. The four narrow cloud-storage
/// services (<see cref="ICloudImageUploader"/>, <see cref="ICloudImageReader"/>,
/// <see cref="ICloudImageDeleter"/>, <see cref="ICloudStorageSync"/>) all
/// share this provider so that one SDK-client init per scope is preserved
/// byte-for-byte from the old behaviour.
/// </summary>
public interface ICloudStorageProviderClients : IDisposable
{
    Task<ImageProcessingConfiguration> GetConfigAsync();
    Task<BlobServiceClient?> GetAzureClientAsync();
    Task<IAmazonS3?> GetS3ClientAsync();
    Task<StorageClient?> GetGcsClientAsync();
    SemaphoreSlim UploadSemaphore { get; }
}

internal sealed class CloudStorageProviderClients : ICloudStorageProviderClients
{
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ILogger<CloudStorageProviderClients> _logger;

    private BlobServiceClient? _blobServiceClient;
    private IAmazonS3? _s3Client;
    private StorageClient? _gcsClient;

    private ImageProcessingConfiguration? _cachedConfig;
    private DateTime _configCacheExpiry = DateTime.MinValue;
    private readonly SemaphoreSlim _configLock = new(1, 1);
    private readonly SemaphoreSlim _uploadSemaphore;

    public SemaphoreSlim UploadSemaphore => _uploadSemaphore;

    public CloudStorageProviderClients(
        IDatabaseConfigurationProvider configProvider,
        ILogger<CloudStorageProviderClients> logger)
    {
        _configProvider = configProvider;
        _logger = logger;
        _uploadSemaphore = new SemaphoreSlim(5, 50);
    }

    public async Task<ImageProcessingConfiguration> GetConfigAsync()
    {
        if (_cachedConfig != null && DateTime.UtcNow < _configCacheExpiry)
        {
            return _cachedConfig;
        }

        await _configLock.WaitAsync();
        try
        {
            if (_cachedConfig != null && DateTime.UtcNow < _configCacheExpiry)
            {
                return _cachedConfig;
            }

            _cachedConfig = await _configProvider.GetImageProcessingConfigurationAsync();
            _configCacheExpiry = DateTime.UtcNow.AddMinutes(5);

            _logger.LogDebug("Loaded image storage configuration: StorageType={StorageType}", _cachedConfig.StorageType);
            return _cachedConfig;
        }
        finally
        {
            _configLock.Release();
        }
    }

    public async Task<BlobServiceClient?> GetAzureClientAsync()
    {
        var config = await GetConfigAsync();

        if (_blobServiceClient == null && !string.IsNullOrEmpty(config.AzureConnectionString))
        {
            try
            {
                _blobServiceClient = new BlobServiceClient(config.AzureConnectionString);
                _logger.LogInformation("Azure Blob Storage client initialized");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize Azure Blob Storage client");
            }
        }

        return _blobServiceClient;
    }

    public async Task<IAmazonS3?> GetS3ClientAsync()
    {
        var config = await GetConfigAsync();

        if (_s3Client == null &&
            !string.IsNullOrEmpty(config.AwsAccessKeyId) &&
            !string.IsNullOrEmpty(config.AwsSecretAccessKey))
        {
            try
            {
                var region = RegionEndpoint.GetBySystemName(config.AwsRegion ?? "us-east-1");
                _s3Client = new AmazonS3Client(config.AwsAccessKeyId, config.AwsSecretAccessKey, region);
                _logger.LogInformation("Amazon S3 client initialized for region {Region}", config.AwsRegion);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize Amazon S3 client");
            }
        }

        return _s3Client;
    }

    public async Task<StorageClient?> GetGcsClientAsync()
    {
        var config = await GetConfigAsync();

        if (_gcsClient == null && !string.IsNullOrEmpty(config.GcsBucketName))
        {
            try
            {
                if (!string.IsNullOrEmpty(config.GcsServiceAccountJson))
                {
                    var credential = GoogleCredential.FromJson(config.GcsServiceAccountJson);
                    _gcsClient = StorageClient.Create(credential);
                    _logger.LogInformation("Google Cloud Storage client initialized from service account JSON");
                }
                else
                {
                    _gcsClient = StorageClient.Create();
                    _logger.LogInformation("Google Cloud Storage client initialized using Application Default Credentials");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize Google Cloud Storage client");
            }
        }

        return _gcsClient;
    }

    public void Dispose()
    {
        _configLock?.Dispose();
        _uploadSemaphore?.Dispose();
        (_s3Client as IDisposable)?.Dispose();
        GC.SuppressFinalize(this);
    }
}
