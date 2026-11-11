using SailNexus.Attributes;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Users;

public class UserRegistrationRequest
{
    [Required(ErrorMessage = "Email is required")]
    [ValidEmail]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Password is required")]
    [StrongPassword]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Password confirmation is required")]
    [Compare("Password", ErrorMessage = "Passwords do not match")]
    public string ConfirmPassword { get; set; } = "";

    [StringLength(50, MinimumLength = 2, ErrorMessage = "First name must be between 2 and 50 characters")]
    [SafeContent]
    public string? FirstName { get; set; }

    [StringLength(50, MinimumLength = 2, ErrorMessage = "Last name must be between 2 and 50 characters")]
    [SafeContent]
    public string? LastName { get; set; }

    [ValidPhone]
    public string? PhoneNumber { get; set; }
}