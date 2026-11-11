namespace SailNexus.DTOs.Notifications;

/// <summary>
/// DTO representing a user's subscription details.
/// </summary>
public class SubscriptionDto
{
    /// <summary>Unique identifier for the subscription.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>ID of the subscription plan.</summary>
    public string PlanId { get; set; } = string.Empty;

    /// <summary>Current status of the subscription (e.g., "active", "canceled", "past_due").</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Start date of the current billing period.</summary>
    public DateTime CurrentPeriodStart { get; set; }

    /// <summary>End date of the current billing period.</summary>
    public DateTime CurrentPeriodEnd { get; set; }

    /// <summary>Amount charged per billing cycle.</summary>
    public decimal Amount { get; set; }

    /// <summary>S05 (FIND-082): the billing cycle <see cref="Amount"/> is charged on ("month" or "year").</summary>
    public string Interval { get; set; } = "month";

    /// <summary>Currency code for the subscription (default: USD).</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Whether the subscription is currently active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Whether the subscription will be canceled at the end of the current period.</summary>
    public bool CancelAtPeriodEnd { get; set; } = false;

    /// <summary>Start date of the trial period, if applicable.</summary>
    public DateTime? TrialStart { get; set; }

    /// <summary>End date of the trial period, if applicable.</summary>
    public DateTime? TrialEnd { get; set; }

    /// <summary>S10 (FIND-103): the plan a scheduled downgrade moves to at <see cref="PendingChangeAt"/>;
    /// null when no change is pending. <see cref="PlanId"/> is the plan held until then.</summary>
    public string? PendingPlanId { get; set; }

    /// <summary>S10: the interval the pending plan is billed on.</summary>
    public string? PendingInterval { get; set; }

    /// <summary>S10: when the pending change takes effect (UTC; the current period's end).</summary>
    public DateTime? PendingChangeAt { get; set; }

    /// <summary>S12 (FIND-105): the row's provenance — <c>stripe</c> (paid) or
    /// <c>admin_grant</c> (complimentary, no Stripe subscription behind it).</summary>
    public string Source { get; set; } = SailNexus.Models.Subscription.SubscriptionSource.Stripe;

    /// <summary>Additional metadata associated with the subscription.</summary>
    public Dictionary<string, string>? Metadata { get; set; }

    /// <summary>Client secret for payment confirmation (Stripe).</summary>
    public string? ClientSecret { get; set; }
}

/// <summary>
/// DTO representing a subscription plan available for purchase.
/// </summary>
public class SubscriptionPlanDto
{
    /// <summary>Unique identifier for the plan.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Display name of the plan.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Description of the plan benefits.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Price per billing interval.</summary>
    public decimal Price { get; set; }

    /// <summary>Currency code (default: USD).</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Billing interval of <see cref="Price"/> (always "month").</summary>
    public string Interval { get; set; } = "month";

    /// <summary>S05 (FIND-082): price per year, or null when the plan is not sold annually.</summary>
    public decimal? AnnualPrice { get; set; }

    /// <summary>S05 (FIND-082): the intervals checkout accepts for this plan ("month", "year").</summary>
    public List<string> Intervals { get; set; } = new() { "month" };

    /// <summary>S06 (FIND-104): true when checkout sells this plan (public paid plans; Free is false).</summary>
    public bool Purchasable { get; set; }

    /// <summary>List of features included in the plan.</summary>
    public List<string> Features { get; set; } = new();

    /// <summary>Maximum number of favorites allowed (-1 for unlimited).</summary>
    public int MaxFavorites { get; set; }

    /// <summary>Maximum number of alerts allowed (-1 for unlimited).</summary>
    public int MaxAlerts { get; set; }

    /// <summary>Maximum number of saved searches allowed (-1 for unlimited, 0 for none).</summary>
    public int MaxSavedSearches { get; set; }

