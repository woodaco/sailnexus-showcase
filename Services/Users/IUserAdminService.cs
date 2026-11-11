using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;

namespace SailNexus.Services.Users;

/// <summary>
/// Admin-only operations: impersonation and login history retrieval.
/// </summary>
public interface IUserAdminService
{
    /// <summary>
    /// Issue a short-lived JWT for the target user. Logs an
    /// "AdminImpersonationStart" entry to AdminAudit.
    /// </summary>
    Task<ImpersonationResult> StartImpersonationAsync(
        string targetUserId,
        string adminUserId,
        string adminEmail,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default);

    /// <summary>
    /// Logs an "AdminImpersonationStop" entry. The frontend is responsible
    /// for restoring the admin token from its localStorage stash.
    /// </summary>
    Task StopImpersonationAsync(
        string adminUserId,
        string adminEmail,
        string? impersonatedUserId,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default);

    Task<PagedResult<LoginHistoryDto>> GetLoginHistoryAsync(
        string userId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    /// <summary>
    /// Soft-delete a user. Sets IsDeleted=true, stamps DeletedAtUtc,
    /// deactivates the account, and tombstones the refresh token so the
    /// session cannot be resumed. Writes an "AdminUserSoftDelete" audit row.
    /// </summary>
    Task SoftDeleteUserAsync(
        string targetUserId,
        string adminUserId,
        string adminEmail,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default);
}

public class ImpersonationResult
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public string TargetUserId { get; set; } = string.Empty;
    public string TargetEmail { get; set; } = string.Empty;
    public string TargetUserName { get; set; } = string.Empty;
    public List<string> TargetRoles { get; set; } = new();
}

