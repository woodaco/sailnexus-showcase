using System.Net;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using SailNexus.Controllers.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Models.Subscription;
using SailNexus.Services.Users;
using SailNexus.Tests.Integration.Fixtures;
using SailNexus.Tests.Unit.Billing.StripeSimulation;
using Xunit;

namespace SailNexus.Tests.Integration.Billing;

/// <summary>
/// S01: the <c>WebApplicationFactory</c> hook. With
/// <see cref="StripeSimulatorHostExtensions.UseStripeSimulator(IWebHostBuilder, StripeSimulator)"/>
/// the real host — DI graph, auth, controllers, webhook signature check —
/// talks to the simulator instead of Stripe, with no network and no Stripe
/// configuration in the environment.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class StripeSimulatorHostTests : IClassFixture<StripeSimulatorFactory>, IAsyncLifetime
{
    private readonly StripeSimulatorFactory _factory;

    public StripeSimulatorHostTests(StripeSimulatorFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.SeedTestDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task AdminPayments_ThroughTheHost_ReadsTheSimulator()
    {
        var invoiceId = _factory.Simulator.AddInvoice("cus_host", "host@test.local", "open", 9900, 0);
        using var admin = _factory.CreateAdminClient();

        var status = await admin.GetFromJsonAsync<ApiResponse<PaymentsStatusDto>>("/api/admin/payments/status");
        var invoices = await admin.GetFromJsonAsync<ApiResponse<List<AdminInvoiceDto>>>("/api/admin/payments/invoices?status=open");

        status!.Data!.Configured.Should().BeTrue();
        status.Data.Mode.Should().Be("test");
        invoices!.Data.Should().Contain(i => i.Id == invoiceId && i.AmountDueCents == 9900);
        _factory.Simulator.Handler.RequestsTo(HttpMethod.Get, "/v1/invoices").Should().NotBeEmpty()
            .And.OnlyContain(r => r.BearerKey == StripeSimulator.ApiKey);
    }

    [Fact]
    public async Task Webhook_SignedWithTheSimulatorSecret_IsVerifiedByTheHost()
    {
        // The hook swaps StripeApiSettings too, so the controller's signature
        // check uses the simulator's secret. The client is Stripe-shaped: no
        // bearer, no XSRF pair (FIND-110, fixed by S02's exact exemption).
        var payload = StripeWebhookSigner.BuildEvent("customer.s01_unhandled", """{"id":"cus_host","object":"customer"}""");
        using var stripe = _factory.CreateClient();

        var signed = await PostWebhookAsync(stripe, payload, StripeWebhookSigner.Sign(payload, StripeSimulator.WebhookSecret));
        var forged = await PostWebhookAsync(stripe, payload, StripeWebhookSigner.Sign(payload, "whsec_not_the_simulator"));

        signed.StatusCode.Should().Be(HttpStatusCode.OK, await signed.Content.ReadAsStringAsync());
        forged.StatusCode.Should().Be(HttpStatusCode.BadRequest, await forged.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Smoke_CheckoutThenSignedCompletion_OverHttp_RecordsTheEntitledStripeRow()
    {
        // S01 smoke moved onto HTTP (S02 bar): the SPA creates checkout as a
        // signed-in user, the customer pays, and Stripe's signed
        // checkout.session.completed arrives from a client with no cookie, no
        // bearer and no XSRF pair. The real host records one entitled row.
        const string userId = "s02-http-smoke-user";
        const string email = "s02-http-smoke@test.local";
        await _factory.EnsureIdentityUserAsync(userId, email);
        using var spa = _factory.CreateAuthenticatedClient(userId, email);

        var create = await spa.PostAsJsonAsync("/api/subscription/create-checkout-session", new
        {
            planId = "pro",
            successUrl = "https://app.test/checkout/success",
            cancelUrl = "https://app.test/pricing",
        });
        var createBody = await create.Content.ReadAsStringAsync();
        create.StatusCode.Should().Be(HttpStatusCode.OK, createBody);
        var data = System.Text.Json.JsonDocument.Parse(createBody).RootElement.GetProperty("data");
        data.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Object, createBody);
        var sessionId = data.GetProperty("sessionId").GetString();
        sessionId.Should().StartWith("cs_test_sim_", createBody);

        var payload = _factory.Simulator.CompleteCheckout(sessionId!, eventId: "evt_s02_http_smoke");
        using var stripe = _factory.CreateClient();
        var delivered = await PostWebhookAsync(stripe, payload, StripeWebhookSigner.Sign(payload, StripeSimulator.WebhookSecret));

        delivered.StatusCode.Should().Be(HttpStatusCode.OK, await delivered.Content.ReadAsStringAsync());
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var domainUser = await db.Users.SingleAsync(u => u.Email == email);
        var row = (await db.UserSubscriptions.Where(s => s.UserId == domainUser.Id).ToListAsync())
            .Should().ContainSingle("one paid checkout records exactly one row").Subject;
        row.Source.Should().Be(SubscriptionSource.Stripe);
        row.PlanId.Should().Be("pro");
        row.Status.Should().Be("active");
        row.StripeSubscriptionId.Should().StartWith("sub_sim_");
        row.StripePriceId.Should().Be(StripeSimulator.PriceId("pro"));
        row.IsActive.Should().BeTrue();
        _factory.Simulator.Handler.Unmatched.Should().BeEmpty("the flow made no Stripe call the simulator does not model");
    }

    private static async Task<HttpResponseMessage> PostWebhookAsync(HttpClient client, string payload, string signature)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/subscription/webhook")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation(StripeWebhookSigner.HeaderName, signature);
        return await client.SendAsync(request);
    }
}

/// <summary>
/// <see cref="TestWebApplicationFactory"/> with the Stripe simulator swapped in
/// and the REAL billing stack restored (the base factory mocks it because it
/// has no Stripe): Stripe context, plans, lifecycle, checkout and webhook
/// handler, so checkout and webhook deliveries run production code end to end.
/// </summary>
public sealed class StripeSimulatorFactory : TestWebApplicationFactory
{
    public StripeSimulator Simulator { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseStripeSimulator(Simulator);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISubscriptionStripeContext>();
            services.RemoveAll<ISubscriptionPlanService>();
            services.RemoveAll<ISubscriptionLifecycleService>();
            services.RemoveAll<ISubscriptionCheckoutService>();
            services.RemoveAll<IStripeWebhookHandler>();
            services.AddScoped<ISubscriptionStripeContext, SubscriptionStripeContext>();
            services.AddScoped<ISubscriptionPlanService, SubscriptionPlanService>();
            services.AddScoped<ISubscriptionLifecycleService, SubscriptionLifecycleService>();
            services.AddScoped<ISubscriptionCheckoutService, SubscriptionCheckoutService>();
            services.AddScoped<IStripeWebhookHandler, StripeWebhookHandler>();
        });
    }
}
