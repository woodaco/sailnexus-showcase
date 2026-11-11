using System;
using SailNexus.Models.Alerts;
using SailNexus.Models.Notifications;
using SailNexus.Services.Alerts;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Alerts;

/// <summary>
/// Validates that the per-kind suppression a disabled notification category
/// writes (NotificationPreferencesController.ApplyCategoryGate) is honored by
/// the PreferenceResolver — i.e. the gate actually suppresses delivery, not just
/// round-trips through the DTO. The PerKindJson here is byte-identical to what
/// ApplyCategoryGate produces (byte-string kind keys, camelCase channel blocks,
/// all channels disabled).
/// </summary>
public class NotificationCategoryGatingTests
{
    // What ApplyCategoryGate writes for a category turned OFF, for BoatWatch (kind 1).
    private const string BoatWatchSuppressedPerKindJson =
        "{\"1\":{\"channels\":{\"inbox\":{\"enabled\":false},\"email\":{\"enabled\":false}," +
        "\"push\":{\"enabled\":false},\"sms\":{\"enabled\":false}}}}";

    private static NotificationPreferences PrefsWith(string perKindJson) => new()
    {
        GlobalJson = "{}",        // global: everything inherits/defaults on
        PerKindJson = perKindJson,
        TimeZone = "UTC",
        QuietHoursBehavior = QuietHoursBehavior.Suppress,
    };

    [Fact]
    public void Resolve_GatedKind_IsFullySuppressed()
    {
        var prefs = PrefsWith(BoatWatchSuppressedPerKindJson);
        var sub = new AlertSubscription { Kind = AlertSubscriptionKind.BoatWatch };

        var resolved = new PreferenceResolver()
            .Resolve(prefs, sub, NotificationSeverity.Info, DateTime.UtcNow);

        Assert.False(resolved.AnyChannelEnabled);
        Assert.False(resolved.Inbox);
        Assert.False(resolved.Email);
        Assert.False(resolved.Push);
    }

    [Fact]
    public void Resolve_UngatedKind_StillDelivers()
    {
        // The same prefs (only BoatWatch gated) must NOT suppress a different kind.
        var prefs = PrefsWith(BoatWatchSuppressedPerKindJson);
        var sub = new AlertSubscription { Kind = AlertSubscriptionKind.MarketWatch };

        var resolved = new PreferenceResolver()
            .Resolve(prefs, sub, NotificationSeverity.Info, DateTime.UtcNow);

        Assert.True(resolved.AnyChannelEnabled);
        Assert.True(resolved.Inbox); // inbox is the always-on floor when not gated
    }

    [Fact]
    public void Resolve_NoOverride_DeliversByDefault()
    {
        var prefs = PrefsWith("{}");
        var sub = new AlertSubscription { Kind = AlertSubscriptionKind.BoatWatch };

        var resolved = new PreferenceResolver()
            .Resolve(prefs, sub, NotificationSeverity.Info, DateTime.UtcNow);

        Assert.True(resolved.AnyChannelEnabled);
    }
}
