using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using SailNexus.Constants;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Auth;

namespace SailNexus.Services.Users;

/// <summary>
/// S17 (FIND-088): the pure role-hierarchy rules, free of HTTP and stores so every rule is
/// unit-testable. Role names are compared by their canonical identity — the key Identity's
/// <see cref="ILookupNormalizer"/> derives (<c>name.Normalize().ToUpperInvariant()</c> by default),
/// which is exactly what <c>RoleExistsAsync</c>/<c>AddToRoleAsync</c> resolve against. Comparing
/// raw strings (even case-insensitively) is not enough: <c>"ſuperAdmin"</c> (U+017F LONG S)
/// is not OrdinalIgnoreCase-equal to <c>"SuperAdmin"</c>, yet Identity normalises it to
/// <c>SUPERADMIN</c> and grants the real SuperAdmin role.
/// </summary>
public static class RoleHierarchyRules
{
    /// <summary>Identity's default normaliser; the guard passes the registered one.</summary>
    public static readonly ILookupNormalizer DefaultNormalizer = new UpperInvariantLookupNormalizer();

    /// <summary>Roles only a SuperAdmin may grant or revoke (display names).</summary>
    public static readonly IReadOnlyList<string> PrivilegedRoles = new[] { RoleNames.Admin, RoleNames.SuperAdmin };

    /// <summary>The acting principal as the rules see it.</summary>
    public sealed record Actor(string? UserId, bool IsSuperAdmin)
    {
        public static Actor From(ClaimsPrincipal principal) => new(
            principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub"),
            principal.IsInRole(RoleNames.SuperAdmin));
    }

    public static RoleHierarchyDecision EvaluateTarget(
        Actor actor, IEnumerable<string> targetRoles, RoleHierarchyOperation operation,
        ILookupNormalizer? normalizer = null)
    {
        var keys = new CanonicalRoles(normalizer);
        if (!actor.IsSuperAdmin && targetRoles.Any(r => keys.Key(r) == keys.SuperAdmin))
        {
            return RoleHierarchyDecision.Deny(
                $"Only a SuperAdmin may {Describe(operation)} a SuperAdmin account.");
        }

        return RoleHierarchyDecision.Allow;
    }

    /// <param name="targetUserId">Null when the account is being created.</param>
    public static RoleHierarchyDecision EvaluateAssignment(
        Actor actor, string? targetUserId, IReadOnlyCollection<string> currentRoles, IEnumerable<string> requestedRoles,
        ILookupNormalizer? normalizer = null)
    {
        var target = EvaluateTarget(actor, currentRoles, RoleHierarchyOperation.ChangeRoles, normalizer);
        if (!target.Allowed) return target;

        var keys = new CanonicalRoles(normalizer);
        var current = new HashSet<string>(currentRoles.Select(keys.Key), StringComparer.Ordinal);
        // The raw posted string is keyed, untrimmed: the controllers hand exactly that string to
        // Identity, so " Admin" is a different (non-existent) role and keeping it must count as
        // revoking Admin, not as keeping it.
        var requested = new HashSet<string>(
            requestedRoles.Where(r => !string.IsNullOrEmpty(r)).Select(keys.Key),
            StringComparer.Ordinal);

        var added = requested.Where(r => !current.Contains(r)).ToList();
        var removed = current.Where(r => !requested.Contains(r)).ToList();

        if (!actor.IsSuperAdmin && added.Concat(removed).Any(keys.IsPrivileged))
        {
            return RoleHierarchyDecision.Deny(
                "Only a SuperAdmin may grant or revoke the Admin or SuperAdmin role.");
        }

        if (targetUserId is not null && actor.UserId is not null
            && string.Equals(targetUserId, actor.UserId, StringComparison.Ordinal)
            && added.Count > 0)
        {
            return RoleHierarchyDecision.Deny("You may not add roles to your own account.");
        }

        return RoleHierarchyDecision.Allow;
    }

    /// <summary>Canonical role keys under one normaliser.</summary>
    private sealed class CanonicalRoles
    {
        private readonly ILookupNormalizer _normalizer;

        public CanonicalRoles(ILookupNormalizer? normalizer)
        {
            _normalizer = normalizer ?? DefaultNormalizer;
            SuperAdmin = Key(RoleNames.SuperAdmin);
            Admin = Key(RoleNames.Admin);
        }

        public string SuperAdmin { get; }
        public string Admin { get; }

        public string Key(string role) => _normalizer.NormalizeName(role) ?? string.Empty;

        public bool IsPrivileged(string key) => key == Admin || key == SuperAdmin;
    }

