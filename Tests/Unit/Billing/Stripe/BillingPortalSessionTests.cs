using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Constants;
using SailNexus.Controllers.Billing;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.DTOs.Common;
using SailNexus.Models;
using SailNexus.Models.Subscription;
using SailNexus.Services;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S09 (FIND-102, FIND-022 billing part): card management goes through the Stripe-hosted
/// Customer Portal. <c>POST /api/billing/portal-session</c> resolves the Stripe customer from
/// the caller's own subscription rows, keyed by their AspNetUserId (a GUID), and hands the
/// browser Stripe's portal URL. Real controller + real Stripe context over the S01 simulator;
/// every assertion on "which customer" reads what the fake Stripe handler actually received.
/// </summary>
public sealed class BillingPortalSessionTests
{
    private const string AppOrigin = "https://app.sailnexus.test";
    private const string ReturnUrl = AppOrigin + "/app/billing";

    [Fact]
    public async Task PayingUser_GetsThePortalFor_TheCustomerOnTheirSubscriptionRow()
    {
        var s = Arrange();
        var user = await SeedUserAsync(s.Db);
        await AddRowAsync(s.Db, user, "cus_paying_s09", SubscriptionStatus.Active);

        var dto = Ok(await Controller(s, user).CreatePortalSession(new BillingPortalSessionRequest(ReturnUrl), Cors()));

        var call = s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/billing_portal/sessions").Should().ContainSingle().Subject;
        call.Param("customer").Should().Be("cus_paying_s09", "the customer Stripe bills for the caller's subscription");
        call.Param("return_url").Should().Be(ReturnUrl);
        dto.Url.Should().StartWith("https://billing.stripe.test/p/session/bps_sim_");
        s.Sim.Handler.Unmatched.Should().BeEmpty();
    }

    [Fact]
    public async Task GuidUser_WhoseDomainIdIsNotTheirIdentityId_StillResolves_FIND102()
    {
        // FIND-102: the old lookup int.TryParse'd the Identity id (a GUID) as the domain User.Id,
        // so it never found a customer. The legacy User.StripeCustomerId is a decoy here: the
        // customer that matters is the one on the subscription row.
        var s = Arrange();
        var user = await SeedUserAsync(s.Db, legacyCustomerId: "cus_legacy_decoy");
        Guid.TryParse(user.AspNetUserId, out _).Should().BeTrue("precondition: the Identity id is a GUID");
        await AddRowAsync(s.Db, user, "cus_row_s09", SubscriptionStatus.Active);

        Ok(await Controller(s, user).CreatePortalSession(new BillingPortalSessionRequest(ReturnUrl), Cors()));

        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/billing_portal/sessions")
            .Should().ContainSingle().Which.Param("customer").Should().Be("cus_row_s09");
    }

    [Fact]
    public async Task PastDueUser_GetsThePortal_ForTheCustomerWhoseCardFailed()
    {
        // S08's banner links here: a past-due subscriber must be able to replace the card.
        var s = Arrange();
        var user = await SeedUserAsync(s.Db);
        await AddRowAsync(s.Db, user, "cus_old_ended", SubscriptionStatus.Canceled, createdDaysAgo: 1, ended: true);
        await AddRowAsync(s.Db, user, "cus_past_due", SubscriptionStatus.PastDue, createdDaysAgo: 60);

        Ok(await Controller(s, user).CreatePortalSession(new BillingPortalSessionRequest(ReturnUrl), Cors()));

        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/billing_portal/sessions")
            .Should().ContainSingle().Which.Param("customer")
            .Should().Be("cus_past_due", "the live subscription's customer wins over a newer ended row");
    }

    [Fact]
    public async Task FormerSubscriber_GetsThePortal_ForTheirLastCustomer_ToSeeInvoices()
    {
        var s = Arrange();
        var user = await SeedUserAsync(s.Db);
        await AddRowAsync(s.Db, user, "cus_first", SubscriptionStatus.Canceled, createdDaysAgo: 400, ended: true);
        await AddRowAsync(s.Db, user, "cus_latest", SubscriptionStatus.Canceled, createdDaysAgo: 30, ended: true);

        Ok(await Controller(s, user).CreatePortalSession(new BillingPortalSessionRequest(ReturnUrl), Cors()));

        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/billing_portal/sessions")
            .Should().ContainSingle().Which.Param("customer").Should().Be("cus_latest");
    }

