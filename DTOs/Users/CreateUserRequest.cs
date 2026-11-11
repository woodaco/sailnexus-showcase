using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Users;

public class CreateUserRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    [StringLength(100)]
    public string FirstName { get; set; } = "";

    [Required]
    [StringLength(100)]
    public string LastName { get; set; } = "";

    [Required]
    [StringLength(100, MinimumLength = 6)]
    public string Password { get; set; } = "";

    public List<string> Roles { get; set; } = new();

    public bool SendInvitation { get; set; } = false;
}

public class UpdateUserRequest
{
    [EmailAddress]
    public string? Email { get; set; }

    [StringLength(100)]
    public string? FirstName { get; set; }

    [StringLength(100)]
    public string? LastName { get; set; }

    public List<string>? Roles { get; set; }

    public bool? IsActive { get; set; }
}