namespace SailNexus.Services.Users;

/// <summary>
/// Completes an external-provider (OAuth) login by create-or-linking the
/// ApplicationUser, provisioning the app-level User profile if needed, and
/// then applying the same <see cref="ISignInPolicy"/> as password login:
/// the JWT + refresh-token pair is issued only when nothing more is owed,
/// and an MFA-enrolled user gets the MFA-pending shape instead (S14).
/// </summary>
public interface IOAuthSignInService
{
    /// <param name="trustedDeviceToken">
    /// The raw trusted-device cookie the browser presented on the callback,
    /// if any; it satisfies the MFA challenge exactly as on password login.
    /// </param>
    Task<OAuthSignInResult> SignInOrLinkAsync(
        ExternalLoginContext context,
        bool rememberMe = false,
        string? trustedDeviceToken = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// S13 / FIND-069: link an external login to the user who started the
    /// link. The target comes only from a consumed <see cref="OAuthLinkState"/>
    /// (minted by <c>link-challenge</c> for the authenticated caller, redeemed
    /// once by <c>link-callback</c>) — there is no overload taking a raw user
    /// id, so no request value can pick the account.
    /// </summary>
    Task<OAuthLinkResult> LinkFromConsumedStateAsync(
        OAuthLinkState state,
        ExternalLoginContext context,
        CancellationToken cancellationToken = default);
}

public sealed class ExternalLoginContext
{
    public required string Provider { get; init; }
    public required string ProviderKey { get; init; }
    public required string Email { get; init; }
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string? DisplayName { get; init; }
}

public sealed class OAuthSignInResult
{
    public bool Success { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }
    public string? AccessToken { get; init; }
    public string? RefreshToken { get; init; }
    public string? UserId { get; init; }
    public bool IsNewUser { get; init; }
    public bool IsNewLink { get; init; }

    /// <summary>
    /// S14: the user must complete MFA. <see cref="AccessToken"/> and
    /// <see cref="RefreshToken"/> are null; <see cref="MfaToken"/> is the
    /// limited MFA-pending token for <c>/api/mfa/validate</c>.
    /// </summary>
    public bool RequiresMfa { get; init; }
    public string? MfaToken { get; init; }
    public string? Email { get; init; }

    public static OAuthSignInResult Ok(string userId, string accessToken, string refreshToken, bool isNewUser, bool isNewLink) =>
        new()
        {
            Success = true,
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            UserId = userId,
            IsNewUser = isNewUser,
            IsNewLink = isNewLink
        };

    public static OAuthSignInResult MfaPending(string userId, string email, string mfaToken, bool isNewUser, bool isNewLink) =>
        new()
        {
            Success = true,
            RequiresMfa = true,
            MfaToken = mfaToken,
            Email = email,
            UserId = userId,
            IsNewUser = isNewUser,
            IsNewLink = isNewLink
        };

    public static OAuthSignInResult Fail(string code, string message) =>
        new() { Success = false, ErrorCode = code, ErrorMessage = message };
}

/// <summary>Error codes <see cref="IOAuthSignInService.SignInOrLinkAsync"/> returns that the SPA acts on.</summary>
public static class OAuthSignInErrorCodes
{
    /// <summary>
    /// S14 / FIND-089: a local account already owns this email but it is not
    /// proven safe to attach the provider login automatically (the email is
    /// unconfirmed, or the account is MFA-protected). The owner signs in and
    /// links the provider from account settings instead.
    /// </summary>
    public const string AccountExistsSignInToLink = "ACCOUNT_EXISTS_SIGN_IN_TO_LINK";

    public const string MfaSetupRequired = "MFA_SETUP_REQUIRED";
    public const string AccountDisabled = "ACCOUNT_DISABLED";

    /// <summary>S20: the Identity lockout is in force (same code password login answers).</summary>
    public const string AccountLocked = "ACCOUNT_LOCKED";
}

public sealed class OAuthLinkResult
{
    public bool Success { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }

    public static OAuthLinkResult Ok() => new() { Success = true };
    public static OAuthLinkResult Fail(string code, string message) =>
        new() { Success = false, ErrorCode = code, ErrorMessage = message };
}
