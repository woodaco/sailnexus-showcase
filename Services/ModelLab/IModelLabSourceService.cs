using SailNexus.DTOs.Common;
using SailNexus.DTOs.ModelLab;

namespace SailNexus.Services.ModelLab;

/// <summary>
/// Source-enumeration + capture-HTML retrieval surface for the Model Lab.
/// Drives the "pick a source" + "pick models" panels in the admin UI and
/// is consumed by the Run service when it needs to resolve a
/// <see cref="ModelLabSourceRefDto"/> to its underlying HTML / fixture
/// key prior to dispatch.
/// </summary>
public interface IModelLabSourceService
{
    Task<PagedResult<ModelLabSourceCaptureDto>> ListCaptureSourcesAsync(
        int page,
        int pageSize,
        string? domain,
        CancellationToken ct = default);

    Task<List<ModelLabSourceFixtureDto>> ListFixtureSourcesAsync(
        string? search = null,
        CancellationToken ct = default);

    Task<List<ModelLabModelOptionDto>> ListModelOptionsAsync(
        string capability,
        CancellationToken ct = default);

    /// <summary>Returns decompressed HTML for a capture (for Model Lab subprocess).</summary>
    Task<(string Html, string? Url, string? PageTitle)?> GetCaptureHtmlAsync(
        int captureId,
        CancellationToken ct = default);

    /// <summary>
    /// Resolves a <see cref="ModelLabSourceRefDto"/> to (html, url, label).
    /// Used by the run service to compute the source hash + URL before
    /// persisting a <c>ModelComparisonRun</c>. Throws
    /// <see cref="ArgumentException"/> for unknown source types or missing
    /// required fields, and <see cref="InvalidOperationException"/> when a
    /// referenced capture doesn't exist.
    /// </summary>
    Task<(string Html, string? Url, string Label)> ResolveSourceAsync(
        ModelLabSourceRefDto source,
        CancellationToken ct = default);
}
