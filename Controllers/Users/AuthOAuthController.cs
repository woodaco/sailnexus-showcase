using System.Security.Claims;
using System.Web;
using AspNet.Security.OAuth.Apple;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// OAuth / external sign-in surface for the /api/auth/oauth/* family:
/// connected-account listing, provider discovery, sign-in challenge +
/// callback, account-linking challenge + callback, and provider unlink.
/// Sits beside <see cref="AuthController"/> (core auth) and
/// <see cref="AuthSessionsController"/> (device list / revoke) under the
/// same <c>/api/auth</c> URL prefix; routes use absolute paths so the URL
/// contract is preserved byte-for-byte while each class owns its own
/// narrow DI ctor and explicit per-endpoint auth attribute.
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthOAuthController : ControllerBase
{
    private readonly IAdminAuditWriter _adminAuditWriter;
    private readonly ILogger<AuthOAuthController> _logger;
    private readonly UserManager<ApplicationUser> _identityUserManager;
    private readonly IOAuthConfigurationService _oauthConfigService;
    private readonly IOAuthSignInService _oauthSignInService;
    private readonly IOAuthAuthorizationCodeStore _oauthCodeStore;
    private readonly IOAuthLinkStateStore _linkStateStore;
    private readonly IAuthenticationSchemeProvider _schemeProvider;

    /// <summary>
    /// <c>AuthenticationProperties.Items</c> key carrying the link-state nonce
    /// through the provider round trip (inside the handler's protected state).
    /// </summary>
    internal const string LinkNonceItem = "sn.linkNonce";

    /// <summary>
    /// HttpOnly cookie holding the browser binding for an in-flight link. Lax,
    /// so it rides the provider's top-level redirect back to link-callback.
    /// </summary>
    internal const string LinkBindingCookieName = "sn_oauth_link";
    private const string LinkBindingCookiePath = "/api/auth/oauth";

    public AuthOAuthController(
        IAdminAuditWriter adminAuditWriter,
        ILogger<AuthOAuthController> logger,
        UserManager<ApplicationUser> identityUserManager,
        IOAuthConfigurationService oauthConfigService,
        IOAuthSignInService oauthSignInService,
        IOAuthAuthorizationCodeStore oauthCodeStore,
        IOAuthLinkStateStore linkStateStore,
        IAuthenticationSchemeProvider schemeProvider)
    {
        _adminAuditWriter = adminAuditWriter;
        _logger = logger;
        _identityUserManager = identityUserManager;
        _oauthConfigService = oauthConfigService;
        _oauthSignInService = oauthSignInService;
        _oauthCodeStore = oauthCodeStore;
        _linkStateStore = linkStateStore;
        _schemeProvider = schemeProvider;
    }

    [HttpGet("connected-accounts")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<List<ConnectedAccountDto>>>> GetConnectedAccounts()
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Ok(ApiResponse<List<ConnectedAccountDto>>.Fail("User not authenticated", "UNAUTHORIZED"));
            }

            var user = await _identityUserManager.FindByIdAsync(userId);
            if (user == null)
            {
                return Ok(ApiResponse<List<ConnectedAccountDto>>.Fail("User not found", "NOT_FOUND"));
            }

            var logins = await _identityUserManager.GetLoginsAsync(user);
            var accounts = logins.Select(l => new ConnectedAccountDto
            {
                Provider = l.LoginProvider,
                IsConnected = true,
                Email = user.Email
            }).ToList();

            return Ok(ApiResponse<List<ConnectedAccountDto>>.Ok(accounts, "Connected accounts retrieved"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting connected accounts");
            return Ok(ApiResponse<List<ConnectedAccountDto>>.Fail("Failed to get connected accounts", "ERROR"));
        }
    }

    [HttpGet("oauth/providers")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<OAuthProviderInfoDto>>>> GetOAuthProviders()
    {
        try
        {
            var cfg = await _oauthConfigService.GetResolvedAsync();
            var providers = new List<OAuthProviderInfoDto>();
            if (cfg.IsGoogleReady)
            {
                providers.Add(new OAuthProviderInfoDto { Name = "Google", DisplayName = "Google" });
            }
            if (cfg.IsAppleReady)
            {
                providers.Add(new OAuthProviderInfoDto { Name = "Apple", DisplayName = "Apple" });
            }
            return Ok(ApiResponse<List<OAuthProviderInfoDto>>.Ok(providers, "Providers retrieved"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing OAuth providers");
            return Ok(ApiResponse<List<OAuthProviderInfoDto>>.Fail("Failed to list providers", "OAUTH_ERROR"));
        }
    }

    [HttpGet("oauth/{provider}/challenge")]
    [AllowAnonymous]
    public async Task<IActionResult> OAuthChallenge(string provider, [FromQuery] string? returnTo = null, [FromQuery] bool rememberMe = false)
    {
        if (!TryMapProviderScheme(provider, out var scheme))
        {
            return BadRequest(ApiResponse<object>.Fail($"Unknown OAuth provider '{provider}'", "UNKNOWN_PROVIDER"));
        }

        if (!await IsSchemeRegisteredAsync(scheme))
        {
            return await RedirectToFrontendWithError(returnTo, "provider_unavailable",
                ProviderUnavailableMessage(provider));
        }

        var safeReturnTo = SanitiseReturnTo(returnTo);
        var redirectUri = $"/api/auth/oauth/{provider.ToLowerInvariant()}/signin?returnTo={HttpUtility.UrlEncode(safeReturnTo)}&rememberMe={(rememberMe ? "true" : "false")}";
        var props = new AuthenticationProperties { RedirectUri = redirectUri };
        props.Items["returnTo"] = safeReturnTo;
        props.Items["rememberMe"] = rememberMe ? "true" : "false";

        _logger.LogInformation("OAuth challenge issued for provider {Provider} (returnTo={ReturnTo})", scheme, safeReturnTo);
        return Challenge(props, scheme);
    }

    /// <summary>
    /// Callback landing for the external auth handler. Authenticates against the
    /// provider scheme, extracts the claims, create-or-links the
    /// <see cref="ApplicationUser"/>, issues JWT + refresh tokens, then redirects
    /// to the frontend callback page with the tokens in the URL fragment.
    /// </summary>
    [HttpGet("oauth/{provider}/signin")]
    [AllowAnonymous]
    public async Task<IActionResult> OAuthCallback(string provider, [FromQuery] string? returnTo = null, [FromQuery] bool rememberMe = false)
    {
        if (!TryMapProviderScheme(provider, out var scheme))
        {
            return BadRequest(ApiResponse<object>.Fail($"Unknown OAuth provider '{provider}'", "UNKNOWN_PROVIDER"));
        }

        var authResult = await HttpContext.AuthenticateAsync(scheme);
        if (!authResult.Succeeded || authResult.Principal == null)
        {
            var reason = authResult.Failure?.Message ?? "unknown";
            _logger.LogWarning("OAuth callback for {Provider} failed: {Reason}", scheme, reason);
            return await RedirectToFrontendWithError(returnTo, "oauth_failed", reason);
        }

        var principal = authResult.Principal;
        var providerKey = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = principal.FindFirstValue(ClaimTypes.Email) ?? principal.FindFirstValue("email");
        var firstName = principal.FindFirstValue(ClaimTypes.GivenName);
        var lastName = principal.FindFirstValue(ClaimTypes.Surname);
        var displayName = principal.FindFirstValue(ClaimTypes.Name);

        if (string.IsNullOrEmpty(providerKey))
        {
            _logger.LogError("OAuth callback for {Provider} missing NameIdentifier claim", scheme);
            return await RedirectToFrontendWithError(returnTo, "missing_provider_key",
                "External provider did not return a subject identifier.");
        }
        if (string.IsNullOrEmpty(email))
        {
            return await RedirectToFrontendWithError(returnTo, "missing_email",
                "External provider did not return an email address.");
        }

        // Prefer the rememberMe value carried via auth properties (set on challenge).
        var effectiveRememberMe = rememberMe;
        if (authResult.Properties?.Items != null &&
            authResult.Properties.Items.TryGetValue("rememberMe", out var rmRaw) &&
            bool.TryParse(rmRaw, out var rmParsed))
        {
            effectiveRememberMe = rmParsed;
        }

        // S14: a remembered device satisfies MFA here exactly as on password
        // login. The cookie is SameSite=Lax, path /, so it rides the
        // provider's top-level redirect back to this callback.
        Request.Cookies.TryGetValue(MfaController.TrustedDeviceCookieName, out var trustedDeviceToken);

        var result = await _oauthSignInService.SignInOrLinkAsync(new ExternalLoginContext
        {
            Provider = scheme,
            ProviderKey = providerKey,
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            DisplayName = displayName
        }, effectiveRememberMe, trustedDeviceToken, HttpContext.RequestAborted);

        // Clean up the external cookie scheme so the browser doesn't retain
        // it — on every outcome, so a refused sign-in leaves nothing behind.
        await SignOutExternalAsync();

        if (!result.Success)
        {
            return await RedirectToFrontendWithError(returnTo,
                result.ErrorCode ?? "signin_failed",
                result.ErrorMessage ?? "Sign-in failed.");
        }

        // Audit
        try
        {
            await _adminAuditWriter.LogAdminActionAsync(
                result.UserId!,
                email,
                result.RequiresMfa ? "OAuthLoginMfaPending" : result.IsNewUser ? "OAuthSignUp" : "OAuthLogin",
                "User",
                null,
                result.RequiresMfa
                    ? $"User passed {scheme} sign-in; MFA challenge issued (newLink={result.IsNewLink})"
                    : $"User signed in via {scheme} (new={result.IsNewUser}, newLink={result.IsNewLink})",
                ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString(),
                userAgent: Request.Headers.UserAgent.ToString(),
                isSuccessful: true);
        }
        catch (Exception auditEx)
        {
            _logger.LogWarning(auditEx, "Failed to audit OAuth login for user {UserId}", result.UserId);
        }

        var cfg = await _oauthConfigService.GetResolvedAsync();
        var frontendPath = cfg.FrontendCallbackPath;
        // W2-7: instead of shipping raw JWTs in the URL fragment (where they
        // land in browser history and can be read by any extension), mint a
        // one-time opaque code and store the tokens against it. The SPA
        // POSTs the code to /api/auth/oauth/exchange to pick up the tokens.
        var safeReturnTo = SanitiseReturnTo(returnTo);
        // S14: an MFA-pending result carries only the limited MFA token; the
        // session pair is minted by /api/mfa/validate after the second factor.
        var payload = new OAuthExchangePayload(
            AccessToken: result.RequiresMfa ? null : result.AccessToken!,
            RefreshToken: result.RequiresMfa ? null : result.RefreshToken!,
            Provider: scheme,
            ReturnTo: safeReturnTo,
            AspNetUserId: result.UserId!,
            IsNewUser: result.IsNewUser,
            IsNewLink: result.IsNewLink,
            RequiresMfa: result.RequiresMfa,
            MfaToken: result.RequiresMfa ? result.MfaToken : null,
            Email: result.RequiresMfa ? result.Email : null);
        var code = await _oauthCodeStore.IssueAsync(payload, TimeSpan.FromSeconds(60));
        var fragment = $"#code={HttpUtility.UrlEncode(code)}" +
                       $"&provider={HttpUtility.UrlEncode(scheme)}" +
                       $"&return_to={HttpUtility.UrlEncode(safeReturnTo)}";
        var target = frontendPath + fragment;
        return Redirect(target);
    }

    /// <summary>
    /// W2-7: exchange a one-time OAuth authorization code for the access +
    /// refresh tokens the callback minted. The code is single-use and
    /// expires after 60s; replays return 404. The response shape mirrors
    /// <see cref="TokenRefreshResponse"/> so the SPA can reuse the same
    /// session-bootstrap helper as login/refresh.
    /// </summary>
    [HttpPost("oauth/exchange")]
    [AllowAnonymous]
    public async Task<IActionResult> ExchangeOAuthCode([FromBody] OAuthExchangeRequest request, CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Code))
        {
            return BadRequest(ApiResponse<object>.Fail("code is required", "INVALID_REQUEST"));
        }

        var payload = await _oauthCodeStore.ConsumeAsync(request.Code, ct);
        if (payload is null)
        {
            return NotFound(ApiResponse<object>.Fail(
                "OAuth code is unknown, expired, or already used", "OAUTH_CODE_INVALID"));
        }

        return Ok(ApiResponse<OAuthExchangeResponse>.Ok(new OAuthExchangeResponse
        {
            AccessToken = payload.AccessToken ?? string.Empty,
            RefreshToken = payload.RefreshToken ?? string.Empty,
            Provider = payload.Provider,
            ReturnTo = payload.ReturnTo,
            IsNewUser = payload.IsNewUser,
            IsNewLink = payload.IsNewLink,
            RequiresMfa = payload.RequiresMfa,
            MfaToken = payload.MfaToken,
            Email = payload.Email,
        }, payload.RequiresMfa ? "MFA verification required" : "OAuth code exchanged"));
    }

    /// <summary>
    /// Starts linking an external provider to the signed-in caller. Mints a
    /// server-side, single-use link state for this user (S13 / FIND-069): the
    /// nonce rides in the protected <see cref="AuthenticationProperties"/>
    /// items and the browser binding in an HttpOnly cookie. The callback URL
    /// carries no user id.
    /// </summary>
    [HttpGet("oauth/{provider}/link-challenge")]
    [Authorize]
    public async Task<IActionResult> OAuthLinkChallenge(string provider, [FromQuery] string? returnTo = null)
    {
        if (!TryMapProviderScheme(provider, out var scheme))
        {
            return BadRequest(ApiResponse<object>.Fail($"Unknown OAuth provider '{provider}'", "UNKNOWN_PROVIDER"));
        }

        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        // Provider handlers are registered at startup only when credentials
        // exist. Challenging an unregistered scheme throws inside the auth
        // middleware and strands the browser on this API URL; send the user
        // back to where they clicked with a real explanation instead.
        if (!await IsSchemeRegisteredAsync(scheme))
        {
            return await RedirectToFrontendWithError(returnTo, "provider_unavailable",
                ProviderUnavailableMessage(provider), flow: "link");
        }

        var safeReturnTo = SanitiseReturnTo(returnTo);
        var ticket = await _linkStateStore.IssueAsync(userId, scheme, HttpContext.RequestAborted);
        Response.Cookies.Append(LinkBindingCookieName, ticket.BrowserBinding, LinkBindingCookieOptions(_linkStateStore.Lifetime));

        var redirectUri = $"/api/auth/oauth/{provider.ToLowerInvariant()}/link-callback" +
                          $"?returnTo={HttpUtility.UrlEncode(safeReturnTo)}";
        var props = new AuthenticationProperties { RedirectUri = redirectUri };
        props.Items[LinkNonceItem] = ticket.Nonce;
        props.Items["returnTo"] = safeReturnTo;
        return Challenge(props, scheme);
    }

    /// <summary>
    /// Redirect target of the provider round trip started by
    /// <see cref="OAuthLinkChallenge"/>. Anonymous only because it is that
    /// redirect target: the provider's top-level navigation back carries no
    /// bearer header and not the SameSite=Strict auth cookie. Authority comes
    /// from the link state instead — the account to link is read solely from
    /// the state consumed here exactly once (bound to this provider and to the
    /// browser that started the link); any <c>userId</c> in the query string
    /// is ignored.
    /// </summary>
    [HttpGet("oauth/{provider}/link-callback")]
    [AllowAnonymous]
    public async Task<IActionResult> OAuthLinkCallback(string provider, [FromQuery] string? returnTo = null)
    {
        if (!TryMapProviderScheme(provider, out var scheme))
        {
            return BadRequest(ApiResponse<object>.Fail($"Unknown OAuth provider '{provider}'", "UNKNOWN_PROVIDER"));
        }

        var browserBinding = Request.Cookies[LinkBindingCookieName];
        Response.Cookies.Delete(LinkBindingCookieName, LinkBindingCookieOptions(maxAge: null));

        var authResult = await HttpContext.AuthenticateAsync(scheme);
        if (!authResult.Succeeded || authResult.Principal == null)
        {
            await SignOutExternalAsync();
            return await RedirectToFrontendWithError(returnTo, "oauth_failed",
                authResult.Failure?.Message ?? "External authentication failed.", flow: "link");
        }

        var items = authResult.Properties?.Items;
        if (items != null && items.TryGetValue("returnTo", out var protectedReturnTo) && !string.IsNullOrEmpty(protectedReturnTo))
        {
            returnTo = protectedReturnTo;
        }

        string? nonce = null;
        items?.TryGetValue(LinkNonceItem, out nonce);
        var state = await _linkStateStore.ConsumeAsync(nonce, scheme, browserBinding, HttpContext.RequestAborted);
        if (state == null)
        {
            await SignOutExternalAsync();
            return await RedirectToFrontendWithError(returnTo, "link_state_invalid",
                "This link request is invalid or has expired. Start linking again from your account settings.", flow: "link");
        }

        // A caller who is still recognisably signed in must be the user the state was minted for.
        var callerId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrEmpty(callerId) && !string.Equals(callerId, state.AspNetUserId, StringComparison.Ordinal))
        {
            _logger.LogWarning("OAuth link state for {StateUser} presented by signed-in user {Caller}", state.AspNetUserId, callerId);
            await SignOutExternalAsync();
            return await RedirectToFrontendWithError(returnTo, "link_state_invalid",
                "This link request was started by a different account.", flow: "link");
        }

        var principal = authResult.Principal;
        var providerKey = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = principal.FindFirstValue(ClaimTypes.Email) ?? principal.FindFirstValue("email") ?? "";
        if (string.IsNullOrEmpty(providerKey))
        {
            await SignOutExternalAsync();
            return await RedirectToFrontendWithError(returnTo, "missing_provider_key",
                "External provider did not return a subject identifier.", flow: "link");
        }

        var linkResult = await _oauthSignInService.LinkFromConsumedStateAsync(state, new ExternalLoginContext
        {
            Provider = scheme,
            ProviderKey = providerKey,
            Email = email,
            FirstName = principal.FindFirstValue(ClaimTypes.GivenName),
            LastName = principal.FindFirstValue(ClaimTypes.Surname),
            DisplayName = principal.FindFirstValue(ClaimTypes.Name)
        }, HttpContext.RequestAborted);

        await SignOutExternalAsync();

        if (!linkResult.Success)
        {
            return await RedirectToFrontendWithError(returnTo, linkResult.ErrorCode ?? "link_failed",
                linkResult.ErrorMessage ?? "Could not link account.", flow: "link");
        }

        var cfg = await _oauthConfigService.GetResolvedAsync();
        var target = cfg.FrontendCallbackPath +
                     $"#linked={HttpUtility.UrlEncode(scheme)}&return_to={HttpUtility.UrlEncode(SanitiseReturnTo(returnTo))}";
        return Redirect(target);
    }

    private CookieOptions LinkBindingCookieOptions(TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = LinkBindingCookiePath,
        MaxAge = maxAge,
        IsEssential = true,
    };

    private async Task SignOutExternalAsync()
    {
        try { await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme); }
        catch (Exception ex) { _logger.LogDebug(ex, "External scheme sign-out failed after link callback — cookie may persist"); }
    }

    [HttpDelete("oauth/{provider}/unlink")]
    [Authorize]
    public async Task<IActionResult> OAuthUnlink(string provider)
    {
        if (!TryMapProviderScheme(provider, out var scheme))
        {
            return BadRequest(ApiResponse<object>.Fail($"Unknown OAuth provider '{provider}'", "UNKNOWN_PROVIDER"));
        }

        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var user = await _identityUserManager.FindByIdAsync(userId);
        if (user == null) return Ok(ApiResponse<object>.Fail("User not found", "NOT_FOUND"));

        var logins = await _identityUserManager.GetLoginsAsync(user);
        var match = logins.FirstOrDefault(l =>
            string.Equals(l.LoginProvider, scheme, StringComparison.OrdinalIgnoreCase));
        if (match == null)
        {
            return Ok(ApiResponse<object>.Ok(new { }, "Nothing to unlink"));
        }

        // Require at least one remaining authentication method (password or another login).
        var hasPassword = await _identityUserManager.HasPasswordAsync(user);
        if (!hasPassword && logins.Count <= 1)
        {
            return Ok(ApiResponse<object>.Fail(
                "Cannot unlink last sign-in method. Set a password first.",
                "LAST_SIGNIN_METHOD"));
        }

        var removeResult = await _identityUserManager.RemoveLoginAsync(user, match.LoginProvider, match.ProviderKey);
        if (!removeResult.Succeeded)
        {
            return Ok(ApiResponse<object>.Fail("Failed to unlink provider", "UNLINK_FAILED"));
        }
        _logger.LogInformation("User {UserId} unlinked {Provider}", userId, scheme);
        return Ok(ApiResponse<object>.Ok(new { }, "Provider unlinked"));
    }

    private static bool TryMapProviderScheme(string provider, out string scheme)
    {
        switch ((provider ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "google":
                scheme = GoogleDefaults.AuthenticationScheme;
                return true;
            case "apple":
                scheme = AppleAuthenticationDefaults.AuthenticationScheme;
                return true;
            default:
                scheme = "";
                return false;
        }
    }

    /// <summary>
    /// Only allow local-relative paths as returnTo. Prevents open-redirect abuse.
    /// </summary>
    private static string SanitiseReturnTo(string? returnTo)
    {
        if (string.IsNullOrWhiteSpace(returnTo)) return "/app";
        if (returnTo.StartsWith('/') && !returnTo.StartsWith("//")) return returnTo;
        return "/app";
    }

    /// <summary>
    /// A provider is usable only when its authentication handler was
    /// registered at startup (see OAuthRegistrationExtensions); the resolved
    /// configuration alone can be newer than the running handler set.
    /// </summary>
    private async Task<bool> IsSchemeRegisteredAsync(string scheme)
        => await _schemeProvider.GetSchemeAsync(scheme) is not null;

    private static string ProviderUnavailableMessage(string provider)
    {
        var display = provider.Trim().ToLowerInvariant() switch
        {
            "google" => "Google",
            "apple" => "Apple",
            _ => provider,
        };
        return $"{display} sign-in is not configured on this server.";
    }

    /// <param name="flow">
    /// "link" when the redirect ends an account-linking attempt by a signed-in
    /// user, so the callback page can send them back to where they started
    /// instead of to the sign-in form.
    /// </param>
    private async Task<IActionResult> RedirectToFrontendWithError(string? returnTo, string code, string message, string? flow = null)
    {
        var cfg = await _oauthConfigService.GetResolvedAsync().ConfigureAwait(false);
        var target = cfg.FrontendCallbackPath +
                     $"#error={HttpUtility.UrlEncode(code)}" +
                     $"&error_description={HttpUtility.UrlEncode(message)}" +
                     $"&return_to={HttpUtility.UrlEncode(SanitiseReturnTo(returnTo))}";
        if (!string.IsNullOrEmpty(flow))
        {
            target += $"&flow={HttpUtility.UrlEncode(flow)}";
        }
        return Redirect(target);
    }
}