    private static string Describe(RoleHierarchyOperation operation) => operation switch
    {
        RoleHierarchyOperation.ChangeRoles => "change the roles of",
        RoleHierarchyOperation.UpdateProfile => "edit",
        RoleHierarchyOperation.ResetPassword => "reset the password of",
        RoleHierarchyOperation.SendPasswordReset => "send a password reset for",
        RoleHierarchyOperation.Lock => "lock",
        RoleHierarchyOperation.Unlock => "unlock",
        RoleHierarchyOperation.Delete => "delete",
        RoleHierarchyOperation.ResetTwoFactor => "reset two-factor authentication on",
        RoleHierarchyOperation.ChangeTwoFactorRequirement => "change the two-factor requirement of",
        _ => "act on",
    };
}

/// <summary>
/// S17 (FIND-088): <see cref="IRoleHierarchyGuard"/> over Identity. The actor's roles come from
/// the principal (the same source the <c>[Authorize(Roles)]</c> gates read); the target's from
/// <see cref="UserManager{TUser}"/>; role names are canonicalised with the same
/// <see cref="ILookupNormalizer"/> RoleManager resolves them with. Every denial writes a <c>RoleHierarchyDenied</c> audit row.
/// </summary>
public sealed class RoleHierarchyGuard : IRoleHierarchyGuard
{
    public const string AuditAction = "RoleHierarchyDenied";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAdminAuditWriter _auditWriter;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILookupNormalizer _normalizer;
    private readonly ILogger<RoleHierarchyGuard> _logger;

    public RoleHierarchyGuard(
        UserManager<ApplicationUser> userManager,
        ILookupNormalizer normalizer,
        IAdminAuditWriter auditWriter,
        IHttpContextAccessor httpContextAccessor,
        ILogger<RoleHierarchyGuard> logger)
    {
        _userManager = userManager;
        _normalizer = normalizer;
        _auditWriter = auditWriter;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task<RoleHierarchyDecision> CheckTargetAsync(
        ClaimsPrincipal actor, ApplicationUser target, RoleHierarchyOperation operation)
    {
        var targetRoles = await _userManager.GetRolesAsync(target);
        var decision = RoleHierarchyRules.EvaluateTarget(
            RoleHierarchyRules.Actor.From(actor), targetRoles, operation, _normalizer);
        if (!decision.Allowed)
        {
            await AuditDenialAsync(actor, target.Id, target.Email, operation, decision, requestedRoles: null);
        }
        return decision;
    }

    public async Task<RoleHierarchyDecision> CheckRoleAssignmentAsync(
        ClaimsPrincipal actor, ApplicationUser? target, IEnumerable<string> requestedRoles)
    {
        var requested = requestedRoles.ToList();
        IReadOnlyCollection<string> currentRoles = target is null
            ? Array.Empty<string>()
            : (await _userManager.GetRolesAsync(target)).ToList();

        var decision = RoleHierarchyRules.EvaluateAssignment(
            RoleHierarchyRules.Actor.From(actor), target?.Id, currentRoles, requested, _normalizer);
        if (!decision.Allowed)
        {
            await AuditDenialAsync(actor, target?.Id, target?.Email, RoleHierarchyOperation.ChangeRoles, decision, requested);
        }
        return decision;
    }

    private async Task AuditDenialAsync(
        ClaimsPrincipal actor,
        string? targetId,
        string? targetEmail,
        RoleHierarchyOperation operation,
        RoleHierarchyDecision decision,
        IReadOnlyCollection<string>? requestedRoles)
    {
        var actorId = actor.FindFirstValue(ClaimTypes.NameIdentifier) ?? actor.FindFirstValue("sub") ?? "unknown";
        var actorEmail = actor.FindFirstValue(ClaimTypes.Email) ?? "unknown";
        var http = _httpContextAccessor.HttpContext;
        var target = targetId is null ? "a new account" : $"user {targetEmail} (id={targetId})";
        var details = requestedRoles is null
            ? $"Denied {operation} on {target}: {decision.Reason}"
            : $"Denied {operation} on {target} with roles [{string.Join(", ", requestedRoles)}]: {decision.Reason}";

        _logger.LogWarning(
            "Role hierarchy denied {Operation} by {ActorId} on {TargetId}: {Reason}",
            operation, actorId, targetId ?? "(new account)", decision.Reason);

        await _auditWriter.LogAdminActionAsync(
            actorId,
            actorEmail,
            action: AuditAction,
            entityType: "User",
            details: details,
            ipAddress: http?.Connection.RemoteIpAddress?.ToString(),
            userAgent: http?.Request.Headers.UserAgent.ToString(),
            isSuccessful: false,
            errorMessage: RoleHierarchyDecision.ErrorCode);
    }
}
