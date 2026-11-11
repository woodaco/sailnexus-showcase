using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Implementation of <see cref="IContentAddressableImageReader"/>. Lifted
/// from <c>ContentAddressableImageStorage.Storage.cs</c>'s
/// <c>GetResizedImageAsync</c> as part of T-0688.
/// </summary>
public sealed class ContentAddressableImageReader : IContentAddressableImageReader
{
    private readonly IContentAddressablePaths _paths;
    private readonly ILogger<ContentAddressableImageReader> _logger;
    private readonly SemaphoreSlim _processingSemaphore = new(3);

    // Standard sizes for responsive images — kept here (not on Paths) because
    // size variants are a Reader-specific concern (the writer only ever
    // stores originals; resizes are generated on demand).
    private static readonly Dictionary<string, (int Width, int Height, int Quality)> ImageSizes = new()
    {
        ["thumbnail"] = (150, 150, 75),
        ["small"] = (300, 300, 80),
        ["medium"] = (600, 600, 85),
        ["large"] = (1200, 1200, 90),
        ["original"] = (0, 0, 95)
    };

    public ContentAddressableImageReader(
        IContentAddressablePaths paths,
        ILogger<ContentAddressableImageReader> logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public async Task<(byte[]? ImageBytes, string? MimeType)> GetResizedImageAsync(
        string contentHash,
        string size = "original")
    {
        var originalPath = await _paths.FindExistingImageAsync(contentHash);
        if (string.IsNullOrEmpty(originalPath))
        {
            _logger.LogWarning("Image not found for hash: {Hash}", contentHash);
            return (null, null);
        }

        var originalFullPath = _paths.GetFullPath(originalPath);
        if (!File.Exists(originalFullPath))
        {
            _logger.LogWarning("Image file not found: {Path}", originalFullPath);
            return (null, null);
        }

        if (size == "original")
        {
            var bytes = await File.ReadAllBytesAsync(originalFullPath);
            var mimeType = ContentAddressablePathUtils.GetMimeTypeFromExtension(Path.GetExtension(originalFullPath));
            return (bytes, mimeType);
        }

        if (!ImageSizes.TryGetValue(size, out var sizeConfig))
        {
            _logger.LogWarning("Unknown image size requested: {Size}", size);
            return (null, null);
        }

        var resizedPath = ContentAddressablePathUtils.GetResizedPath(originalPath, size);
        var resizedFullPath = _paths.GetFullPath(resizedPath);

        if (File.Exists(resizedFullPath))
        {
            var bytes = await File.ReadAllBytesAsync(resizedFullPath);
            return (bytes, "image/webp");
        }

        await _processingSemaphore.WaitAsync();
        try
        {
            if (File.Exists(resizedFullPath))
            {
                var bytes = await File.ReadAllBytesAsync(resizedFullPath);
                return (bytes, "image/webp");
            }

            _logger.LogDebug("Generating {Size} version for {Hash}", size, contentHash);

            using var originalImage = await SixLabors.ImageSharp.Image.LoadAsync(originalFullPath);

            var (targetWidth, targetHeight, quality) = sizeConfig;
            originalImage.Mutate(ctx =>
            {
                ctx.Resize(new ResizeOptions
                {
                    Size = new Size(targetWidth, targetHeight),
                    Mode = ResizeMode.Max,
                    Sampler = KnownResamplers.Lanczos3
                });
            });

            var directory = Path.GetDirectoryName(resizedFullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var encoder = new WebpEncoder { Quality = quality };
            await originalImage.SaveAsync(resizedFullPath, encoder);

            var resizedBytes = await File.ReadAllBytesAsync(resizedFullPath);
            _logger.LogDebug("Generated {Size} version: {Path} ({Bytes} bytes)",
                size, resizedPath, resizedBytes.Length);

            return (resizedBytes, "image/webp");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating resized image: {Hash} {Size}", contentHash, size);
            return (null, null);
        }
        finally
        {
            _processingSemaphore.Release();
        }
    }
}
