using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Admin: core user CRUD surface — list, get, create, update, delete.
/// MFA admin ops live in <see cref="UserMfaController"/>; roles/lock/password
/// admin ops in <see cref="UserRolesController"/>; bulk ops in
/// <see cref="UserBulkController"/>; impersonation in
/// <see cref="UserImpersonationController"/>; per-user activity/favorites
/// in <see cref="UserActivityController"/>; per-user login-history/alerts
/// in <see cref="UserHistoryAndAlertsController"/>. Create (with roles), update and delete
/// ask <see cref="IRoleHierarchyGuard"/> first (S17 / FIND-088).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class UserController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<UserController> _logger;
    private readonly IMfaService _mfaService;
    private readonly IRoleHierarchyGuard _roleHierarchyGuard;
    private readonly IUserAdminService _userAdminService;
    private readonly IAccountAccessPolicy _accountAccess;

    public UserController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        SailboatNexusContext context,
        ILogger<UserController> logger,
        IMfaService mfaService,
        IRoleHierarchyGuard roleHierarchyGuard,
        IUserAdminService userAdminService,
        IAccountAccessPolicy accountAccess)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _context = context;
        _logger = logger;
        _mfaService = mfaService;
        _roleHierarchyGuard = roleHierarchyGuard;
        _userAdminService = userAdminService;
        _accountAccess = accountAccess;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<UserDto>>>> GetAllUsers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            // Identity is the source of truth for the admin user grid.
            // We query IdentityContext directly (via UserManager.Users which
            // exposes its DbSet<ApplicationUser>) for both the page slice
            // and the total — the SailboatNexus business User table only
            // contributes profile fields (FirstName/LastName/Avatar/etc.).
            // T-0462: we previously crashed in this method when the profile
            // dictionary contained a null AspNetUserId or duplicate keys, or
            // when a per-user side call (GetMfaStatusAsync, GetRolesAsync)
            // threw — a single bad row would 500 the entire listing and
            // /admin/users showed "0 total users" while Identity actually
            // had users. Defenses below keep the listing alive regardless.
            var totalCount = await _userManager.Users.CountAsync(cancellationToken);
            var identityUsers = await _userManager.Users
                .OrderBy(u => u.Email)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            // Get profile records for the current page only. Filter out
            // null/empty AspNetUserId rows defensively (the column is
            // marked Required + unique, but legacy data can violate that)
            // and use ToLookup so duplicate keys don't throw — we just
            // take the first profile per Identity user.
            var aspNetUserIds = identityUsers.Select(u => u.Id).ToList();
            var profileRows = await _context.Users
                .Where(u => aspNetUserIds.Contains(u.AspNetUserId))
                .ToListAsync(cancellationToken);
            var userProfiles = profileRows
                .Where(p => !string.IsNullOrEmpty(p.AspNetUserId))
                .GroupBy(p => p.AspNetUserId)
                .ToDictionary(g => g.Key, g => g.First());

            var userDtos = new List<UserDto>(identityUsers.Count);
            foreach (var identityUser in identityUsers)
            {
                userProfiles.TryGetValue(identityUser.Id, out var profile);

                var roles = new List<string>();
                bool isLockedOut = false;
                SailNexus.Models.Security.MfaStatusResponse? mfaStatus = null;

                try
                {
                    roles = (await _userManager.GetRolesAsync(identityUser)).ToList();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Failed to load roles for user {UserId}; continuing with empty role list",
                        identityUser.Id);
                }

                try
                {
                    isLockedOut = await _userManager.IsLockedOutAsync(identityUser);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Failed to evaluate lockout for user {UserId}; assuming not locked",
                        identityUser.Id);
                }

                try
                {
                    mfaStatus = await _mfaService.GetMfaStatusAsync(identityUser.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Failed to load MFA status for user {UserId}; reporting disabled",
                        identityUser.Id);
                }

                // Compute status based on Identity fields.
                string status = "Active";
                if (isLockedOut || !identityUser.IsActive)
                    status = "Disabled";
                else if (!identityUser.EmailConfirmed)
                    status = "Pending";

                userDtos.Add(new UserDto
                {
                    Id = identityUser.Id,
                    Email = identityUser.Email ?? "",
                    FirstName = profile?.FirstName ?? "",
                    LastName = profile?.LastName ?? "",
                    Avatar = profile?.ProfileImageUrl,
                    CreatedDate = profile?.CreatedDate ?? identityUser.CreatedAt,
                    LastLoginDate = identityUser.LastLoginDate,
                    EmailAlerts = profile?.EmailAlerts ?? true,
                    SMSAlerts = profile?.SMSAlerts ?? false,
                    PushNotifications = profile?.PushNotifications ?? true,
                    Roles = roles,
                    Status = status,
                    IsActive = identityUser.IsActive,
                    TwoFactorEnabled = mfaStatus?.IsEnabled ?? false,
                    TwoFactorEnabledAt = mfaStatus?.EnabledAt,
                    TwoFactorLastUsedAt = mfaStatus?.LastUsedAt
                });
            }

            var paged = PagedResult<UserDto>.Create(userDtos, totalCount, page, pageSize);
            return Ok(ApiResponse<PagedResult<UserDto>>.Ok(paged, "Users retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all users");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to get users", "INTERNAL_ERROR"));
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UserDto>> GetUser(string id)
    {
        try
        {
            var identityUser = await _userManager.FindByIdAsync(id);
            if (identityUser == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var roles = await _userManager.GetRolesAsync(identityUser);
            var isLockedOut = await _userManager.IsLockedOutAsync(identityUser);

            // Get profile from User entity
            var profile = await _context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == id);

            // Compute status based on Identity fields
            string status = "Active";
            if (isLockedOut || !identityUser.IsActive)
                status = "Disabled";
            else if (!identityUser.EmailConfirmed)
                status = "Pending";

            // Get MFA status
            var mfaStatus = await _mfaService.GetMfaStatusAsync(identityUser.Id);

            var userDto = new UserDto
            {
                Id = identityUser.Id,
                Email = identityUser.Email ?? "",
                FirstName = profile?.FirstName ?? "",
                LastName = profile?.LastName ?? "",
                Avatar = profile?.ProfileImageUrl,
                CreatedDate = profile?.CreatedDate ?? identityUser.CreatedAt,
                LastLoginDate = identityUser.LastLoginDate,
                EmailAlerts = profile?.EmailAlerts ?? true,
                SMSAlerts = profile?.SMSAlerts ?? false,
                PushNotifications = profile?.PushNotifications ?? true,
                Roles = roles.ToList(),
                Status = status,
                IsActive = identityUser.IsActive,
                TwoFactorEnabled = mfaStatus.IsEnabled,
                TwoFactorEnabledAt = mfaStatus.EnabledAt,
                TwoFactorLastUsedAt = mfaStatus.LastUsedAt
            };

            return Ok(ApiResponse<UserDto>.Ok(userDto, "User retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to get user", "INTERNAL_ERROR"));
        }
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> CreateUser([FromBody] CreateUserRequest request)
    {
        try
        {
            // S17: granting Admin/SuperAdmin at creation is a grant like any other.
            if (request.Roles.Any())
            {
                var decision = await _roleHierarchyGuard.CheckRoleAssignmentAsync(User, null, request.Roles);
                if (!decision.Allowed)
                {
                    return decision.ToForbiddenResult();
                }
            }

            // Check if user already exists
            var existingUser = await _userManager.FindByEmailAsync(request.Email);
            if (existingUser != null)
            {
                return BadRequest(ApiResponse<object>.Fail("User with this email already exists", "VALIDATION_ERROR"));
            }

            var identityUser = new ApplicationUser
            {
                UserName = request.Email,
                Email = request.Email,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            var result = await _userManager.CreateAsync(identityUser, request.Password);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponse<object>.Fail(string.Join(", ", result.Errors.Select(e => e.Description)), "VALIDATION_ERROR"));
            }

            // Create User profile in main database
            var userProfile = new User
            {
                AspNetUserId = identityUser.Id,
                Email = request.Email,
                FirstName = request.FirstName,
                LastName = request.LastName,
                DisplayName = $"{request.FirstName} {request.LastName}".Trim(),
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            _context.Users.Add(userProfile);
            await _context.SaveChangesAsync();

            // Add roles if specified
            if (request.Roles.Any())
            {
                foreach (var roleName in request.Roles)
                {
                    if (await _roleManager.RoleExistsAsync(roleName))
                    {
                        await _userManager.AddToRoleAsync(identityUser, roleName);
                    }
                }
            }

            var userDto = new UserDto
            {
                Id = identityUser.Id,
                Email = identityUser.Email ?? "",
                FirstName = userProfile.FirstName ?? "",
                LastName = userProfile.LastName ?? "",
                CreatedDate = userProfile.CreatedDate,
                LastLoginDate = identityUser.LastLoginDate,
                EmailAlerts = userProfile.EmailAlerts,
                SMSAlerts = userProfile.SMSAlerts,
                PushNotifications = userProfile.PushNotifications,
                Roles = request.Roles,
                Status = request.SendInvitation ? "Pending" : "Active",
                IsActive = identityUser.IsActive
            };

            return CreatedAtAction(nameof(GetUser), new { id = identityUser.Id }, userDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating user");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to create user", "INTERNAL_ERROR"));
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<UserDto>> UpdateUser(string id, [FromBody] UpdateUserRequest request)
    {
        try
        {
            var identityUser = await _userManager.FindByIdAsync(id);
            if (identityUser == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            // S17: decide everything before writing anything — a denied role change must not
            // leave the email/profile half of the request applied.
            var targetDecision = await _roleHierarchyGuard.CheckTargetAsync(User, identityUser, RoleHierarchyOperation.UpdateProfile);
            if (!targetDecision.Allowed)
            {
                return targetDecision.ToForbiddenResult();
            }
            if (request.Roles != null)
            {
                var roleDecision = await _roleHierarchyGuard.CheckRoleAssignmentAsync(User, identityUser, request.Roles);
                if (!roleDecision.Allowed)
                {
                    return roleDecision.ToForbiddenResult();
                }
            }

            // Update identity user properties
            if (!string.IsNullOrEmpty(request.Email))
            {
                identityUser.Email = request.Email;
                identityUser.UserName = request.Email;
            }
            var wasActive = identityUser.IsActive;
            if (request.IsActive.HasValue)
                identityUser.IsActive = request.IsActive.Value;

            var result = await _userManager.UpdateAsync(identityUser);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponse<object>.Fail(string.Join(", ", result.Errors.Select(e => e.Description)), "VALIDATION_ERROR"));
            }

            // S20 / FIND-080: disabling through the edit form ends access like the
            // lock action does; any change to the flag drops the cached state.
            if (wasActive && !identityUser.IsActive)
            {
                await _accountAccess.RevokeAccessAsync(identityUser.Id, "admin_disabled");
            }
            else if (wasActive != identityUser.IsActive)
            {
                _accountAccess.Invalidate(identityUser.Id);
            }

            // Update User profile in main database
            var profile = await _context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == id);
            if (profile != null)
            {
                if (!string.IsNullOrEmpty(request.FirstName))
                    profile.FirstName = request.FirstName;
                if (!string.IsNullOrEmpty(request.LastName))
                    profile.LastName = request.LastName;
                if (!string.IsNullOrEmpty(request.Email))
                    profile.Email = request.Email;
                if (request.IsActive.HasValue)
                    profile.IsActive = request.IsActive.Value;

                await _context.SaveChangesAsync();
            }

            // Update roles if specified
            if (request.Roles != null)
            {
                var currentRoles = await _userManager.GetRolesAsync(identityUser);
                await _userManager.RemoveFromRolesAsync(identityUser, currentRoles);

                foreach (var roleName in request.Roles)
                {
                    if (await _roleManager.RoleExistsAsync(roleName))
                    {
                        await _userManager.AddToRoleAsync(identityUser, roleName);
                    }
                }
            }

            var roles = await _userManager.GetRolesAsync(identityUser);
            var isLockedOut = await _userManager.IsLockedOutAsync(identityUser);

            // Compute status based on Identity fields
            string status = "Active";
            if (isLockedOut || !identityUser.IsActive)
                status = "Disabled";
            else if (!identityUser.EmailConfirmed)
                status = "Pending";

            var userDto = new UserDto
            {
                Id = identityUser.Id,
                Email = identityUser.Email ?? "",
                FirstName = profile?.FirstName ?? "",
                LastName = profile?.LastName ?? "",
                Avatar = profile?.ProfileImageUrl,
                CreatedDate = profile?.CreatedDate ?? identityUser.CreatedAt,
                LastLoginDate = identityUser.LastLoginDate,
                EmailAlerts = profile?.EmailAlerts ?? true,
                SMSAlerts = profile?.SMSAlerts ?? false,
                PushNotifications = profile?.PushNotifications ?? true,
                Roles = roles.ToList(),
                Status = status,
                IsActive = identityUser.IsActive
            };

            return Ok(ApiResponse<UserDto>.Ok(userDto, "User updated successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to update user", "INTERNAL_ERROR"));
        }
    }

    /// <summary>
    /// S20 / FIND-080 (owner Q2: soft over hard delete): an admin delete is the
    /// audited soft delete of <see cref="IUserAdminService.SoftDeleteUserAsync"/>,
    /// which tombstones the account and ends every session it had.
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteUser(string id)
    {
        try
        {
            var identityUser = await _userManager.FindByIdAsync(id);
            if (identityUser == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var decision = await _roleHierarchyGuard.CheckTargetAsync(User, identityUser, RoleHierarchyOperation.Delete);
            if (!decision.Allowed)
            {
                return decision.ToForbiddenResult();
            }

            var adminUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown";
            var adminEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "unknown";
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var userAgent = Request.Headers.UserAgent.ToString();

            await _userAdminService.SoftDeleteUserAsync(id, adminUserId, adminEmail, ipAddress, userAgent, HttpContext.RequestAborted);

            _logger.LogInformation("Admin {AdminUserId} soft-deleted user {UserId}", adminUserId, id);

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to delete user", "INTERNAL_ERROR"));
        }
    }
}
