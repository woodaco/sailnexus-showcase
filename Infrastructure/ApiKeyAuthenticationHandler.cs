using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace SailNexus.Infrastructure;

public class ApiKeyAuthenticationSchemeOptions : AuthenticationSchemeOptions { }

public class ApiKeyAuthenticationHandler : AuthenticationHandler<ApiKeyAuthenticationSchemeOptions>
{
    private const string ApiKeyHeaderName = "X-API-Key";

    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<ApiKeyAuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var providedApiKey = Request.Headers[ApiKeyHeaderName].FirstOrDefault();

        if (string.IsNullOrEmpty(providedApiKey))
            return Task.FromResult(AuthenticateResult.NoResult());

        var expectedApiKey = Context.RequestServices
            .GetRequiredService<IConfiguration>()["PythonScraperService:ApiKey"];

        if (string.IsNullOrEmpty(expectedApiKey))
        {
            Logger.LogError("PythonScraperService:ApiKey is not configured");
            return Task.FromResult(AuthenticateResult.Fail("API key not configured"));
        }

        var providedHash = CryptoUtility.ComputeSha256Bytes(providedApiKey);
        var expectedHash = CryptoUtility.ComputeSha256Bytes(expectedApiKey);

        if (!CryptographicOperations.FixedTimeEquals(providedHash, expectedHash))
            return Task.FromResult(AuthenticateResult.Fail("Invalid API key"));

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, "PythonScraperService"),
            new Claim(ClaimTypes.Role, "Service"),
            new Claim(ClaimTypes.Role, "Admin"),
            new Claim(ClaimTypes.Role, "SuperAdmin"),
            new Claim("auth_method", "api_key")
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
