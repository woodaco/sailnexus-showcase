using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Injects <c>data-sdfi-field</c> markers into decompressed capture HTML at
/// retrieval time so the viewer's Strategy-0 fast path can locate elements
/// even when the Python scrape-time tracker failed (e.g. because the LLM
/// value drifted from the rendered text). Runs per-request with a memory
/// cache keyed on the HTML + element-set fingerprint.
/// </summary>
public interface IHtmlAnnotator
{
    string Annotate(int captureScope, string html, IReadOnlyList<ExtractedElementDto> elements);
}
