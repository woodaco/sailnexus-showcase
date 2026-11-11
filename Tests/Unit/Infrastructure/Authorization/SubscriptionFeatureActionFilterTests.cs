using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Services;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure.Authorization;

/// <summary>
/// Contract tests for the declarative subscription gate
/// (<see cref="RequireSubscriptionFeatureAttribute"/> /
/// <see cref="SubscriptionFeatureActionFilter"/>).
///
/// This filter is the single choke point deciding whether a paying vs
/// non-paying user reaches AI analysis, SMS alerts, exports, scraper creation
/// and API access, so the exact wire shape of the denial (HTTP 402, error code
/// FEATURE_LOCKED, metadata.feature / metadata.suggestedPlan) is pinned here —
/// the SPA routes to /upgrade off it.
/// </summary>
public class SubscriptionFeatureActionFilterTests
{
    private const string AspNetUserId = "asp-net-user-guid";
    private const int UserId = 4242;

    private readonly Mock<IUserService> _userService = new();
    private readonly Mock<ISubscriptionEnforcementService> _enforcement = new();

    public SubscriptionFeatureActionFilterTests()
    {
        _userService
            .Setup(s => s.GetUserIdAsync(AspNetUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserId);
    }

    // ---------------------------------------------------------------- helpers

    private SubscriptionFeatureActionFilter CreateFilter(string feature) =>
        new(_userService.Object,
            _enforcement.Object,
            new Microsoft.Extensions.Logging.Abstractions.NullLogger<SubscriptionFeatureActionFilter>(),
            feature);

    private static ActionExecutingContext CreateContext(ClaimsPrincipal user)
    {
        var httpContext = new DefaultHttpContext { User = user };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        return new ActionExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller: new object());
    }

