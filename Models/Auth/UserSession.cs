using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace SailNexus.Models.Auth;

// S18: logout, refresh and session revoke find a row by user + family. (The
// Data/Mappings/Auth map is excluded from SailboatNexusContext, so the index
// is declared here.)
[Index(nameof(UserId), nameof(RefreshTokenFamilyId), Name = "IX_UserSessions_User_RefreshTokenFamily")]
public class UserSession
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(450)]
    public required string UserId { get; set; }

    [MaxLength(500)]
    public string? DeviceInfo { get; set; }

    [MaxLength(45)]
    public string? IpAddress { get; set; }

    public DateTime LastActivity { get; set; } = DateTime.UtcNow;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAt { get; set; }

    [MaxLength(500)]
    public string? UserAgent { get; set; }

    [MaxLength(100)]
    public string? Location { get; set; }

    /// <summary>
    /// S18: the refresh-token family this sign-in owns (IdentityContext
    /// <c>RefreshTokenRecords.FamilyId</c>). It is also the <c>sid</c> claim of
    /// every access token the session mints, so revoking this row revokes the
    /// family and the sid. Null only for rows written before S18.
    /// </summary>
    public Guid? RefreshTokenFamilyId { get; set; }

    // Navigation Properties
    // User navigation removed - cross-context relationship (User in IdentityContext)
}
