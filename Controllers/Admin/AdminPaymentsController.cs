using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Services.Users;
using Stripe;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Admin lens over Stripe invoices &amp; failed payments for
/// /admin/billing/payments.
///
/// Reads directly from the Stripe API — no local DB cache, so the view
/// is always live. The Stripe services are built over the injected
/// singleton <see cref="IStripeClient"/> (S01); whether Stripe is
/// configured comes from <see cref="StripeApiSettings"/>, never from the
/// process-global <c>StripeConfiguration</c>.
///
/// Stripe-not-configured (any test environment, dev without secrets)
/// returns empty + a <c>configured: false</c> hint so the UI can render
/// a clear "Stripe disabled" state instead of a 500.
/// </summary>
[Authorize(Roles = RoleNames.AdminSuperAdminOrSupport)]
[ApiController]
[Route("api/admin/payments")]
[Produces("application/json")]
public sealed class AdminPaymentsController : ControllerBase
{
    private readonly StripeApiSettings _stripeSettings;
    private readonly IStripeClient _stripeClient;
    private readonly ILogger<AdminPaymentsController> _logger;

    public AdminPaymentsController(
        StripeApiSettings stripeSettings,
        IStripeClient stripeClient,
        ILogger<AdminPaymentsController> logger)
    {
        _stripeSettings = stripeSettings;
        _stripeClient = stripeClient;
        _logger = logger;
    }

    [HttpGet("status")]
    [ProducesResponseType(typeof(ApiResponse<PaymentsStatusDto>), StatusCodes.Status200OK)]
    public ActionResult<ApiResponse<PaymentsStatusDto>> Status()
    {
        return Ok(ApiResponse<PaymentsStatusDto>.Ok(new PaymentsStatusDto
        {
            Configured = _stripeSettings.HasSecretKey,
            Mode = _stripeSettings.Mode
        }));
    }

    [HttpGet("invoices")]
    [ProducesResponseType(typeof(ApiResponse<List<AdminInvoiceDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<List<AdminInvoiceDto>>>> ListInvoices(
        [FromQuery] string? status,
        [FromQuery] int limit = 50,
        CancellationToken ct = default)
    {
        if (limit < 1) limit = 1;
        if (limit > 100) limit = 100;

        if (!_stripeSettings.HasSecretKey)
        {
            return Ok(ApiResponse<List<AdminInvoiceDto>>.Ok(new List<AdminInvoiceDto>()));
        }

        try
        {
            var invoiceService = new InvoiceService(_stripeClient);
            var options = new InvoiceListOptions { Limit = limit };
            if (!string.IsNullOrWhiteSpace(status))
            {
                options.Status = status;
            }
            var invoices = await invoiceService.ListAsync(options, cancellationToken: ct);
            var dtos = invoices.Data.Select(MapInvoice).ToList();
            return Ok(ApiResponse<List<AdminInvoiceDto>>.Ok(dtos));
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Stripe invoice list failed: {Code} {Message}", ex.StripeError?.Code, ex.Message);
            return StatusCode(StatusCodes.Status502BadGateway,
                ApiResponse<object>.Fail($"Stripe API error: {ex.Message}", "BAD_GATEWAY"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Listing invoices failed");
            return StatusCode(StatusCodes.Status500InternalServerError,
                ApiResponse<object>.InternalError("Failed to list invoices"));
        }
    }

    [HttpGet("failed")]
    [ProducesResponseType(typeof(ApiResponse<List<AdminFailedChargeDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<List<AdminFailedChargeDto>>>> ListFailedCharges(
        [FromQuery] int limit = 50,
        CancellationToken ct = default)
    {
        if (limit < 1) limit = 1;
        if (limit > 100) limit = 100;

        if (!_stripeSettings.HasSecretKey)
        {
            return Ok(ApiResponse<List<AdminFailedChargeDto>>.Ok(new List<AdminFailedChargeDto>()));
        }

        try
        {
            var chargeService = new ChargeService(_stripeClient);
            // Stripe's ListOptions doesn't accept a `status=failed` filter
            // server-side — pull a broader page and filter locally. Limit
            // bumped so we still get a usable failed page after filtering.
            var options = new ChargeListOptions { Limit = Math.Min(limit * 4, 100) };
            var charges = await chargeService.ListAsync(options, cancellationToken: ct);
            var dtos = charges.Data
                .Where(c => string.Equals(c.Status, "failed", StringComparison.OrdinalIgnoreCase))
                .Take(limit)
                .Select(MapFailedCharge)
                .ToList();
            return Ok(ApiResponse<List<AdminFailedChargeDto>>.Ok(dtos));
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Stripe failed-charge list failed: {Code} {Message}", ex.StripeError?.Code, ex.Message);
            return StatusCode(StatusCodes.Status502BadGateway,
                ApiResponse<object>.Fail($"Stripe API error: {ex.Message}", "BAD_GATEWAY"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Listing failed charges failed");
            return StatusCode(StatusCodes.Status500InternalServerError,
                ApiResponse<object>.InternalError("Failed to list failed charges"));
        }
    }

    private static AdminInvoiceDto MapInvoice(Invoice inv) => new()
    {
        Id = inv.Id,
        Number = inv.Number,
        CustomerEmail = inv.CustomerEmail,
        Status = inv.Status ?? "unknown",
        AmountDueCents = inv.AmountDue,
        AmountPaidCents = inv.AmountPaid,
        Currency = inv.Currency,
        Created = inv.Created,
        PaidAt = inv.StatusTransitions?.PaidAt,
        HostedInvoiceUrl = inv.HostedInvoiceUrl,
        InvoicePdf = inv.InvoicePdf,
        AttemptCount = (int)inv.AttemptCount
    };

    private static AdminFailedChargeDto MapFailedCharge(Charge c) => new()
    {
        Id = c.Id,
        CustomerEmail = c.BillingDetails?.Email,
        AmountCents = c.Amount,
        Currency = c.Currency,
        Created = c.Created,
        FailureCode = c.FailureCode,
        FailureMessage = c.FailureMessage,
        PaymentIntentId = c.PaymentIntentId,
        ReceiptUrl = c.ReceiptUrl
    };
}

public sealed class PaymentsStatusDto
{
    public required bool Configured { get; init; }
    public required string Mode { get; init; }
}

public sealed class AdminInvoiceDto
{
    public required string Id { get; init; }
    public string? Number { get; init; }
    public string? CustomerEmail { get; init; }
    public required string Status { get; init; }
    public long AmountDueCents { get; init; }
    public long AmountPaidCents { get; init; }
    public string? Currency { get; init; }
    public DateTime Created { get; init; }
    public DateTime? PaidAt { get; init; }
    public string? HostedInvoiceUrl { get; init; }
    public string? InvoicePdf { get; init; }
    public int AttemptCount { get; init; }
}

public sealed class AdminFailedChargeDto
{
    public required string Id { get; init; }
    public string? CustomerEmail { get; init; }
    public long AmountCents { get; init; }
    public string? Currency { get; init; }
    public DateTime Created { get; init; }
    public string? FailureCode { get; init; }
    public string? FailureMessage { get; init; }
    public string? PaymentIntentId { get; init; }
    public string? ReceiptUrl { get; init; }
}
