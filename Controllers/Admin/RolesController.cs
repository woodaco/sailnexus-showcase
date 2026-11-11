using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Roles &amp; permissions surface for /admin/roles.
///
/// Two read-only endpoints:
/// - <c>GET /</c> — every well-known role (from <see cref="RoleNames"/>)
///   with its member count, description, and whether the seeder has
///   actually created it in <see cref="RoleManager{TRole}"/>.
/// - <c>GET /permissions-matrix</c> — reflection-scan of every controller
///   action and its [Authorize(Roles=...)] attribute, expanded into a
///   role × endpoint grid.
///
/// Both endpoints are gated to Admin / SuperAdmin (write) plus Support
/// (read). Mutation (granting roles) lives on the existing
/// <c>/api/users/{id}/roles</c> surface in <see cref="Users.UserController"/>
/// — this page is the catalog + audit lens only, deliberately read-only.
/// </summary>
[Authorize(Roles = RoleNames.AdminSuperAdminOrSupport)]
[ApiController]
[Route("api/admin/roles")]
[Produces("application/json")]
public sealed class RolesController : ControllerBase
{
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<RolesController> _logger;

    public RolesController(
        RoleManager<IdentityRole> roleManager,
        UserManager<ApplicationUser> userManager,
        ILogger<RolesController> logger)
    {
        _roleManager = roleManager;
        _userManager = userManager;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<List<RoleSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<List<RoleSummaryDto>>>> List(CancellationToken ct)
    {
        // Canonical role catalog: every constant on RoleNames that isn't a
        // composite (composites are comma-joined for [Authorize] attributes).
        var canonical = new (string Name, string Description)[]
        {
            (RoleNames.SuperAdmin, "Full system access including destructive maintenance. Bypasses every gate."),
            (RoleNames.Admin, "Read + write on every admin surface. Cannot run destructive DB maintenance."),
            (RoleNames.Moderator, "Moderation queue, user content actions, audit read-only."),
            (RoleNames.Support, "Read-only across the admin section. No mutations."),
            (RoleNames.Pro, "Premium app features. Not an admin-panel role."),
            (RoleNames.User, "Default app role. Not an admin-panel role.")
        };

        var existing = _roleManager.Roles
            .ToDictionary(r => r.Name ?? "", r => r, StringComparer.OrdinalIgnoreCase);

        var summaries = new List<RoleSummaryDto>(canonical.Length);
        foreach (var (name, description) in canonical)
        {
            int memberCount = 0;
            bool seeded = existing.ContainsKey(name);
            if (seeded)
            {
                try
                {
                    var users = await _userManager.GetUsersInRoleAsync(name);
                    memberCount = users.Count;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "GetUsersInRoleAsync failed for role {Role}", name);
                }
            }
            summaries.Add(new RoleSummaryDto
            {
                Name = name,
                Description = description,
                Seeded = seeded,
                MemberCount = memberCount,
                IsAdminPanelRole = IsAdminPanelRole(name)
            });
        }

        return Ok(ApiResponse<List<RoleSummaryDto>>.Ok(summaries));
    }

    /// <summary>
    /// Reflection-derived endpoint × role permissions matrix.
    ///
    /// Walks every loaded type, collects controllers, and for each public
    /// action method extracts the effective <c>[Authorize(Roles=…)]</c>
    /// constraint — class-level attrs are merged with method-level attrs
    /// (any method-level role list overrides). Endpoints without an
    /// <c>[Authorize]</c> are treated as anonymous and excluded from the
    /// matrix.
    /// </summary>
    [HttpGet("permissions-matrix")]
    [ProducesResponseType(typeof(ApiResponse<PermissionsMatrixDto>), StatusCodes.Status200OK)]
    public ActionResult<ApiResponse<PermissionsMatrixDto>> PermissionsMatrix(CancellationToken ct)
    {
        var roles = new[]
        {
            RoleNames.SuperAdmin,
            RoleNames.Admin,
            RoleNames.Moderator,
            RoleNames.Support,
            RoleNames.Pro,
            RoleNames.User
        };

        var rows = new List<PermissionsMatrixRowDto>();

        var assembly = typeof(RolesController).Assembly;
        var controllerTypes = assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal);

