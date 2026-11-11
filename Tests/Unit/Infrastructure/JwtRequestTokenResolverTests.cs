using Microsoft.AspNetCore.Http;
using SailNexus.Infrastructure;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

[Trait("Category", "Unit")]
public class JwtRequestTokenResolverTests
{
    private static HttpRequest Request(string path, string? query = null, string? cookie = null, string? authHeader = null)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = path;
        if (query is not null) ctx.Request.QueryString = new QueryString(query);
        if (cookie is not null) ctx.Request.Headers.Cookie = cookie;
        if (authHeader is not null) ctx.Request.Headers.Authorization = authHeader;
        return ctx.Request;
    }

    [Theory]
    [InlineData("/scraperHub")]
    [InlineData("/notificationHub/negotiate")]
    [InlineData("/llmActivityHub")]
    public void Resolve_HubPathWithAccessToken_ReturnsQueryToken(string path)
    {
        var token = JwtRequestTokenResolver.Resolve(Request(path, "?access_token=hub-jwt"));
        Assert.Equal("hub-jwt", token);
    }

    [Fact]
    public void Resolve_NonHubPathWithAccessToken_IgnoresQuery()
    {
        Assert.Null(JwtRequestTokenResolver.Resolve(Request("/api/listings", "?access_token=leaked")));
    }

    [Fact]
    public void Resolve_LinkChallengeWithCookie_ReturnsCookieToken()
    {
        var token = JwtRequestTokenResolver.Resolve(
            Request("/api/auth/oauth/google/link-challenge", "?returnTo=/app/profile", cookie: "auth_token=cookie-jwt"));
        Assert.Equal("cookie-jwt", token);
    }

    [Fact]
    public void Resolve_LinkChallengeWithAuthorizationHeader_LeavesHeaderAuthority()
    {
        var token = JwtRequestTokenResolver.Resolve(
            Request("/api/auth/oauth/google/link-challenge", cookie: "auth_token=cookie-jwt", authHeader: "Bearer header-jwt"));
        Assert.Null(token);
    }

    [Theory]
    [InlineData("/api/auth/oauth/google/link-callback")]
    [InlineData("/api/auth/oauth/google/challenge")]
    [InlineData("/api/auth/oauth/google/unlink")]
    [InlineData("/api/listings")]
    [InlineData("/api/auth/oauth/link-challenge")]
    public void Resolve_OtherPathsWithCookie_IgnoreCookie(string path)
    {
        Assert.Null(JwtRequestTokenResolver.Resolve(Request(path, cookie: "auth_token=cookie-jwt")));
    }

    [Fact]
    public void IsOAuthLinkChallengePath_IsCaseInsensitive()
    {
        Assert.True(JwtRequestTokenResolver.IsOAuthLinkChallengePath("/API/Auth/OAuth/Apple/Link-Challenge"));
        Assert.False(JwtRequestTokenResolver.IsOAuthLinkChallengePath("/api/auth/oauth//link-challenge"));
    }
}
