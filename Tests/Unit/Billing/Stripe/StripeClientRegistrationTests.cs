using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Controllers.Admin;
using SailNexus.DTOs.Common;
using SailNexus.Extensions;
using SailNexus.Services.Users;
using Stripe;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S01: one singleton <see cref="IStripeClient"/> built from the resolved key,
/// the simulator hook replaces it, and the admin payments lens reads Stripe
/// through it instead of the process-global configuration.
/// </summary>
[Collection(StripeEnvironmentCollection.Name)]
public sealed class StripeClientRegistrationTests
{
    [Fact]
    public void AddStripeClient_RegistersOneSingletonClient_CarryingTheResolvedKey()
    {
        using var _ = new EnvVarScope("STRIPE_SECRET_KEY");
        using var provider = BuildProvider(new() { ["Stripe:SecretKey"] = "sk_test_injected" }, "Production");

        IStripeClient first;
        IStripeClient second;
        using (var scope = provider.CreateScope()) first = scope.ServiceProvider.GetRequiredService<IStripeClient>();
        using (var scope = provider.CreateScope()) second = scope.ServiceProvider.GetRequiredService<IStripeClient>();

        first.Should().BeSameAs(second, "StripeClient is thread-safe and pools its HttpClient");
        first.ApiKey.Should().Be("sk_test_injected");
        provider.GetRequiredService<StripeApiSettings>().Mode.Should().Be("test");
    }

    [Fact]
    public void AddStripeClient_WithoutAKey_StillBuilds_AndReportsDisabled()
    {
        using var _ = new EnvVarScope("STRIPE_SECRET_KEY");
        using var provider = BuildProvider(new(), "Testing");

        provider.GetRequiredService<IStripeClient>().ApiKey.Should().BeNull();
        var settings = provider.GetRequiredService<StripeApiSettings>();
        settings.HasSecretKey.Should().BeFalse();
        settings.IsBillingConfigured.Should().BeFalse();
        settings.Mode.Should().Be("disabled");
    }

    [Theory]
    [InlineData("Development", "sk_test_env_specific")]
    [InlineData("Production", "sk_live_env_specific")]
    public void SecretKey_EnvironmentSpecificKeyWinsOverTheGenericOne(string environment, string expected)
    {
        using var _ = new EnvVarScope("STRIPE_SECRET_KEY");
        var config = Config(new()
        {
            ["Stripe:TestSecretKey"] = "sk_test_env_specific",
            ["Stripe:LiveSecretKey"] = "sk_live_env_specific",
            ["Stripe:SecretKey"] = "sk_test_generic",
        });

        StripeApiSettings.ResolveSecretKey(config, environment == "Development").Should().Be(expected);
    }

    [Fact]
    public void SecretKey_EmptyValuesFallThrough_ToGeneric_ThenToTheEnvironmentVariable()
    {
        using var _ = new EnvVarScope("STRIPE_SECRET_KEY");
        var config = Config(new() { ["Stripe:TestSecretKey"] = "", ["Stripe:SecretKey"] = "  " });
        StripeApiSettings.ResolveSecretKey(config, isDevelopment: true).Should().BeNull();

        Environment.SetEnvironmentVariable("STRIPE_SECRET_KEY", "sk_test_from_env");
        StripeApiSettings.ResolveSecretKey(config, isDevelopment: true).Should().Be("sk_test_from_env");
    }

    [Theory]
    [InlineData("sk_live_abc", "live")]
    [InlineData("rk_live_abc", "live")]
    [InlineData("sk_test_abc", "test")]
    [InlineData(null, "disabled")]
    public void Mode_FollowsTheKeyPrefix(string? key, string mode) =>
        new StripeApiSettings(key).Mode.Should().Be(mode);

    [Fact]
    public void BillingConfigured_NeedsSecretWebhookAndPublishableKeys()
    {
        new StripeApiSettings("sk_test_x", "pk_test_x", "whsec_x").IsBillingConfigured.Should().BeTrue();
        new StripeApiSettings("sk_test_x", "", "whsec_x").IsBillingConfigured.Should().BeFalse();
        new StripeApiSettings("sk_test_x", "pk_test_x", "").IsBillingConfigured.Should().BeFalse();
        new StripeApiSettings(null, "pk_test_x", "whsec_x").IsBillingConfigured.Should().BeFalse();
    }

    [Fact]
    public void UseStripeSimulator_ReplacesTheClientAndSettings()
    {
        var sim = new StripeSimulator();
        var services = BaseServices(new() { ["Stripe:SecretKey"] = "sk_live_must_not_be_used" }, "Production");
        services.AddStripeClient();

        services.UseStripeSimulator(sim);
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IStripeClient>().Should().BeSameAs(sim.Client);
        provider.GetRequiredService<StripeApiSettings>().Should().BeSameAs(sim.Settings);
        services.Count(d => d.ServiceType == typeof(IStripeClient)).Should().Be(1);
    }