    /// <summary>Whether this plan is marked as popular/recommended.</summary>
    public bool IsPopular { get; set; }

    /// <summary>Stripe product ID for this plan.</summary>
    public string StripeProductId { get; set; } = string.Empty;

    /// <summary>Stripe price ID for this plan.</summary>
    public string StripePriceId { get; set; } = string.Empty;

    /// <summary>Number of trial days (0 for no trial).</summary>
    public int TrialPeriodDays { get; set; } = 0;

    /// <summary>One-time setup fee.</summary>
    public decimal SetupFee { get; set; } = 0;

    // Feature flags
    /// <summary>Whether AI features are available (recommendations, market intelligence, etc.).</summary>
    public bool CanUseAI { get; set; }

    /// <summary>Whether SMS notifications are available.</summary>
    public bool CanUseSMS { get; set; }

    /// <summary>Whether CSV export is available.</summary>
    public bool CanExportCSV { get; set; }

    /// <summary>Whether Excel/PDF export is available.</summary>
    public bool CanExportExcelPdf { get; set; }

    /// <summary>Whether custom scrapers can be created (Enterprise only).</summary>
    public bool CanCreateScrapers { get; set; }

    /// <summary>Whether API access is available (Enterprise only).</summary>
    public bool CanAccessAPI { get; set; }
}

/// <summary>
/// Request DTO for creating a new subscription.
/// </summary>
public class CreateSubscriptionRequest
{
    /// <summary>ID of the plan to subscribe to.</summary>
    public string PlanId { get; set; } = string.Empty;

    /// <summary>ID of the payment method to use.</summary>
    public string PaymentMethodId { get; set; } = string.Empty;

    /// <summary>S05 (FIND-082): billing interval ("month" or "year"); null means monthly.</summary>
    public string? Interval { get; set; }

    /// <summary>Additional metadata for the subscription.</summary>
    public Dictionary<string, string> Metadata { get; set; } = new();
}

/// <summary>
/// Request DTO for updating an existing subscription.
/// </summary>
public class UpdateSubscriptionRequest
{
    /// <summary>New plan ID to switch to, if changing plans.</summary>
    public string? PlanId { get; set; }

    /// <summary>
    /// S05 (FIND-082): billing interval to move to ("month" or "year"); null keeps the
    /// subscription's current interval.
    /// </summary>
    public string? Interval { get; set; }

    /// <summary>Whether to cancel at the end of the current period.</summary>
    public bool? CancelAtPeriodEnd { get; set; }

    /// <summary>Updated metadata for the subscription.</summary>
    public Dictionary<string, string>? Metadata { get; set; }
}

/// <summary>
/// DTO representing a billing history entry/invoice.
/// </summary>
public class BillingHistoryDto
{
    /// <summary>Unique identifier for the invoice.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Date of the invoice.</summary>
    public DateTime Date { get; set; }

    /// <summary>Total amount charged.</summary>
    public decimal Amount { get; set; }

    /// <summary>Currency code.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Payment status (e.g., "paid", "pending", "failed").</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Description of the charge.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>URL to view the invoice online.</summary>
    public string InvoiceUrl { get; set; } = string.Empty;

    /// <summary>URL to download the invoice PDF.</summary>
    public string DownloadUrl { get; set; } = string.Empty;

    /// <summary>Invoice number for reference.</summary>
    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>Start of the billing period.</summary>
    public DateTime PeriodStart { get; set; }

    /// <summary>End of the billing period.</summary>
    public DateTime PeriodEnd { get; set; }

    /// <summary>Subtotal before tax.</summary>
    public decimal Subtotal { get; set; }

    /// <summary>Tax amount.</summary>
    public decimal Tax { get; set; }

    /// <summary>Total amount including tax.</summary>
    public decimal Total { get; set; }
}

/// <summary>
/// DTO representing a saved payment method.
/// </summary>
public class PaymentMethodDto
{
    /// <summary>Unique identifier for the payment method.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Type of payment method (e.g., "card").</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Last 4 digits of the card number.</summary>
    public string? Last4 { get; set; }

