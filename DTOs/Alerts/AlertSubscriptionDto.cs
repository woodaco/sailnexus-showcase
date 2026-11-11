using System;
using SailNexus.Models.Alerts;

namespace SailNexus.DTOs.Alerts;

/// <summary>
/// API-facing shape of an <see cref="AlertSubscription"/>. The criteria JSON
/// is passed through as-is so the frontend can interpret it in its per-Kind
/// form. All state bits the management UI needs (active, paused, last-matched,
/// fire count) are denormalized into scalar fields.
/// </summary>
public sealed class AlertSubscriptionDto
{
    public int Id { get; set; }
    public AlertSubscriptionKind Kind { get; set; }
    public string KindLabel { get; set; } = "";
    public string? Name { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public bool RequiresProTier { get; set; }
    public DateTime? PausedUntil { get; set; }
    public string CriteriaJson { get; set; } = "{}";
    public string? PreferencesOverrideJson { get; set; }
    public DateTime? LastMatchedAt { get; set; }
    public int MatchCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Request payload for creating a new <see cref="AlertSubscription"/>. The
/// criteria JSON shape is per-Kind (<see cref="AlertSubscriptionKind"/>) and
/// validated on the server by <c>IAlertSubscriptionManager</c> against the
/// matching typed criteria record before persistence.
/// </summary>
public sealed class CreateAlertSubscriptionRequest
{
    public AlertSubscriptionKind Kind { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }

    /// <summary>
    /// Typed criteria payload (camelCase). Shape must match the entity's Kind.
    /// The manager deserializes this against the matching record type and
    /// rejects unknown/invalid shapes with HTTP 400.
    /// </summary>
    public object Criteria { get; set; } = new { };

    /// <summary>
    /// Optional per-subscription preference overrides. Deep-merges on top of
    /// the user's global and per-Kind preferences at dispatch time.
    /// </summary>
    public object? PreferencesOverride { get; set; }
}

/// <summary>
/// Update request — the manager only applies provided fields. Null fields
/// are ignored. Criteria updates rehash the <c>CriteriaHash</c> computed
/// column and may collide with the filtered-unique index (duplicate sub)
/// — the manager returns HTTP 409 on collision.
/// </summary>
public sealed class UpdateAlertSubscriptionRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public object? Criteria { get; set; }
    public object? PreferencesOverride { get; set; }
}

/// <summary>
/// Pause (snooze) request body. When <c>Until</c> is null, the manager
/// defaults to a 7-day pause.
/// </summary>
public sealed class PauseAlertSubscriptionRequest
{
    public DateTime? Until { get; set; }
}
