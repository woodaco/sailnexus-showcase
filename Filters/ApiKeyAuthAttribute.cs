using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Cryptography;
using System.Text;

namespace SailNexus.Filters;

/// <summary>
/// Validates X-API-Key against PythonScraperService:ApiKey using constant-time
/// comparison (FixedTimeEquals) to prevent timing attacks.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public class ApiKeyAuthAttribute : Attribute, IAuthorizationFilter
{
    private const string ApiKeyHeaderName = "X-API-Key";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<ApiKeyAuthAttribute>>();

        var providedApiKey = context.HttpContext.Request.Headers[ApiKeyHeaderName].FirstOrDefault();

        if (string.IsNullOrEmpty(providedApiKey))
        {
            logger.LogWarning("API key authentication failed: No API key provided for {Path}",
                context.HttpContext.Request.Path);
            context.Result = new UnauthorizedObjectResult(new { error = "Invalid API key" });
            return;
        }

        var expectedApiKey = configuration["PythonScraperService:ApiKey"];

        if (string.IsNullOrEmpty(expectedApiKey))
        {
            logger.LogError("API key authentication failed: PythonScraperService:ApiKey is not configured");
            context.Result = new UnauthorizedObjectResult(new { error = "Invalid API key" });
            return;
        }

        var providedKeyBytes = Encoding.UTF8.GetBytes(providedApiKey);
        var expectedKeyBytes = Encoding.UTF8.GetBytes(expectedApiKey);

        if (!CryptographicOperations.FixedTimeEquals(providedKeyBytes, expectedKeyBytes))
        {
            logger.LogWarning("API key authentication failed: Invalid API key provided for {Path}",
                context.HttpContext.Request.Path);
            context.Result = new UnauthorizedObjectResult(new { error = "Invalid API key" });
            return;
        }
    }
}