        foreach (var t in controllerTypes)
        {
            var classAuth = t.GetCustomAttributes<AuthorizeAttribute>(true).ToList();
            var classRoles = classAuth
                .SelectMany(a => SplitRoles(a.Roles))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var classRequiresAuth = classAuth.Count > 0;

            foreach (var method in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                // Skip non-action methods. We can't import every Mvc attribute
                // so use string match on the well-known set.
                var httpAttrs = method.GetCustomAttributes(true)
                    .Where(a => a.GetType().Name.StartsWith("Http", StringComparison.Ordinal)
                                && a.GetType().Name.EndsWith("Attribute", StringComparison.Ordinal))
                    .Select(a => a.GetType().Name.Replace("Http", "").Replace("Attribute", "").ToUpperInvariant())
                    .Distinct()
                    .ToList();
                if (httpAttrs.Count == 0) continue;

                var methodAuth = method.GetCustomAttributes<AuthorizeAttribute>(true).ToList();
                var methodAllowAnon = method.GetCustomAttributes<AllowAnonymousAttribute>(true).Any();

                if (methodAllowAnon)
                {
                    // AllowAnonymous on the action overrides class auth — no
                    // role gates apply. Emit the row so the matrix surface
                    // includes the "yes, this is wide open" signal.
                    rows.Add(new PermissionsMatrixRowDto
                    {
                        Controller = t.Name,
                        Action = method.Name,
                        Verbs = httpAttrs,
                        AllowedRoles = Array.Empty<string>(),
                        IsAnonymous = true,
                        ClassRoles = classRoles
                    });
                    continue;
                }

                var methodRoles = methodAuth
                    .SelectMany(a => SplitRoles(a.Roles))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                string[] effectiveRoles;
                if (methodRoles.Length > 0)
                {
                    effectiveRoles = methodRoles;
                }
                else if (methodAuth.Count > 0 || classRoles.Length > 0)
                {
                    effectiveRoles = classRoles;
                }
                else if (classRequiresAuth)
                {
                    // [Authorize] with no Roles → any authenticated user.
                    effectiveRoles = Array.Empty<string>();
                }
                else
                {
                    // No auth attributes anywhere — treat as anonymous so the
                    // matrix surfaces it loudly.
                    rows.Add(new PermissionsMatrixRowDto
                    {
                        Controller = t.Name,
                        Action = method.Name,
                        Verbs = httpAttrs,
                        AllowedRoles = Array.Empty<string>(),
                        IsAnonymous = true,
                        ClassRoles = classRoles
                    });
                    continue;
                }

                rows.Add(new PermissionsMatrixRowDto
                {
                    Controller = t.Name,
                    Action = method.Name,
                    Verbs = httpAttrs,
                    AllowedRoles = effectiveRoles,
                    IsAnonymous = false,
                    ClassRoles = classRoles
                });
            }
        }

        var dto = new PermissionsMatrixDto
        {
            Roles = roles,
            Rows = rows
                .OrderBy(r => r.Controller, StringComparer.Ordinal)
                .ThenBy(r => r.Action, StringComparer.Ordinal)
                .ToList()
        };
        return Ok(ApiResponse<PermissionsMatrixDto>.Ok(dto));
    }

    private static IEnumerable<string> SplitRoles(string? rolesCsv)
    {
        if (string.IsNullOrWhiteSpace(rolesCsv)) yield break;
        foreach (var part in rolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            yield return part;
        }
    }

    private static bool IsAdminPanelRole(string role) =>
        role == RoleNames.SuperAdmin
        || role == RoleNames.Admin
        || role == RoleNames.Moderator
        || role == RoleNames.Support;
}

public sealed class RoleSummaryDto
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public bool Seeded { get; init; }
    public int MemberCount { get; init; }
    public bool IsAdminPanelRole { get; init; }
}

public sealed class PermissionsMatrixDto
{
    public required string[] Roles { get; init; }
    public required List<PermissionsMatrixRowDto> Rows { get; init; }
}

public sealed class PermissionsMatrixRowDto
{
    public required string Controller { get; init; }
    public required string Action { get; init; }
    public required List<string> Verbs { get; init; }
    public required string[] AllowedRoles { get; init; }
    public bool IsAnonymous { get; init; }
    public string[] ClassRoles { get; init; } = Array.Empty<string>();
}
