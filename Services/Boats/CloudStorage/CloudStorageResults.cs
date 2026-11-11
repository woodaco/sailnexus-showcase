namespace SailNexus.Services.Boats.CloudStorage;

/// <summary>
/// Shared DTOs for the cloud-storage abstraction layer. Lifted from
/// <c>IImageStorageService.cs</c> (god-interface deleted in T-0688).
/// </summary>
public class ImageUploadResult
{
    public bool Success { get; set; }
    public string? PublicUrl { get; set; }
    public string? CdnUrl { get; set; }
    public string? ContainerName { get; set; }
    public string? BlobName { get; set; }
    public string? Error { get; set; }
    public long FileSizeBytes { get; set; }
    public TimeSpan UploadDuration { get; set; }
}

public class StorageSyncResult
{
    public int UploadedFiles { get; set; }
    public int SkippedFiles { get; set; }
    public int FailedFiles { get; set; }
    public List<string> Errors { get; set; } = new();
    public TimeSpan Duration { get; set; }
    public long TotalBytesTransferred { get; set; }
}

public class StorageCleanupResult
{
    public int DeletedFiles { get; set; }
    public int SkippedFiles { get; set; }
    public int FailedDeletions { get; set; }
    public List<string> Errors { get; set; } = new();
    public TimeSpan Duration { get; set; }
    public long BytesFreed { get; set; }
}
