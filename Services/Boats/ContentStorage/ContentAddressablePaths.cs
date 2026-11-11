using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Implementation of <see cref="IContentAddressablePaths"/>. Lifted from
/// <c>ContentAddressableImageStorage.Paths.cs</c> as part of T-0688.
/// </summary>
public sealed class ContentAddressablePaths : IContentAddressablePaths
{
    private readonly SailboatNexusContext _context;
    private readonly string _basePath;

    public string BasePath => _basePath;

    public ContentAddressablePaths(
        IConfiguration configuration,
        SailboatNexusContext context)
    {
        _context = context;

        _basePath = Path.Combine(
            configuration["ImageStorage:LocalPath"] ?? "wwwroot/images",
            "content");

        Directory.CreateDirectory(_basePath);
    }

    public string ComputeContentHash(byte[] imageBytes)
        => ContentAddressablePathUtils.ComputeContentHash(imageBytes);

    public string GetStoragePath(string contentHash, string extension)
        => ContentAddressablePathUtils.GetStoragePath(contentHash, extension);

    public string GetFullPath(string storagePath)
        => Path.Combine(_basePath, storagePath);

    public string GetImageUrl(string contentHash, string size = "original")
        => ContentAddressablePathUtils.GetImageUrl(contentHash, size);

    public async Task<string?> FindExistingImageAsync(string contentHash)
    {
        var existing = await _context.ListingImages
            .Where(li => li.ContentHash == contentHash && li.IsStored)
            .Select(li => li.StoragePath)
            .FirstOrDefaultAsync();

        if (!string.IsNullOrEmpty(existing) && File.Exists(GetFullPath(existing)))
        {
            return existing;
        }

        var extensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
        foreach (var ext in extensions)
        {
            var storagePath = GetStoragePath(contentHash, ext);
            if (File.Exists(GetFullPath(storagePath)))
            {
                return storagePath;
            }
        }

        return null;
    }
}
