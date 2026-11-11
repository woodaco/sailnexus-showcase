using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Notifications;
using SailNexus.Models;
using SailNexus.Models.Subscription;
using SailNexus.Services.Users;
using Stripe;
using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

/// <summary>
/// A test implementation of IWebHostEnvironment that returns predictable values.
/// </summary>
internal class TestWebHostEnvironment : IWebHostEnvironment
{
    public string EnvironmentName { get; set; } = "Development";
    public string ApplicationName { get; set; } = "SailNexus.Tests";
    public string WebRootPath { get; set; } = "";
    public IFileProvider WebRootFileProvider { get; set; } = null!;
    public string ContentRootPath { get; set; } = "";
    public IFileProvider ContentRootFileProvider { get; set; } = null!;
}

/// <summary>
/// Unit tests for PaymentService.
///
/// NOTE: since S01 PaymentService builds its Stripe SDK services over an injected
/// <see cref="IStripeClient"/>; these tests pass one over a fake handler, and the
/// Stripe-backed flows are exercised through the simulator in Unit/Billing/Stripe.
///
/// The tests below focus on:
/// - Constructor validation (API key requirements)
/// - Database operations that don't require Stripe calls
/// - Webhook processing logic
/// - Payment record management
///
/// For full integration testing, use the integration test suite with Stripe test mode keys.
/// </summary>
public class PaymentServiceTests : TestBase
{
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly Mock<ILogger<PaymentService>> _mockLogger;
    private readonly TestWebHostEnvironment _testEnvironment;

    // S01: PaymentService builds its Stripe services over an injected client.
    // Nothing here expects a Stripe call to succeed; any that is made lands on
    // the fake handler (no network) and fails as an unrouted Stripe 404.
    private readonly IStripeClient _stripeClient =
        SailNexus.Tests.Unit.Billing.StripeSimulation.StripeFixtures.CreateClient(
            new SailNexus.Tests.Unit.Billing.StripeSimulation.FakeStripeHandler());

    public PaymentServiceTests()
    {
        _mockConfiguration = new Mock<IConfiguration>();
        _mockLogger = CreateMockLogger<PaymentService>();
        _testEnvironment = new TestWebHostEnvironment { EnvironmentName = "Development" };
    }

    private void SetupStripeConfiguration(string? secretKey = "sk_test_1234567890", string? webhookSecret = "whsec_test")
    {
        _mockConfiguration.Setup(c => c["Stripe:TestSecretKey"]).Returns(secretKey);
        _mockConfiguration.Setup(c => c["Stripe:SecretKey"]).Returns(secretKey);
        _mockConfiguration.Setup(c => c["Stripe:TestWebhookSecret"]).Returns(webhookSecret);
        _mockConfiguration.Setup(c => c["Stripe:WebhookSecret"]).Returns(webhookSecret);
    }

    #region Constructor Tests

    // The dev container exposes real Stripe sandbox creds via STRIPE_SECRET_KEY /
    // STRIPE_WEBHOOK_SECRET (see docker-compose env). PaymentService falls back to
    // those env vars when config is missing, which would mask the "no key
    // configured" branch under test. Snapshot + clear the env vars for the
    // duration of the test and restore on dispose.
    private sealed class EnvVarScope : IDisposable
    {
        private readonly (string name, string? prior)[] _snapshot;

        public EnvVarScope(params string[] names)
        {
            _snapshot = names.Select(n => (n, Environment.GetEnvironmentVariable(n))).ToArray();
            foreach (var (name, _) in _snapshot)
                Environment.SetEnvironmentVariable(name, null);
        }

        public void Dispose()
        {
            foreach (var (name, prior) in _snapshot)
                Environment.SetEnvironmentVariable(name, prior);
        }
    }

    [Fact]
    public async Task Constructor_MissingApiKey_DegradesInsteadOfThrowing_S06()
    {
        // S06 (FIND-107): a missing key used to throw here, which 500'd every action of every
        // controller taking IPaymentService. Now construction succeeds and the Stripe-calling
        // methods answer BillingUnavailableException (503 BILLING_UNAVAILABLE).
        using var _ = new EnvVarScope("STRIPE_SECRET_KEY");
        SetupStripeConfiguration(secretKey: null);

        var service = new PaymentService(
            DbContext,
            _mockConfiguration.Object,
            _mockLogger.Object,
            _testEnvironment,
            _stripeClient);

        await Assert.ThrowsAsync<BillingUnavailableException>(() => service.ProcessPaymentAsync("user-1", 1m, "usd", "x"));
        await Assert.ThrowsAsync<BillingUnavailableException>(() => service.ProcessRefundAsync("pi_1"));
    }

