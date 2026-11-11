using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Infrastructure;
using SailNexus.Models.Analytics;
using SailNexus.Models.Auth;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace SailNexus.Services.Users;

/// <summary>
/// Issues a short-lived impersonation JWT for the target user and writes
/// AdminImpersonationStart / AdminImpersonationStop entries to AdminAudit.
/// Login history is sourced from AdminAudit rows tagged with login-related
/// actions (the existing audit trail is the authoritative login record;
/// no separate LoginHistory entity is added).
/// </summary>
public class UserAdminService : IUserAdminService
{
    // Impersonation tokens are short-lived: 30 minutes is enough for a
    // realistic support session but limits blast radius if the admin
    // forgets to call /stop.
    private static readonly TimeSpan ImpersonationLifetime = TimeSpan.FromMinutes(30);

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IdentityContext _identityContext;
    private readonly JwtConfiguration _jwtConfig;
    private readonly IAccountAccessPolicy _accountAccess;
    private readonly ILogger<UserAdminService> _logger;

    public UserAdminService(
        UserManager<ApplicationUser> userManager,
        IdentityContext identityContext,
        IOptions<JwtConfiguration> jwtConfig,
        IAccountAccessPolicy accountAccess,
        ILogger<UserAdminService> logger)
    {
        _userManager = userManager;
        _identityContext = identityContext;
        _jwtConfig = jwtConfig.Value;
        _accountAccess = accountAccess;
        _logger = logger;
    }

    public async Task<ImpersonationResult> StartImpersonationAsync(
        string targetUserId,
        string adminUserId,
        string adminEmail,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default)
    {
        var target = await _userManager.FindByIdAsync(targetUserId)
            ?? throw new KeyNotFoundException($"User {targetUserId} not found");

        if (!target.IsActive)
        {
            throw new InvalidOperationException("Cannot impersonate an inactive user");
        }

        var roles = await _userManager.GetRolesAsync(target);

        var token = BuildImpersonationToken(target, roles, adminUserId, adminEmail, out var expiresAt);

        var audit = new AdminAudit
        {
            UserId = adminUserId,
            UserEmail = adminEmail,
            Action = "AdminImpersonationStart",
            EntityType = "User",
            IpAddress = ipAddress,
            UserAgent = userAgent,
            Timestamp = DateTime.UtcNow,
            IsSuccessful = true,
            Details = $"Admin {adminEmail} ({adminUserId}) started impersonating {target.Email} ({target.Id}). Token expires {expiresAt:O}.",
            NewValues = System.Text.Json.JsonSerializer.Serialize(new
            {
                impersonatedUserId = target.Id,
                impersonatedEmail = target.Email,
                expiresAt
            })
        };
        _identityContext.AdminAuditLogs.Add(audit);
        await _identityContext.SaveChangesAsync(ct);

        _logger.LogWarning(
            "ADMIN IMPERSONATION STARTED: admin {AdminId} ({AdminEmail}) → user {TargetId} ({TargetEmail})",
            adminUserId, adminEmail, target.Id, target.Email);

        return new ImpersonationResult
        {
            Token = token,
            ExpiresAt = expiresAt,
            TargetUserId = target.Id,
            TargetEmail = target.Email ?? string.Empty,
            TargetUserName = target.UserName ?? string.Empty,
            TargetRoles = roles.ToList()
        };
    }

    public async Task StopImpersonationAsync(
        string adminUserId,
        string adminEmail,
        string? impersonatedUserId,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default)
    {
        var audit = new AdminAudit
        {
            UserId = adminUserId,
            UserEmail = adminEmail,
            Action = "AdminImpersonationStop",
            EntityType = "User",
            IpAddress = ipAddress,
            UserAgent = userAgent,
            Timestamp = DateTime.UtcNow,
            IsSuccessful = true,
            Details = impersonatedUserId is null
                ? $"Admin {adminEmail} ({adminUserId}) stopped impersonation."
                : $"Admin {adminEmail} ({adminUserId}) stopped impersonating user {impersonatedUserId}.",
            NewValues = impersonatedUserId is null
                ? null
                : System.Text.Json.JsonSerializer.Serialize(new { impersonatedUserId })
        };
        _identityContext.AdminAuditLogs.Add(audit);
        await _identityContext.SaveChangesAsync(ct);

        _logger.LogWarning(
            "ADMIN IMPERSONATION STOPPED: admin {AdminId} ({AdminEmail}) was impersonating {TargetId}",
            adminUserId, adminEmail, impersonatedUserId ?? "(unknown)");
    }

