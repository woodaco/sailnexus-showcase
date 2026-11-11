namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Result of storing an image via the content-addressable storage layer.
/// Moved from the old <c>ContentAddressableImageStorage.cs</c> base partial
/// as part of the T-0688 image-trio split.
/// </summary>
public class ImageStorageResult
{
    public bool Success { get; set; }
    public string? ContentHash { get; set; }
    public string? StoragePath { get; set; }
    public string? SourceUrl { get; set; }
    public string? Error { get; set; }
    public bool IsDuplicate { get; set; }
    public long SizeBytes { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public string? FileFormat { get; set; }
    public string? MimeType { get; set; }
}

/// <summary>
/// Storage statistics for the content-addressable image store.
/// </summary>
public class ImageStorageStats
{
    public int TotalFiles { get; set; }
    public long TotalSizeBytes { get; set; }
    public int TotalImagesInDb { get; set; }
    public int StoredImagesInDb { get; set; }
    public int UniqueHashes { get; set; }

    public double DuplicationRatio => UniqueHashes > 0
        ? (double)StoredImagesInDb / UniqueHashes
        : 0;

    public string TotalSizeFormatted => FormatBytes(TotalSizeBytes);

    private static string FormatBytes(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        int order = 0;
        double size = bytes;
        while (size >= 1024 && order < sizes.Length - 1)
        {
            order++;
            size /= 1024;
        }
        return $"{size:0.##} {sizes[order]}";
    }
}
