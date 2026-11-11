using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models;
using SailNexus.Models.Auth;

namespace SailNexus.Services.Users;

/// <summary>
/// Default OAuth sign-in service. Uses ASP.NET Identity's built-in
/// AspNetUserLogins store (UserManager.FindByLoginAsync / AddLoginAsync)
/// for provider ↔ user link tracking — no parallel table needed.
/// </summary>
public class OAuthSignInService : IOAuthSignInService
{
    private readonly UserManager<ApplicationUser> _identityUserManager;
    private readonly SailboatNexusContext _appDbContext;
    private readonly IAuthTokenIssuer _authTokenIssuer;
    private readonly ISignInPolicy _signInPolicy;
    private readonly ILogger<OAuthSignInService> _logger;

    public OAuthSignInService(
        UserManager<ApplicationUser> identityUserManager,
        SailboatNexusContext appDbContext,
        IAuthTokenIssuer authTokenIssuer,
        ISignInPolicy signInPolicy,
        ILogger<OAuthSignInService> logger)
    {
        _identityUserManager = identityUserManager;
        _appDbContext = appDbContext;
        _authTokenIssuer = authTokenIssuer;
        _signInPolicy = signInPolicy;
        _logger = logger;
    }

    public async Task<OAuthSignInResult> SignInOrLinkAsync(
        ExternalLoginContext context,
        bool rememberMe = false,
        string? trustedDeviceToken = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(context.Email))
        {
            _logger.LogWarning(
                "OAuth sign-in rejected — provider {Provider} returned no email claim (ProviderKey={ProviderKey})",
                context.Provider, context.ProviderKey);
            return OAuthSignInResult.Fail("MISSING_EMAIL",
                "The OAuth provider did not return an email address. Cannot create or match an account.");
        }

        // 1) existing external login?
        var user = await _identityUserManager.FindByLoginAsync(context.Provider, context.ProviderKey);
        var isNewUser = false;
        var isNewLink = false;
        SignInDecision? decision = null;