    private static ActionExecutingContext AuthenticatedContext() =>
        CreateContext(new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, AspNetUserId) }, "TestAuth")));

    private static ActionExecutingContext AnonymousContext() =>
        CreateContext(new ClaimsPrincipal(new ClaimsIdentity()));

    /// <summary>Counting next-delegate: records how many times the action ran.</summary>
    private sealed class NextSpy
    {
        public int Invocations { get; private set; }
        public ActionExecutionDelegate Delegate(ActionExecutingContext ctx) => () =>
        {
            Invocations++;
            return Task.FromResult(new ActionExecutedContext(ctx, new List<IFilterMetadata>(), ctx.Controller));
        };
    }

    private static (int StatusCode, ApiResponse<object> Body) AssertPaymentRequired(ActionExecutingContext ctx)
    {
        var objectResult = Assert.IsType<ObjectResult>(ctx.Result);
        Assert.Equal(StatusCodes.Status402PaymentRequired, objectResult.StatusCode);
        Assert.Equal(402, objectResult.StatusCode);
        var body = Assert.IsType<ApiResponse<object>>(objectResult.Value);
        Assert.False(body.Success);
        Assert.NotNull(body.Error);
        Assert.Equal("FEATURE_LOCKED", body.Error!.Code);
        return (objectResult.StatusCode!.Value, body);
    }

    /// <summary>Stub every enforcement method to allow.</summary>
    private void AllowEverything()
    {
        _enforcement.Setup(e => e.IsAdminAsync(It.IsAny<int>())).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanUseAIFeaturesAsync(It.IsAny<int>())).ReturnsAsync(true);
        _enforcement.Setup(e => e.CanUseSMSAsync(It.IsAny<int>())).ReturnsAsync(true);
        _enforcement.Setup(e => e.CanExportCSVAsync(It.IsAny<int>())).ReturnsAsync(true);
        _enforcement.Setup(e => e.CanExportExcelPdfAsync(It.IsAny<int>())).ReturnsAsync(true);
        _enforcement.Setup(e => e.CanCreateScrapersAsync(It.IsAny<int>())).ReturnsAsync(true);
        _enforcement.Setup(e => e.CanAccessAPIAsync(It.IsAny<int>())).ReturnsAsync(true);
        _enforcement.Setup(e => e.CanCreateAlertAsync(It.IsAny<int>()))
            .ReturnsAsync(EnforcementResult.Allow("alerts", 0, -1));
        _enforcement.Setup(e => e.CanAddFavoriteAsync(It.IsAny<int>()))
            .ReturnsAsync(EnforcementResult.Allow("favorites", 0, -1));
        _enforcement.Setup(e => e.CanCreateScraperAsync(It.IsAny<int>()))
            .ReturnsAsync(EnforcementResult.Allow("scrapers", 0, -1));
        _enforcement.Setup(e => e.CanSaveSearchAsync(It.IsAny<int>()))
            .ReturnsAsync(EnforcementResult.Allow("saved_searches", 0, -1));
    }

    // ------------------------------------------------------- attribute itself

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void Attribute_BlankFeature_ThrowsArgumentExceptionNamingFeature(string feature)
    {
        var ex = Assert.Throws<ArgumentException>(() => new RequireSubscriptionFeatureAttribute(feature));
        Assert.Equal("feature", ex.ParamName);
        Assert.Contains("feature is required", ex.Message);
    }

    [Fact]
    public void Attribute_NullFeature_ThrowsArgumentExceptionNamingFeature()
    {
        var ex = Assert.Throws<ArgumentException>(() => new RequireSubscriptionFeatureAttribute(null!));
        Assert.Equal("feature", ex.ParamName);
    }

    [Fact]
    public void Attribute_ValidFeature_ExposesFeatureAndForwardsItAsTheSingleFilterArgument()
    {
        var attr = new RequireSubscriptionFeatureAttribute(SubscriptionFeatures.AI);

        Assert.Equal("ai", attr.Feature);
        Assert.Equal(typeof(SubscriptionFeatureActionFilter), attr.ImplementationType);
        Assert.NotNull(attr.Arguments);
        Assert.Equal(new object[] { "ai" }, attr.Arguments!);
    }

    // --------------------------------------------------------- short circuits

    [Fact]
    public async Task NoNameIdentifierClaim_Returns401Unauthorized_AndNeverTouchesUserService()
    {
        var ctx = AnonymousContext();
        var next = new NextSpy();

        await CreateFilter(SubscriptionFeatures.AI).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        var unauthorized = Assert.IsType<UnauthorizedObjectResult>(ctx.Result);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthorized.StatusCode);
        var body = Assert.IsType<ApiResponse<object>>(unauthorized.Value);
        Assert.False(body.Success);
        Assert.Equal("UNAUTHORIZED", body.Error!.Code);
        Assert.Equal("Authentication required to access this feature.", body.Message);
        Assert.Equal("Authentication required to access this feature.", body.Error.Message);
        Assert.Null(body.Metadata);

        Assert.Equal(0, next.Invocations);
        _userService.VerifyNoOtherCalls();
        _enforcement.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EmptyNameIdentifierClaim_Returns401Unauthorized()
    {
        var ctx = CreateContext(new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, string.Empty) }, "TestAuth")));
        var next = new NextSpy();

        await CreateFilter(SubscriptionFeatures.AI).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        var unauthorized = Assert.IsType<UnauthorizedObjectResult>(ctx.Result);
        var body = Assert.IsType<ApiResponse<object>>(unauthorized.Value);
        Assert.Equal("UNAUTHORIZED", body.Error!.Code);
        Assert.Equal(0, next.Invocations);
        _userService.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetUserIdAsyncThrows_Returns401WithUserNotFound_AndNeverRunsTheAction()
    {
        _userService
            .Setup(s => s.GetUserIdAsync(AspNetUserId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("no such user"));
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        await CreateFilter(SubscriptionFeatures.AI).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        var unauthorized = Assert.IsType<UnauthorizedObjectResult>(ctx.Result);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthorized.StatusCode);
        var body = Assert.IsType<ApiResponse<object>>(unauthorized.Value);
        Assert.False(body.Success);
        Assert.Equal("USER_NOT_FOUND", body.Error!.Code);
        Assert.Equal("User profile not found.", body.Message);

        Assert.Equal(0, next.Invocations);
        _enforcement.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Admin_BypassesTheGate_EvenWhenTheFeatureCheckWouldDeny()
    {
        _enforcement.Setup(e => e.IsAdminAsync(UserId)).ReturnsAsync(true);
        _enforcement.Setup(e => e.CanUseAIFeaturesAsync(It.IsAny<int>())).ReturnsAsync(false);
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        await CreateFilter(SubscriptionFeatures.AI).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        Assert.Null(ctx.Result);
        Assert.Equal(1, next.Invocations);
        _enforcement.Verify(e => e.IsAdminAsync(UserId), Times.Once);
        _enforcement.Verify(e => e.CanUseAIFeaturesAsync(It.IsAny<int>()), Times.Never);
        _enforcement.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ResolvedUserId_IsThePrincipalsInternalId_NotTheAspNetId()
    {
        _enforcement.Setup(e => e.IsAdminAsync(It.IsAny<int>())).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanUseAIFeaturesAsync(It.IsAny<int>())).ReturnsAsync(true);
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        await CreateFilter(SubscriptionFeatures.AI).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        _userService.Verify(s => s.GetUserIdAsync(AspNetUserId, It.IsAny<CancellationToken>()), Times.Once);
        _enforcement.Verify(e => e.IsAdminAsync(UserId), Times.Once);
        _enforcement.Verify(e => e.CanUseAIFeaturesAsync(UserId), Times.Once);
        _enforcement.VerifyNoOtherCalls();
    }

    // ------------------------------------------------- boolean flag deny path

    [Fact]
    public async Task AiDenied_Produces402FeatureLockedEnvelopeWithFeatureAndSuggestedPlanMetadata()
    {
        _enforcement.Setup(e => e.IsAdminAsync(UserId)).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanUseAIFeaturesAsync(UserId)).ReturnsAsync(false);
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        await CreateFilter(SubscriptionFeatures.AI).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        var (_, body) = AssertPaymentRequired(ctx);
        Assert.Equal("AI features require Pro+ or higher.", body.Message);
        Assert.Equal("AI features require Pro+ or higher.", body.Error!.Message);
        Assert.NotNull(body.Metadata);
        Assert.NotNull(body.Metadata!.Additional);
        Assert.Equal("ai", body.Metadata.Additional!["feature"]);
        Assert.Equal("pro", body.Metadata.Additional["suggestedPlan"]);
        Assert.Equal(2, body.Metadata.Additional.Count);
        Assert.Null(body.Data);

        Assert.Equal(0, next.Invocations);
        _enforcement.Verify(e => e.CanUseAIFeaturesAsync(UserId), Times.Once);
    }

    public static TheoryData<string, string, string> BooleanFlagDenyCases() => new()
    {
        { SubscriptionFeatures.AI, "AI features require Pro+ or higher.", "pro" },
        { SubscriptionFeatures.SMS, "SMS notifications require Pro+ or higher.", "pro" },
        { SubscriptionFeatures.ExportCsv, "CSV export requires Basic+ or higher.", "basic" },
        { SubscriptionFeatures.ExportExcelPdf, "Excel/PDF export requires Pro+ or higher.", "pro" },
        { SubscriptionFeatures.CreateScrapers, "Custom scrapers are Enterprise-only.", "enterprise" },
        { SubscriptionFeatures.ApiAccess, "API access is Enterprise-only.", "enterprise" },
    };

    [Theory]
    [MemberData(nameof(BooleanFlagDenyCases))]
    public async Task BooleanFlagDenied_LocksExactMessageAndSuggestedPlan_AndCallsOnlyTheMatchingCheck(
        string feature, string expectedMessage, string expectedPlan)
    {
        _enforcement.Setup(e => e.IsAdminAsync(UserId)).ReturnsAsync(false);
        // Every boolean flag denies; only the one matching `feature` may actually be consulted.
        _enforcement.Setup(e => e.CanUseAIFeaturesAsync(UserId)).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanUseSMSAsync(UserId)).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanExportCSVAsync(UserId)).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanExportExcelPdfAsync(UserId)).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanCreateScrapersAsync(UserId)).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanAccessAPIAsync(UserId)).ReturnsAsync(false);
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        await CreateFilter(feature).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        var (_, body) = AssertPaymentRequired(ctx);
        Assert.Equal(expectedMessage, body.Message);
        Assert.Equal(feature, body.Metadata!.Additional!["feature"]);
        Assert.Equal(expectedPlan, body.Metadata.Additional["suggestedPlan"]);
        Assert.Equal(0, next.Invocations);

        // Exactly one enforcement check (plus the admin probe) may have run.
        _enforcement.Verify(e => e.IsAdminAsync(UserId), Times.Once);
        _enforcement.Verify(e => e.CanUseAIFeaturesAsync(UserId),
            feature == SubscriptionFeatures.AI ? Times.Once() : Times.Never());
        _enforcement.Verify(e => e.CanUseSMSAsync(UserId),
            feature == SubscriptionFeatures.SMS ? Times.Once() : Times.Never());
        _enforcement.Verify(e => e.CanExportCSVAsync(UserId),
            feature == SubscriptionFeatures.ExportCsv ? Times.Once() : Times.Never());
        _enforcement.Verify(e => e.CanExportExcelPdfAsync(UserId),
            feature == SubscriptionFeatures.ExportExcelPdf ? Times.Once() : Times.Never());
        _enforcement.Verify(e => e.CanCreateScrapersAsync(UserId),
            feature == SubscriptionFeatures.CreateScrapers ? Times.Once() : Times.Never());
        _enforcement.Verify(e => e.CanAccessAPIAsync(UserId),
            feature == SubscriptionFeatures.ApiAccess ? Times.Once() : Times.Never());
        _enforcement.VerifyNoOtherCalls();
    }

    // ------------------------------------------------- per-create gate denies

    public static TheoryData<string> PerCreateFeatures() => new()
    {
        SubscriptionFeatures.CreateAlert,
        SubscriptionFeatures.AddFavorite,
        SubscriptionFeatures.CreateScraper,
        SubscriptionFeatures.SaveSearch,
    };

    [Theory]
    [MemberData(nameof(PerCreateFeatures))]
    public async Task PerCreateGateDenied_UsesTheEnforcementResultsOwnMessageVerbatim(string feature)
    {
        var denial = new EnforcementResult
        {
            Allowed = false,
            Feature = feature,
            CurrentUsage = 5,
            Limit = 5,
            SuggestedPlan = "pro",
            SuggestedPlanName = "Pro",
            Message = "Alert limit reached",
        };
        _enforcement.Setup(e => e.IsAdminAsync(UserId)).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanCreateAlertAsync(UserId)).ReturnsAsync(denial);
        _enforcement.Setup(e => e.CanAddFavoriteAsync(UserId)).ReturnsAsync(denial);
        _enforcement.Setup(e => e.CanCreateScraperAsync(UserId)).ReturnsAsync(denial);
        _enforcement.Setup(e => e.CanSaveSearchAsync(UserId)).ReturnsAsync(denial);
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        await CreateFilter(feature).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        var (_, body) = AssertPaymentRequired(ctx);
        Assert.Equal("Alert limit reached", body.Message);
        Assert.NotEqual("This feature requires a higher subscription plan.", body.Message);
        Assert.Equal(feature, body.Metadata!.Additional!["feature"]);
        Assert.Equal("pro", body.Metadata.Additional["suggestedPlan"]);
        Assert.Equal(0, next.Invocations);

        _enforcement.Verify(e => e.CanCreateAlertAsync(UserId),
            feature == SubscriptionFeatures.CreateAlert ? Times.Once() : Times.Never());
        _enforcement.Verify(e => e.CanAddFavoriteAsync(UserId),
            feature == SubscriptionFeatures.AddFavorite ? Times.Once() : Times.Never());
        _enforcement.Verify(e => e.CanCreateScraperAsync(UserId),
            feature == SubscriptionFeatures.CreateScraper ? Times.Once() : Times.Never());
        _enforcement.Verify(e => e.CanSaveSearchAsync(UserId),
            feature == SubscriptionFeatures.SaveSearch ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task PerCreateGateDenied_WithNullMessageAndPlan_FallsBackToGenericMessageAndEmptyPlan()
    {
        _enforcement.Setup(e => e.IsAdminAsync(UserId)).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanSaveSearchAsync(UserId)).ReturnsAsync(new EnforcementResult
        {
            Allowed = false,
            Feature = "saved_searches",
            SuggestedPlan = null,
            Message = null,
        });
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        await CreateFilter(SubscriptionFeatures.SaveSearch).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        var (_, body) = AssertPaymentRequired(ctx);
        Assert.Equal("This feature requires a higher subscription plan.", body.Message);
        Assert.Equal(string.Empty, body.Metadata!.Additional!["suggestedPlan"]);
        Assert.Equal("save_search", body.Metadata.Additional["feature"]);
        Assert.Equal(0, next.Invocations);
    }

    // ------------------------------------------------------------ allow paths

    public static TheoryData<string> AllFeatureConstants()
    {
        var data = new TheoryData<string>();
        foreach (var key in FeatureKeys()) data.Add(key);
        return data;
    }

    private static IEnumerable<string> FeatureKeys() =>
        typeof(SubscriptionFeatures)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .OrderBy(v => v, StringComparer.Ordinal);

    [Theory]
    [MemberData(nameof(AllFeatureConstants))]
    public async Task EveryFeatureConstant_WhenAllowed_RunsTheActionAndLeavesResultNull(string feature)
    {
        AllowEverything();
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        await CreateFilter(feature).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        Assert.Null(ctx.Result);
        Assert.Equal(1, next.Invocations);
    }

    /// <summary>
    /// Completeness guard: SubscriptionFeatures.cs documents that adding a
    /// constant REQUIRES adding a branch to CheckAsync. Nothing else enforces
    /// that — a constant without a branch ships as a 500 on a live endpoint.
    /// </summary>
    [Fact]
    public async Task EveryDeclaredFeatureConstant_HasABranchInCheckAsync()
    {
        AllowEverything();
        var keys = FeatureKeys().ToList();
        Assert.NotEmpty(keys);

        foreach (var key in keys)
        {
            var ctx = AuthenticatedContext();
            var next = new NextSpy();
            var ex = await Record.ExceptionAsync(() =>
                CreateFilter(key).OnActionExecutionAsync(ctx, next.Delegate(ctx)));
            Assert.True(ex is null, $"SubscriptionFeatures constant '{key}' has no branch in SubscriptionFeatureActionFilter.CheckAsync: {ex}");
        }
    }

    /// <summary>Wire contract: the SPA switches on these literal keys.</summary>
    [Fact]
    public void FeatureKeyConstants_AreTheDocumentedWireStrings()
    {
        Assert.Equal("ai", SubscriptionFeatures.AI);
        Assert.Equal("sms", SubscriptionFeatures.SMS);
        Assert.Equal("export_csv", SubscriptionFeatures.ExportCsv);
        Assert.Equal("export_excel_pdf", SubscriptionFeatures.ExportExcelPdf);
        Assert.Equal("create_scrapers", SubscriptionFeatures.CreateScrapers);
        Assert.Equal("api_access", SubscriptionFeatures.ApiAccess);
        Assert.Equal("create_alert", SubscriptionFeatures.CreateAlert);
        Assert.Equal("add_favorite", SubscriptionFeatures.AddFavorite);
        Assert.Equal("create_scraper", SubscriptionFeatures.CreateScraper);
        Assert.Equal("save_search", SubscriptionFeatures.SaveSearch);
        Assert.Equal(10, FeatureKeys().Count());
        Assert.Equal(10, FeatureKeys().Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task UnknownFeatureKey_ThrowsInvalidOperationExceptionNamingTheKey()
    {
        AllowEverything();
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateFilter("not_a_real_feature").OnActionExecutionAsync(ctx, next.Delegate(ctx)));

        Assert.Contains("Unknown subscription feature key 'not_a_real_feature'", ex.Message);
        Assert.Equal(0, next.Invocations);
        Assert.Null(ctx.Result);
    }

    [Fact]
    public async Task FeatureKeyMatchIsCaseSensitive_SoAnUppercasedKeyIsUnknown()
    {
        AllowEverything();
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateFilter("AI").OnActionExecutionAsync(ctx, next.Delegate(ctx)));

        Assert.Contains("Unknown subscription feature key 'AI'", ex.Message);
    }

    [Fact]
    public async Task Idempotency_RunningTheSameDeniedFilterTwice_ProducesTheIdenticalEnvelope()
    {
        _enforcement.Setup(e => e.IsAdminAsync(UserId)).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanUseSMSAsync(UserId)).ReturnsAsync(false);
        var filter = CreateFilter(SubscriptionFeatures.SMS);

        var first = AuthenticatedContext();
        var firstNext = new NextSpy();
        await filter.OnActionExecutionAsync(first, firstNext.Delegate(first));

        var second = AuthenticatedContext();
        var secondNext = new NextSpy();
        await filter.OnActionExecutionAsync(second, secondNext.Delegate(second));

        var (_, a) = AssertPaymentRequired(first);
        var (_, b) = AssertPaymentRequired(second);
        Assert.Equal(a.Message, b.Message);
        Assert.Equal(a.Error!.Code, b.Error!.Code);
        Assert.Equal(a.Metadata!.Additional!["feature"], b.Metadata!.Additional!["feature"]);
        Assert.Equal(a.Metadata.Additional["suggestedPlan"], b.Metadata.Additional["suggestedPlan"]);
        Assert.Equal(0, firstNext.Invocations);
        Assert.Equal(0, secondNext.Invocations);
    }

    [Fact]
    public async Task DenialIsNever403Or401_SoTheSpaRoutesToUpgradeNotLogin()
    {
        _enforcement.Setup(e => e.IsAdminAsync(UserId)).ReturnsAsync(false);
        _enforcement.Setup(e => e.CanAccessAPIAsync(UserId)).ReturnsAsync(false);
        var ctx = AuthenticatedContext();
        var next = new NextSpy();

        await CreateFilter(SubscriptionFeatures.ApiAccess).OnActionExecutionAsync(ctx, next.Delegate(ctx));

        var result = Assert.IsType<ObjectResult>(ctx.Result);
        Assert.NotEqual(StatusCodes.Status401Unauthorized, result.StatusCode);
        Assert.NotEqual(StatusCodes.Status403Forbidden, result.StatusCode);
        Assert.IsNotType<UnauthorizedObjectResult>(ctx.Result);
        Assert.IsNotType<ForbidResult>(ctx.Result);
    }
}
