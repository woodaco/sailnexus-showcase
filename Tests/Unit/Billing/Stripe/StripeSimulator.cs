using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SailNexus.Services.Users;
using Stripe;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// A small in-memory Stripe over <see cref="FakeStripeHandler"/>: enough of
/// the customers / products / prices / checkout / subscriptions / invoices
/// surface for the billing flows REFACTOR_PLAN S02–S12 change, answered from
/// the recorded fixtures.
///
/// The product catalogue is seeded from
/// <see cref="SubscriptionPlanCatalog.PredefinedPlans"/> (one product per plan and
/// one recurring price per interval the plan is sold on — S05 — ids
/// <c>prod_sim_{plan}</c> / <c>price_sim_{plan}_{interval}</c>), so the app's
/// one-time product initialisation finds everything and creates nothing. A
/// simulator built with <c>seedAnnualPrices: false</c> models a Stripe account
/// from before annual billing; <c>POST /v1/prices</c> then records what the app creates.
///
/// <see cref="CompleteCheckout"/> plays the part of the customer paying:
/// it creates the subscription and returns the
/// <c>checkout.session.completed</c> event body, ready to sign with
/// <see cref="StripeWebhookSigner"/>.
/// </summary>
public sealed class StripeSimulator
{
    public const string ApiKey = "sk_test_simulator";
    public const string PublishableKey = "pk_test_simulator";
    public const string WebhookSecret = "whsec_simulator_test_secret";

    private readonly ConcurrentDictionary<string, string> _customers = new();
    private readonly ConcurrentDictionary<string, SimSession> _sessions = new();
    private readonly ConcurrentDictionary<string, string> _subscriptions = new();
    private readonly ConcurrentQueue<(string Id, string Customer, string Status, string Json)> _invoices = new();
    private readonly ConcurrentDictionary<string, string> _extraPrices = new();
    private readonly ConcurrentDictionary<string, SimSchedule> _schedules = new();
    private readonly List<(string ProductId, string ProductJson)> _products = new();
    private readonly ConcurrentQueue<(string ProductId, string PriceId, string PriceJson)> _catalog = new();
    private int _sequence;

    public StripeSimulator(bool seedAnnualPrices = true)
    {
        Handler = new FakeStripeHandler();
        Settings = new StripeApiSettings(ApiKey, PublishableKey, WebhookSecret);
        Client = StripeFixtures.CreateClient(Handler, ApiKey);
        SeedCatalog(seedAnnualPrices);
        RegisterRoutes();
    }

    public FakeStripeHandler Handler { get; }

    public StripeApiSettings Settings { get; }

    /// <summary>A production-built <see cref="StripeClient"/> whose transport is <see cref="Handler"/>.</summary>
    public IStripeClient Client { get; }

    public IReadOnlyDictionary<string, SimSession> Sessions => _sessions;

    /// <summary>
    /// S09: whether the account has a Customer Portal configuration (set in the Stripe
    /// dashboard). Without one Stripe refuses <c>POST /v1/billing_portal/sessions</c> with a
    /// 400 <c>invalid_request_error</c>, which is what this models when false.
    /// </summary>
    public bool CustomerPortalConfigured { get; set; } = true;

    /// <summary>The Customer Portal URL Stripe hands out for portal session <paramref name="sessionId"/>.</summary>
    public static string PortalUrl(string sessionId) => $"https://billing.stripe.test/p/session/{sessionId}";

    public static string PriceId(string planId, string interval = "month") => $"price_sim_{planId}_{interval}";