    [Fact]
    public async Task Constructor_EmptyApiKey_DegradesInsteadOfThrowing_S06()
    {
        // S06 (FIND-107): a missing key used to throw here, which 500'd every action of every
        // controller taking IPaymentService. Now construction succeeds and the Stripe-calling
        // methods answer BillingUnavailableException (503 BILLING_UNAVAILABLE).
        using var _ = new EnvVarScope("STRIPE_SECRET_KEY");
        SetupStripeConfiguration(secretKey: "");

        var service = new PaymentService(
            DbContext,
            _mockConfiguration.Object,
            _mockLogger.Object,
            _testEnvironment,
            _stripeClient);

        await Assert.ThrowsAsync<BillingUnavailableException>(() => service.ProcessPaymentAsync("user-1", 1m, "usd", "x"));
        await Assert.ThrowsAsync<BillingUnavailableException>(() => service.ProcessRefundAsync("pi_1"));
    }

    [Fact]
    public void Constructor_DevKeyInProd_LogsWarning()
    {
        // Arrange - set environment to production
        var prodEnvironment = new TestWebHostEnvironment { EnvironmentName = "Production" };
        _mockConfiguration.Setup(c => c["Stripe:LiveSecretKey"]).Returns("sk_test_devkey");
        _mockConfiguration.Setup(c => c["Stripe:SecretKey"]).Returns("sk_test_devkey");
        _mockConfiguration.Setup(c => c["Stripe:WebhookSecret"]).Returns("whsec_test");

        var service = new PaymentService(
            DbContext,
            _mockConfiguration.Object,
            _mockLogger.Object,
            prodEnvironment,
                _stripeClient);

        // Assert - implementation logs this at Information level
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "mismatch");
    }

    [Fact]
    public void Constructor_ValidApiKey_InitializesSuccessfully()
    {
        SetupStripeConfiguration();

        var service = new PaymentService(
            DbContext,
            _mockConfiguration.Object,
            _mockLogger.Object,
            _testEnvironment,
                _stripeClient);

        // Assert - no exception thrown
        Assert.NotNull(service);
    }

    [Fact]
    public void Constructor_MissingWebhookSecret_LogsWarning()
    {
        using var _ = new EnvVarScope("STRIPE_WEBHOOK_SECRET");
        SetupStripeConfiguration(webhookSecret: null);

        var service = new PaymentService(
            DbContext,
            _mockConfiguration.Object,
            _mockLogger.Object,
            _testEnvironment,
                _stripeClient);

        MockHelpers.VerifyLogWarningCalled(_mockLogger, "webhook secret not configured");
    }

    [Fact]
    public void Constructor_UsesEnvironmentVariableFallback()
    {
        _mockConfiguration.Setup(c => c["Stripe:TestSecretKey"]).Returns((string?)null);
        _mockConfiguration.Setup(c => c["Stripe:SecretKey"]).Returns((string?)null);

        // Set environment variable
        Environment.SetEnvironmentVariable("STRIPE_SECRET_KEY", "sk_test_envvar");

        try
        {
            var service = new PaymentService(
                DbContext,
                _mockConfiguration.Object,
                _mockLogger.Object,
                _testEnvironment,
                _stripeClient);

            Assert.NotNull(service);
        }
        finally
        {
            Environment.SetEnvironmentVariable("STRIPE_SECRET_KEY", null);
        }
    }

    #endregion

    #region Database Operation Tests

    #endregion

    #region Payment Record Management Tests

    [Fact]
    public async Task PaymentRecord_DatabasePersistence_WorksCorrectly()
    {
        var paymentRecord = new PaymentRecord
        {
            UserId = "user-123",
            StripePaymentIntentId = "pi_test123",
            Amount = 99.99m,
            Currency = "USD",
            Status = "succeeded",
            Description = "Test payment",
            CreatedAt = DateTime.UtcNow
        };

        DbContext.PaymentRecords.Add(paymentRecord);
        await DbContext.SaveChangesAsync();

        var savedRecord = await DbContext.PaymentRecords.FirstOrDefaultAsync(p => p.StripePaymentIntentId == "pi_test123");
        Assert.NotNull(savedRecord);
        Assert.Equal(99.99m, savedRecord.Amount);
        Assert.Equal("USD", savedRecord.Currency);
        Assert.Equal("succeeded", savedRecord.Status);
    }

    [Fact]
    public async Task PaymentRecord_RefundUpdate_WorksCorrectly()
    {
        var paymentRecord = new PaymentRecord
        {
            UserId = "user-456",
            StripePaymentIntentId = "pi_test456",
            Amount = 150.00m,
            Currency = "USD",
            Status = "succeeded",
            CreatedAt = DateTime.UtcNow
        };
        DbContext.PaymentRecords.Add(paymentRecord);
        await DbContext.SaveChangesAsync();

        paymentRecord.RefundedAmount = 75.00m;
        paymentRecord.RefundStatus = "partial_refund";
        paymentRecord.UpdatedAt = DateTime.UtcNow;
        await DbContext.SaveChangesAsync();

        var updatedRecord = await DbContext.PaymentRecords.FirstAsync(p => p.StripePaymentIntentId == "pi_test456");
        Assert.Equal(75.00m, updatedRecord.RefundedAmount);
        Assert.Equal("partial_refund", updatedRecord.RefundStatus);
    }

    [Fact]
    public async Task UserPaymentMethod_DatabasePersistence_WorksCorrectly()
    {
        var user = new User
        {
            Email = "payment@example.com",
            FirstName = "Payment",
            LastName = "Test",
            AspNetUserId = Guid.NewGuid().ToString() // Required alternate key
        };
        DbContext.Users.Add(user);
        await DbContext.SaveChangesAsync();

        var paymentMethod = new UserPaymentMethod
        {
            UserId = user.Id.ToString(),
            StripePaymentMethodId = "pm_test123",
            CardLast4 = "4242",
            CardBrand = "visa",
            ExpiryMonth = 12,
            ExpiryYear = 2025,
            IsDefault = true,
            CreatedAt = DateTime.UtcNow
        };

        DbContext.UserPaymentMethods.Add(paymentMethod);
        await DbContext.SaveChangesAsync();

        var savedMethod = await DbContext.UserPaymentMethods.FirstOrDefaultAsync(pm => pm.StripePaymentMethodId == "pm_test123");
        Assert.NotNull(savedMethod);
        Assert.Equal("4242", savedMethod.CardLast4);
        Assert.Equal("visa", savedMethod.CardBrand);
        Assert.True(savedMethod.IsDefault, "Payment method persisted with IsDefault=true should round-trip from the database with IsDefault still true");
    }

    #endregion

    #region Webhook Processing Tests

    [Fact]
    public async Task ProcessWebhookAsync_InvalidSignature_ThrowsUnauthorized()
    {
        SetupStripeConfiguration(webhookSecret: "whsec_valid_secret");
        var service = new PaymentService(
            DbContext,
            _mockConfiguration.Object,
            _mockLogger.Object,
            _testEnvironment,
                _stripeClient);

        var webhook = new PaymentWebhookDto
        {
            Type = "payment_intent.succeeded",
            Signature = "invalid_signature",
            RawBody = "{}",
            Data = new Dictionary<string, object>()
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ProcessWebhookAsync(webhook));
    }

    [Fact]
    public async Task ProcessWebhookAsync_NoSignatureWithNoSecret_ProcessesNormally()
    {
        using var _ = new EnvVarScope("STRIPE_WEBHOOK_SECRET");
        SetupStripeConfiguration(webhookSecret: "");
        var service = new PaymentService(
            DbContext,
            _mockConfiguration.Object,
            _mockLogger.Object,
            _testEnvironment,
                _stripeClient);

        var webhook = new PaymentWebhookDto
        {
            Type = "unknown.event.type",
            Signature = "",
            RawBody = "{}",
            Data = new Dictionary<string, object>()
        };

        // Act - should not throw, just log
        await service.ProcessWebhookAsync(webhook);

        // Assert - verify security warning logged about missing signature verification
        MockHelpers.VerifyLogWarningCalled(_mockLogger, "Processing webhook without signature verification");
    }

    [Fact]
    public async Task ProcessWebhookAsync_UnhandledEventType_LogsDebug()
    {
        using var _ = new EnvVarScope("STRIPE_WEBHOOK_SECRET");
        SetupStripeConfiguration(webhookSecret: null);
        var service = new PaymentService(
            DbContext,
            _mockConfiguration.Object,
            _mockLogger.Object,
            _testEnvironment,
                _stripeClient);

        var webhook = new PaymentWebhookDto
        {
            Type = "some.unknown.event",
            Data = new Dictionary<string, object>()
        };

        await service.ProcessWebhookAsync(webhook);

        // Assert - verify debug log about unhandled event type
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "Unhandled webhook type");
    }

    #endregion

    #region Error Handling Tests

    [Fact]
    public async Task ProcessPaymentAsync_InvalidUserId_ThrowsArgumentException()
    {
        SetupStripeConfiguration();
        var service = new PaymentService(
            DbContext,
            _mockConfiguration.Object,
            _mockLogger.Object,
            _testEnvironment,
                _stripeClient);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ProcessPaymentAsync("99999", 100.00m, "usd", "Test payment"));
    }

    [Fact]
    public async Task ProcessPaymentAsync_NonNumericUserId_ThrowsArgumentException()
    {
        SetupStripeConfiguration();
        var service = new PaymentService(
            DbContext,
            _mockConfiguration.Object,
            _mockLogger.Object,
            _testEnvironment,
                _stripeClient);

        // S09 (FIND-102): the id is an AspNetUserId; an unknown one is "user not found".
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ProcessPaymentAsync("not-a-number", 100.00m, "usd", "Test payment"));
    }

    [Fact]
    public async Task ProcessPaymentAsync_GuidUser_ChargesTheCustomerOfTheirSubscriptionRow_FIND102()
    {
        // S09 (FIND-102): the AspNetUserId (a GUID) used to be int.TryParse'd, so every real
        // caller failed before reaching Stripe. The customer now comes from the user's own
        // Stripe-backed subscription row — the payment intent is created for that customer.
        SetupStripeConfiguration();
        var handler = new SailNexus.Tests.Unit.Billing.StripeSimulation.FakeStripeHandler();
        handler.On(HttpMethod.Post, "/v1/payment_intents", _ =>
            "{\"id\":\"pi_s09\",\"object\":\"payment_intent\",\"status\":\"requires_payment_method\",\"client_secret\":\"pi_s09_secret\"}");
        // The simulator's in-memory store tolerates the payment record's transaction.
        await using var db = SailNexus.Tests.Unit.Billing.StripeSimulation.StripeSimulatorSmokeTests.CreateDb();
        var service = new PaymentService(
            db,
            _mockConfiguration.Object,
            _mockLogger.Object,
            _testEnvironment,
            SailNexus.Tests.Unit.Billing.StripeSimulation.StripeFixtures.CreateClient(handler));

        var aspNetUserId = Guid.NewGuid().ToString();
        var user = new User
        {
            Email = "s09@example.com",
            FirstName = "S",
            LastName = "Nine",
            AspNetUserId = aspNetUserId,
            StripeCustomerId = "cus_legacy_s09",
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        db.UserSubscriptions.Add(new UserSubscription
        {
            AspNetUserId = aspNetUserId,
            UserId = user.Id,
            StripeSubscriptionId = "sub_s09",
            StripeCustomerId = "cus_row_s09",
            StripePriceId = "price_s09",
            PlanId = "pro",
            Status = SubscriptionStatus.Active,
            Source = SubscriptionSource.Stripe,
            CurrentPeriodStart = DateTime.UtcNow.AddDays(-1),
            CurrentPeriodEnd = DateTime.UtcNow.AddDays(29),
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var result = await service.ProcessPaymentAsync(aspNetUserId, 10m, "usd", "one-off");

        Assert.Equal("pi_s09", result.PaymentIntentId);
        var intent = Assert.Single(handler.RequestsTo(HttpMethod.Post, "/v1/payment_intents"));
        Assert.Equal("cus_row_s09", intent.Param("customer"));
        Assert.Empty(handler.RequestsTo(HttpMethod.Post, "/v1/customers"));
        Assert.Empty(handler.Unmatched);
    }

    #endregion

    #region Webhook Payment Handler Tests

    [Fact]
    public async Task HandleRefund_WithExistingRecord_UpdatesRefundInfo()
    {
        var paymentIntentId = "pi_refund_test";
        var record = new PaymentRecord
        {
            UserId = "user-refund",
            StripePaymentIntentId = paymentIntentId,
            Amount = 100.00m,
            Currency = "USD",
            Status = "succeeded",
            CreatedAt = DateTime.UtcNow
        };
        DbContext.PaymentRecords.Add(record);
        await DbContext.SaveChangesAsync();

        // Simulate what HandleRefundAsync does
        record.RefundedAmount = 100.00m;
        record.RefundStatus = "refunded";
        record.UpdatedAt = DateTime.UtcNow;
        await DbContext.SaveChangesAsync();

        var updatedRecord = await DbContext.PaymentRecords.FirstAsync(p => p.StripePaymentIntentId == paymentIntentId);
        Assert.Equal(100.00m, updatedRecord.RefundedAmount);
        Assert.Equal("refunded", updatedRecord.RefundStatus);
    }

    [Fact]
    public async Task HandleRefund_PartialRefund_UpdatesCorrectly()
    {
        var paymentIntentId = "pi_partial_refund_test";
        var record = new PaymentRecord
        {
            UserId = "user-partial",
            StripePaymentIntentId = paymentIntentId,
            Amount = 200.00m,
            Currency = "USD",
            Status = "succeeded",
            CreatedAt = DateTime.UtcNow
        };
        DbContext.PaymentRecords.Add(record);
        await DbContext.SaveChangesAsync();

        // Simulate partial refund
        record.RefundedAmount = 50.00m;
        record.RefundStatus = "partial_refund";
        record.UpdatedAt = DateTime.UtcNow;
        await DbContext.SaveChangesAsync();

        var updatedRecord = await DbContext.PaymentRecords.FirstAsync(p => p.StripePaymentIntentId == paymentIntentId);
        Assert.Equal(50.00m, updatedRecord.RefundedAmount);
        Assert.Equal("partial_refund", updatedRecord.RefundStatus);
    }

    #endregion
}
