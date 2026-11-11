using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ValidationException = FluentValidation.ValidationException;

namespace SailNexus.Filters;

public class ValidationFilter : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (!context.ModelState.IsValid)
        {
            var errors = context.ModelState
                .Where(x => x.Value?.Errors.Count > 0)
                .ToDictionary(
                    kvp => kvp.Key,
                    kvp => kvp.Value?.Errors.Select(e => e.ErrorMessage).ToArray() ?? Array.Empty<string>()
                );

            var response = new ValidationErrorResponse
            {
                Message = "Validation failed",
                Errors = errors,
                Timestamp = DateTime.UtcNow
            };

            context.Result = new BadRequestObjectResult(response);
        }

        base.OnActionExecuting(context);
    }
}

public class ValidationErrorResponse
{
    public string Message { get; set; } = "";
    public Dictionary<string, string[]> Errors { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

public class SecurityHeadersFilter : ActionFilterAttribute
{
    public override void OnActionExecuted(ActionExecutedContext context)
    {
        var headers = context.HttpContext.Response.Headers;

        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["X-XSS-Protection"] = "1; mode=block";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: https:; font-src 'self'; connect-src 'self';";

        base.OnActionExecuted(context);
    }
}

public class InputSanitizationFilter : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        foreach (var parameter in context.ActionArguments)
        {
            if (parameter.Value is string stringValue)
            {
                context.ActionArguments[parameter.Key] = SanitizeString(stringValue);
            }
            else if (parameter.Value != null)
            {
                SanitizeObject(parameter.Value);
            }
        }

        base.OnActionExecuting(context);
    }

    private string SanitizeString(string input)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        return input
            .Replace("<script", "&lt;script", StringComparison.OrdinalIgnoreCase)
            .Replace("</script", "&lt;/script", StringComparison.OrdinalIgnoreCase)
            .Replace("javascript:", "javascript&#58;", StringComparison.OrdinalIgnoreCase)
            .Replace("vbscript:", "vbscript&#58;", StringComparison.OrdinalIgnoreCase)
            .Replace("onload=", "onload&#61;", StringComparison.OrdinalIgnoreCase)
            .Replace("onerror=", "onerror&#61;", StringComparison.OrdinalIgnoreCase)
            .Replace("onclick=", "onclick&#61;", StringComparison.OrdinalIgnoreCase)
            .Replace("onmouseover=", "onmouseover&#61;", StringComparison.OrdinalIgnoreCase)
            .Trim();
    }

    private void SanitizeObject(object obj)
    {
        var properties = obj.GetType().GetProperties()
            .Where(p => p.PropertyType == typeof(string) && p.CanWrite && p.CanRead);

        foreach (var property in properties)
        {
            var value = property.GetValue(obj) as string;
            if (value != null)
            {
                property.SetValue(obj, SanitizeString(value));
            }
        }
    }
}