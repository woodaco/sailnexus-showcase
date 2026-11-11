using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract.Scrapers;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Thin scoped wrapper around the singleton <see cref="DryRunPreviewStore"/>
/// that exposes read/discard access through the
/// <see cref="IDryRunPreviewService"/> abstraction. Carved from the public
/// <c>GetDryRunPreview</c> + <c>DiscardDryRunPreview</c> methods on the
/// pre-split god-class (T-0688 sub-slice 3).
/// </summary>
public sealed class DryRunPreviewService : IDryRunPreviewService
{
    private readonly DryRunPreviewStore _store;

    public DryRunPreviewService(DryRunPreviewStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public IReadOnlyList<ExtractedListingData>? GetDryRunPreview(int runId) => _store.Get(runId);

    public bool DiscardDryRunPreview(int runId) => _store.Discard(runId);
}
