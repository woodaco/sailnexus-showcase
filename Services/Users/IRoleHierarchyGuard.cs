using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.Models.Auth;

namespace SailNexus.Services.Users;

/// <summary>
/// S17 (FIND-088): the one place that decides whether an admin actor may act on a target
/// account and whether an actor may assign a role set. The class-level role gates on the
/// user-admin controllers only say "is this caller an operator"; this guard says "may this
/// operator do this to that account". Rules (see <see cref="RoleHierarchyRules"/>):
/// <list type="bullet">
///   <item>Only a SuperAdmin grants or revokes Admin/SuperAdmin.</item>
///   <item>Only a SuperAdmin changes a SuperAdmin account in any way (roles, password reset,
///   lock/unlock, delete, email/profile, 2FA).</item>
///   <item>No actor adds a role to their own account.</item>
/// </list>
/// Every denial is written to the admin audit log; the controller answers HTTP 403 with
/// error code <see cref="RoleHierarchyDecision.ErrorCode"/>.
/// </summary>
public interface IRoleHierarchyGuard
{
    /// <summary>May <paramref name="actor"/> perform <paramref name="operation"/> on <paramref name="target"/>?</summary>
    Task<RoleHierarchyDecision> CheckTargetAsync(
        ClaimsPrincipal actor,
        ApplicationUser target,
        RoleHierarchyOperation operation);

    /// <summary>
    /// May <paramref name="actor"/> replace <paramref name="target"/>'s roles with
    /// <paramref name="requestedRoles"/>? <paramref name="target"/> is null when the account is
    /// being created (it has no roles yet). Includes the target check.
    /// </summary>
    Task<RoleHierarchyDecision> CheckRoleAssignmentAsync(
        ClaimsPrincipal actor,
        ApplicationUser? target,
        IEnumerable<string> requestedRoles);
}

/// <summary>The admin operations the guard distinguishes (used in denial messages and audit rows).</summary>
public enum RoleHierarchyOperation
{
    ChangeRoles,
    UpdateProfile,
    ResetPassword,
    SendPasswordReset,
    Lock,
    Unlock,
    Delete,
    ResetTwoFactor,
    ChangeTwoFactorRequirement,
}

/// <summary>The outcome of a role-hierarchy check.</summary>
public sealed record RoleHierarchyDecision(bool Allowed, string? Reason)
{
    /// <summary>The <c>errorCode</c> of every role-hierarchy denial envelope.</summary>
    public const string ErrorCode = "ROLE_HIERARCHY";

    public static RoleHierarchyDecision Allow { get; } = new(true, null);

    public static RoleHierarchyDecision Deny(string reason) => new(false, reason);

    /// <summary>The HTTP 403 envelope a controller returns for a denial.</summary>
    public ObjectResult ToForbiddenResult() =>
        new ObjectResult(ApiResponse<object>.Fail(Reason ?? "Not permitted by the role hierarchy", ErrorCode))
        {
            StatusCode = StatusCodes.Status403Forbidden,
        };
}
