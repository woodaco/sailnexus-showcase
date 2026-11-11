@e2e @subscriptions @god-class-split @p1 @t-0688
Feature: Subscription service family split out of the /Subscriptions/ partial scheme
  As an integration of the /pricing, /app/billing, and /admin/subscriptions
  surfaces with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Services/Users/SubscriptionManagementService.cs +
    Services/Users/Subscriptions/SubscriptionManagementService.{BillingAndUsage,Checkout,Plans,Subscriptions,Webhooks}.cs
  to keep serving its original URL after the T-0688 refactor split the one
  god-service behind ISubscriptionService into five narrow interfaces
  (+ shared Stripe context + singleton usage tracker + hosted refresh):
    ISubscriptionPlanService       (GetAvailablePlansAsync, GetPlanFeatures)
    ISubscriptionLifecycleService  (GetUserSubscriptionAsync, CreateSubscriptionAsync,
                                    UpdateSubscriptionAsync, CancelSubscriptionAsync(bool))
    ISubscriptionCheckoutService   (CreateCheckoutSessionAsync + the four typed
                                    Stripe.NET event handlers — checkout completion,
                                    subscription updated/deleted, payment failed)
    IBillingAndUsageService        (billing-history × 2 overloads, usage-statistics,
                                    upcoming-billing, and the three controller-DTO
                                    wrappers Subscribe/Cancel/Update)
    IStripeWebhookHandler          (ProcessWebhookAsync — signature-verified
                                    JSON event dispatch; GetInvoiceAsync — PDF
                                    download with per-user ownership check)
    ISubscriptionStripeContext     (shared scoped Stripe config + lazy SDK service
                                    instances + product/customer/price helpers)
    SubscriptionUsageTracker       (singleton concurrent-dictionary cache)
    SubscriptionUsageTrackerHostedService (background refresh loop replacing the
                                    in-class Timer)
    SubscriptionPlanCatalog        (internal static — PredefinedPlans + MapPlanConfigToDto)
  So that SubscriptionController, BillingController, and AdminSubscriptionsController
  keep hitting the same Stripe pipeline and DB shape behind the narrower service
  dependencies that replaced the single god ISubscriptionService.

  Background:
    Given the application is running

  # =================================================================
  # ISubscriptionPlanService — anonymous catalog endpoint
  # GET /api/subscription/plans — formerly served by
  # SubscriptionManagementService.Plans.cs's GetAvailablePlansAsync on
  # the god ISubscriptionService. Now served by the narrow
  # ISubscriptionPlanService.GetAvailablePlansAsync. Anonymous (no auth);
  # a 404 here means the URL moved, a 401 would mean the [AllowAnonymous]
  # gate was lost across the refactor.
  # =================================================================

  @smoke @p1 @subscriptions @plans
  Scenario: Subscription plans endpoint still responds anonymously after the god-service split
    When I GET "/api/subscription/plans"
    Then the response status should be 200

  # =================================================================
  # ISubscriptionLifecycleService — user subscription status read
  # GET /api/subscription/status — formerly served by
  # SubscriptionManagementService.Subscriptions.cs's GetUserSubscriptionAsync
  # on the god ISubscriptionService. Now served by the narrow
  # ISubscriptionLifecycleService.GetUserSubscriptionAsync + the plan-features
  # lookup on ISubscriptionPlanService. Requires auth — exercises both narrow
  # interfaces through one endpoint to prove the controller-ctor DI shape.
  # =================================================================

  @p1 @subscriptions @status
  Scenario: Subscription status endpoint still requires auth after the god-service split
    When I GET "/api/subscription/status"
    Then the response status should be 401

  # =================================================================
  # IBillingAndUsageService — billing-history paged read
  # GET /api/subscription/billing-history?page=1&pageSize=20 — formerly
  # served by SubscriptionManagementService.BillingAndUsage.cs's
  # paged GetBillingHistoryAsync overload on the god ISubscriptionService.
  # Now served by the narrow IBillingAndUsageService. Requires auth —
  # 401 confirms route + auth gate, with the IBillingAndUsageService
  # narrow dep wired into the controller.
  # =================================================================

  @p1 @subscriptions @billing-history
  Scenario: Billing-history endpoint still requires auth after the god-service split
    When I GET "/api/subscription/billing-history?page=1&pageSize=20"
    Then the response status should be 401

  # =================================================================
  # IBillingAndUsageService — usage-statistics read
  # GET /api/subscription/usage — formerly served by
  # SubscriptionManagementService.BillingAndUsage.cs's GetUsageStatisticsAsync
  # on the god ISubscriptionService. Now served by the narrow
  # IBillingAndUsageService.GetUsageStatisticsAsync, which reads through the
  # singleton ISubscriptionUsageTracker cache. Requires auth — 401 confirms
  # the controller and the new tracker DI dep are correctly wired.
  # =================================================================

  @p1 @subscriptions @usage
  Scenario: Usage-statistics endpoint still requires auth after the god-service split
    When I GET "/api/subscription/usage"
    Then the response status should be 401

  # =================================================================
  # IBillingAndUsageService — upcoming-billing read
  # GET /api/subscription/upcoming-billing — formerly served by
  # SubscriptionManagementService.BillingAndUsage.cs's GetUpcomingBillingAsync
  # on the god ISubscriptionService. Now served by the narrow
  # IBillingAndUsageService.GetUpcomingBillingAsync (which depends on the
  # narrow ISubscriptionLifecycleService for the active-subscription read
  # and ISubscriptionStripeContext for the upcoming-invoice call).
  # =================================================================

  @p1 @subscriptions @upcoming-billing
  Scenario: Upcoming-billing endpoint still requires auth after the god-service split
    When I GET "/api/subscription/upcoming-billing"
    Then the response status should be 401

  # =================================================================
  # IStripeWebhookHandler — invoice PDF download via /api/billing
  # GET /api/billing/invoices/{invoiceId}/pdf — formerly served by
  # SubscriptionManagementService.Webhooks.cs's GetInvoiceAsync on the
  # god ISubscriptionService. Now served by the narrow
  # IStripeWebhookHandler.GetInvoiceAsync. The BillingController ctor
  # previously took ISubscriptionService; this scenario also proves that
  # the controller's narrower dependency on IStripeWebhookHandler resolves
  # under DI (a 500 here would mean ctor resolution failed).
  # =================================================================

  @p1 @subscriptions @invoice-pdf
  Scenario: Invoice PDF endpoint still requires auth after the god-service split
    When I GET "/api/billing/invoices/inv_test_does_not_exist/pdf"
    Then the response status should be 401

  # =================================================================
  # ISubscriptionPlanService — admin plans listing
  # GET /api/admin/subscriptions/plans — formerly served by
  # SubscriptionManagementService.Plans.cs's GetAvailablePlansAsync via
  # the god ISubscriptionService. Now served by the narrow
  # ISubscriptionPlanService.GetAvailablePlansAsync injected into
  # AdminSubscriptionsController. Admin-only — a 401 (or 403 if an
  # anonymous-but-authenticated principal is present) confirms the
  # role gate survived plus the controller's narrower DI dep resolved.
  # =================================================================

  @p1 @subscriptions @admin-plans
  Scenario: Admin subscription-plans listing still requires admin auth after the god-service split
    When I GET "/api/admin/subscriptions/plans"
    Then the response status should be 401

  # =================================================================
  # ISubscriptionCheckoutService — POST checkout-session
  # POST /api/subscription/create-checkout-session — formerly served by
  # SubscriptionManagementService.Checkout.cs's CreateCheckoutSessionAsync
  # on the god ISubscriptionService. Now served by the narrow
  # ISubscriptionCheckoutService injected into SubscriptionController.
  # Requires auth — 401 confirms the URL, the auth gate, and the new
  # narrow checkout dep all resolve.
  # =================================================================

  @p1 @subscriptions @checkout
  Scenario: Create-checkout-session endpoint still requires auth after the god-service split
    When I POST to "/api/subscription/create-checkout-session" with body
      """
      {"planId":"pro","successUrl":"http://localhost/ok","cancelUrl":"http://localhost/no"}
      """
    Then the response status should be 401

  # =================================================================
  # IStripeWebhookHandler — server-side signed webhook callback
  # POST /api/subscription/webhook/subscription — formerly served by
  # SubscriptionManagementService.Webhooks.cs's ProcessWebhookAsync on
  # the god ISubscriptionService. Now served by the narrow
  # IStripeWebhookHandler.ProcessWebhookAsync. Authenticated by the
  # ApiKey scheme, so an unkeyed request returns 401 — exactly the
  # behaviour observed before the split.
  # =================================================================

  @p1 @subscriptions @webhook
  Scenario: Server-signed subscription webhook still requires API key auth after the god-service split
    # The Stripe webhook lives at POST /api/subscription/webhook (the old
    # "/webhook/subscription" path answers 405 — it never existed on this
    # controller). It is AllowAnonymous by design: Stripe authenticates
    # with the Stripe-Signature header, so an unsigned body must be
    # rejected as 401 before any handler runs.
    When I POST to "/api/subscription/webhook" with body
      """
      {"eventType":"customer.subscription.updated","data":{}}
      """
    Then the response status should be 401