    /// <summary>Card brand (e.g., "visa", "mastercard").</summary>
    public string? Brand { get; set; }

    /// <summary>Card expiration month (1-12).</summary>
    public int ExpiryMonth { get; set; }

    /// <summary>Card expiration year (4 digits).</summary>
    public int ExpiryYear { get; set; }

    /// <summary>Whether this is the default payment method.</summary>
    public bool IsDefault { get; set; }
}

/// <summary>
/// DTO for handling payment webhook events from the payment provider.
/// </summary>
public class PaymentWebhookDto
{
    /// <summary>Type of webhook event.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Webhook signature for verification.</summary>
    public string Signature { get; set; } = string.Empty;

    /// <summary>Raw webhook body for verification.</summary>
    public string RawBody { get; set; } = string.Empty;

    /// <summary>Specific event type (e.g., "payment_intent.succeeded").</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>ID of the payment associated with this event.</summary>
    public string PaymentId { get; set; } = string.Empty;

    /// <summary>Status of the payment.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Payment amount.</summary>
    public decimal Amount { get; set; }

    /// <summary>Currency code.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Additional event data.</summary>
    public Dictionary<string, object> Data { get; set; } = new();
}

/// <summary>
/// DTO for handling subscription webhook events from the payment provider.
/// </summary>
public class SubscriptionWebhookDto
{
    /// <summary>Type of subscription event.</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>ID of the affected subscription.</summary>
    public string SubscriptionId { get; set; } = string.Empty;

    /// <summary>New status of the subscription.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>End date of the current period, if applicable.</summary>
    public DateTime? CurrentPeriodEnd { get; set; }

    /// <summary>Additional event data.</summary>
    public Dictionary<string, object> Data { get; set; } = new();

    /// <summary>Webhook signature for verification (Stripe-Signature header).</summary>
    public string Signature { get; set; } = string.Empty;

    /// <summary>Raw webhook body for Stripe signature verification.</summary>
    public string RawBody { get; set; } = string.Empty;
}

/// <summary>
/// DTO representing current usage statistics for a subscription.
/// </summary>
public class UsageStatisticsDto
{
    /// <summary>Name of the current subscription plan.</summary>
    public string PlanName { get; set; } = string.Empty;

    // Numeric usage
    /// <summary>Number of favorites currently in use.</summary>
    public int FavoritesUsed { get; set; }

    /// <summary>Maximum favorites allowed by the plan (-1 for unlimited).</summary>
    public int MaxFavorites { get; set; }

    /// <summary>Number of alerts currently in use.</summary>
    public int AlertsUsed { get; set; }

    /// <summary>Maximum alerts allowed by the plan (-1 for unlimited).</summary>
    public int MaxAlerts { get; set; }

    /// <summary>Number of saved searches currently in use.</summary>
    public int SavedSearchesUsed { get; set; }

    /// <summary>Maximum saved searches allowed by the plan (-1 for unlimited, 0 for none).</summary>
    public int MaxSavedSearches { get; set; }

    // Feature flags
    /// <summary>Whether AI features are available.</summary>
    public bool CanUseAI { get; set; }

    /// <summary>Whether SMS notifications are available.</summary>
    public bool CanUseSMS { get; set; }

    /// <summary>Whether CSV export is available.</summary>
    public bool CanExportCSV { get; set; }

    /// <summary>Whether Excel/PDF export is available.</summary>
    public bool CanExportExcelPdf { get; set; }

    /// <summary>Whether custom scrapers can be created.</summary>
    public bool CanCreateScrapers { get; set; }

    /// <summary>Whether API access is available.</summary>
    public bool CanAccessAPI { get; set; }

    /// <summary>Start of the current usage period.</summary>
    public DateTime PeriodStart { get; set; }

