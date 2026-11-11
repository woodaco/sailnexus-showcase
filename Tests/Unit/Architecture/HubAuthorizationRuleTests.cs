using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace SailNexus.Tests.Unit.Architecture;

/// <summary>
/// Standing architecture rule (S16 / FIND-002): SignalR hubs expose NO
/// client-invokable fan-out methods. A public hub method named
/// <c>Send*</c>, <c>Broadcast*</c>, <c>Notify*</c>, <c>Publish*</c>, <c>Push*</c>
/// or <c>Process*</c> is a server-side broadcast that a connected client could
/// call to forge events for other users — role-gating it (the earlier rule) only
/// narrows who can forge. Server fan-out belongs on <c>IHubContext&lt;THub&gt;</c>
/// (broadcaster services, jobs, stream consumers), never on the hub instance.
///
/// Enforced with plain reflection over every concrete
/// <see cref="Microsoft.AspNetCore.SignalR.Hub"/> subclass in the
/// <c>SailNexus.Hubs</c> namespace. SignalR dispatches exactly the public
/// instance methods of a hub, so this is the client-invokable surface.
/// </summary>
[Trait("Category", "Architecture")]
public class HubAuthorizationRuleTests
{
    /// <summary>Names that mark a server-side fan-out rather than a caller-scoped action.</summary>
    private static readonly Regex FanOutNamePattern = new(
        "^(Send|Broadcast|Notify|Publish|Push|Process)",
        RegexOptions.Compiled);

    /// <summary>Hubs the scan must find, so a namespace/layout change can't make it vacuous.</summary>
    private static readonly string[] KnownHubs =
    [
        nameof(SailNexus.Hubs.NotificationHub),
        nameof(SailNexus.Hubs.PriceUpdateHub),
        nameof(SailNexus.Hubs.RecommendationHub),
        nameof(SailNexus.Hubs.SchedulingHub),
        nameof(SailNexus.Hubs.ScraperHub),
        nameof(SailNexus.Hubs.SemanticIntelligenceHub),
        nameof(SailNexus.Hubs.LlmActivityHub),
    ];

    private static IEnumerable<Type> HubClasses()
    {
        var asm = typeof(Program).Assembly;
        return asm.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && !t.IsNested)
            .Where(t => t.Namespace is not null
                && t.Namespace.StartsWith("SailNexus.Hubs", StringComparison.Ordinal))
            .Where(t => typeof(Microsoft.AspNetCore.SignalR.Hub).IsAssignableFrom(t));
    }

    [Fact]
    public void Hubs_ExposeNoClientInvokableFanOutMethods()
    {
        var hubs = HubClasses().ToArray();

        var missing = KnownHubs.Except(hubs.Select(h => h.Name)).ToArray();
        Assert.True(missing.Length == 0,
            "Reflection scan did not find these hubs in SailNexus.Hubs (renamed/moved?): " + string.Join(", ", missing));

        var inspected = 0;
        var violations = new List<string>();

        foreach (var hub in hubs)
        {
            var methods = hub.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName);

            foreach (var method in methods)
            {
                inspected++;
                if (FanOutNamePattern.IsMatch(method.Name))
                {
                    violations.Add($"{hub.Name}.{method.Name}");
                }
            }
        }

        // Non-vacuity: the hubs above declare well over a dozen client methods
        // (Ping, Join*/Leave*, Subscribe*, MarkNotificationAsRead, ...).
        Assert.True(inspected >= 20,
            $"Expected to inspect at least 20 public hub methods but saw {inspected}; the scan is probably broken.");

        Assert.True(violations.Count == 0,
            "SignalR hubs must not expose client-invokable Send/Broadcast/Notify/Publish/Push/Process methods — " +
            "move the fan-out to an IHubContext<THub> caller (FIND-002). Offending methods:\n  - " +
            string.Join("\n  - ", violations));
    }
}
