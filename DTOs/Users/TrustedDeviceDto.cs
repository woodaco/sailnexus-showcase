namespace SailNexus.DTOs.Users;

/// <summary>
/// Public projection of a <see cref="SailNexus.Models.Auth.TrustedDevice"/>
/// returned by the trusted-devices management endpoints. Excludes the
/// hashed token and any forensic IP — those are server-side concerns.
/// </summary>
public sealed class TrustedDeviceDto
{
    public Guid Id { get; init; }
    public string? UserAgent { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime LastUsedAt { get; init; }
    public DateTime ExpiresAt { get; init; }
}
