using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Services.Users;
using Stripe;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// Verifies that SubscriptionStripeContext retries transient Stripe failures.
/// </summary>
public sealed class SubscriptionStripeContextRetryTests
{
    [Fact]
    public async Task GetOrCreateStripeCustomerAsync_RetriesOn500_ThenSucceeds()
    {
        var sim = new StripeSimulator();
        var callCount = 0;

        // Override POST /v1/customers: fail on first call, succeed on second.
        sim.Handler.Override(
            HttpMethod.Post,
            "/v1/customers",
            _ =>
            {
                callCount++;
                if (callCount == 1)
                {
                    return new FakeStripeResponse(
                        HttpStatusCode.InternalServerError,
                        StripeFixtures.Error("api_error", "An error occurred while processing your request."));
                }
                return null; // fall through to simulator's normal handler
            });

        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var context = BuildContext(sim, db);

        var customer = await context.GetOrCreateStripeCustomerAsync(user);

        customer.Should().NotBeNull();
        callCount.Should().Be(2, "the SDK call should have been retried once on the transient 500");
    }

    [Fact]
    public async Task GetOrCreateStripeCustomerAsync_RetriesOnNetworkError_ThenSucceeds()
    {
        var sim = new StripeSimulator();
        var callCount = 0;

        sim.Handler.Override(
            HttpMethod.Post,
            "/v1/customers",
            _ =>
            {
                callCount++;
                if (callCount == 1)
                {
                    throw new HttpRequestException("Connection reset", inner: new IOException("Broken pipe"));
                }
                return null;
            });

        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var context = BuildContext(sim, db);

        var customer = await context.GetOrCreateStripeCustomerAsync(user);

        customer.Should().NotBeNull();
        callCount.Should().Be(2, "the SDK call should have been retried once on the network error");
    }

    [Fact]
    public async Task GetOrCreateStripeCustomerAsync_ThrowsAfterMaxRetries()
    {
        var sim = new StripeSimulator();
        var callCount = 0;

        sim.Handler.Override(
            HttpMethod.Post,
            "/v1/customers",
            _ =>
            {
                callCount++;
                return new FakeStripeResponse(
                    HttpStatusCode.InternalServerError,
                    StripeFixtures.Error("api_error", "An error occurred while processing your request."));
            });

        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var context = BuildContext(sim, db);

        var act = async () => await context.GetOrCreateStripeCustomerAsync(user);

        await act.Should().ThrowAsync<StripeException>();
        callCount.Should().Be(4, "initial call + 3 retries = 4 total attempts");
    }

    [Fact]
    public async Task GetOrCreateStripeCustomerAsync_DoesNotRetryOnNonRetryableError()
    {
        var sim = new StripeSimulator();
        var callCount = 0;

        sim.Handler.Override(
            HttpMethod.Post,
            "/v1/customers",
            _ =>
            {
                callCount++;
                return new FakeStripeResponse(
                    HttpStatusCode.NotFound,
                    StripeFixtures.Error("resource_missing", "No such resource."));
            });

        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var context = BuildContext(sim, db);

        var act = async () => await context.GetOrCreateStripeCustomerAsync(user);

        await act.Should().ThrowAsync<StripeException>();
        callCount.Should().Be(1, "resource_missing is not in the retryable set, so no retry");
    }

    [Fact]
    public async Task GetOrCreateStripeCustomerAsync_DoesNotRetryOnInvalidRequestError()
    {
        var sim = new StripeSimulator();
        var callCount = 0;

        sim.Handler.Override(
            HttpMethod.Post,
            "/v1/customers",
            _ =>
            {
                callCount++;
                return new FakeStripeResponse(
                    HttpStatusCode.BadRequest,
                    StripeFixtures.Error("invalid_request_error", "Invalid email address."));
            });

        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var context = BuildContext(sim, db);

        var act = async () => await context.GetOrCreateStripeCustomerAsync(user);

        await act.Should().ThrowAsync<StripeException>();
        callCount.Should().Be(1, "invalid_request_error is a permanent 4xx, so no retry");
    }

    [Fact]
    public async Task GetOrCreateStripeCustomerAsync_DoesNotRetryOnCardError()
    {
        var sim = new StripeSimulator();
        var callCount = 0;

        sim.Handler.Override(
            HttpMethod.Post,
            "/v1/customers",
            _ =>
            {
                callCount++;
                return new FakeStripeResponse(
                    HttpStatusCode.PaymentRequired,
                    StripeFixtures.Error("card_error", "Your card was declined."));
            });

        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var context = BuildContext(sim, db);

        var act = async () => await context.GetOrCreateStripeCustomerAsync(user);

        await act.Should().ThrowAsync<StripeException>();
        callCount.Should().Be(1, "card_error is a permanent 4xx, so no retry");
    }

    private static SubscriptionStripeContext BuildContext(
        StripeSimulator sim, SailboatNexusContext db)
    {
        return new SubscriptionStripeContext(
            NullLogger<SubscriptionStripeContext>.Instance,
            new ConfigurationBuilder().Build(),
            sim.Settings,
            sim.Client,
            db,
            new Mock<ICacheService>().Object);
    }
}
