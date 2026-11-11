using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SailNexus.Filters;

/// <summary>
/// Global action filter that rejects POST/PUT/PATCH actions whose [FromBody]
/// parameter bound to <c>null</c> (e.g. empty request body or literal <c>null</c>
/// JSON). Returns RFC 7807 ProblemDetails 400 naming the body parameter and
/// listing its required fields.
///
/// Background: ASP.NET Core's [ApiController] performs automatic 400 responses
/// for invalid model state, but a syntactically valid empty/absent body still
/// flows through as a <c>null</c> action argument and lets controllers crash on
/// NRE or silently no-op. This filter closes that gap consistently.
/// </summary>
public sealed class RequireNonEmptyBodyFilter : IAsyncActionFilter
{
    private static readonly string[] BodyMethods = { "POST", "PUT", "PATCH" };

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var method = context.HttpContext.Request.Method;
        if (!BodyMethods.Contains(method, StringComparer.OrdinalIgnoreCase))
        {
            await next();
            return;
        }

        if (context.ActionDescriptor is not ControllerActionDescriptor descriptor)
        {
            await next();
            return;
        }

        var bodyParam = descriptor.Parameters
            .OfType<ControllerParameterDescriptor>()
            .FirstOrDefault(p => p.BindingInfo?.BindingSource == BindingSource.Body
                              || p.ParameterInfo.GetCustomAttribute<FromBodyAttribute>() != null);

        if (bodyParam is null)
        {
            await next();
            return;
        }

        if (!context.ActionArguments.TryGetValue(bodyParam.Name, out var value) || value is null)
        {
            context.Result = BuildProblemDetails(context, bodyParam);
            return;
        }

        await next();
    }

    private static BadRequestObjectResult BuildProblemDetails(
        ActionExecutingContext context,
        ControllerParameterDescriptor bodyParam)
    {
        var requiredFields = GetRequiredFields(bodyParam.ParameterInfo.ParameterType);

        var problem = new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc7231#section-6.5.1",
            Title = "Request body is required.",
            Status = StatusCodes.Status400BadRequest,
            Detail = $"The '{bodyParam.Name}' request body must not be empty or null.",
            Instance = context.HttpContext.Request.Path,
        };

        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        problem.Extensions["parameter"] = bodyParam.Name;
        problem.Extensions["expectedType"] = bodyParam.ParameterInfo.ParameterType.Name;
        problem.Extensions["requiredFields"] = requiredFields;

        return new BadRequestObjectResult(problem)
        {
            ContentTypes = { "application/problem+json" },
        };
    }

    private static IReadOnlyList<string> GetRequiredFields(Type bodyType)
    {
        // Unwrap Nullable<T> if the parameter is declared as a nullable struct.
        var underlying = Nullable.GetUnderlyingType(bodyType) ?? bodyType;

        if (underlying.IsPrimitive || underlying == typeof(string) || underlying == typeof(decimal))
        {
            return Array.Empty<string>();
        }

        var props = underlying.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite || p.SetMethod is { IsPublic: true })
            .Where(IsRequired)
            .Select(p => ToCamelCase(p.Name))
            .ToArray();

        if (props.Length > 0)
        {
            return props;
        }

        // Fall back to listing every readable public property so callers see the
        // shape of the body even when no field is explicitly marked required.
        return underlying.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => ToCamelCase(p.Name))
            .ToArray();
    }

    private static bool IsRequired(PropertyInfo p)
    {
        if (p.GetCustomAttribute<System.ComponentModel.DataAnnotations.RequiredAttribute>() != null)
        {
            return true;
        }

        // C# 11 `required` keyword surfaces as RequiredMemberAttribute.
        return p.GetCustomAttributes()
            .Any(a => a.GetType().FullName == "System.Runtime.CompilerServices.RequiredMemberAttribute");
    }

    private static string ToCamelCase(string name)
    {
        if (string.IsNullOrEmpty(name) || char.IsLower(name[0]))
        {
            return name;
        }
        return char.ToLowerInvariant(name[0]) + name[1..];
    }
}
