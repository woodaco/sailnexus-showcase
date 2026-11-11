namespace SailNexus.Constants;

/// <summary>
/// Single source of truth for all role name strings used in authorization.
/// Every [Authorize(Roles = "...")] attribute and role check MUST reference
/// constants from this class instead of hardcoding string literals.
/// </summary>
public static class RoleNames
{
    // ── Individual Roles ────────────────────────────────────────────────────
    public const string Admin = "Admin";
    public const string SuperAdmin = "SuperAdmin";
    public const string Moderator = "Moderator";
    public const string Support = "Support";
    public const string Pro = "Pro";
    public const string User = "User";

    // ── Common Role Combinations (for [Authorize(Roles = "...")] attributes) ──
    // These must be compile-time constants since attribute arguments require them.
    public const string AdminOrSuperAdmin = Admin + "," + SuperAdmin;
    public const string AdminSuperAdminOrModerator = Admin + "," + SuperAdmin + "," + Moderator;
    public const string AdminSuperAdminOrSupport = Admin + "," + SuperAdmin + "," + Support;
    public const string AdminSuperAdminModeratorOrSupport =
        Admin + "," + SuperAdmin + "," + Moderator + "," + Support;
    public const string ProAdminOrSuperAdmin = Pro + "," + Admin + "," + SuperAdmin;
}
