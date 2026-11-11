namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Path / URL / lookup surface for the content-addressable image store.
/// Lifted from the old <c>IContentAddressableImageStorage</c> god-interface
/// as part of the T-0688 image-trio split.
///
/// Owns the base-path configuration (<c>ImageStorage:LocalPath</c> /
/// <c>ImageStorage:LocalUrl</c>) so callers don't have to redo that
/// resolution. The pure helpers
/// (<see cref="ContentAddressablePathUtils.ComputeContentHash"/> etc.) stay
/// in the static utility — this interface only exposes path operations
/// that need the resolved base path or DbContext.
/// </summary>
public interface IContentAddressablePaths
{
    /// <summary>SHA256[..32] of the image bytes — pass-through to the static utility.</summary>
    string ComputeContentHash(byte[] imageBytes);

    /// <summary>Compose the on-disk layout path for a hash + extension.</summary>
    string GetStoragePath(string contentHash, string extension);

    /// <summary>Resolve <paramref name="storagePath"/> against the configured base path.</summary>
    string GetFullPath(string storagePath);

    /// <summary>Build the public URL for a content hash + optional size variant.</summary>
    string GetImageUrl(string contentHash, string size = "original");

    /// <summary>Find an existing stored image by hash (DB lookup + filesystem probe).</summary>
    Task<string?> FindExistingImageAsync(string contentHash);

    /// <summary>The configured base directory on disk — exposed for the admin / writer / reader layers.</summary>
    string BasePath { get; }
}