    /// <summary>End of the current usage period.</summary>
    public DateTime PeriodEnd { get; set; }

    /// <summary>Overall usage percentage (0-100).</summary>
    public decimal UsagePercentage { get; set; }
}

/// <summary>
/// Request DTO for subscribing to a plan with full options.
/// </summary>
public class SubscribeRequestDto
{
    /// <summary>ID of the plan to subscribe to.</summary>
    public string PlanId { get; set; } = string.Empty;

    /// <summary>ID of the payment method to use.</summary>
    public string PaymentMethodId { get; set; } = string.Empty;

    /// <summary>Additional metadata for the subscription.</summary>
    public Dictionary<string, string> Metadata { get; set; } = new();

    /// <summary>Whether to use annual billing (vs monthly).</summary>
    public bool AnnualBilling { get; set; } = false;

    /// <summary>Coupon code to apply, if any.</summary>
    public string? CouponCode { get; set; }

    /// <summary>Tax ID for business accounts.</summary>
    public string? TaxId { get; set; }

    /// <summary>Billing address for the subscription.</summary>
    public AddressDto? BillingAddress { get; set; }
}

/// <summary>
/// DTO representing the result of a subscription operation.
/// </summary>
public class SubscriptionResultDto
{
    /// <summary>Whether the operation was successful.</summary>
    public bool Success { get; set; }

    /// <summary>ID of the created/updated subscription.</summary>
    public string? SubscriptionId { get; set; }

    /// <summary>Error message if the operation failed.</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>Error code for programmatic handling.</summary>
    public string? ErrorCode { get; set; }

    /// <summary>The subscription details.</summary>
    public SubscriptionDto? Subscription { get; set; }

    /// <summary>The payment method used.</summary>
    public PaymentMethodDto? PaymentMethod { get; set; }

    /// <summary>Proration amount for plan changes.</summary>
    public decimal? ProrationAmount { get; set; }

    /// <summary>Date of the next billing cycle.</summary>
    public DateTime? NextBillingDate { get; set; }

    /// <summary>Client secret for payment confirmation (Stripe).</summary>
    public string? ClientSecret { get; set; }

    /// <summary>Additional data related to the operation.</summary>
    public Dictionary<string, object> AdditionalData { get; set; } = new();
}

/// <summary>
/// Request DTO for canceling a subscription.
/// </summary>
public class CancelSubscriptionRequestDto
{
    /// <summary>Reason for cancellation.</summary>
    public string? Reason { get; set; }

    /// <summary>Whether to cancel immediately (vs end of period).</summary>
    public bool CancelImmediately { get; set; } = false;

    /// <summary>Whether to cancel at the end of the billing period.</summary>
    public bool CancelAtPeriodEnd { get; set; } = true;

    /// <summary>Additional feedback about the cancellation.</summary>
    public string? Feedback { get; set; }

    /// <summary>Metadata for the cancellation.</summary>
    public Dictionary<string, string> Metadata { get; set; } = new();
}

/// <summary>
/// DTO representing the result of a cancellation request.
/// </summary>
public class CancellationResultDto
{
    /// <summary>Whether the cancellation was successful.</summary>
    public bool Success { get; set; }

    /// <summary>Error message if the cancellation failed.</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>Error code for programmatic handling.</summary>
    public string? ErrorCode { get; set; }

    /// <summary>Date when the cancellation was processed.</summary>
    public DateTime? CancellationDate { get; set; }

    /// <summary>Date when service will end.</summary>
    public DateTime? ServiceEndDate { get; set; }

    /// <summary>Refund amount, if applicable.</summary>
    public decimal? RefundAmount { get; set; }

    /// <summary>Whether a refund was issued.</summary>
    public bool HasRefund { get; set; }

    /// <summary>Status of the refund, if applicable.</summary>
    public string? RefundStatus { get; set; }

    /// <summary>The recorded cancellation reason.</summary>
    public string CancellationReason { get; set; } = string.Empty;

