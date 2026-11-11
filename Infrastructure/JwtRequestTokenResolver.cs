using Microsoft.AspNetCore.Http;

namespace SailNexus.Infrastructure;

/// <summary>
/// Finds a JWT for requests that cannot carry an <c>Authorization</c> header.
/// Two narrow cases, each scoped to the paths that need it so the bearer
/// header stays the only credential everywhere else:
/// <list type="bullet">
///   <item>SignalR hub connections pass the token as the <c>access_token</c>
///   query parameter (the browser WebSocket API cannot set headers).</item>
///   <item>The OAuth account-link challenge is a full-page navigation started
///   by <c>window.location</c>, which sends cookies but no header. The SPA
///   mirrors its JWT into the SameSite=Strict <c>auth_token</c> cookie for
///   server-rendered layouts; the challenge reads that mirror.</item>
/// </list>
/// </summary>
public static class JwtRequestTokenResolver
{
    public const string AuthTokenCookieName = "auth_token";

    private static readonly string[] HubPathPrefixes =
    [
        "/scraperHub",
        "/notificationHub",
        "/priceUpdateHub",
        "/recommendationHub",
        "/schedulingHub",
        "/semanticIntelligenceHub",
        "/llmActivityHub",
    ];

    public static string? Resolve(HttpRequest request)
    {
        var path = request.Path;

        var accessToken = request.Query["access_token"].ToString();
        if (!string.IsNullOrEmpty(accessToken) && IsHubPath(path))
        {
            return accessToken;
        }

        if (IsOAuthLinkChallengePath(path) &&
            !request.Headers.ContainsKey("Authorization") &&
            request.Cookies.TryGetValue(AuthTokenCookieName, out var cookieToken) &&
            !string.IsNullOrWhiteSpace(cookieToken))
        {
            return cookieToken;
        }

        return null;
    }

    public static bool IsHubPath(PathString path)
    {
        foreach (var prefix in HubPathPrefixes)
        {
            if (path.StartsWithSegments(prefix)) return true;
        }
        return false;
    }

    /// <summary>Matches <c>/api/auth/oauth/{provider}/link-challenge</c> exactly (any casing).</summary>
    public static bool IsOAuthLinkChallengePath(PathString path)
    {
        if (!path.HasValue) return false;
        var segments = path.Value!.Trim('/').Split('/');
        return segments.Length == 5 &&
               segments[0].Equals("api", StringComparison.OrdinalIgnoreCase) &&
               segments[1].Equals("auth", StringComparison.OrdinalIgnoreCase) &&
               segments[2].Equals("oauth", StringComparison.OrdinalIgnoreCase) &&
               segments[3].Length > 0 &&
               segments[4].Equals("link-challenge", StringComparison.OrdinalIgnoreCase);
    }
}