        if (user == null)
        {
            // 2) fall back to email match → link to existing local account
            user = await _identityUserManager.FindByEmailAsync(context.Email);
            if (user != null)
            {
                // S14 / FIND-089: attaching a provider login is a permanent new
                // way into the account, so it is done automatically only when
                // the account's email is proven (confirmed) — otherwise whoever
                // registered the address first, without ever owning it, would
                // get the real owner's Google/Apple identity attached to their
                // account (or the reverse). Nothing is written to AspNetUserLogins.
                if (!user.EmailConfirmed)
                {
                    _logger.LogWarning(
                        "OAuth email-match link refused for user {UserId}: local email is unconfirmed ({Provider})",
                        user.Id, context.Provider);
                    return OAuthSignInResult.Fail(OAuthSignInErrorCodes.AccountExistsSignInToLink,
                        $"An account with this email already exists but its email address has not been verified. " +
                        $"Sign in with your password (or verify your email), then link {context.Provider} from your account settings.");
                }

                // The link is decided by the same policy as the sign-in it
                // would complete: a disabled account gets no new login, and an
                // MFA-protected account is never altered before its second
                // factor — its owner signs in (with MFA) and links from settings.
                decision = await _signInPolicy.DecideAsync(user, trustedDeviceToken, cancellationToken);
                if (decision.Requirement == SignInRequirement.AccountDisabled)
                {
                    return OAuthSignInResult.Fail(OAuthSignInErrorCodes.AccountDisabled, "This account has been deactivated.");
                }
                if (decision.Requirement == SignInRequirement.AccountLocked)
                {
                    return OAuthSignInResult.Fail(OAuthSignInErrorCodes.AccountLocked, "This account is locked. Please try again later.");
                }
                if (decision.Requirement == SignInRequirement.MfaChallenge)
                {
                    _logger.LogInformation(
                        "OAuth email-match link refused for MFA-protected user {UserId} ({Provider}); owner must link from settings",
                        user.Id, context.Provider);
                    return OAuthSignInResult.Fail(OAuthSignInErrorCodes.AccountExistsSignInToLink,
                        $"An account with this email already exists and is protected by two-factor authentication. " +
                        $"Sign in with your password and authenticator, then link {context.Provider} from your account settings.");
                }
                if (decision.Requirement == SignInRequirement.MfaSetup)
                {
                    // The sign-in this link would complete is refused anyway, so
                    // the account must not gain a login it cannot use yet.
                    return OAuthSignInResult.Fail(OAuthSignInErrorCodes.MfaSetupRequired,
                        "Two-factor authentication setup is required before you can log in. Please contact your administrator or set up 2FA.");
                }

                var linkResult = await _identityUserManager.AddLoginAsync(
                    user,
                    new UserLoginInfo(context.Provider, context.ProviderKey, context.Provider));
                if (!linkResult.Succeeded)
                {
                    var err = string.Join("; ", linkResult.Errors.Select(e => e.Description));
                    _logger.LogError("Failed to link {Provider} login to existing user {UserId}: {Errors}",
                        context.Provider, user.Id, err);
                    return OAuthSignInResult.Fail("LINK_FAILED", "Could not link external account to existing user.");
                }
                isNewLink = true;
                _logger.LogInformation("Linked {Provider} login to existing user {UserId} (email match)",
                    context.Provider, user.Id);
            }
            else
            {
                // 3) no local user — provision one
                user = new ApplicationUser
                {
                    Email = context.Email,
                    UserName = context.Email,
                    EmailConfirmed = true, // OAuth provider has already verified the email
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                };

                var createResult = await _identityUserManager.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    var err = string.Join("; ", createResult.Errors.Select(e => e.Description));
                    _logger.LogError("Failed to create ApplicationUser for OAuth sign-in ({Provider}, {Email}): {Errors}",
                        context.Provider, context.Email, err);
                    return OAuthSignInResult.Fail("CREATE_FAILED", "Could not create account for OAuth user.");
                }

                var loginAdd = await _identityUserManager.AddLoginAsync(
                    user,
                    new UserLoginInfo(context.Provider, context.ProviderKey, context.Provider));
                if (!loginAdd.Succeeded)
                {
                    // Orphan-prevent: delete the user we just created.
                    var err = string.Join("; ", loginAdd.Errors.Select(e => e.Description));
                    _logger.LogError("Failed to attach {Provider} login to new user {UserId}: {Errors}. Rolling back user creation.",
                        context.Provider, user.Id, err);
                    await _identityUserManager.DeleteAsync(user);
                    return OAuthSignInResult.Fail("LINK_FAILED", "Could not attach external login to new account.");
                }

                // Add the default "User" role. Mirrors UserManager.RegisterAsync behaviour.
                var roleResult = await _identityUserManager.AddToRoleAsync(user, "User");
                if (!roleResult.Succeeded)
                {
                    var err = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                    _logger.LogWarning("Could not assign 'User' role to OAuth-created user {UserId}: {Errors}",
                        user.Id, err);
                }

                // Create app-level User profile alongside the identity user.
                try
                {
                    var existingProfile = await _appDbContext.Users
                        .FirstOrDefaultAsync(u => u.AspNetUserId == user.Id, cancellationToken);
                    if (existingProfile == null)
                    {
                        var first = context.FirstName ?? string.Empty;
                        var last = context.LastName ?? string.Empty;
                        var display = !string.IsNullOrWhiteSpace(context.DisplayName)
                            ? context.DisplayName
                            : $"{first} {last}".Trim();

                        _appDbContext.Users.Add(new User
                        {
                            AspNetUserId = user.Id,
                            Email = context.Email,
                            FirstName = first,
                            LastName = last,
                            DisplayName = string.IsNullOrWhiteSpace(display) ? context.Email : display,
                            IsActive = true,
                            CreatedDate = DateTime.UtcNow
                        });
                        await _appDbContext.SaveChangesAsync(cancellationToken);
                    }
                }
                catch (Exception profileEx)
                {
                    _logger.LogError(profileEx,
                        "Failed to create app-level User profile for OAuth user {UserId}. Identity user remains; profile will need manual reconciliation.",
                        user.Id);
                    // Don't fail sign-in — the identity record is valid and the profile
                    // can be repaired. But propagate a descriptive error so the caller
                    // logs the incident.
                    return OAuthSignInResult.Fail("PROFILE_CREATE_FAILED",
                        "Account created but profile provisioning failed. Contact support.");
                }

                isNewUser = true;
                _logger.LogInformation("Created new user {UserId} from {Provider} OAuth sign-in",
                    user.Id, context.Provider);
            }
        }

        // S14 / FIND-081: the same post-first-factor decision as password
        // login. The provider proved the first factor; it never proves MFA.
        decision ??= await _signInPolicy.DecideAsync(user, trustedDeviceToken, cancellationToken);
        switch (decision.Requirement)
        {
            case SignInRequirement.AccountDisabled:
                return OAuthSignInResult.Fail(OAuthSignInErrorCodes.AccountDisabled, "This account has been deactivated.");

            case SignInRequirement.AccountLocked:
                return OAuthSignInResult.Fail(OAuthSignInErrorCodes.AccountLocked, "This account is locked. Please try again later.");

            case SignInRequirement.MfaSetup:
                return OAuthSignInResult.Fail(OAuthSignInErrorCodes.MfaSetupRequired,
                    "Two-factor authentication setup is required before you can log in. Please contact your administrator or set up 2FA.");

            case SignInRequirement.MfaChallenge:
                // No session is minted and LastLoginDate is untouched: the
                // sign-in is not complete until /api/mfa/validate succeeds.
                _logger.LogInformation("OAuth sign-in for user {UserId} ({Provider}) requires MFA", user.Id, context.Provider);
                var mfaToken = await _signInPolicy.CreateMfaChallengeTokenAsync(user);
                return OAuthSignInResult.MfaPending(user.Id, user.Email ?? context.Email, mfaToken, isNewUser, isNewLink);
        }

        // W2-11: single source for minting session tokens. Same claims +
        // refresh-store path as password login + MFA validate.
        var session = await _authTokenIssuer.IssueAsync(new IssueAuthTokenRequest
        {
            User = user,
            RememberMe = rememberMe,
        }, cancellationToken);

        user.LastLoginDate = DateTime.UtcNow;
        var updateResult = await _identityUserManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            var err = string.Join("; ", updateResult.Errors.Select(e => e.Description));
            _logger.LogError("Failed to persist LastLoginDate for user {UserId} after OAuth sign-in: {Errors}",
                user.Id, err);
            return OAuthSignInResult.Fail("TOKEN_PERSIST_FAILED", "Could not complete sign-in.");
        }

        return OAuthSignInResult.Ok(user.Id, session.AccessToken, session.RawRefreshToken, isNewUser, isNewLink);
    }

    public async Task<OAuthLinkResult> LinkFromConsumedStateAsync(
        OAuthLinkState state,
        ExternalLoginContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (!string.Equals(state.Provider, context.Provider, StringComparison.Ordinal))
        {
            return OAuthLinkResult.Fail("LINK_STATE_INVALID",
                "The link request does not match this provider. Start linking again from settings.");
        }

        var user = await _identityUserManager.FindByIdAsync(state.AspNetUserId);
        if (user == null)
        {
            return OAuthLinkResult.Fail("USER_NOT_FOUND", "Authenticated user does not exist.");
        }

        // Prevent stealing a provider identity already attached to a DIFFERENT user.
        var existingOwner = await _identityUserManager.FindByLoginAsync(context.Provider, context.ProviderKey);
        if (existingOwner != null && existingOwner.Id != user.Id)
        {
            return OAuthLinkResult.Fail("ALREADY_LINKED_TO_OTHER",
                $"This {context.Provider} account is already linked to another user.");
        }
        if (existingOwner != null && existingOwner.Id == user.Id)
        {
            return OAuthLinkResult.Ok(); // idempotent
        }

        var addResult = await _identityUserManager.AddLoginAsync(
            user,
            new UserLoginInfo(context.Provider, context.ProviderKey, context.Provider));
        if (!addResult.Succeeded)
        {
            var err = string.Join("; ", addResult.Errors.Select(e => e.Description));
            _logger.LogError("Failed to link {Provider} login to user {UserId}: {Errors}",
                context.Provider, user.Id, err);
            return OAuthLinkResult.Fail("LINK_FAILED", err);
        }

        _logger.LogInformation("User {UserId} linked {Provider} login", user.Id, context.Provider);
        return OAuthLinkResult.Ok();
    }
}
