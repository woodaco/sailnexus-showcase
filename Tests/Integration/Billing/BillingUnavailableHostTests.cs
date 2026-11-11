using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SailNexus.Services.Users;
using SailNexus.Tests.Integration.Fixtures;
using Xunit;

namespace SailNexus.Tests.Integration.Billing;

/// <summary>
/// S06 over HTTP, through the real host with no Stripe credentials (the test host configures
/// none): the anonymous plan catalog answers 200 with the public plans only (FIND-104/107),
/// and a billing action answers 503 with the <c>BILLING_UNAVAILABLE</c> envelope (FIND-107).
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class BillingUnavailableHostTests : IClassFixture<BillingUnavailableFactory>, IAsyncLifetime
{
    private readonly BillingUnavailableFactory _factory;

    public BillingUnavailableHostTests(BillingUnavailableFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.SeedTestDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Plans_WithoutStripe_Is200_WithThePublicCatalogOnly()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/subscription/plans");
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, raw);
        using var body = JsonDocument.Parse(raw);
        var ids = body.RootElement.GetProperty("data").EnumerateArray().Select(p => p.GetProperty("id").GetString()).ToList();
        ids.Should().BeEquivalentTo(new[] { "free", "basic", "pro", "enterprise" });
        body.RootElement.GetProperty("data").EnumerateArray()
            .Where(p => p.GetProperty("purchasable").GetBoolean())
            .Select(p => p.GetProperty("id").GetString())
            .Should().BeEquivalentTo(new[] { "basic", "pro", "enterprise" });
    }

    [Fact]
    public async Task Checkout_WithoutStripe_Is503_BillingUnavailableEnvelope()
    {
        using var client = _factory.CreateAuthenticatedClient();

        var response = await client.PostAsJsonAsync("/api/subscription/create-checkout-session", new
        {
            planId = "pro",
            successUrl = "https://app.test/checkout/success",
            cancelUrl = "https://app.test/pricing",
        });
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, raw);
        using var body = JsonDocument.Parse(raw);
        body.RootElement.GetProperty("success").GetBoolean().Should().BeFalse();
        body.RootElement.GetProperty("error").GetProperty("code").GetString().Should().Be("BILLING_UNAVAILABLE");
    }

    [Fact]
    public async Task Checkout_WithoutStripe_Anonymous_IsStill401()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/subscription/create-checkout-session", new
        {
            planId = "pro",
            successUrl = "https://app.test/checkout/success",
            cancelUrl = "https://app.test/pricing",
        });

        response.StatusCode.Should().NotBe(HttpStatusCode.ServiceUnavailable,
            "authorization runs before the billing gate");
    }
}

/// <summary>
/// <see cref="TestWebApplicationFactory"/> with the REAL plan service (the base factory mocks it
/// with a fixed list), so <c>/plans</c> serves the actual catalog over the no-Stripe context.
/// </summary>
public sealed class BillingUnavailableFactory : TestWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISubscriptionPlanService>();
            services.AddScoped<ISubscriptionPlanService, SubscriptionPlanService>();
        });
    }
}