    [Fact]
    public async Task AnotherUsersCustomer_IsNeverUsed()
    {
        var s = Arrange();
        var owner = await SeedUserAsync(s.Db);
        await AddRowAsync(s.Db, owner, "cus_owner", SubscriptionStatus.Active);
        var caller = await SeedUserAsync(s.Db);

        var response = await Controller(s, caller).CreatePortalSession(new BillingPortalSessionRequest(ReturnUrl), Cors());

        ErrorCode(response, 409).Should().Be(BillingController.NoBillingAccountCode);
        s.Sim.Handler.Requests.Should().BeEmpty("no Stripe call is made for a caller without a customer");
    }

    [Fact]
    public async Task AdminGrantOnly_HasNoBillingAccount_AndItsSyntheticCustomerNeverReachesStripe()
    {
        var s = Arrange();
        var user = await SeedUserAsync(s.Db);
        await AddRowAsync(s.Db, user, "admin_cus_synthetic", SubscriptionStatus.Active, source: SubscriptionSource.AdminGrant);

        var response = await Controller(s, user).CreatePortalSession(new BillingPortalSessionRequest(ReturnUrl), Cors());

        ErrorCode(response, 409).Should().Be(BillingController.NoBillingAccountCode);
        s.Sim.Handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/app/billing")]
    [InlineData("https://evil.example/app/billing")]
    [InlineData(AppOrigin + "/login")]
    [InlineData(AppOrigin + "/app/billingx")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:pass@app.sailnexus.test/app/billing")]
    public async Task ReturnUrl_OffTheBillingPageOrOffOrigin_Is400_AndStripeIsNotCalled(string? returnUrl)
    {
        var s = Arrange();
        var user = await SeedUserAsync(s.Db);
        await AddRowAsync(s.Db, user, "cus_s09", SubscriptionStatus.Active);

        var response = await Controller(s, user).CreatePortalSession(new BillingPortalSessionRequest(returnUrl), Cors());

        response.Result.Should().BeOfType<BadRequestObjectResult>();
        s.Sim.Handler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ReturnUrl_WithAQueryOnTheBillingPage_IsAccepted()
    {
        var s = Arrange();
        var user = await SeedUserAsync(s.Db);
        await AddRowAsync(s.Db, user, "cus_s09", SubscriptionStatus.Active);

        Ok(await Controller(s, user).CreatePortalSession(
            new BillingPortalSessionRequest(ReturnUrl + "?from=portal"), Cors()));

        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/billing_portal/sessions")
            .Should().ContainSingle().Which.Param("return_url").Should().Be(ReturnUrl + "?from=portal");
    }

    [Fact]
    public async Task PortalNotConfiguredAtStripe_Is502_BillingPortalFailed_WithoutLeakingStripesMessage()
    {
        var s = Arrange();
        s.Sim.CustomerPortalConfigured = false;
        var user = await SeedUserAsync(s.Db);
        await AddRowAsync(s.Db, user, "cus_s09", SubscriptionStatus.Active);

        var response = await Controller(s, user).CreatePortalSession(new BillingPortalSessionRequest(ReturnUrl), Cors());

        ErrorCode(response, 502).Should().Be(BillingController.BillingPortalFailedCode);
        var body = ((ObjectResult)response.Result!).Value.Should().BeOfType<ApiResponse<BillingPortalSessionDto>>().Subject;
        body.Message.Should().NotContain("configuration", "Stripe's internal error text stays in the server log");
    }

    [Fact]
    public async Task WithoutStripe_Is503_BillingUnavailable()
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var context = new SubscriptionStripeContext(
            NullLogger<SubscriptionStripeContext>.Instance,
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(),
            new StripeApiSettings(null),
            sim.Client,
            db,
            new Mock<ICacheService>().Object);
        var user = await SeedUserAsync(db);
        await AddRowAsync(db, user, "cus_s09", SubscriptionStatus.Active);

        var response = await Controller(new Scenario(sim, db, context), user)
            .CreatePortalSession(new BillingPortalSessionRequest(ReturnUrl), Cors());

        ErrorCode(response, 503).Should().Be(BillingUnavailableException.ErrorCode);
        sim.Handler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Answer_OnTheWire_IsJustTheUrl()
    {
        var s = Arrange();
        var user = await SeedUserAsync(s.Db);
        await AddRowAsync(s.Db, user, "cus_s09", SubscriptionStatus.Active);

        var response = await Controller(s, user).CreatePortalSession(new BillingPortalSessionRequest(ReturnUrl), Cors());

        var ok = response.Result.Should().BeOfType<OkObjectResult>().Subject;
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var data = json.RootElement.GetProperty("data");
        data.EnumerateObject().Select(p => p.Name).Should().Equal("url");
        data.GetProperty("url").GetString().Should().StartWith("https://billing.stripe.test/");
    }

    [Fact]
    public void CardCrudEndpoints_AreGone_FromTheSubscriptionController()
    {
        typeof(SailNexus.Controllers.Users.SubscriptionController).GetMethods()
            .Select(m => m.Name)
            .Should().NotContain(new[] { "UpdatePaymentMethod", "GetPaymentMethods", "CreateSetupIntent" });
        typeof(IPaymentService).GetMethods().Select(m => m.Name)
            .Should().NotContain(new[]
            {
                "CreatePaymentMethodAsync", "UpdatePaymentMethodAsync", "GetPaymentMethodsAsync",
                "DeletePaymentMethodAsync", "CreateSetupIntentAsync", "ValidatePaymentMethodAsync",
            });
    }

    // ------------------------------------------------------------------

    private sealed record Scenario(StripeSimulator Sim, SailboatNexusContext Db, ISubscriptionStripeContext Context);

    private static Scenario Arrange()
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var (context, _) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        return new Scenario(sim, db, context);
    }

    private static async Task<User> SeedUserAsync(SailboatNexusContext db, string? legacyCustomerId = null)
    {
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        if (legacyCustomerId != null)
        {
            user.StripeCustomerId = legacyCustomerId;
            await db.SaveChangesAsync();
        }
        return user;
    }

    private static async Task AddRowAsync(
        SailboatNexusContext db,
        User user,
        string customerId,
        string status,
        int createdDaysAgo = 10,
        bool ended = false,
        string source = SubscriptionSource.Stripe)
    {
        var created = DateTime.UtcNow.AddDays(-createdDaysAgo);
        db.UserSubscriptions.Add(new UserSubscription
        {
            AspNetUserId = user.AspNetUserId,
            UserId = user.Id,
            StripeSubscriptionId = $"sub_{customerId}",
            StripeCustomerId = customerId,
            StripePriceId = "price_sim_pro_month",
            PlanId = "pro",
            Status = status,
            Source = source,
            CurrentPeriodStart = created,
            CurrentPeriodEnd = ended ? DateTime.UtcNow.AddDays(-1) : DateTime.UtcNow.AddDays(20),
            EndedAt = ended ? DateTime.UtcNow.AddDays(-1) : null,
            PastDueGraceEndsAt = status == SubscriptionStatus.PastDue ? DateTime.UtcNow.AddDays(3) : null,
            CreatedAt = created,
        });
        await db.SaveChangesAsync();
    }

    /// <summary>The SPA's CORS policy, as Program.cs builds it for a production host on <see cref="AppOrigin"/>.</summary>
    private static ICorsPolicyProvider Cors()
    {
        var policy = new CorsPolicyBuilder(AppOrigin).AllowAnyHeader().AllowAnyMethod().AllowCredentials().Build();
        var provider = new Mock<ICorsPolicyProvider>();
        provider.Setup(p => p.GetPolicyAsync(It.IsAny<HttpContext>(), PolicyNames.SvelteFrontend)).ReturnsAsync(policy);
        return provider.Object;
    }

    private static BillingPortalSessionDto Ok(ActionResult<ApiResponse<BillingPortalSessionDto>> response)
    {
        var ok = response.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ApiResponse<BillingPortalSessionDto>>().Subject;
        body.Success.Should().BeTrue();
        return body.Data!;
    }

    private static string? ErrorCode(ActionResult<ApiResponse<BillingPortalSessionDto>> response, int status)
    {
        var result = response.Result.Should().BeAssignableTo<ObjectResult>().Subject;
        result.StatusCode.Should().Be(status);
        return result.Value switch
        {
            ApiResponse<BillingPortalSessionDto> typed => typed.Error?.Code,
            ApiResponse untyped => untyped.Error?.Code,
            _ => null,
        };
    }

    private static BillingController Controller(Scenario s, User caller)
    {
        var controller = new BillingController(
            new Mock<IStripeWebhookHandler>().Object,
            new Mock<IUserService>(MockBehavior.Strict).Object, // the portal never maps to the int id
            s.Context,
            s.Db,
            NullLogger<BillingController>.Instance);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, caller.AspNetUserId) }, "test")),
            },
        };
        return controller;
    }
}