    /// <summary>
    /// The customer pays: marks the session complete, creates the
    /// subscription Stripe would create for it and returns the
    /// <c>checkout.session.completed</c> event JSON.
    /// </summary>
    public string CompleteCheckout(string sessionId, string? eventId = null, string status = "active")
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            throw new InvalidOperationException($"No simulated checkout session {sessionId}");
        }

        var subscriptionId = $"sub_sim_{Next()}";
        var now = DateTimeOffset.UtcNow;
        var price = _catalog.Where(c => c.PriceId == session.PriceId).Select(c => c.PriceJson).FirstOrDefault()
            ?? throw new InvalidOperationException($"Session {sessionId} references unknown price {session.PriceId}");
        var yearly = System.Text.Json.Nodes.JsonNode.Parse(price)!["recurring"]?["interval"]?.GetValue<string>() == "year";

        _subscriptions[subscriptionId] = StripeFixtures.Render("subscription",
            ("id", subscriptionId),
            ("created", now),
            ("current_period_start", now),
            ("current_period_end", yearly ? now.AddYears(1) : now.AddMonths(1)),
            ("customer", session.CustomerId),
            ("status", status),
            ("trial_start", null),
            ("trial_end", null),
            ("price", StripeFixtures.Raw(price)),
            ("metadata", StripeFixtures.Json(session.SubscriptionMetadata)));

        var completed = session with { SubscriptionId = subscriptionId, Status = "complete", PaymentStatus = "paid" };
        _sessions[sessionId] = completed;
        return StripeWebhookSigner.BuildEvent("checkout.session.completed", RenderSession(completed), eventId);
    }

    /// <summary>
    /// Changes a simulated subscription's status the way Stripe would after a lifecycle event
    /// the app did not cause (e.g. cancelled from the dashboard); <c>canceled</c> also stamps
    /// <c>canceled_at</c> / <c>ended_at</c>.
    /// </summary>
    public void SetSubscriptionStatus(string subscriptionId, string status) =>
        _subscriptions[subscriptionId] = WithStatus(_subscriptions[subscriptionId], status, DateTimeOffset.UtcNow);

    /// <summary>Forgets a subscription, so Stripe answers <c>resource_missing</c> for it.</summary>
    public void RemoveSubscription(string subscriptionId) => _subscriptions.TryRemove(subscriptionId, out _);

    /// <summary>
    /// The catalog price JSON for <paramref name="planId"/> (as seeded), optionally without its
    /// <c>plan_id</c> metadata — the shape of a price created in the Stripe dashboard.
    /// </summary>
    public string CatalogPriceJson(string planId, bool withMetadata = true, string interval = "month")
    {
        var json = _catalog.Single(c => c.PriceId == PriceId(planId, interval)).PriceJson;
        return withMetadata ? json : WithoutMetadata(json);
    }

    /// <summary>The prices the catalogue holds for <paramref name="planId"/>'s product, as JSON.</summary>
    public IReadOnlyList<string> PricesOf(string planId) =>
        _catalog.Where(c => c.ProductId == $"prod_sim_{planId}").Select(c => c.PriceJson).ToList();

    /// <summary>
    /// Adds an active price to <paramref name="planId"/>'s product — e.g. one left over from an
    /// earlier catalog amount — and returns its id. Listed before the seeded prices, the way
    /// Stripe lists the newest first.
    /// </summary>
    public string AddCatalogPrice(string planId, string interval, long unitAmountCents, string? priceId = null)
    {
        var id = priceId ?? $"price_sim_{planId}_{interval}_{unitAmountCents}";
        var json = StripeFixtures.Render("price",
            ("id", id),
            ("created", DateTimeOffset.UtcNow),
            ("currency", "usd"),
            ("product", $"prod_sim_{planId}"),
            ("interval", interval),
            ("unit_amount", unitAmountCents),
            ("metadata", StripeFixtures.Json(new Dictionary<string, string> { ["plan_id"] = planId })));
        var rest = _catalog.ToList();
        _catalog.Clear();
        _catalog.Enqueue(($"prod_sim_{planId}", id, json));
        foreach (var entry in rest)
        {
            _catalog.Enqueue(entry);
        }
        return id;
    }

    /// <summary>
    /// A price Stripe knows but the catalog does not (no <c>plan_id</c> anywhere), attached to a
    /// product that is not the app's either. Returns its JSON.
    /// </summary>
    public string AddUnlistedPrice(string priceId, long unitAmountCents = 4200)
    {
        var json = StripeFixtures.Render("price",
            ("id", priceId),
            ("created", DateTimeOffset.UtcNow),
            ("currency", "usd"),
            ("product", $"prod_unlisted_{priceId}"),
            ("interval", "month"),
            ("unit_amount", unitAmountCents),
            ("metadata", StripeFixtures.Json(new Dictionary<string, string>())));
        _extraPrices[priceId] = json;
        return json;
    }

    /// <summary>
    /// Moves a simulated subscription onto another price, the way a plan change in the
    /// Customer Portal or the Stripe dashboard does. Follow with <see cref="SubscriptionEvent"/>
    /// for the <c>customer.subscription.updated</c> it causes.
    /// </summary>
    public void SetSubscriptionPrice(string subscriptionId, string priceJson)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(_subscriptions[subscriptionId])!.AsObject();
        node["items"]!["data"]![0]!["price"] = System.Text.Json.Nodes.JsonNode.Parse(priceJson);
        _subscriptions[subscriptionId] = node.ToJsonString();
    }

    /// <summary>A <c>customer.subscription.*</c> event carrying the simulator's current subscription object.</summary>
    public string SubscriptionEvent(string type, string subscriptionId, string? eventId = null) =>
        StripeWebhookSigner.BuildEvent(type, _subscriptions[subscriptionId], eventId);

    public string SubscriptionJson(string subscriptionId) => _subscriptions[subscriptionId];

    /// <summary>S10: the subscription schedules the app created, by id.</summary>
    public IReadOnlyDictionary<string, SimSchedule> Schedules => _schedules;

    /// <summary>The schedule currently managing <paramref name="subscriptionId"/> (Stripe's <c>subscription.schedule</c>), if any.</summary>
    public string? ScheduleOf(string subscriptionId) =>
        System.Text.Json.Nodes.JsonNode.Parse(_subscriptions[subscriptionId])!["schedule"]?.GetValue<string>();

    /// <summary>
    /// S10: releases or cancels a schedule the way the Stripe dashboard does, and returns the
    /// <c>subscription_schedule.released</c> / <c>.canceled</c> event body.
    /// </summary>
    public string EndSchedule(string scheduleId, string status = "released", string? eventId = null)
    {
        var schedule = _schedules[scheduleId];
        DetachSchedule(schedule, status);
        return StripeWebhookSigner.BuildEvent($"subscription_schedule.{status}", RenderSchedule(schedule), eventId);
    }

    /// <summary>
    /// S10: the clock reaches the subscription's <c>current_period_end</c>. The subscription
    /// renews: a schedule managing it moves to its next phase (switching the price, as a
    /// scheduled downgrade does), and the new period runs for the new price's interval.
    /// A schedule with <c>end_behavior=release</c> whose last phase has started releases the
    /// subscription once that phase ends. Returns the <c>customer.subscription.updated</c>
    /// event body Stripe sends.
    /// </summary>
    public string AdvanceToPeriodEnd(string subscriptionId, string? eventId = null)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(_subscriptions[subscriptionId])!.AsObject();
        var periodEnd = node["current_period_end"]!.GetValue<long>();
        var priceJson = node["items"]!["data"]![0]!["price"]!.ToJsonString();

        if (node["schedule"]?.GetValue<string>() is { } scheduleId && _schedules.TryGetValue(scheduleId, out var schedule))
        {
            var next = schedule.Phases.FindIndex(p => p.Start >= periodEnd);
            if (next >= 0 && next == schedule.CurrentPhase + 1)
            {
                schedule.CurrentPhase = next;
                var phasePrice = schedule.Phases[next].Items[0].Price;
                priceJson = FindPrice(phasePrice) ?? throw new InvalidOperationException($"Schedule phase price {phasePrice} is unknown");
            }
            else if (schedule.CurrentPhase == schedule.Phases.Count - 1 && schedule.EndBehavior == "release")
            {
                DetachSchedule(schedule, "released");
                node = System.Text.Json.Nodes.JsonNode.Parse(_subscriptions[subscriptionId])!.AsObject();
            }
        }

        var yearly = System.Text.Json.Nodes.JsonNode.Parse(priceJson)!["recurring"]?["interval"]?.GetValue<string>() == "year";
        var start = DateTimeOffset.FromUnixTimeSeconds(periodEnd);
        node["current_period_start"] = periodEnd;
        node["current_period_end"] = (yearly ? start.AddYears(1) : start.AddMonths(1)).ToUnixTimeSeconds();
        node["items"]!["data"]![0]!["price"] = System.Text.Json.Nodes.JsonNode.Parse(priceJson);
        _subscriptions[subscriptionId] = node.ToJsonString();
        return StripeWebhookSigner.BuildEvent("customer.subscription.updated", _subscriptions[subscriptionId], eventId);
    }

    public string AddInvoice(string customerId, string customerEmail, string status, long amountDueCents, long amountPaidCents, int attemptCount = 1)
    {
        var id = $"in_sim_{Next()}";
        var now = DateTimeOffset.UtcNow;
        _invoices.Enqueue((id, customerId, status, StripeFixtures.Render("invoice",
            ("id", id),
            ("amount_due", amountDueCents),
            ("amount_paid", amountPaidCents),
            ("attempt_count", attemptCount),
            ("created", now),
            ("customer", customerId),
            ("customer_email", customerEmail),
            ("number", $"SIM-{_sequence:D4}"),
            ("status", status),
            ("paid_at", status == "paid" ? StripeFixtures.Unix(now) : (object?)null),
            ("subscription", "sub_sim_invoice"))));
        return id;
    }

    private void SeedCatalog(bool seedAnnualPrices)
    {
        var created = DateTimeOffset.UtcNow.AddDays(-30);
        foreach (var plan in SubscriptionPlanCatalog.PredefinedPlans.Values)
        {
            var productId = $"prod_sim_{plan.Id}";
            var metadata = StripeFixtures.Json(new Dictionary<string, string> { ["plan_id"] = plan.Id });
            _products.Add((productId, StripeFixtures.Render("product",
                ("id", productId),
                ("created", created),
                ("name", plan.Name),
                ("description", plan.Description ?? string.Empty),
                ("metadata", metadata))));
            foreach (var interval in plan.Intervals)
            {
                if (interval == BillingInterval.Year && !seedAnnualPrices)
                {
                    continue;
                }

                var priceId = PriceId(plan.Id, interval);
                _catalog.Enqueue((productId, priceId, StripeFixtures.Render("price",
                    ("id", priceId),
                    ("created", created),
                    ("currency", plan.Currency.ToLowerInvariant()),
                    ("product", productId),
                    ("interval", interval),
                    ("unit_amount", plan.UnitAmountFor(interval)!.Value),
                    ("metadata", metadata))));
            }
        }
    }

    private void RegisterRoutes()
    {
        Handler
            .On(HttpMethod.Post, "/v1/customers", r =>
            {
                var id = $"cus_sim_{Next()}";
                var json = StripeFixtures.Render("customer",
                    ("id", id),
                    ("created", DateTimeOffset.UtcNow),
                    ("email", r.Param("email") ?? string.Empty),
                    ("name", r.Param("name") ?? string.Empty),
                    ("metadata", StripeFixtures.Json(Prefixed(r.Form, "metadata"))));
                _customers[id] = json;
                return json;
            })
            .On(HttpMethod.Get, "/v1/customers/{id}", r =>
                _customers.TryGetValue(r.Route("id"), out var json)
                    ? FakeStripeResponse.Ok(json)
                    : FakeStripeResponse.NotFound("resource_missing", $"No such customer: '{r.Route("id")}'"))
            .On(HttpMethod.Get, "/v1/products", _ =>
                StripeFixtures.List("/v1/products", _products.Select(c => c.ProductJson)))
            .On(HttpMethod.Get, "/v1/products/{id}", r =>
                _products.FirstOrDefault(c => c.ProductId == r.Route("id")) is { ProductJson: { } product }
                    ? FakeStripeResponse.Ok(product)
                    : FakeStripeResponse.NotFound("resource_missing", $"No such product: '{r.Route("id")}'"))
            .On(HttpMethod.Get, "/v1/prices/{id}", r =>
                _catalog.FirstOrDefault(c => c.PriceId == r.Route("id")) is { PriceJson: { } price }
                    ? FakeStripeResponse.Ok(price)
                    : _extraPrices.TryGetValue(r.Route("id"), out var extra)
                        ? FakeStripeResponse.Ok(extra)
                        : FakeStripeResponse.NotFound("resource_missing", $"No such price: '{r.Route("id")}'"))
            .On(HttpMethod.Post, "/v1/prices", r =>
            {
                var id = $"price_sim_created_{Next()}";
                var json = StripeFixtures.Render("price",
                    ("id", id),
                    ("created", DateTimeOffset.UtcNow),
                    ("currency", r.Param("currency") ?? "usd"),
                    ("product", r.Param("product") ?? throw new InvalidOperationException("price without product")),
                    ("interval", r.Param("recurring[interval]") ?? throw new InvalidOperationException("price without interval")),
                    ("unit_amount", long.Parse(r.Param("unit_amount") ?? "0")),
                    ("metadata", StripeFixtures.Json(Prefixed(r.Form, "metadata"))));
                _catalog.Enqueue((r.Param("product")!, id, json));
                return json;
            })
            .On(HttpMethod.Get, "/v1/prices", r =>
                StripeFixtures.List("/v1/prices", _catalog
                    .Where(c => r.Param("product") is not { } product || c.ProductId == product)
                    .Select(c => c.PriceJson)))
            .On(HttpMethod.Post, "/v1/billing_portal/sessions", r =>
            {
                if (!CustomerPortalConfigured)
                {
                    return new FakeStripeResponse(System.Net.HttpStatusCode.BadRequest, StripeFixtures.Error(
                        "resource_missing",
                        "No configuration provided and your test mode default configuration has not been created."));
                }
                var id = $"bps_sim_{Next()}";
                return FakeStripeResponse.Ok(StripeFixtures.Render("billing_portal_session",
                    ("id", id),
                    ("created", DateTimeOffset.UtcNow),
                    ("customer", r.Param("customer") ?? throw new InvalidOperationException("portal session without customer")),
                    ("return_url", r.Param("return_url") ?? string.Empty),
                    ("url", PortalUrl(id))));
            })
            .On(HttpMethod.Post, "/v1/checkout/sessions", r =>
            {
                var session = new SimSession(
                    Id: $"cs_test_sim_{Next()}",
                    CustomerId: r.Param("customer") ?? throw new InvalidOperationException("checkout without customer"),
                    PriceId: r.Param("line_items[0][price]") ?? throw new InvalidOperationException("checkout without a price"),
                    SuccessUrl: r.Param("success_url") ?? string.Empty,
                    CancelUrl: r.Param("cancel_url") ?? string.Empty,
                    Metadata: Prefixed(r.Form, "metadata"),
                    SubscriptionMetadata: Prefixed(r.Form, "subscription_data[metadata]"),
                    TrialPeriodDays: r.Param("subscription_data[trial_period_days]"),
                    SubscriptionId: null,
                    Status: "open",
                    PaymentStatus: "unpaid");
                _sessions[session.Id] = session;
                return RenderSession(session);
            })
            .On(HttpMethod.Get, "/v1/checkout/sessions/{id}", r =>
                _sessions.TryGetValue(r.Route("id"), out var session)
                    ? FakeStripeResponse.Ok(RenderSession(session))
                    : FakeStripeResponse.NotFound("resource_missing", $"No such checkout.session: '{r.Route("id")}'"))
            .On(HttpMethod.Get, "/v1/subscriptions/{id}", r =>
                _subscriptions.TryGetValue(r.Route("id"), out var json)
                    ? FakeStripeResponse.Ok(json)
                    : FakeStripeResponse.NotFound("resource_missing", $"No such subscription: '{r.Route("id")}'"))
            // Update: moves the (single) item onto items[0][price] and applies cancel_at_period_end.
            .On(HttpMethod.Post, "/v1/subscriptions/{id}", r =>
            {
                var id = r.Route("id");
                if (!_subscriptions.ContainsKey(id))
                {
                    return FakeStripeResponse.NotFound("resource_missing", $"No such subscription: '{id}'");
                }
                if (r.Param("items[0][price]") is { } priceId)
                {
                    var price = FindPrice(priceId);
                    if (price == null)
                    {
                        return FakeStripeResponse.NotFound("resource_missing", $"No such price: '{priceId}'");
                    }
                    SetSubscriptionPrice(id, price);
                }
                if (r.Param("cancel_at_period_end") is { } cancelAtPeriodEnd)
                {
                    if (ScheduleOf(id) is { } managedBy)
                    {
                        return new FakeStripeResponse(System.Net.HttpStatusCode.BadRequest, StripeFixtures.Error(
                            "invalid_request_error",
                            $"The subscription is managed by the subscription schedule `{managedBy}`, and updating any cancelation behavior directly is not allowed. Please update the schedule instead."));
                    }
                    var node = System.Text.Json.Nodes.JsonNode.Parse(_subscriptions[id])!.AsObject();
                    // Stripe.net form-encodes a bool as "True"/"False".
                    node["cancel_at_period_end"] = string.Equals(cancelAtPeriodEnd, "true", StringComparison.OrdinalIgnoreCase);
                    _subscriptions[id] = node.ToJsonString();
                }
                return FakeStripeResponse.Ok(_subscriptions[id]);
            })
            // Cancel (DELETE). The subscription becomes canceled and ended, as Stripe answers;
            // prorate / invoice_now arrive as parameters the test can assert on.
            .On(HttpMethod.Delete, "/v1/subscriptions/{id}", r =>
            {
                var id = r.Route("id");
                if (!_subscriptions.TryGetValue(id, out var json))
                {
                    return FakeStripeResponse.NotFound("resource_missing", $"No such subscription: '{id}'");
                }
                var canceled = WithStatus(json, "canceled", DateTimeOffset.UtcNow);
                _subscriptions[id] = canceled;
                return FakeStripeResponse.Ok(canceled);
            })
            // S10: Subscription Schedules. Created from a subscription, the schedule has one
            // phase — the current period on the current price — and manages the subscription
            // until it is released or canceled.
            .On(HttpMethod.Post, "/v1/subscription_schedules", r =>
            {
                var subscriptionId = r.Param("from_subscription")
                    ?? throw new InvalidOperationException("schedule without from_subscription");
                if (!_subscriptions.TryGetValue(subscriptionId, out var subscriptionJson))
                {
                    return FakeStripeResponse.NotFound("resource_missing", $"No such subscription: '{subscriptionId}'");
                }
                if (ScheduleOf(subscriptionId) is { } existing)
                {
                    return new FakeStripeResponse(System.Net.HttpStatusCode.BadRequest, StripeFixtures.Error(
                        "resource_already_exists",
                        $"You cannot migrate a subscription that is already attached to a schedule: `{existing}`."));
                }
                var sub = System.Text.Json.Nodes.JsonNode.Parse(subscriptionJson)!;
                var schedule = new SimSchedule
                {
                    Id = $"sub_sched_sim_{Next()}",
                    SubscriptionId = subscriptionId,
                    CustomerId = sub["customer"]!.GetValue<string>(),
                    Status = "active",
                    EndBehavior = "release",
                    Created = DateTimeOffset.UtcNow,
                    Phases =
                    {
                        new SimPhase(
                            sub["current_period_start"]!.GetValue<long>(),
                            sub["current_period_end"]!.GetValue<long>(),
                            null,
                            new List<SimPhaseItem> { new(sub["items"]!["data"]![0]!["price"]!["id"]!.GetValue<string>(), 1) },
                            null),
                    },
                };
                _schedules[schedule.Id] = schedule;
                SetSchedule(subscriptionId, schedule.Id);
                return FakeStripeResponse.Ok(RenderSchedule(schedule));
            })
            .On(HttpMethod.Get, "/v1/subscription_schedules/{id}", r =>
                _schedules.TryGetValue(r.Route("id"), out var schedule)
                    ? FakeStripeResponse.Ok(RenderSchedule(schedule))
                    : FakeStripeResponse.NotFound("resource_missing", $"No such subscription_schedule: '{r.Route("id")}'"))
            // Update: replaces the phases (Stripe requires the current phase to keep its start).
            .On(HttpMethod.Post, "/v1/subscription_schedules/{id}", r =>
            {
                if (!_schedules.TryGetValue(r.Route("id"), out var schedule))
                {
                    return FakeStripeResponse.NotFound("resource_missing", $"No such subscription_schedule: '{r.Route("id")}'");
                }
                if (schedule.Status is not ("active" or "not_started"))
                {
                    return new FakeStripeResponse(System.Net.HttpStatusCode.BadRequest, StripeFixtures.Error(
                        "schedule_not_active", $"You cannot update a subscription schedule that is currently in the `{schedule.Status}` status."));
                }
                var phases = ParsePhases(r.Form);
                if (phases.Count > 0)
                {
                    if (phases[0].Start != schedule.Phases[schedule.CurrentPhase].Start)
                    {
                        return new FakeStripeResponse(System.Net.HttpStatusCode.BadRequest, StripeFixtures.Error(
                            "invalid_request_error", "You can not modify the start date of the current phase."));
                    }
                    // Stripe answers every phase with its end_date, computing it from
                    // `iterations` billing periods of the phase's price when not given.
                    for (var i = 0; i < phases.Count; i++)
                    {
                        if (phases[i].End is null && FindPrice(phases[i].Items[0].Price) is { } phasePrice)
                        {
                            var yearly = System.Text.Json.Nodes.JsonNode.Parse(phasePrice)!["recurring"]?["interval"]?.GetValue<string>() == "year";
                            var start = DateTimeOffset.FromUnixTimeSeconds(phases[i].Start);
                            var periods = (int)(phases[i].Iterations ?? 1);
                            phases[i] = phases[i] with
                            {
                                End = (yearly ? start.AddYears(periods) : start.AddMonths(periods)).ToUnixTimeSeconds(),
                            };
                        }
                    }
                    schedule.Phases.Clear();
                    schedule.Phases.AddRange(phases);
                    schedule.CurrentPhase = 0;
                }
                if (r.Param("end_behavior") is { } endBehavior)
                {
                    schedule.EndBehavior = endBehavior;
                }
                return FakeStripeResponse.Ok(RenderSchedule(schedule));
            })
            .On(HttpMethod.Post, "/v1/subscription_schedules/{id}/release", r =>
            {
                if (!_schedules.TryGetValue(r.Route("id"), out var schedule))
                {
                    return FakeStripeResponse.NotFound("resource_missing", $"No such subscription_schedule: '{r.Route("id")}'");
                }
                if (schedule.Status is not ("active" or "not_started"))
                {
                    return new FakeStripeResponse(System.Net.HttpStatusCode.BadRequest, StripeFixtures.Error(
                        "schedule_not_active", $"You cannot release a subscription schedule that is currently in the `{schedule.Status}` status."));
                }
                DetachSchedule(schedule, "released");
                return FakeStripeResponse.Ok(RenderSchedule(schedule));
            })
            .On(HttpMethod.Get, "/v1/invoices", r =>
                StripeFixtures.List("/v1/invoices", _invoices
                    .Where(i => r.Param("status") is not { } status || i.Status == status)
                    .Where(i => r.Param("customer") is not { } customer || i.Customer == customer)
                    .Take(int.TryParse(r.Param("limit"), out var limit) ? limit : 10)
                    .Select(i => i.Json)))
            // Registered before /v1/invoices/{id}: first match wins. A known customer
            // with nothing due answers Stripe's invoice_upcoming_none; an unknown one
            // (e.g. a synthetic admin_ id) answers resource_missing, as Stripe does.
            .On(HttpMethod.Get, "/v1/invoices/upcoming", r =>
                r.Param("customer") is { } customer && _customers.ContainsKey(customer)
                    ? FakeStripeResponse.NotFound("invoice_upcoming_none", $"No upcoming invoices for customer: {customer}")
                    : FakeStripeResponse.NotFound("resource_missing", $"No such customer: '{r.Param("customer")}'"))
            .On(HttpMethod.Get, "/v1/invoices/{id}", r =>
                _invoices.FirstOrDefault(i => i.Id == r.Route("id")) is { Json: { } json }
                    ? FakeStripeResponse.Ok(json)
                    : FakeStripeResponse.NotFound("resource_missing", $"No such invoice: '{r.Route("id")}'"))
            .On(HttpMethod.Get, "/v1/charges", _ => StripeFixtures.List("/v1/charges", Array.Empty<string>()));
    }

    private string? FindPrice(string priceId) =>
        _catalog.FirstOrDefault(c => c.PriceId == priceId).PriceJson
        ?? (_extraPrices.TryGetValue(priceId, out var extra) ? extra : null);

    private void SetSchedule(string subscriptionId, string? scheduleId)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(_subscriptions[subscriptionId])!.AsObject();
        node["schedule"] = scheduleId;
        _subscriptions[subscriptionId] = node.ToJsonString();
    }

    private void DetachSchedule(SimSchedule schedule, string status)
    {
        schedule.Status = status;
        schedule.ReleasedAt = DateTimeOffset.UtcNow;
        if (_subscriptions.ContainsKey(schedule.SubscriptionId) && ScheduleOf(schedule.SubscriptionId) == schedule.Id)
        {
            SetSchedule(schedule.SubscriptionId, null);
        }
    }

    /// <summary>Reads <c>phases[i][…]</c> form fields (the SDK's encoding of the phases list).</summary>
    private static List<SimPhase> ParsePhases(IReadOnlyDictionary<string, string> form)
    {
        var phases = new List<SimPhase>();
        for (var i = 0; form.Keys.Any(k => k.StartsWith($"phases[{i}]", StringComparison.Ordinal)); i++)
        {
            var items = new List<SimPhaseItem>();
            for (var j = 0; form.TryGetValue($"phases[{i}][items][{j}][price]", out var price); j++)
            {
                items.Add(new SimPhaseItem(price,
                    form.TryGetValue($"phases[{i}][items][{j}][quantity]", out var q) ? long.Parse(q) : 1));
            }
            long? Long(string key) => form.TryGetValue($"phases[{i}][{key}]", out var v) ? long.Parse(v) : null;
            phases.Add(new SimPhase(
                Long("start_date") ?? (phases.Count > 0 ? phases[^1].End ?? 0 : 0),
                Long("end_date"),
                Long("iterations"),
                items,
                form.TryGetValue($"phases[{i}][proration_behavior]", out var proration) ? proration : null));
        }
        return phases;
    }

    private static string RenderSchedule(SimSchedule s) => StripeFixtures.Render("subscription_schedule",
        ("id", s.Id),
        ("created", s.Created),
        ("current_phase", s.Status == "active" && s.Phases.Count > s.CurrentPhase
            ? StripeFixtures.Json(new Dictionary<string, long?>
            {
                ["start_date"] = s.Phases[s.CurrentPhase].Start,
                ["end_date"] = s.Phases[s.CurrentPhase].End,
            })
            : StripeFixtures.Json(null)),
        ("customer", s.CustomerId),
        ("end_behavior", s.EndBehavior),
        ("phases", StripeFixtures.Raw(System.Text.Json.JsonSerializer.Serialize(s.Phases.Select(p => new Dictionary<string, object?>
        {
            ["start_date"] = p.Start,
            ["end_date"] = p.End,
            ["iterations"] = p.Iterations,
            ["proration_behavior"] = p.ProrationBehavior ?? "create_prorations",
            ["items"] = p.Items.Select(i => new Dictionary<string, object> { ["price"] = i.Price, ["quantity"] = i.Quantity }),
        })))),
        ("released_at", s.ReleasedAt is { } at ? StripeFixtures.Unix(at) : null),
        ("released_subscription", StripeFixtures.Json(s.Status == "released" ? s.SubscriptionId : null)),
        ("status", s.Status),
        ("subscription", StripeFixtures.Json(s.Status is "active" or "not_started" ? s.SubscriptionId : null)));

    private static string RenderSession(SimSession s) => StripeFixtures.Render("checkout_session",
        ("id", s.Id),
        ("cancel_url", s.CancelUrl),
        ("created", DateTimeOffset.UtcNow),
        ("customer", s.CustomerId),
        ("expires_at", DateTimeOffset.UtcNow.AddHours(24)),
        ("payment_status", s.PaymentStatus),
        ("status", s.Status),
        ("subscription", StripeFixtures.Json(s.SubscriptionId)),
        ("success_url", s.SuccessUrl),
        ("url", $"https://checkout.stripe.test/c/pay/{s.Id}"),
        ("metadata", StripeFixtures.Json(s.Metadata)));

    /// <summary>Collects <c>prefix[key]=value</c> form fields into a dictionary.</summary>
    private static Dictionary<string, string> Prefixed(IReadOnlyDictionary<string, string> form, string prefix) =>
        form.Where(kv => kv.Key.StartsWith(prefix + "[", StringComparison.Ordinal)
                         && kv.Key.EndsWith("]", StringComparison.Ordinal)
                         && kv.Key.IndexOf('[', prefix.Length + 1) < 0)
            .ToDictionary(kv => kv.Key[(prefix.Length + 1)..^1], kv => kv.Value, StringComparer.Ordinal);

    private static string WithoutMetadata(string json)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        node["metadata"] = new System.Text.Json.Nodes.JsonObject();
        return node.ToJsonString();
    }

    private static string WithStatus(string subscriptionJson, string status, DateTimeOffset at)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(subscriptionJson)!.AsObject();
        node["status"] = status;
        if (status == "canceled")
        {
            node["canceled_at"] = at.ToUnixTimeSeconds();
            node["ended_at"] = at.ToUnixTimeSeconds();
        }
        return node.ToJsonString();
    }

    private int Next() => Interlocked.Increment(ref _sequence);

    /// <summary>S10: a simulated Subscription Schedule (mutable: phases move and it gets released).</summary>
    public sealed class SimSchedule
    {
        public required string Id { get; init; }
        public required string SubscriptionId { get; init; }
        public required string CustomerId { get; init; }
        public required string Status { get; set; }
        public required string EndBehavior { get; set; }
        public DateTimeOffset Created { get; init; }
        public DateTimeOffset? ReleasedAt { get; set; }
        public int CurrentPhase { get; set; }
        public List<SimPhase> Phases { get; } = new();
    }

    public sealed record SimPhase(long Start, long? End, long? Iterations, List<SimPhaseItem> Items, string? ProrationBehavior);

    public sealed record SimPhaseItem(string Price, long Quantity);

    public sealed record SimSession(
        string Id,
        string CustomerId,
        string PriceId,
        string SuccessUrl,
        string CancelUrl,
        IReadOnlyDictionary<string, string> Metadata,
        IReadOnlyDictionary<string, string> SubscriptionMetadata,
        string? TrialPeriodDays,
        string? SubscriptionId,
        string Status,
        string PaymentStatus);
}

/// <summary>
/// The <c>WebApplicationFactory</c> hook: swaps the app's
/// <see cref="IStripeClient"/> and <see cref="StripeApiSettings"/> for the
/// simulator's, so every Stripe call the host makes — services, controllers,
/// the webhook secret the signature check uses — lands on the fake.
/// </summary>
public static class StripeSimulatorHostExtensions
{
    public static IServiceCollection UseStripeSimulator(this IServiceCollection services, StripeSimulator simulator)
    {
        services.RemoveAll<IStripeClient>();
        services.RemoveAll<StripeApiSettings>();
        services.AddSingleton(simulator.Settings);
        services.AddSingleton(simulator.Client);
        return services;
    }

    /// <summary>Call from a factory's <c>ConfigureWebHost</c> (after <c>base.ConfigureWebHost</c>).</summary>
    public static IWebHostBuilder UseStripeSimulator(this IWebHostBuilder builder, StripeSimulator simulator) =>
        builder.ConfigureTestServices(services => services.UseStripeSimulator(simulator));
}
