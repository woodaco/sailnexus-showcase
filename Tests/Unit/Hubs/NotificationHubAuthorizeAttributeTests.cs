using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using SailNexus.Hubs;
using Xunit;

namespace SailNexus.Tests.Unit.Hubs;

/// <summary>
/// S16 / FIND-002 guard for <see cref="NotificationHub"/>: no client-invokable
/// send / broadcast method survives. The earlier slice gated seven of them with
/// <c>[Authorize(Roles = AdminOrSuperAdmin)]</c> and left six more behind inline
/// role checks; none had a client caller (the SPA invokes only
/// JoinUserGroup/LeaveUserGroup here), and every server push goes through
/// <c>IHubContext&lt;NotificationHub&gt;</c>, so S16 deletes all thirteen.
/// </summary>
[Trait("Category", "Unit")]
public class NotificationHubAuthorizeAttributeTests
{
    public static IEnumerable<object[]> RemovedMethods() => new[]
    {
        "SendNotificationToUser",
        "SendPriceAlertToUser",
        "BroadcastNotification",
        "SendNotificationToSpecificUser",
        "SendPriceAlertToSpecificUser",
        "BroadcastSystemNotification",
        "SendAdminNotification",
        "SendScraperNotification",
        "SendNotificationWithRetry",
        "SendBatchNotifications",
        "SendPriceDropAlert",
        "SendAlertTriggered",
        "SendAlertHistoryUpdate",
    }.Select(n => new object[] { n });

    [Theory]
    [MemberData(nameof(RemovedMethods))]
    public void NotificationHub_SendMethod_IsNotClientInvokable(string name)
    {
        typeof(NotificationHub)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.Name == name)
            .Should().BeEmpty($"NotificationHub.{name} must not be a public hub method (FIND-002)");
    }

    [Theory]
    [InlineData(nameof(NotificationHub.JoinUserGroup))]
    [InlineData(nameof(NotificationHub.LeaveUserGroup))]
    [InlineData(nameof(NotificationHub.JoinUserAlertGroup))]
    [InlineData(nameof(NotificationHub.MarkNotificationAsRead))]
    [InlineData(nameof(NotificationHub.MarkAllNotificationsAsRead))]
    public void CallerScopedMethod_RemainsWithoutRoleGate(string name)
    {
        var method = typeof(NotificationHub).GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
        method.Should().NotBeNull();
        method!.GetCustomAttribute<AuthorizeAttribute>().Should().BeNull();
    }
}
