using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Cryptography;
using System.Text;

namespace SailNexus.Infrastructure;

/// <summary>
/// API Key authentication attribute for external services like Python scraper
/// </summary>
public class ApiKeyAuthenticationAttribute : Attribute, IAsyncAuthorizationFilter
{
    private const string ApiKeyHeaderName = "X-API-Key";
    private const string SignatureHeaderName = "X-Signature";
    private const string TimestampHeaderName = "X-Timestamp";

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<ApiKeyAuthenticationAttribute>>();

        try
        {
            // Get headers
            var request = context.HttpContext.Request;
            var providedApiKey = request.Headers[ApiKeyHeaderName].FirstOrDefault();
            var providedSignature = request.Headers[SignatureHeaderName].FirstOrDefault();
            var providedTimestamp = request.Headers[TimestampHeaderName].FirstOrDefault();

            // Check if API key is provided
            if (string.IsNullOrEmpty(providedApiKey))
            {
                logger.LogWarning("API key authentication failed: No API key provided");
                context.Result = new UnauthorizedObjectResult(new { error = "API key is required" });
                return;
            }

            // Get expected API key from configuration
            var expectedApiKey = configuration["PythonScraperService:ApiKey"];
            if (string.IsNullOrEmpty(expectedApiKey))
            {
                logger.LogError("API key authentication failed: No API key configured in settings");
                context.Result = new UnauthorizedObjectResult(new { error = "API key configuration error" });
                return;
            }

            // Validate API key using constant-time comparison on SHA256 hashes
            // SECURITY: Hashing first ensures equal-length inputs, preventing timing attacks
            // that could leak key length when raw bytes differ in size
            var providedKeyHash = CryptoUtility.ComputeSha256Bytes(providedApiKey);
            var expectedKeyHash = CryptoUtility.ComputeSha256Bytes(expectedApiKey);

            if (!CryptographicOperations.FixedTimeEquals(providedKeyHash, expectedKeyHash))
            {
                logger.LogWarning("API key authentication failed: Invalid API key provided");
                context.Result = new UnauthorizedObjectResult(new { error = "Invalid API key" });
                return;
            }

            // Validate HMAC signature when signing secret is configured (mandatory)
            var signingSecret = configuration["PythonScraperService:SigningSecret"];
            if (!string.IsNullOrEmpty(signingSecret))
            {
                if (string.IsNullOrEmpty(providedSignature) || string.IsNullOrEmpty(providedTimestamp))
                {
                    logger.LogWarning("Request missing required signature headers when signing is configured");
                    context.Result = new UnauthorizedObjectResult(new { error = "Signature required" });
                    return;
                }
                if (!await ValidateSignatureAsync(context.HttpContext, providedSignature, providedTimestamp, signingSecret, logger))
                {
                    context.Result = new UnauthorizedObjectResult(new { error = "Invalid signature" });
                    return;
                }
            }

            logger.LogDebug("API key authentication successful");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during API key authentication");
            context.Result = new UnauthorizedObjectResult(new { error = "Authentication error" });
        }
    }

    private static async Task<bool> ValidateSignatureAsync(HttpContext context, string providedSignature, string providedTimestamp, string signingSecret, ILogger logger)
    {
        try
        {
            // Validate timestamp (prevent replay attacks)
            if (!long.TryParse(providedTimestamp, out var timestamp))
            {
                logger.LogWarning("Invalid timestamp format: {Timestamp}", providedTimestamp);
                return false;
            }

            var requestTime = DateTimeOffset.FromUnixTimeSeconds(timestamp);
            var currentTime = DateTimeOffset.UtcNow;
            var timeDifference = Math.Abs((currentTime - requestTime).TotalMinutes);

            // Allow 5 minutes tolerance
            if (timeDifference > 5)
            {
                logger.LogWarning("Request timestamp too old: {TimeDifference} minutes", timeDifference);
                return false;
            }

            // Create signature payload
            var method = context.Request.Method;
            var path = context.Request.Path.Value ?? "";
            var queryString = context.Request.QueryString.Value ?? "";

            // Read body for POST requests
            string body = "";
            if (method == "POST" || method == "PUT" || method == "PATCH")
            {
                context.Request.EnableBuffering();
                using var reader = new StreamReader(context.Request.Body, leaveOpen: true);
                body = await reader.ReadToEndAsync();
                context.Request.Body.Position = 0;
            }

            var payload = $"{method}\n{path}{queryString}\n{providedTimestamp}\n{body}";

            // Calculate expected signature
            var expectedSignature = CalculateHmacSha256(payload, signingSecret);

            // Compare signatures using constant-time comparison on SHA256 hashes
            // SECURITY: Hashing first ensures equal-length inputs, preventing timing attacks
            var providedSigHash = CryptoUtility.ComputeSha256Bytes(providedSignature);
            var expectedSigHash = CryptoUtility.ComputeSha256Bytes(expectedSignature);

            if (!CryptographicOperations.FixedTimeEquals(providedSigHash, expectedSigHash))
            {
                logger.LogWarning(
                    "Signature mismatch for request {Method} {Path}. " +
                    "BodyLength={BodyLength}, TimestampAge={TimestampAge:F1}s, " +
                    "PayloadPreview={PayloadPreview}",
                    context.Request.Method, context.Request.Path,
                    body.Length,
                    Math.Abs((currentTime - requestTime).TotalSeconds),
                    body.Length > 100 ? body[..100] + "..." : body);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error validating signature");
            return false;
        }
    }

    private static string CalculateHmacSha256(string data, string secret)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var dataBytes = Encoding.UTF8.GetBytes(data);

        using var hmac = new HMACSHA256(keyBytes);
        var hashBytes = hmac.ComputeHash(dataBytes);
        return Convert.ToBase64String(hashBytes);
    }
}

public class ApiKeyPolicyAttribute : AuthorizeAttribute
{
    public ApiKeyPolicyAttribute() : base("ApiKeyPolicy")
    {
    }
}

public class ApiKeyAuthenticationConfiguration
{
    public string ApiKey { get; set; } = string.Empty;
    public string SigningSecret { get; set; } = string.Empty;
    public bool RequireSignature { get; set; } = false;
    public int TimestampToleranceMinutes { get; set; } = 5;
    public string[] AllowedIpAddresses { get; set; } = Array.Empty<string>();
}
