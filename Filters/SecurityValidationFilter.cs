using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SailNexus.Infrastructure;
using System.Collections;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SailNexus.Filters;

public class SecurityValidationFilter : IAsyncActionFilter
{
    private readonly ILogger<SecurityValidationFilter> _logger;
    private readonly IStructuredLoggingService _structuredLogging;

    // Common injection patterns
    private static readonly Regex SqlInjectionPattern = new(@"(\b(SELECT|INSERT|UPDATE|DELETE|DROP|CREATE|ALTER|EXEC|UNION|SCRIPT)\b|--|/\*|\*/|;|'|""|<|>)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex XssPattern = new(@"<script[^>]*>.*?</script>|javascript:|on\w+\s*=|<iframe|<object|<embed|<link|<meta", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PathTraversalPattern = new(@"(\.\./|\.\.\\|%2e%2e%2f|%2e%2e%5c)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CommandInjectionPattern = new(@"(\b(cmd|sh|bash|powershell|exec|system|eval|import|require)\b|&|\||\$\(|\`)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    // LDAP injection check removed — this app doesn't use LDAP, and the pattern
    // matched *, (, ), \, /, null, nil which caused false positives on normal input.

    public SecurityValidationFilter(ILogger<SecurityValidationFilter> logger, IStructuredLoggingService structuredLogging)
    {
        _logger = logger;
        _structuredLogging = structuredLogging;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var correlationId = _structuredLogging.GetCurrentCorrelationId();
        var ipAddress = GetClientIpAddress(context.HttpContext);
        var userAgent = context.HttpContext.Request.Headers["User-Agent"].FirstOrDefault() ?? "Unknown";
        var endpoint = context.HttpContext.Request.Path;

        try
        {
            var queryValidationResult = ValidateQueryParameters(context.HttpContext.Request.Query);
            if (!queryValidationResult.IsValid)
            {
                await LogSecurityViolation(context, queryValidationResult, "Query Parameters", correlationId, ipAddress, userAgent, endpoint);
                context.Result = new BadRequestObjectResult(new { error = "Invalid input detected", details = queryValidationResult.Issues });
                return;
            }

            var headerValidationResult = ValidateHeaders(context.HttpContext.Request.Headers);
            if (!headerValidationResult.IsValid)
            {
                await LogSecurityViolation(context, headerValidationResult, "Headers", correlationId, ipAddress, userAgent, endpoint);
                context.Result = new BadRequestObjectResult(new { error = "Invalid headers detected", details = headerValidationResult.Issues });
                return;
            }

            var parameterValidationResult = ValidateActionParameters(context.ActionArguments);
            if (!parameterValidationResult.IsValid)
            {
                await LogSecurityViolation(context, parameterValidationResult, "Action Parameters", correlationId, ipAddress, userAgent, endpoint);
                context.Result = new BadRequestObjectResult(new { error = "Invalid parameters detected", details = parameterValidationResult.Issues });
                return;
            }

            if (HttpMethods.IsPost(context.HttpContext.Request.Method) || HttpMethods.IsPut(context.HttpContext.Request.Method))
            {
                var bodyValidationResult = await ValidateRequestBody(context.HttpContext.Request);
                if (!bodyValidationResult.IsValid)
                {
                    await LogSecurityViolation(context, bodyValidationResult, "Request Body", correlationId, ipAddress, userAgent, endpoint);
                    context.Result = new BadRequestObjectResult(new { error = "Invalid request body detected", details = bodyValidationResult.Issues });
                    return;
                }
            }

            await next();
        }
        catch (Exception ex)
        {
            _structuredLogging.LogError(ex, "SecurityValidation", "SecurityValidationFilter",
                "Error during security validation", correlationId);

            // Allow the request through on validation errors to prevent DoS via filter exceptions.
            await next();
        }
    }

    private ValidationResult ValidateQueryParameters(IQueryCollection queryCollection)
    {
        var result = new ValidationResult { IsValid = true };
        var issues = new List<string>();

        foreach (var query in queryCollection)
        {
            var key = query.Key;
            var values = query.Value;

            if (ContainsMaliciousPattern(key))
            {
                issues.Add($"Malicious pattern detected in query key: {key}");
                result.IsValid = false;
            }

            foreach (var value in values)
            {
                if (string.IsNullOrEmpty(value)) continue;

                if (ContainsMaliciousPattern(value))
                {
                    issues.Add($"Malicious pattern detected in query value for key '{key}': {value}");
                    result.IsValid = false;
                }

                // 1000 char cap — potential DoS via oversized query strings.
                if (value.Length > 1000)
                {
                    issues.Add($"Excessively long query value for key '{key}': {value.Length} characters");
                    result.IsValid = false;
                }
            }
        }

        result.Issues = issues;
        return result;
    }

    private ValidationResult ValidateHeaders(IHeaderDictionary headers)
    {
        var result = new ValidationResult { IsValid = true };
        var issues = new List<string>();

        foreach (var header in headers)
        {
            var key = header.Key;
            var values = header.Value;

            if (IsStandardHeader(key)) continue;

            if (ContainsMaliciousPattern(key))
            {
                issues.Add($"Malicious pattern detected in header key: {key}");
                result.IsValid = false;
            }

            foreach (var value in values)
            {
                if (string.IsNullOrEmpty(value)) continue;

                if (ContainsMaliciousPattern(value))
                {
                    issues.Add($"Malicious pattern detected in header value for key '{key}': {value}");
                    result.IsValid = false;
                }

                if (value.Length > 2000)
                {
                    issues.Add($"Excessively long header value for key '{key}': {value.Length} characters");
                    result.IsValid = false;
                }
            }
        }

        result.Issues = issues;
        return result;
    }

    private ValidationResult ValidateActionParameters(IDictionary<string, object?> actionArguments)
    {
        var result = new ValidationResult { IsValid = true };
        var issues = new List<string>();

        foreach (var argument in actionArguments)
        {
            var key = argument.Key;
            var value = argument.Value;

            if (value == null) continue;

            // Complex objects are validated by model binding/validation. Their ToString()
            // leaks type metadata that would false-positive here.
            if (value is IDictionary || value is IList || value.GetType().IsClass && value.GetType() != typeof(string))
            {
                continue;
            }

            var stringValue = value.ToString();
            if (string.IsNullOrEmpty(stringValue)) continue;

            if (ContainsMaliciousPattern(stringValue))
            {
                issues.Add($"Malicious pattern detected in parameter '{key}': {stringValue}");
                result.IsValid = false;
            }

            if (value is string strValue && strValue.Length > 5000)
            {
                issues.Add($"Excessively long string parameter '{key}': {strValue.Length} characters");
                result.IsValid = false;
            }
        }

        result.Issues = issues;
        return result;
    }

    private async Task<ValidationResult> ValidateRequestBody(HttpRequest request)
    {
        var result = new ValidationResult { IsValid = true };
        var issues = new List<string>();

        try
        {
            var contentType = request.ContentType?.ToLower();
            if (contentType == null || (!contentType.Contains("application/json") && !contentType.Contains("application/x-www-form-urlencoded")))
            {
                return result;
            }

            request.EnableBuffering();
            request.Body.Position = 0;
            using var reader = new StreamReader(request.Body, encoding: System.Text.Encoding.UTF8, leaveOpen: true);
            var bodyContent = await reader.ReadToEndAsync();
            request.Body.Position = 0;

            if (string.IsNullOrEmpty(bodyContent))
            {
                return result;
            }

            if (bodyContent.Length > 50000)
            {
                issues.Add($"Excessively large request body: {bodyContent.Length} characters");
                result.IsValid = false;
            }

            if (contentType.Contains("application/json"))
            {
                try
                {
                    // JSON naturally contains quotes/brackets/angles that false-positive the
                    // injection regexes. Parse for syntactic validity only; content-level
                    // security is handled by model validation and business rules downstream.
                    JsonDocument.Parse(bodyContent);
                }
                catch (JsonException)
                {
                    issues.Add("Invalid JSON format in request body");
                    result.IsValid = false;
                }
            }
            else if (ContainsMaliciousPattern(bodyContent))
            {
                issues.Add("Malicious pattern detected in request body");
                result.IsValid = false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating request body");
        }

        result.Issues = issues;
        return result;
    }

    private bool ContainsMaliciousPattern(string input)
    {
        if (string.IsNullOrEmpty(input)) return false;

        // Date/time strings contain colons, slashes, and dashes that false-positive.
        if (IsValidDateTimeString(input)) return false;

        return SqlInjectionPattern.IsMatch(input) ||
               XssPattern.IsMatch(input) ||
               PathTraversalPattern.IsMatch(input) ||
               CommandInjectionPattern.IsMatch(input);
    }

    private bool IsValidDateTimeString(string input)
    {
        if (DateTime.TryParse(input, out _))
            return true;

        if (DateTimeOffset.TryParse(input, out _))
            return true;

        var dateFormats = new[] { "yyyy-MM-dd", "MM/dd/yyyy", "dd/MM/yyyy", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ssZ" };
        foreach (var format in dateFormats)
        {
            if (DateTime.TryParseExact(input, format, null, System.Globalization.DateTimeStyles.None, out _))
                return true;
        }

        return false;
    }

    private bool IsStandardHeader(string headerName)
    {
        var standardHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Accept", "Accept-Charset", "Accept-Encoding", "Accept-Language", "Authorization",
            "Cache-Control", "Connection", "Content-Length", "Content-Type", "Cookie",
            "Date", "Expect", "From", "Host", "If-Match", "If-Modified-Since", "If-None-Match",
            "If-Range", "If-Unmodified-Since", "Max-Forwards", "Origin", "Pragma", "Proxy-Authorization",
            "Range", "Referer", "TE", "Trailer", "Transfer-Encoding", "Upgrade", "User-Agent", "Via", "Warning",
            "X-Requested-With", "X-Forwarded-For", "X-Forwarded-Host", "X-Forwarded-Proto", "X-Real-IP",
            "X-Correlation-ID", "X-API-Key"
        };

        return standardHeaders.Contains(headerName);
    }

    private string GetClientIpAddress(HttpContext context)
    {
        // ForwardedHeaders middleware already processes X-Forwarded-For
        // and updates RemoteIpAddress with the real client IP.
        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private Task LogSecurityViolation(ActionExecutingContext context, ValidationResult validationResult,
        string violationType, string? correlationId, string ipAddress, string userAgent, string endpoint)
    {
        var userId = context.HttpContext.User?.Identity?.Name ?? "anonymous";

        _structuredLogging.LogSecurityEvent(
            "InputValidationViolation",
            userId,
            ipAddress,
            userAgent,
            false,
            $"Type: {violationType}, Endpoint: {endpoint}, Issues: {string.Join(", ", validationResult.Issues)}",
            correlationId
        );

        _logger.LogWarning(
            "Security validation failed for {UserId} from {IpAddress} on {Endpoint}. Type: {ViolationType}, Issues: {Issues}",
            userId, ipAddress, endpoint, violationType, string.Join(", ", validationResult.Issues)
        );

        return Task.CompletedTask;
    }
}

public class ValidationResult
{
    public bool IsValid { get; set; }
    public List<string> Issues { get; set; } = new();
}