using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Google.Cloud.Storage.V1;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Internal static helpers for per-provider (Azure / S3 / GCS / Local)
/// upload / delete / URL / exists / cleanup operations. Lifted from the
/// old <c>ImageStorageService.ProviderHelpers.cs</c> partial as part of the
/// T-0688 image-trio split — see <see cref="ICloudStorageProviderClients"/>
/// for the shared client cache that owns the live SDK clients.
///
/// All methods are intentionally <see langword="static"/>: they take the
/// pre-initialised SDK client and the resolved
/// <see cref="ImageProcessingConfiguration"/> from the caller. No hidden
/// state.
/// </summary>
internal static class CloudStorageProviderHelpers
{
    public static string GetContentType(string filePath)
    {
        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        return extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".avif" => "image/avif",
            _ => "application/octet-stream"
        };
    }

    // ===== Azure =====

    public static async Task<ImageUploadResult> UploadToAzureAsync(
        BlobServiceClient? client,
        string localPath,
        string containerName,
        string blobName,
        ImageUploadResult result,
        ImageProcessingConfiguration config,
        ILogger logger)
    {
        if (client == null)
        {
            result.Success = false;
            result.Error = "Azure Blob Storage client not configured. Please provide AzureConnectionString in Image Processing Configuration.";
            return result;
        }

        var containerClient = client.GetBlobContainerClient(containerName.ToLowerInvariant());
        await containerClient.CreateIfNotExistsAsync(PublicAccessType.Blob);

        var blobClient = containerClient.GetBlobClient(blobName);

        var contentType = GetContentType(localPath);
        var blobUploadOptions = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
        };

        await blobClient.UploadAsync(localPath, blobUploadOptions);

        result.Success = true;
        result.PublicUrl = blobClient.Uri.ToString();
        result.CdnUrl = string.IsNullOrEmpty(config.CdnBaseUrl) ? result.PublicUrl : $"{config.CdnBaseUrl}/{containerName}/{blobName}";

        logger.LogDebug("Uploaded {BlobName} to Azure Blob Storage container {Container}", blobName, containerName);
        return result;
    }

    public static async Task<bool> DeleteFromAzureAsync(BlobServiceClient? client, string containerName, string blobName)
    {
        if (client == null) return false;

        var containerClient = client.GetBlobContainerClient(containerName.ToLowerInvariant());
        var blobClient = containerClient.GetBlobClient(blobName);

        var response = await blobClient.DeleteIfExistsAsync();
        return response.Value;
    }

    public static Task<string?> GetAzureUrlAsync(BlobServiceClient? client, string containerName, string blobName)
    {
        if (client == null) return Task.FromResult<string?>(null);

        var containerClient = client.GetBlobContainerClient(containerName.ToLowerInvariant());
        var blobClient = containerClient.GetBlobClient(blobName);

        return Task.FromResult<string?>(blobClient.Uri.ToString());
    }

    public static async Task<bool> ImageExistsInAzureAsync(BlobServiceClient? client, string containerName, string blobName)
    {
        if (client == null) return false;

        var containerClient = client.GetBlobContainerClient(containerName.ToLowerInvariant());
        var blobClient = containerClient.GetBlobClient(blobName);

        var response = await blobClient.ExistsAsync();
        return response.Value;
    }

    // ===== S3 =====

    public static async Task<ImageUploadResult> UploadToS3Async(
        IAmazonS3? client,
        string localPath,
        string containerName,
        string blobName,
        ImageUploadResult result,
        ImageProcessingConfiguration config,
        ILogger logger)
    {
        if (client == null || string.IsNullOrEmpty(config.AwsBucketName))
        {
            result.Success = false;
            result.Error = "Amazon S3 client not configured. Please provide AwsAccessKeyId, AwsSecretAccessKey, and AwsBucketName in Image Processing Configuration.";
            return result;
        }

        var s3Key = $"{containerName.ToLowerInvariant()}/{blobName}";
        var contentType = GetContentType(localPath);

        using var transferUtility = new TransferUtility(client);
        var uploadRequest = new TransferUtilityUploadRequest
        {
            FilePath = localPath,
            BucketName = config.AwsBucketName,
            Key = s3Key,
            ContentType = contentType,
            CannedACL = S3CannedACL.PublicRead
        };

        await transferUtility.UploadAsync(uploadRequest);

        result.Success = true;
        result.PublicUrl = $"https://{config.AwsBucketName}.s3.{config.AwsRegion}.amazonaws.com/{s3Key}";
        result.CdnUrl = string.IsNullOrEmpty(config.CdnBaseUrl) ? result.PublicUrl : $"{config.CdnBaseUrl}/{containerName}/{blobName}";

        logger.LogDebug("Uploaded {Key} to Amazon S3 bucket {Bucket}", s3Key, config.AwsBucketName);
        return result;
    }

    public static async Task<bool> DeleteFromS3Async(IAmazonS3? client, string containerName, string blobName, ImageProcessingConfiguration config)
    {
        if (client == null || string.IsNullOrEmpty(config.AwsBucketName)) return false;

        var s3Key = $"{containerName.ToLowerInvariant()}/{blobName}";

        try
        {
            var deleteRequest = new DeleteObjectRequest
            {
                BucketName = config.AwsBucketName,
                Key = s3Key
            };

            await client.DeleteObjectAsync(deleteRequest);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public static Task<string?> GetS3UrlAsync(string containerName, string blobName, ImageProcessingConfiguration config)
    {
        if (string.IsNullOrEmpty(config.AwsBucketName))
            return Task.FromResult<string?>(null);

        var s3Key = $"{containerName.ToLowerInvariant()}/{blobName}";
        var url = $"https://{config.AwsBucketName}.s3.{config.AwsRegion}.amazonaws.com/{s3Key}";

        return Task.FromResult<string?>(url);
    }

    public static async Task<bool> ImageExistsInS3Async(IAmazonS3? client, string containerName, string blobName, ImageProcessingConfiguration config)
    {
        if (client == null || string.IsNullOrEmpty(config.AwsBucketName)) return false;

        var s3Key = $"{containerName.ToLowerInvariant()}/{blobName}";

        try
        {
            var metadataRequest = new GetObjectMetadataRequest
            {
                BucketName = config.AwsBucketName,
                Key = s3Key
            };

            await client.GetObjectMetadataAsync(metadataRequest);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    // ===== GCS =====

    public static async Task<ImageUploadResult> UploadToGcsAsync(
        StorageClient? client,
        string localPath,
        string containerName,
        string blobName,
        ImageUploadResult result,
        ImageProcessingConfiguration config,
        ILogger logger)
    {
        if (client == null || string.IsNullOrEmpty(config.GcsBucketName))
        {
            result.Success = false;
            result.Error = "Google Cloud Storage client not configured. Please provide GcsBucketName and either GcsServiceAccountJson or set GOOGLE_APPLICATION_CREDENTIALS in Image Processing Configuration.";
            return result;
        }

        var objectName = $"{containerName.ToLowerInvariant()}/{blobName}";
        var contentType = GetContentType(localPath);

        using var fileStream = File.OpenRead(localPath);
        var uploadedObject = await client.UploadObjectAsync(
            config.GcsBucketName,
            objectName,
            contentType,
            fileStream,
            options: new UploadObjectOptions
            {
                PredefinedAcl = PredefinedObjectAcl.PublicRead
            });

        result.Success = true;
        result.PublicUrl = $"https://storage.googleapis.com/{config.GcsBucketName}/{objectName}";
        result.CdnUrl = string.IsNullOrEmpty(config.CdnBaseUrl) ? result.PublicUrl : $"{config.CdnBaseUrl}/{containerName}/{blobName}";

        logger.LogDebug("Uploaded {ObjectName} to Google Cloud Storage bucket {Bucket}", objectName, config.GcsBucketName);
        return result;
    }

    public static async Task<bool> DeleteFromGcsAsync(StorageClient? client, string containerName, string blobName, ImageProcessingConfiguration config)
    {
        if (client == null || string.IsNullOrEmpty(config.GcsBucketName)) return false;

        var objectName = $"{containerName.ToLowerInvariant()}/{blobName}";

        try
        {
            await client.DeleteObjectAsync(config.GcsBucketName, objectName);
            return true;
        }
        catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public static Task<string?> GetGcsUrlAsync(string containerName, string blobName, ImageProcessingConfiguration config)
    {
        if (string.IsNullOrEmpty(config.GcsBucketName))
            return Task.FromResult<string?>(null);

        var objectName = $"{containerName.ToLowerInvariant()}/{blobName}";
        var url = $"https://storage.googleapis.com/{config.GcsBucketName}/{objectName}";

        return Task.FromResult<string?>(url);
    }

    public static async Task<bool> ImageExistsInGcsAsync(StorageClient? client, string containerName, string blobName, ImageProcessingConfiguration config)
    {
        if (client == null || string.IsNullOrEmpty(config.GcsBucketName)) return false;

        var objectName = $"{containerName.ToLowerInvariant()}/{blobName}";

        try
        {
            await client.GetObjectAsync(config.GcsBucketName, objectName);
            return true;
        }
        catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    // ===== Local =====

    public static async Task<ImageUploadResult> UploadToLocalAsync(
        string localPath,
        string containerName,
        string blobName,
        ImageUploadResult result,
        ImageProcessingConfiguration config)
    {
        var targetDirectory = Path.Combine(config.LocalImagePath, containerName);
        Directory.CreateDirectory(targetDirectory);

        var targetPath = Path.Combine(targetDirectory, blobName);

        using var sourceStream = new FileStream(localPath, FileMode.Open, FileAccess.Read);
        using var targetStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write);
        await sourceStream.CopyToAsync(targetStream);

        result.Success = true;
        result.PublicUrl = $"{config.LocalImageUrl}/{containerName}/{blobName}";
        result.CdnUrl = string.IsNullOrEmpty(config.CdnBaseUrl) ? result.PublicUrl : $"{config.CdnBaseUrl}/{containerName}/{blobName}";

        return result;
    }

    public static Task<bool> DeleteFromLocalAsync(string containerName, string blobName, ImageProcessingConfiguration config)
    {
        var filePath = Path.Combine(config.LocalImagePath, containerName, blobName);

        if (File.Exists(filePath))
        {
            File.Delete(filePath);
            return Task.FromResult(true);
        }

        return Task.FromResult(false);
    }

    public static string GetLocalUrl(string containerName, string blobName, ImageProcessingConfiguration config)
    {
        return $"{config.LocalImageUrl}/{containerName}/{blobName}";
    }

    public static bool ImageExistsLocally(string containerName, string blobName, ImageProcessingConfiguration config)
    {
        var filePath = Path.Combine(config.LocalImagePath, containerName, blobName);
        return File.Exists(filePath);
    }
}