    public async Task<PagedResult<LoginHistoryDto>> GetLoginHistoryAsync(
        string userId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        // Login-related audit actions. We treat any AdminAudit row whose
        // Action contains "Login" as a login event (e.g. "Login",
        // "LoginFailed", "LoginSuccess") plus impersonation events that
        // affected this user.
        var query = _identityContext.AdminAuditLogs
            .AsNoTracking()
            .Where(a => a.UserId == userId &&
                        (a.Action.Contains("Login") || a.Action == "AdminImpersonationStart"));

        var total = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(a => a.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new LoginHistoryDto
            {
                Timestamp = a.Timestamp,
                IpAddress = a.IpAddress ?? string.Empty,
                UserAgent = a.UserAgent ?? string.Empty,
                Location = a.Action, // surface event type via Location field
                IsSuccessful = a.IsSuccessful
            })
            .ToListAsync(ct);

        return PagedResult<LoginHistoryDto>.Create(rows, total, page, pageSize);
    }

    public async Task SoftDeleteUserAsync(
        string targetUserId,
        string adminUserId,
        string adminEmail,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default)
    {
        var target = await _userManager.FindByIdAsync(targetUserId)
            ?? throw new KeyNotFoundException($"User {targetUserId} not found");

        if (target.IsDeleted)
        {
            // Idempotent: already tombstoned, nothing to do.
            return;
        }

        var now = DateTime.UtcNow;
        target.IsDeleted = true;
        target.DeletedAtUtc = now;
        target.IsActive = false;

        var update = await _userManager.UpdateAsync(target);
        if (!update.Succeeded)
        {
            var errors = string.Join("; ", update.Errors.Select(e => $"{e.Code}: {e.Description}"));
            throw new InvalidOperationException($"Failed to soft-delete user {targetUserId}: {errors}");
        }

        // S20 / FIND-080: end every session (rows, refresh families, sids, plus a
        // cutoff for sid-less tokens) once the tombstone is persisted. Revoking
        // only the refresh tokens left the live access token at HTTP 200.
        await _accountAccess.RevokeAccessAsync(target.Id, "user_soft_deleted", ct);

        var audit = new AdminAudit
        {
            UserId = adminUserId,
            UserEmail = adminEmail,
            Action = "AdminUserSoftDelete",
            EntityType = "User",
            IpAddress = ipAddress,
            UserAgent = userAgent,
            Timestamp = now,
            IsSuccessful = true,
            Details = $"Admin {adminEmail} ({adminUserId}) soft-deleted user {target.Email} ({target.Id}).",
            NewValues = System.Text.Json.JsonSerializer.Serialize(new
            {
                deletedUserId = target.Id,
                deletedEmail = target.Email,
                deletedAtUtc = now
            })
        };
        _identityContext.AdminAuditLogs.Add(audit);
        await _identityContext.SaveChangesAsync(ct);

        _logger.LogWarning(
            "ADMIN USER SOFT-DELETE: admin {AdminId} ({AdminEmail}) deleted user {TargetId} ({TargetEmail})",
            adminUserId, adminEmail, target.Id, target.Email);
    }

    private string BuildImpersonationToken(
        ApplicationUser target,
        IList<string> roles,
        string adminUserId,
        string adminEmail,
        out DateTime expiresAt)
    {
        var handler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(_jwtConfig.Key);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, target.Id),
            new(ClaimTypes.Name, target.UserName ?? string.Empty),
            new(ClaimTypes.Email, target.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Sub, target.Id),
            new(JwtRegisteredClaimNames.Email, target.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(DateTime.UtcNow).ToUnixTimeSeconds().ToString(),
                ClaimValueTypes.Integer64),
            new("user_id", target.Id),
            new("email_verified", target.EmailConfirmed.ToString().ToLower()),
            new("account_active", target.IsActive.ToString().ToLower()),
            // Marker claims so the token is auditable end-to-end.
            new("impersonated", "true"),
            new("impersonator_id", adminUserId),
            new("impersonator_email", adminEmail)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        expiresAt = DateTime.UtcNow.Add(ImpersonationLifetime);

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            Issuer = _jwtConfig.Issuer,
            Audience = _jwtConfig.Audience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key),
                SecurityAlgorithms.HmacSha256Signature),
            NotBefore = DateTime.UtcNow,
            IssuedAt = DateTime.UtcNow
        };

        var token = handler.CreateToken(descriptor);
        return handler.WriteToken(token);
    }
}
