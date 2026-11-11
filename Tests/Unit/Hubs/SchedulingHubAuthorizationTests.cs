using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using SailNexus.Hubs;
using Xunit;

namespace SailNexus.Tests.Unit.Hubs;

/// <summary>
/// Reflection guard for the SchedulingHub fix: the admin-scheduling broadcast
/// / group methods that can fan-out to the whole <c>AdminScheduling</c> group
/// must carry <c>[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]</c> — not the
/// class-level <c>[Authorize]</c> alone, which lets ANY signed-in user call
/// them.
///
/// The test walks <c>SchedulingHub</c> by reflection and asserts that
/// <see cref="SchedulingHub.JoinAdminSchedulingGroup"/>,
/// <see cref="SchedulingHub.LeaveAdminSchedulingGroup"/> each have an
/// <see cref="AuthorizeAttribute"/> whose <see cref="AuthorizeAttribute.Roles"/>
/// is EXACTLY <see cref="RoleNames.AdminOrSuperAdmin"/> (Admin + SuperAdmin, in
/// that order). It also asserts that the legitimate self-service methods
/// <see cref="SchedulingHub.Ping"/> and <see cref="SchedulingHub.JoinJobGroup"/>
/// carry NO method-level <see cref="AuthorizeAttribute"/> — they rely on
/// <c>Context.UserIdentifier</c> scoping, not a role gate.
///
/// This is a guard, not a characterization test: it pins the secure state the
/// fix slice is supposed to leave behind; S16 deleted the former
/// <c>SendBatchJobUpdates</c> fan-out entirely, so the class-level <c>[Authorize]</c>
/// can never silently become the only gate on an admin broadcast again.
/// </summary>
public class SchedulingHubAuthorizationTests
{
    // The public methods on SchedulingHub that manage membership of the
    // admin broadcast group and therefore require an admin caller.
    private static readonly string[] AdminMethodNames =
    [
        nameof(SchedulingHub.JoinAdminSchedulingGroup),
        nameof(SchedulingHub.LeaveAdminSchedulingGroup),
    ];

    // The legitimate self-service methods that must NOT gain a method-level
    // role gate — they scope by Context.UserIdentifier already.
    private static readonly string[] SelfServiceMethodNames =
    [
        nameof(SchedulingHub.Ping),
        nameof(SchedulingHub.JoinJobGroup),
    ];

    [Theory]
    [InlineData(nameof(SchedulingHub.JoinAdminSchedulingGroup))]
    [InlineData(nameof(SchedulingHub.LeaveAdminSchedulingGroup))]
    public void AdminMethods_CarryAdminOrSuperAdminRole(string methodName)
    {
        var method = FindPublicMethod(methodName);
        var authAttr = method.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authAttr);
        Assert.Equal(RoleNames.AdminOrSuperAdmin, authAttr!.Roles);
        Assert.Contains("Admin", authAttr.Roles!.Split(','));
    }

    [Fact]
    public void SendBatchJobUpdates_IsNotClientInvokable()
    {
        // S16 / FIND-002: the AdminScheduling fan-out lives server-side
        // (SchedulingHubExtensions on IHubContext<SchedulingHub>); no client
        // can push forged job telemetry into the admin group.
        var method = typeof(SchedulingHub).GetMethod("SendBatchJobUpdates", BindingFlags.Public | BindingFlags.Instance);
        Assert.True(method is null, "SchedulingHub.SendBatchJobUpdates must not be a public hub method (FIND-002)");
    }

    [Theory]
    [InlineData(nameof(SchedulingHub.Ping))]
    [InlineData(nameof(SchedulingHub.JoinJobGroup))]
    public void SelfServiceMethods_HaveNoMethodLevelAuthorize(string methodName)
    {
        var method = FindPublicMethod(methodName);
        // Method-level attribute only; the class-level [Authorize] is expected
        // to remain the shared gate and is not visible here.
        Assert.Null(method.GetCustomAttribute<AuthorizeAttribute>());
    }

    [Fact]
    public void EveryNamedMethod_IsPresentOnTheHub()
    {
        // Sanity: if a method were renamed or removed, the Theories above would
        // only fail if FindPublicMethod throws. This guard makes a missing
        // method a loud failure for both sets.
        foreach (var name in AdminMethodNames.Concat(SelfServiceMethodNames))
        {
            var method = typeof(SchedulingHub).GetMethod(
                name,
                BindingFlags.Public | BindingFlags.Instance);
            Assert.True(method is not null, $"SchedulingHub.{name} not found (public instance method)");
        }
    }

    private static MethodInfo FindPublicMethod(string methodName)
    {
        var method = typeof(SchedulingHub).GetMethod(
            methodName,
            BindingFlags.Public | BindingFlags.Instance);
        Assert.True(method is not null, $"SchedulingHub.{methodName} not found (public instance method)");
        return method!;
    }
}
