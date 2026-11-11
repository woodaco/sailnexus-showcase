using System.Reflection;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Controllers.Billing;
using SailNexus.Controllers.Users;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Extensions;
using SailNexus.Filters;
using SailNexus.Infrastructure;
using SailNexus.Monitoring;
using SailNexus.Services;
using SailNexus.Services.Users;
using SailNexus.Tests.Unit.Services;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S06 — purchasable plans only (FIND-104) and billing that degrades without Stripe (FIND-107).
///
/// FIND-104: the internal <c>test-favorites-limit-50</c> $0 plan sat in the public catalog, so
/// any user could buy it through checkout and startup created it as a real Stripe product.
/// FIND-107: with no Stripe key <see cref="PaymentService"/> threw in its constructor, so every
/// <see cref="SubscriptionController"/> action — the anonymous <c>/plans</c> included — 500'd.
///
/// Bar: internal plan → 400 <c>PLAN_NOT_PURCHASABLE</c>; no key → <c>/plans</c> 200; no key →
/// checkout 503 envelope <c>BILLING_UNAVAILABLE</c>.
/// </summary>
[Collection(StripeEnvironmentCollection.Name)]
public sealed class PurchasablePlansAndBillingAvailabilityTests
{
    private const string SuccessUrl = "https://app.test/checkout/success";
    private const string CancelUrl = "https://app.test/pricing";

