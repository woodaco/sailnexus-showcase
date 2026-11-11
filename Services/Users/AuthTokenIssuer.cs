using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using SailNexus.Models.Auth;

namespace SailNexus.Services.Users;

/// <summary>
/// W2-11: single source of truth for minting access + refresh tokens.
/// Consolidates the JWT generation, role lookup, and refresh-store issue
/// that every successful-auth call site used to inline. See
/// <see cref="IAuthTokenIssuer"/> for why.
/// </summary>
public sealed class AuthTokenIssuer : IAuthTokenIssuer
{
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IRefreshTokenStore _refreshTokenStore;
    private readonly UserManager<ApplicationUser> _identityUserManager;
    private readonly IAuthSessionTrackingService _sessionTracking;
    private readonly IAccountAccessPolicy _accountAccess;
    private readonly JwtConfiguration _jwtConfig;
    private readonly ILogger<AuthTokenIssuer> _logger;

    public AuthTokenIssuer(
        IJwtTokenService jwtTokenService,
        IRefreshTokenStore refreshTokenStore,
        UserManager<ApplicationUser> identityUserManager,
        IAuthSessionTrackingService sessionTracking,
        IAccountAccessPolicy accountAccess,
        IOptions<JwtConfiguration> jwtConfig,
        ILogger<AuthTokenIssuer> logger)
    {
        _jwtTokenService = jwtTokenService;
        _refreshTokenStore = refreshTokenStore;
        _identityUserManager = identityUserManager;
        _sessionTracking = sessionTracking;
        _accountAccess = accountAccess;
        _jwtConfig = jwtConfig.Value;
        _logger = logger;
    }

    public async Task<IssuedSessionTokens> IssueAsync(IssueAuthTokenRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.User);

        // S20 / FIND-080 backstop: every sign-in path checks the account first and
        // answers with its own error code; whatever slips past (a race with an
        // admin disable) still gets no session for a disabled or deleted account.
        // Lockout is the entry points' call — change-password re-issues for a
        // signed-in user and must not fail on a failed-attempt lockout.
        var access = await _accountAccess.CanSignInAsync(request.User, AccountAccessPurpose.ContinueSession, cancellationToken);
        if (access != AccountAccess.Allowed)
        {
            throw new AccountAccessDeniedException(request.User.Id, access);
        }

        var roles = await _identityUserManager.GetRolesAsync(request.User);

        var refreshTtl = request.RememberMe
            ? _jwtConfig.RememberMeRefreshTokenExpiry
            : _jwtConfig.RefreshTokenExpiry;

        // S18: every sign-in is a new session. The refresh family is minted
        // first because its id is the session id: the access token's sid
        // claim and the UserSessions row both carry it.
        var issued = await _refreshTokenStore.IssueAsync(
            request.User.Id,
            refreshTtl,
            ipAddress: request.IpAddress,
            cancellationToken: cancellationToken);

        var accessToken = await _jwtTokenService.GenerateAccessTokenAsync(
            request.User, roles, request.RememberMe, sessionId: issued.FamilyId);

        try
        {
            await _sessionTracking.CaptureSessionAsync(request.User.Id, issued.FamilyId, cancellationToken);
        }
        catch (Exception ex)
        {
            // The device list is bookkeeping; the session itself (family + sid)
            // is already real and logout still ends it.
            _logger.LogWarning(ex, "Failed to record session row for user {UserId}", request.User.Id);
        }

        _logger.LogInformation(
            "Session tokens issued (user={UserId}, rememberMe={RememberMe}, refreshTtl={Ttl})",
            request.User.Id, request.RememberMe, refreshTtl);

        return new IssuedSessionTokens(
            AccessToken: accessToken,
            RawRefreshToken: issued.RawToken,
            RefreshTokenExpiresAt: issued.ExpiresAt,
            Roles: roles.AsReadOnly(),
            SessionId: issued.FamilyId);
    }
}
