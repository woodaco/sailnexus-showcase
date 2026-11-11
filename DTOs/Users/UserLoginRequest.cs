using SailNexus.Attributes;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Users;

public class UserLoginRequest
{
    [Required(ErrorMessage = "Email is required")]
    [ValidEmail]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Password is required")]
    public string Password { get; set; } = "";

    public bool RememberMe { get; set; } = false;
}