    /// <summary>Whether access continues until the end of the period.</summary>
    public bool AccessUntilPeriodEnd { get; set; }

    /// <summary>Additional data related to the cancellation.</summary>
    public Dictionary<string, object> AdditionalData { get; set; } = new();
}

/// <summary>
/// Request DTO for updating subscription settings.
/// </summary>
public class UpdateSubscriptionRequestDto
{
    /// <summary>New plan ID to switch to.</summary>
    public string? NewPlanId { get; set; }

    /// <summary>Whether to cancel at period end.</summary>
    public bool? CancelAtPeriodEnd { get; set; }

    /// <summary>New payment method ID.</summary>
    public string? PaymentMethodId { get; set; }

    /// <summary>Whether to switch to annual billing.</summary>
    public bool? AnnualBilling { get; set; }

    /// <summary>Coupon code to apply.</summary>
    public string? CouponCode { get; set; }

    /// <summary>Updated metadata.</summary>
    public Dictionary<string, string>? Metadata { get; set; }

    /// <summary>Updated billing address.</summary>
    public AddressDto? BillingAddress { get; set; }

    /// <summary>Whether to apply changes immediately.</summary>
    public bool ApplyImmediately { get; set; } = true;
}

/// <summary>
/// DTO representing upcoming billing information.
/// </summary>
public class UpcomingBillingDto
{
    /// <summary>Date of the next billing cycle.</summary>
    public DateTime NextBillingDate { get; set; }

    /// <summary>Amount to be charged.</summary>
    public decimal Amount { get; set; }

    /// <summary>Currency code.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Description of the charge.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Name of the subscription plan.</summary>
    public string PlanName { get; set; } = string.Empty;

    /// <summary>Billing interval description.</summary>
    public string BillingInterval { get; set; } = string.Empty;

    /// <summary>Payment method that will be charged.</summary>
    public PaymentMethodDto? PaymentMethod { get; set; }

    /// <summary>Breakdown of charges.</summary>
    public List<BillingLineItemDto> LineItems { get; set; } = new();

    /// <summary>Discount amount, if applicable.</summary>
    public decimal? DiscountAmount { get; set; }

    /// <summary>Subtotal before tax and discounts.</summary>
    public decimal SubtotalAmount { get; set; }

    /// <summary>Tax amount.</summary>
    public decimal TaxAmount { get; set; }

    /// <summary>Whether auto-renewal is enabled.</summary>
    public bool AutoRenewal { get; set; } = true;

    /// <summary>Number of days until the next billing.</summary>
    public int DaysUntilDue { get; set; }

    /// <summary>ID of the upcoming invoice, if available.</summary>
    public string? InvoiceId { get; set; }

    /// <summary>Proration amount for plan changes.</summary>
    public decimal? ProrationAmount { get; set; }
}

/// <summary>
/// DTO representing a line item on a billing statement.
/// </summary>
public class BillingLineItemDto
{
    /// <summary>Description of the line item.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Amount for this line item.</summary>
    public decimal Amount { get; set; }

    /// <summary>Quantity (default: 1).</summary>
    public int Quantity { get; set; } = 1;

    /// <summary>Start of the period this item covers.</summary>
    public DateTime? PeriodStart { get; set; }

    /// <summary>End of the period this item covers.</summary>
    public DateTime? PeriodEnd { get; set; }

    /// <summary>Type of line item (e.g., "subscription", "usage", "discount", "tax").</summary>
    public string Type { get; set; } = string.Empty;
}

/// <summary>
/// DTO representing a billing/shipping address.
/// </summary>
public class AddressDto
{
    /// <summary>Street address line 1.</summary>
    public string Line1 { get; set; } = string.Empty;

    /// <summary>Street address line 2 (optional).</summary>
    public string? Line2 { get; set; }

    /// <summary>City name.</summary>
    public string City { get; set; } = string.Empty;

