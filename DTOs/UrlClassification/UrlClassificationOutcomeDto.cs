namespace SailNexus.DTOs.UrlClassification;

/// <summary>
/// Outcome-recording payload posted by the Python scraper (end of a crawl
/// run) and by the .NET extraction-review feedback loop (on Approve /
/// Reject). A single observation updates:
///  - <c>ScoreEma</c> (EMA with α from UrlClassificationDefaults)
///  - <c>SupportCount</c> (+= 1)
///  - <c>PositiveOutcomes</c> / <c>NegativeOutcomes</c> based on
///  <see cref="Success"/> and <see cref="Category"/>
///  - <c>Confidence</c> (Wilson lower bound recomputed from new counts)
///  - <c>UpdatedAt</c>, <c>LastObservedAt</c>, <c>StaleAfter</c>
///
/// When the Python worker already has the normalized template data from
/// its in-process normalizer it includes <see cref="TemplateHash"/> to
/// avoid a re-normalization round-trip on the .NET side. The server falls
/// back to re-normalizing via <c>UrlTemplateNormalizer</c> when the hash
/// is omitted (as it is from the extraction-review flow).
/// </summary>
public class UrlClassificationOutcomeDto
{
    /// <summary>
    /// The URL being reported on. Required — the server normalizes this
    /// to derive the domain and template if those fields are not supplied.
    /// </summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Optional pre-computed template hash. When provided, the server
    /// trusts it verbatim (Python and .NET have byte-identical normalizers,
    /// verified by a golden-dataset parity test).
    /// </summary>
    public string? TemplateHash { get; set; }

    /// <summary>
    /// Optional pre-computed domain. Same rationale as
    /// <see cref="TemplateHash"/>.
    /// </summary>
    public string? Domain { get; set; }

    /// <summary>
    /// Optional pre-computed template string. Only used when creating a
    /// brand-new row — existing rows preserve their template.
    /// </summary>
    public string? Template { get; set; }

    /// <summary>
    /// Category observed for this URL, one of
    /// <see cref="SailNexus.Constants.UrlClassificationDefaults.Category"/>.
    /// When <see cref="Success"/> is true and a brand-new row is being
    /// inserted, this category becomes the initial category for the template.
    /// </summary>
    public string Category { get; set; } = "unknown";

    /// <summary>
    /// LLM score (0.0-1.0) observed on this URL. If the caller doesn't
    /// have a score (e.g. the extraction-review feedback flow), they pass
    /// 1.0 for Success=true and 0.0 for Success=false.
    /// </summary>
    public double Score { get; set; }

    /// <summary>
    /// True when this observation is a positive signal (extraction succeeded
    /// or human approved), false when it is a negative signal (zero listings
    /// or human rejected the page as "not a listing").
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Optional free-text source label for audit logging (e.g.
    /// "python_scraper", "extraction_review_approve",
    /// "extraction_review_reject_not_a_listing"). Not persisted on the
    /// pattern row itself — lives only in the service log line.
    /// </summary>
    public string? Source { get; set; }
}
