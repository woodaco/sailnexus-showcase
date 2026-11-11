namespace SailNexus.Constants;

/// <summary>
/// Single source of truth for all authorization policy name strings.
/// Every AddPolicy() definition and [Authorize(Policy = "...")] attribute MUST
/// reference constants from this class instead of hardcoding string literals.
///
/// <para><b>Admin role matrix (W10-5)</b> — apply consistently when authoring
/// or modifying admin controllers:</para>
/// <list type="bullet">
///   <item>
///     <b>Observability (read-only ops visibility)</b> — audit, jobs, flags,
///     incidents, HUD, system status, container/process lists. Guard with
///     <see cref="RoleNames.AdminSuperAdminOrModerator"/>. Moderator is the
///     "ops oncall" role — sees state, doesn't mutate.
///   </item>
///   <item>
///     <b>Customer service</b> — payments, subscriptions, role grants, user
///     lookups, support overrides. Guard with
///     <see cref="RoleNames.AdminSuperAdminOrSupport"/>. Support is the
///     "talk-to-customers" role — touches user records, never infra.
///   </item>
///   <item>
///     <b>Admin actions (default)</b> — most admin mutations (semantic admin,
///     enrichment DLQ, normalization, notifications, fixture pipeline).
///     Guard with <see cref="RoleNames.AdminOrSuperAdmin"/>.
///   </item>
///   <item>
///     <b>Destructive / irreversible</b> — database reset, full data
///     deletion, secrets/OAuth client mutation. Guard the action with
///     <c>[Authorize(Roles = RoleNames.SuperAdmin)]</c> even when the
///     controller's class-level guard is broader.
///   </item>
/// </list>
/// </summary>
public static class PolicyNames
{
    public const string AdminAccess = "AdminAccess";
    public const string SuperAdminAccess = "SuperAdminAccess";
    public const string ModeratorAccess = "ModeratorAccess";
    public const string ScraperManagement = "ScraperManagement";
    public const string UserDataAccess = "UserDataAccess";
    public const string ApiAccess = "ApiAccess";
    public const string ApiKeyPolicy = "ApiKeyPolicy";
    public const string ApiKeyScheme = "ApiKey";
    public const string AdminPolicy = "AdminPolicy";
    public const string ScraperPolicy = "ScraperPolicy";
    public const string UserPolicy = "UserPolicy";
    public const string SvelteFrontend = "SvelteFrontend";
}