    /// <summary>State/province/region.</summary>
    public string State { get; set; } = string.Empty;

    /// <summary>Postal/ZIP code.</summary>
    public string PostalCode { get; set; } = string.Empty;

    /// <summary>Country code (e.g., "US", "CA").</summary>
    public string Country { get; set; } = string.Empty;
}

/// <summary>
/// DTO representing the result of a payment operation.
/// </summary>
public class PaymentResultDto
{
    /// <summary>Whether the payment was successful.</summary>
    public bool Success { get; set; }

    /// <summary>Payment intent ID from the payment provider.</summary>
    public string? PaymentIntentId { get; set; }

    /// <summary>Client secret for payment confirmation.</summary>
    public string? ClientSecret { get; set; }

    /// <summary>Error message if the payment failed.</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>Error code for programmatic handling.</summary>
    public string? ErrorCode { get; set; }

    /// <summary>Status of the payment.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Amount charged.</summary>
    public decimal Amount { get; set; }

    /// <summary>Currency code.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>URL for the payment receipt.</summary>
    public string? ReceiptUrl { get; set; }

    /// <summary>Date when the payment was processed.</summary>
    public DateTime ProcessedDate { get; set; }

    /// <summary>Additional payment data.</summary>
    public Dictionary<string, object> AdditionalData { get; set; } = new();
}

/// <summary>
/// DTO representing the result of a refund operation.
/// </summary>
public class RefundResultDto
{
    /// <summary>Whether the refund was successful.</summary>
    public bool Success { get; set; }

    /// <summary>Refund ID from the payment provider.</summary>
    public string? RefundId { get; set; }

    /// <summary>Error message if the refund failed.</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>Error code for programmatic handling.</summary>
    public string? ErrorCode { get; set; }

    /// <summary>Status of the refund.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Amount refunded.</summary>
    public decimal Amount { get; set; }

    /// <summary>Currency code.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Reason for the refund.</summary>
    public string? Reason { get; set; }

    /// <summary>Date when the refund was processed.</summary>
    public DateTime ProcessedDate { get; set; }

    /// <summary>Additional refund data.</summary>
    public Dictionary<string, object> AdditionalData { get; set; } = new();
}

/// <summary>
/// Request DTO for creating a Stripe Checkout Session.
/// </summary>
public class CreateCheckoutSessionRequest
{
    /// <summary>ID of the plan to subscribe to.</summary>
    [System.ComponentModel.DataAnnotations.Required]
    public string PlanId { get; set; } = string.Empty;

    /// <summary>
    /// S05 (FIND-082): billing interval — "month" (default when omitted) or "year".
    /// The session is created on the plan's Stripe price for exactly this interval.
    /// </summary>
    public string? Interval { get; set; }

    /// <summary>URL to redirect to after successful checkout.</summary>
    [System.ComponentModel.DataAnnotations.Required]
    public string SuccessUrl { get; set; } = string.Empty;

    /// <summary>URL to redirect to if the user cancels checkout.</summary>
    [System.ComponentModel.DataAnnotations.Required]
    public string CancelUrl { get; set; } = string.Empty;
}

/// <summary>
/// Response DTO for Stripe Checkout Session creation.
/// </summary>
public class CheckoutSessionResult
{
    /// <summary>The Stripe Checkout Session ID.</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>The URL to redirect the user to for checkout.</summary>
    public string Url { get; set; } = string.Empty;
}
/// <summary>
/// S03 (FIND-083): <c>error.details</c> of a <c>409 SUBSCRIPTION_EXISTS</c> answer from
/// create-checkout-session — the live plan the user already pays for, its Stripe status,
/// and the plan they asked for (the SPA opens plan change on it).
/// </summary>
public sealed record CheckoutSubscriptionExistsDetails(
    string CurrentPlanId,
    string CurrentStatus,
    string RequestedPlanId);
