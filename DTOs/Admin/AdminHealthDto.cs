namespace SailNexus.DTOs.Admin;

/// <summary>
/// Single pill on the admin dashboard health HUD. Five of these are emitted
/// (scrapers, enrichment, LLM, database, queues) by GET /api/admin/health and
/// each renders as a click-through status badge that deep-links to its
/// detail page.
/// </summary>
public sealed record AdminHealthPillDto(
    /// One of: "ok" | "degraded" | "down" | "unknown".
    string State,
    /// Operator-facing short label rendered under the icon.
    string Message,
    /// Frontend route the badge click navigates to.
    string DetailUrl,
    /// Optional numeric the UI may surface beside the state pill (e.g.
    /// failed-job count, error scraper count). Null when not applicable.
    int? Count = null);

/// <summary>
/// Aggregate dashboard health snapshot. Every probe runs under a per-source
/// timeout — a slow source surfaces as <c>state="unknown"</c> rather than
/// blocking the rest of the response.
/// </summary>
public sealed record AdminHealthOverviewDto(
    AdminHealthPillDto Scrapers,
    AdminHealthPillDto Enrichment,
    AdminHealthPillDto Llm,
    AdminHealthPillDto Database,
    AdminHealthPillDto Queues,
    DateTime AsOfUtc);