    [Fact]
    public void SubscriptionStripeContext_BuildsEveryServiceOverTheInjectedClient()
    {
        var sim = new StripeSimulator();
        var context = new SubscriptionStripeContext(
            NullLogger<SubscriptionStripeContext>.Instance,
            Config(new()),
            sim.Settings,
            sim.Client,
            null!,
            null!);

        new Service[]
        {
            context.Subscriptions, context.Customers, context.Products, context.Prices,
            context.Invoices, context.PaymentMethods, context.CheckoutSessions,
        }.Should().OnlyContain(s => ReferenceEquals(RequestorOf(s), RequestorOf(sim.Client)),
            "every service sends through the injected client's requestor");
        ReferenceEquals(RequestorOf(new CustomerService()), RequestorOf(sim.Client)).Should().BeFalse(
            "control: a parameterless service binds to the process-global client instead");
        context.IsStripeConfigured.Should().BeTrue();
        context.StripeWebhookSecret.Should().Be(StripeSimulator.WebhookSecret);
    }

    // ------------------------------------------------------------------
    // AdminPaymentsController — services from DI, not the global config
    // ------------------------------------------------------------------

    [Fact]
    public void AdminPayments_Status_ComesFromTheResolvedSettings()
    {
        var sim = new StripeSimulator();

        Status(new AdminPaymentsController(sim.Settings, sim.Client, NullLogger<AdminPaymentsController>.Instance))
            .Should().BeEquivalentTo(new { Configured = true, Mode = "test" });
        Status(new AdminPaymentsController(new StripeApiSettings(null), sim.Client, NullLogger<AdminPaymentsController>.Instance))
            .Should().BeEquivalentTo(new { Configured = false, Mode = "disabled" });
    }

    [Fact]
    public async Task AdminPayments_ListInvoices_ReadsStripeThroughTheInjectedClient()
    {
        var sim = new StripeSimulator();
        var open = sim.AddInvoice("cus_admin", "owner@test.local", "open", 2900, 0, attemptCount: 3);
        sim.AddInvoice("cus_admin", "owner@test.local", "paid", 2900, 2900);
        var controller = new AdminPaymentsController(sim.Settings, sim.Client, NullLogger<AdminPaymentsController>.Instance);

        var result = await controller.ListInvoices(status: "open", limit: 25);

        var body = result.Result.Should().BeOfType<OkObjectResult>().Subject.Value
            .Should().BeOfType<ApiResponse<List<AdminInvoiceDto>>>().Subject;
        var invoice = body.Data.Should().ContainSingle().Subject;
        invoice.Id.Should().Be(open);
        invoice.Status.Should().Be("open");
        invoice.AmountDueCents.Should().Be(2900);
        invoice.AttemptCount.Should().Be(3);
        invoice.CustomerEmail.Should().Be("owner@test.local");

        var request = sim.Handler.RequestsTo(HttpMethod.Get, "/v1/invoices").Should().ContainSingle().Subject;
        request.Param("status").Should().Be("open");
        request.Param("limit").Should().Be("25");
        request.BearerKey.Should().Be(StripeSimulator.ApiKey);
    }

    [Fact]
    public async Task AdminPayments_WithoutAKey_ReturnsEmpty_AndNeverCallsStripe()
    {
        var sim = new StripeSimulator();
        var controller = new AdminPaymentsController(new StripeApiSettings(null), sim.Client, NullLogger<AdminPaymentsController>.Instance);

        var invoices = await controller.ListInvoices(status: null);
        var failed = await controller.ListFailedCharges();

        invoices.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeOfType<ApiResponse<List<AdminInvoiceDto>>>().Which.Data.Should().BeEmpty();
        failed.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeOfType<ApiResponse<List<AdminFailedChargeDto>>>().Which.Data.Should().BeEmpty();
        sim.Handler.Requests.Should().BeEmpty();
    }

    // ------------------------------------------------------------------

    // Stripe.net 47 routes every call through the (non-public) ApiRequestor
    // the service was built with; the public Service.Client property is
    // obsolete and does not reflect it.
    private static object? RequestorOf(object serviceOrClient) =>
        serviceOrClient.GetType()
            .GetProperty("Requestor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(serviceOrClient);

    private static PaymentsStatusDto Status(AdminPaymentsController controller) =>
        controller.Status().Result.Should().BeOfType<OkObjectResult>().Subject.Value
            .Should().BeOfType<ApiResponse<PaymentsStatusDto>>().Subject.Data!;

    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static ServiceCollection BaseServices(Dictionary<string, string?> values, string environment)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Config(values));
        services.AddSingleton<IHostEnvironment>(new FixedEnvironment(environment));
        return services;
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?> values, string environment)
    {
        var services = BaseServices(values, environment);
        services.AddStripeClient();
        return services.BuildServiceProvider();
    }

    private sealed class FixedEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "SailNexus.Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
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

/// <summary>Serialises the tests that mutate the STRIPE_SECRET_KEY process environment variable.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class StripeEnvironmentCollection
{
    public const string Name = "StripeEnvironment";
}
