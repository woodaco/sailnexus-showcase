namespace SailNexus.DTOs.Users;

/// <summary>
/// S19: a fresh token pair for the caller's (new) session, returned when an action rotates the
/// caller's own session — change-password today. The SPA stores it through the one authStore
/// token-write function, so the actor stays signed in.
/// </summary>
public sealed class SessionTokensDto
{
    /// <summary>The new access token (its <c>sid</c> names the new session).</summary>
    public required string Token { get; init; }

    /// <summary>The new raw refresh token of the new session's refresh family.</summary>
    public required string RefreshToken { get; init; }
}
