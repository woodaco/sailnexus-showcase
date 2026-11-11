using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SailNexus.DTOs.Common;
using SailNexus.Services;
using SailNexus.Services.Users;

namespace SailNexus.Infrastructure.Authorization;

/// <summary>
/// W3-1: declarative subscription-feature gate.
///
/// Replaces nine copies of this incantation at the top of every gated action:
/// <code>
/// var aspId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
/// if (string.IsNullOrEmpty(aspId)) return Unauthorized();
/// var userId = await _userService.GetUserIdAsync(aspId);
/// if (!await _enforcement.CanUseAIFeaturesAsync(userId))
///     return StatusCode(402, ApiResponse&lt;object&gt;.Fail("Pro+ required", "FEATURE_LOCKED"));
/// </code>
/// with:
/// <code>
/// [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
/// </code>
///
/// On deny the filter short-circuits with HTTP 402 (Payment Required) +
/// the canonical <see cref="ApiResponse{T}"/> envelope so the SPA gets a
/// uniform "upgrade required" shape (code = <c>FEATURE_LOCKED</c>,
/// metadata.suggestedPlan = the cheapest plan that grants the feature).
/// Admins always pass.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public sealed class RequireSubscriptionFeatureAttribute : TypeFilterAttribute
{
    public RequireSubscriptionFeatureAttribute(string feature)
        : base(typeof(SubscriptionFeatureActionFilter))
    {
        if (string.IsNullOrWhiteSpace(feature)) throw new ArgumentException("feature is required", nameof(feature));
        Feature = feature;
        Arguments = new object[] { feature };
    }

    public string Feature { get; }
}

/// <summary>
/// The actual filter behind <see cref="RequireSubscriptionFeatureAttribute"/>.
/// Resolves <see cref="IUserService"/> + <see cref="ISubscriptionEnforcementService"/>
/// per request (scoped) and runs the matching check.
/// </summary>
public sealed class SubscriptionFeatureActionFilter : IAsyncActionFilter
{
    private readonly IUserService _userService;
    private readonly ISubscriptionEnforcementService _enforcement;
    private readonly ILogger<SubscriptionFeatureActionFilter> _logger;
    private readonly string _feature;

    public SubscriptionFeatureActionFilter(
        IUserService userService,
        ISubscriptionEnforcementService enforcement,
        ILogger<SubscriptionFeatureActionFilter> logger,
        string feature)
    {
        _userService = userService;
        _enforcement = enforcement;
        _logger = logger;
        _feature = feature;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var aspNetUserId = context.HttpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            context.Result = new UnauthorizedObjectResult(
                ApiResponse<object>.Fail("Authentication required to access this feature.", "UNAUTHORIZED"));
            return;
        }

        int userId;
        try
        {
            userId = await _userService.GetUserIdAsync(aspNetUserId, context.HttpContext.RequestAborted);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Subscription gate could not resolve internal userId for AspNet user {AspId}", aspNetUserId);
            context.Result = new UnauthorizedObjectResult(
                ApiResponse<object>.Fail("User profile not found.", "USER_NOT_FOUND"));
            return;
        }

        // Admins skip all subscription gates.
        if (await _enforcement.IsAdminAsync(userId))
        {
            await next();
            return;
        }

        var (allowed, suggestedPlan, message) = await CheckAsync(userId, _feature);
        if (allowed)
        {
            await next();
            return;
        }

        // 402 Payment Required — distinct from 401/403 so the SPA can route to /upgrade
        // instead of /login or a generic forbidden page.
        var deny = ApiResponse<object>.Fail(
            message ?? $"This feature requires a higher subscription plan.",
            "FEATURE_LOCKED");
        deny.Metadata = new ApiMetadata
        {
            Additional = new Dictionary<string, object>
            {
                ["feature"] = _feature,
                ["suggestedPlan"] = suggestedPlan ?? string.Empty,
            },
        };
        context.Result = new ObjectResult(deny) { StatusCode = StatusCodes.Status402PaymentRequired };
    }

    private async Task<(bool Allowed, string? SuggestedPlan, string? Message)> CheckAsync(int userId, string feature)
    {
        // Boolean feature flags — Pro+ etc.
        switch (feature)
        {
            case SubscriptionFeatures.AI:
                return (await _enforcement.CanUseAIFeaturesAsync(userId), "pro", "AI features require Pro+ or higher.");
            case SubscriptionFeatures.SMS:
                return (await _enforcement.CanUseSMSAsync(userId), "pro", "SMS notifications require Pro+ or higher.");
            case SubscriptionFeatures.ExportCsv:
                return (await _enforcement.CanExportCSVAsync(userId), "basic", "CSV export requires Basic+ or higher.");
            case SubscriptionFeatures.ExportExcelPdf:
                return (await _enforcement.CanExportExcelPdfAsync(userId), "pro", "Excel/PDF export requires Pro+ or higher.");
            case SubscriptionFeatures.CreateScrapers:
                return (await _enforcement.CanCreateScrapersAsync(userId), "enterprise", "Custom scrapers are Enterprise-only.");
            case SubscriptionFeatures.ApiAccess:
                return (await _enforcement.CanAccessAPIAsync(userId), "enterprise", "API access is Enterprise-only.");
        }

        // Per-create gates that return a richer EnforcementResult.
        EnforcementResult result = feature switch
        {
            SubscriptionFeatures.CreateAlert => await _enforcement.CanCreateAlertAsync(userId),
            SubscriptionFeatures.AddFavorite => await _enforcement.CanAddFavoriteAsync(userId),
            SubscriptionFeatures.CreateScraper => await _enforcement.CanCreateScraperAsync(userId),
            SubscriptionFeatures.SaveSearch => await _enforcement.CanSaveSearchAsync(userId),
            _ => throw new InvalidOperationException(
                $"Unknown subscription feature key '{feature}'. Add it to SubscriptionFeatures and the switch in SubscriptionFeatureActionFilter."),
        };
        return (result.Allowed, result.SuggestedPlan, result.Message);
    }
}
