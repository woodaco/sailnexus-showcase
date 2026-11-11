namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Reader for the content-addressable image store — resolves a content hash
/// + size variant to bytes, generating the resized variant on demand when
/// not yet cached on disk. Lifted from the old
/// <c>IContentAddressableImageStorage</c> god-interface as part of the
/// T-0688 image-trio split.
/// </summary>
public interface IContentAddressableImageReader
{
    Task<(byte[]? ImageBytes, string? MimeType)> GetResizedImageAsync(string contentHash, string size = "original");
}
