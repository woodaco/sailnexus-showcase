using SailNexus.DTOs.Configuration;

namespace SailNexus.Services.Semantic;

/// <summary>
/// CRUD on the single-row AdaptiveLearningConfiguration table. The
/// Update path upserts (create if no row exists) — matches the legacy
/// god-class behavior byte-for-byte.
/// </summary>
public interface IAdaptiveLearningConfigurationService
{
    Task<AdaptiveLearningConfigurationDto?> GetAdaptiveLearningConfigurationAsync();
    Task<AdaptiveLearningConfigurationDto> CreateAdaptiveLearningConfigurationAsync(AdaptiveLearningConfigurationDto dto);
    Task<AdaptiveLearningConfigurationDto> UpdateAdaptiveLearningConfigurationAsync(AdaptiveLearningConfigurationDto dto);
}
