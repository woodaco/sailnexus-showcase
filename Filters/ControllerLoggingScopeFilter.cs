using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace SailNexus.Filters;

/// <summary>
/// Global action filter (T-0313) that pushes a logging scope around every
/// controller action containing <c>{Action, UserId}</c>. Combined with the
/// wave-27 T-0314 correlation-id scope, every log line emitted from inside
/// MVC carries Action + UserId + CorrelationId without per-controller code.
/// </summary>
public sealed class ControllerLoggingScopeFilter : IAsyncActionFilter
{
    private readonly ILoggerFactory _loggerFactory;

    public ControllerLoggingScopeFilter(ILoggerFactory loggerFactory)
    {
        _loggerFactory = loggerFactory;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        string actionLabel;
        string categoryName;

        if (context.ActionDescriptor is ControllerActionDescriptor descriptor)
        {
            actionLabel = $"{descriptor.ControllerName}.{descriptor.ActionName}";
            categoryName = descriptor.ControllerTypeInfo.FullName ?? descriptor.ControllerName;
        }
        else
        {
            actionLabel = context.ActionDescriptor.DisplayName ?? "Unknown";
            categoryName = typeof(ControllerLoggingScopeFilter).FullName!;
        }

        var user = context.HttpContext.User;
        var userId = user?.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? user?.FindFirstValue("sub")
                     ?? "anonymous";

        var logger = _loggerFactory.CreateLogger(categoryName);

        using (logger.BeginScope(new Dictionary<string, object>
        {
            ["Action"] = actionLabel,
            ["UserId"] = userId,
        }))
        {
            await next();
        }
    }
}
