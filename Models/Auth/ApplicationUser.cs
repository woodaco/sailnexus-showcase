using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Auth;

/// <summary>
/// ASP.NET Identity user - ONLY for authentication data.
/// User preferences and profile data are stored in the User entity in SailboatNexusContext.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime LastLoginDate { get; set; }

    // W2-2: refresh tokens migrated to RefreshTokenRecords (hashed,
    // rotation with reuse detection). The legacy RefreshToken /
    // RefreshTokenExpiryTime columns are dropped by migration
    // 20260525_DropLegacyRefreshTokenColumns. All issuance/lookup goes
    // through IRefreshTokenStore.

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Indicates if the user is required to set up 2FA.
    /// Admins can set this to force users to enable 2FA on next login.
    /// </summary>
    public bool TwoFactorRequired { get; set; } = false;

    /// <summary>
    /// Soft-delete flag. When true, the row is excluded by the
    /// <see cref="SailNexus.Data.IdentityContext"/> global query filter so
    /// admin queries (and Identity lookups) no longer surface the user.
    /// </summary>
    public bool IsDeleted { get; set; } = false;

    /// <summary>
    /// UTC timestamp when the user was soft-deleted. Null for live users.
    /// </summary>
    public DateTime? DeletedAtUtc { get; set; }
}
