using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Users;

public class UpdateProfileRequest
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }

    [MaxLength(20)]
    public string? Phone { get; set; }

    [MaxLength(200)]
    public string? Location { get; set; }

    [MaxLength(1000)]
    public string? Bio { get; set; }

    [MaxLength(50)]
    public string? BoatingExperience { get; set; }

    /// <summary>Full replacement list of preferred boat types. Null = leave unchanged.</summary>
    public List<string>? PreferredBoatTypes { get; set; }

    /// <summary>Full replacement list of sailing certifications. Null = leave unchanged.</summary>
    public List<string>? SailingCertifications { get; set; }

    /// <summary>
    /// New avatar as a `data:image/...;base64,...` URI. When present, the backend uploads it to
    /// image storage and sets ProfileImageUrl. Null = leave the current avatar unchanged.
    /// </summary>
    public string? Avatar { get; set; }
}