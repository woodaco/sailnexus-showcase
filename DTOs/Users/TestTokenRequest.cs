namespace SailNexus.DTOs.Users;

/// <summary>
/// Request body for the Development-only /api/auth/test-token endpoint.
/// Autonomy QA sessions call this to mint a JWT for a pre-configured test
/// user so Playwright runs don't have to drive the login form.
/// </summary>
public class TestTokenRequest
{
    public string? Email { get; set; }
}
