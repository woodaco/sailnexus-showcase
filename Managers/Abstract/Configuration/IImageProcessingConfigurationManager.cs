// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// Owns the ImageProcessingConfiguration row (storage backend, upload
// concurrency, quality / vision-analysis knobs). Python reads this on the
// enrichment path; the Safe variant is its fallback when the DB is down.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration;

public interface IImageProcessingConfigurationManager
{
    Task<ImageProcessingConfiguration> GetImageProcessingConfigurationAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns null on DB failure — used by Python fallback path.</summary>
    Task<ImageProcessingConfiguration?> GetImageProcessingConfigurationSafeAsync(CancellationToken cancellationToken = default);

    Task<ImageProcessingConfiguration> UpdateImageProcessingConfigurationAsync(UpdateImageProcessingConfigurationRequest request, CancellationToken cancellationToken = default);

    Task<ImageProcessingConfiguration> ResetImageProcessingConfigurationAsync(CancellationToken cancellationToken = default);
}
