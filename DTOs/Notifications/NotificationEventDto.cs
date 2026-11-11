namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Inbox row read by the SPA bell dropdown and /app/notifications page.
/// Surfaces the canonical <c>NotificationEvent</c> with only the fields the UI
/// needs — full <c>PayloadJson</c> is intentionally not exposed here so the
/// SPA never depends on internal payload shape (use deep-link route + the
/// /api/notifications/{id} detail endpoint when added).
/// </summary>
public sealed class NotificationEventDto
{
    public long Id { get; set; }
    public string Kind { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public DateTime? ReadAt { get; set; }
    public string DeepLinkUrl { get; set; } = "";
}

/// <summary>
/// Response from <c>POST /api/notifications/{id}/mark-read</c>. Idempotent —
/// <c>AlreadyRead</c> distinguishes the no-op call from the state-changing
/// one so the SPA can render a stable count vs. a "just marked" toast.
/// </summary>
public sealed record MarkReadResultDto(long Id, DateTime ReadAt, bool AlreadyRead);

/// <summary>
/// Response from <c>POST /api/notifications/mark-all-read</c>. <c>MarkedCount</c>
/// is how many previously-unread events were flipped (0 when nothing was
/// unread, so the SPA can skip the "marked" toast).
/// </summary>
public sealed record MarkAllReadResultDto(int MarkedCount, DateTime MarkedAt);
