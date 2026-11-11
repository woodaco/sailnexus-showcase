namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Single-method writer for the content-addressable image store. Lifted
/// from the old <c>IContentAddressableImageStorage</c> god-interface as
/// part of the T-0688 image-trio split. Used by user-upload paths (boat
/// images, listing uploads) that already have the image bytes in hand —
/// distinct from <see cref="IContentAddressableImageDownloader"/> which
/// owns the 3-tier remote download pipeline.
/// </summary>
public interface IContentAddressableImageWriter
{
    Task<ImageStorageResult> StoreImageAsync(byte[] imageBytes, string mimeType, string? sourceUrl = null);
}