    // ------------------------------------------------------------------
    // FIND-104 — checkout sells public paid plans only
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("test-favorites-limit-50")]
    [InlineData("free")]
    [InlineData("platinum")]
    public async Task Checkout_OfAPlanThatIsNotSold_Is400PlanNotPurchasable_BeforeAnyStripeCall(string planId)
    {
        var sim = new StripeSimulator();
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (_, checkout) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        var controller = Controller(db, user, checkout, sim.Settings);

        var result = await controller.CreateCheckoutSession(new CreateCheckoutSessionRequest
        {
            PlanId = planId, SuccessUrl = SuccessUrl, CancelUrl = CancelUrl,
        });

        var body = result.Result.Should().BeOfType<BadRequestObjectResult>().Subject.Value
            .Should().BeOfType<ApiResponse<CheckoutSessionResult>>().Subject;
        body.Success.Should().BeFalse();
        body.Error!.Code.Should().Be("PLAN_NOT_PURCHASABLE");
        sim.Handler.RequestsTo(HttpMethod.Post, "/v1/checkout/sessions").Should().BeEmpty();
        sim.Handler.RequestsTo(HttpMethod.Post, "/v1/customers").Should().BeEmpty();
    }

    [Fact]
    public async Task Checkout_OfAPurchasablePlan_StillCreatesTheSession()
    {
        var sim = new StripeSimulator();
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (_, checkout) = StripeSimulatorSmokeTests.CreateStack(sim, db);

        var result = await checkout.CreateCheckoutSessionAsync(user.Id, "basic", SuccessUrl, CancelUrl);

        result.SessionId.Should().StartWith("cs_test_sim_");
    }

    [Fact]
    public async Task DirectSubscribe_OfTheFixturePlan_IsRefusedAsNotPurchasable()
    {
        var sim = new StripeSimulator();
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (context, _) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        var lifecycle = new SubscriptionLifecycleService(
            NullLogger<SubscriptionLifecycleService>.Instance,
            new Mock<IStructuredLoggingService>().Object,
            db,
            new Mock<ICacheService>().Object,
            new Mock<IMetricsService>().Object,
            context);

        var act = () => lifecycle.CreateSubscriptionAsync(user.Id, new CreateSubscriptionRequest { PlanId = "test-favorites-limit-50" });

        (await act.Should().ThrowAsync<PlanNotPurchasableException>()).Which.PlanId.Should().Be("test-favorites-limit-50");
        sim.Handler.RequestsTo(HttpMethod.Post, "/v1/subscriptions").Should().BeEmpty();
    }

    [Fact]
    public async Task PlanCatalog_WithoutStripe_ListsThePublicPlans_WithTheirPurchasableFlag()
    {
        var service = PlanService(Unconfigured());

        var plans = await service.GetAvailablePlansAsync();

        plans.Select(p => p.Id).Should().Equal("free", "basic", "pro", "enterprise");
        plans.Where(p => p.Purchasable).Select(p => p.Id).Should().Equal("basic", "pro", "enterprise");
    }

    // ------------------------------------------------------------------
    // FIND-107 — no Stripe key is a degraded state, not a constructor throw
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void PaymentService_WithoutAKey_Constructs(string environment)
    {
        using var _ = new EnvVarScope("STRIPE_SECRET_KEY", "STRIPE_WEBHOOK_SECRET");

        var act = () => NoKeyPaymentService(environment);

        act.Should().NotThrow("a missing Stripe key used to throw here and 500 every SubscriptionController action");
    }

    [Fact]
    public async Task PaymentService_WithoutAKey_BillingActionsAreUnavailable_ReadsDegrade()
    {
        using var _ = new EnvVarScope("STRIPE_SECRET_KEY", "STRIPE_WEBHOOK_SECRET");
        var service = NoKeyPaymentService("Production");

        // S09: the card CRUD these used to cover is gone (Stripe Customer Portal).
        await FluentActions.Awaiting(() => service.ProcessPaymentAsync("u1", 1m, "usd", "x")).Should().ThrowAsync<BillingUnavailableException>();
        await FluentActions.Awaiting(() => service.ProcessRefundAsync("pi_1")).Should().ThrowAsync<BillingUnavailableException>();
    }

    [Fact]
    public async Task Plans_WithoutAKey_In_Production_Is200_WithThePublicCatalog()
    {
        using var _ = new EnvVarScope("STRIPE_SECRET_KEY", "STRIPE_WEBHOOK_SECRET");
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var settings = new StripeApiSettings(null);

        // The controller's whole dependency graph, built as DI would for a no-key Production host.
        var controller = new SubscriptionController(
            null!,
            PlanService(Unconfigured()),
            new Mock<ISubscriptionLifecycleService>().Object,
            new Mock<ISubscriptionCheckoutService>().Object,
            new Mock<IBillingAndUsageService>().Object,
            new Mock<IStripeWebhookHandler>().Object,
            new Mock<IUserService>().Object,
            db,
            NullLogger<SubscriptionController>.Instance,
            settings);

        var result = await controller.GetSubscriptionPlans();

        var body = result.Result.Should().BeOfType<OkObjectResult>().Subject.Value
            .Should().BeOfType<ApiResponse<List<SubscriptionPlanDto>>>().Subject;
        body.Success.Should().BeTrue();
        body.Data!.Select(p => p.Id).Should().Equal("free", "basic", "pro", "enterprise");
    }

    [Fact]
    public async Task RequiresBilling_WithoutBilling_Answers503BillingUnavailableEnvelope_AndSkipsTheAction()
    {
        var context = ActionContext(new BillingAvailability(new StripeApiSettings(null)));
        var invoked = false;

        await new RequiresBillingAttribute().OnActionExecutionAsync(context, () =>
        {
            invoked = true;
            return Task.FromResult<ActionExecutedContext>(null!);
        });

        invoked.Should().BeFalse();
        var result = context.Result.Should().BeOfType<ObjectResult>().Subject;
        result.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        var body = result.Value.Should().BeAssignableTo<ApiResponse<object>>().Subject;
        body.Success.Should().BeFalse();
        body.Error!.Code.Should().Be("BILLING_UNAVAILABLE");
        body.Message.Should().Contain("Nothing has been charged");
    }

    [Fact]
    public async Task RequiresBilling_WithBilling_RunsTheAction()
    {
        var sim = new StripeSimulator();
        var context = ActionContext(new BillingAvailability(sim.Settings));
        var invoked = false;

        await new RequiresBillingAttribute().OnActionExecutionAsync(context, () =>
        {
            invoked = true;
            return Task.FromResult<ActionExecutedContext>(null!);
        });

        invoked.Should().BeTrue();
        context.Result.Should().BeNull();
    }

    [Fact]
    public void BillingAvailability_NeedsEveryCredential()
    {
        new BillingAvailability(new StripeApiSettings(null)).IsAvailable.Should().BeFalse();
        new BillingAvailability(new StripeApiSettings("sk_test_x")).IsAvailable.Should().BeFalse();
        new BillingAvailability(new StripeApiSettings("sk_test_x", "pk_test_x", "whsec_x")).IsAvailable.Should().BeTrue();
        new BillingAvailability(new StripeApiSettings(null)).Mode.Should().Be("disabled");
    }

    [Fact]
    public void AddStripeClient_RegistersBillingAvailability_OverTheResolvedSettings()
    {
        using var _ = new EnvVarScope("STRIPE_SECRET_KEY");
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IHostEnvironment>(new TestWebHostEnvironment { EnvironmentName = "Production" });
        services.AddStripeClient();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IBillingAvailability>().IsAvailable.Should().BeFalse();

        var simulated = new ServiceCollection();
        simulated.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        simulated.AddSingleton<IHostEnvironment>(new TestWebHostEnvironment { EnvironmentName = "Production" });
        simulated.AddStripeClient();
        simulated.UseStripeSimulator(new StripeSimulator());
        using var simulatedProvider = simulated.BuildServiceProvider();

        simulatedProvider.GetRequiredService<IBillingAvailability>().IsAvailable.Should().BeTrue(
            "a host that swaps the Stripe settings swaps availability with them");
    }

    [Fact]
    public void StripeContext_EnsureConfigured_WithoutBilling_ThrowsTheTypedException()
    {
        var act = () => Unconfigured().EnsureConfigured();

        act.Should().Throw<BillingUnavailableException>();
    }

    [Fact]
    public async Task Checkout_WhenTheServiceReportsBillingUnavailable_Is503BillingUnavailable()
    {
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var checkout = new Mock<ISubscriptionCheckoutService>();
        checkout.Setup(c => c.CreateCheckoutSessionAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>()))
            .ThrowsAsync(new BillingUnavailableException());
        var controller = Controller(db, user, checkout.Object, new StripeApiSettings(null));

        var result = await controller.CreateCheckoutSession(new CreateCheckoutSessionRequest
        {
            PlanId = "pro", SuccessUrl = SuccessUrl, CancelUrl = CancelUrl,
        });

        var objectResult = result.Result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(503);
        objectResult.Value.Should().BeAssignableTo<ApiResponse<object>>()
            .Which.Error!.Code.Should().Be("BILLING_UNAVAILABLE");
    }

    /// <summary>
    /// Which actions need Stripe is a decision, pinned here: billing writes answer 503 without
    /// it; the catalog, status, usage and history degrade and stay 200.
    /// </summary>
    [Fact]
    public void RequiresBilling_IsOnExactlyTheBillingActions()
    {
        static IEnumerable<string> Gated(Type controller) => controller
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttribute<RequiresBillingAttribute>() != null)
            .Select(m => $"{controller.Name}.{m.Name}");

        Gated(typeof(SubscriptionController)).Concat(Gated(typeof(BillingController)))
            .OrderBy(n => n, StringComparer.Ordinal)
            .Should().Equal(
                "BillingController.CreatePortalSession",
                "BillingController.DownloadInvoicePdf",
                "SubscriptionController.CancelSubscription",
                "SubscriptionController.CreateCheckoutSession",
                "SubscriptionController.DownloadInvoice",
                "SubscriptionController.Subscribe",
                "SubscriptionController.UpdateSubscription");
    }

    // ------------------------------------------------------------------

    private static SubscriptionStripeContext Unconfigured() => new(
        NullLogger<SubscriptionStripeContext>.Instance,
        new ConfigurationBuilder().Build(),
        new StripeApiSettings(null),
        StripeFixtures.CreateClient(new FakeStripeHandler()),
        StripeSimulatorSmokeTests.CreateDb(),
        new Mock<ICacheService>().Object);

    private static SubscriptionPlanService PlanService(ISubscriptionStripeContext stripe) => new(
        NullLogger<SubscriptionPlanService>.Instance,
        new Mock<IStructuredLoggingService>().Object,
        new Mock<ICacheService>().Object,
        new Mock<IMetricsService>().Object,
        stripe);

    private static PaymentService NoKeyPaymentService(string environment) => new(
        StripeSimulatorSmokeTests.CreateDb(),
        new ConfigurationBuilder().Build(),
        NullLogger<PaymentService>.Instance,
        new TestWebHostEnvironment { EnvironmentName = environment },
        StripeFixtures.CreateClient(new FakeStripeHandler()));

    private static ActionExecutingContext ActionContext(IBillingAvailability availability)
    {
        var services = new ServiceCollection();
        services.AddSingleton(availability);
        var http = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        return new ActionExecutingContext(
            new ActionContext(http, new RouteData(), new ActionDescriptor()),
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller: null!);
    }

    private static SubscriptionController Controller(
        SailboatNexusContext db, SailNexus.Models.User user, ISubscriptionCheckoutService checkout, StripeApiSettings settings)
    {
        var users = new Mock<IUserService>();
        users.Setup(u => u.GetUserIdAsync(user.AspNetUserId, It.IsAny<CancellationToken>())).ReturnsAsync(user.Id);
        var controller = new SubscriptionController(
            null!,
            new Mock<ISubscriptionPlanService>().Object,
            new Mock<ISubscriptionLifecycleService>().Object,
            checkout,
            new Mock<IBillingAndUsageService>().Object,
            new Mock<IStripeWebhookHandler>().Object,
            users.Object,
            db,
            NullLogger<SubscriptionController>.Instance,
            settings);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, user.AspNetUserId) }, "test")),
            },
        };
        return controller;
    }

    private sealed class EnvVarScope : IDisposable
    {
        private readonly (string Name, string? Prior)[] _snapshot;

        public EnvVarScope(params string[] names)
        {
            _snapshot = names.Select(n => (n, Environment.GetEnvironmentVariable(n))).ToArray();
            foreach (var (name, _) in _snapshot) Environment.SetEnvironmentVariable(name, null);
        }

        public void Dispose()
        {
            foreach (var (name, prior) in _snapshot) Environment.SetEnvironmentVariable(name, prior);
        }
    }
}
