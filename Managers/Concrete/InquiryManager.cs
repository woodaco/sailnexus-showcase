using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Journey;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Listings;
using SailNexus.Services;
using SailNexus.Services.Journey;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Manager for handling boat listing inquiries.
/// Coordinates between controllers, database context, and the financing engine.
/// </summary>
public class InquiryManager : IInquiryManager
{
    private const string StatusPending = "Pending";
    private const string BoatNotFoundFormat = "Boat listing {0} not found";
    private const string BrokerInquirySuccessMessage = "Your inquiry has been submitted. The broker will be notified.";
    private const string BrokerInquiryFailureMessage = "Unable to submit inquiry. Please try again later.";
    private const string ShowingSuccessMessage = "Your showing request has been submitted. You will be contacted to confirm the date.";
    private const string ShowingFailureMessage = "Unable to submit showing request. Please try again later.";
    private const string SurveySuccessMessage = "Your survey request has been submitted. A surveyor will contact you to schedule.";
    private const string SurveyFailureMessage = "Unable to submit survey request. Please try again later.";
    private const string FinancingPartnerContactMessage = "Your financing inquiry has been submitted. A partner will contact you soon.";
    private const string FinancingCalculationOnlyMessage = "Financing calculation complete. Submit an inquiry for personalized rates.";
    private const string FinancingFailureMessage = "Unable to process financing inquiry. Please try again later.";
    private const string FinancingPartnerNotesPrefix = "A financing partner will contact you within 1-2 business days. ";
    private const string BrokerInquiryTitle = "Hailed the broker";
    private const string ShowingTitle = "Showing requested";
    private const string SurveyTitle = "Sea trial requested";
    private const string FinancingTitle = "Financing explored";
    private const string ThreadKeyBoatPrefix = "boat:";
    private const string ActionUrlBoatPrefix = "/app/boat-listings/";
    private const string EventIdInquiryPrefix = "inquiry:";
    private const string EventIdShowingPrefix = "showing:";
    private const string EventIdSurveyPrefix = "survey:";
    private const string EventIdFinancingPrefix = "financing:";
    private const string MetadataKeySurveyType = "surveyType";
    private const string MetadataKeyMonthlyPayment = "monthlyPayment";
    private const string MetadataKeyApr = "apr";
    private const string MetadataKeyTermMonths = "termMonths";

    private readonly SailboatNexusContext _context;
    private readonly IFinancingEngine _financingEngine;
    private readonly IJourneyLiveBroadcaster _journeyBroadcaster;
    private readonly IUserService _userService;
    private readonly ILogger<InquiryManager> _logger;

    public InquiryManager(
        SailboatNexusContext context,
        IFinancingEngine financingEngine,
        IJourneyLiveBroadcaster journeyBroadcaster,
        IUserService userService,
        ILogger<InquiryManager> logger)
    {
        _context = context;
        _financingEngine = financingEngine;
        _journeyBroadcaster = journeyBroadcaster;
        _userService = userService;
        _logger = logger;
    }

    private async Task BroadcastInquiryEventAsync(
        int? userId,
        int boatListingId,
        string id,
        JourneyEventType type,
        DateTime timestampUtc,
        string title,
        string? subtitle,
        Dictionary<string, object?>? metadata = null,
        CancellationToken ct = default)
    {
        if (userId is null) return;
        try
        {
            var aspNetUserId = await _userService.GetAspNetUserIdAsync(userId.Value);
            if (string.IsNullOrEmpty(aspNetUserId)) return;

            var boat = await _context.BoatListings
                .AsNoTracking()
                .Where(b => b.Id == boatListingId)
                .Select(b => new
                {
                    b.Id,
                    b.Title,
                    b.Make,
                    b.Model,
                    b.Year,
                    b.LengthOverall,
                    b.Price,
                    b.Currency,
                    b.City,
                    b.State,
                    b.Country,
                    b.Latitude,
                    b.Longitude,
                    MarinaName = b.Marina != null ? b.Marina.Name : null
                })
                .FirstOrDefaultAsync(ct);

            var evt = new JourneyEvent
            {
                Id = id,
                Type = type,
                Timestamp = DateTime.SpecifyKind(timestampUtc, DateTimeKind.Utc),
                Title = title,
                Subtitle = subtitle,
                Boat = boat is null ? null : new JourneyBoatContext
                {
                    BoatListingId = boat.Id,
                    Title = boat.Title,
                    Make = boat.Make,
                    Model = boat.Model,
                    Year = boat.Year,
                    LengthFeet = boat.LengthOverall,
                    Price = boat.Price,
                    Currency = boat.Currency
                },
                Location = boat is null ? null : new JourneyEventLocation
                {
                    Latitude = boat.Latitude.HasValue ? (double?)(double)boat.Latitude.Value : null,
                    Longitude = boat.Longitude.HasValue ? (double?)(double)boat.Longitude.Value : null,
                    MarinaName = boat.MarinaName,
                    City = boat.City,
                    State = boat.State,
                    Country = boat.Country,
                    DisplayName = boat.MarinaName ?? boat.City
                },
                ThreadKey = $"{ThreadKeyBoatPrefix}{boatListingId}",
                ActionUrl = $"{ActionUrlBoatPrefix}{boatListingId}",
                Metadata = metadata ?? new Dictionary<string, object?>()
            };
            JourneyEventMetadata.Apply(evt);
            await _journeyBroadcaster.BroadcastEventAsync(aspNetUserId, evt, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to broadcast journey event {EventId} for boat {BoatId}",
                id, boatListingId);
        }
    }

    /// <inheritdoc />
    public async Task<BrokerInquiryResult> SubmitBrokerInquiryAsync(int boatId, ContactBrokerRequest request, int? userId, CancellationToken cancellationToken = default)
    {
        try
        {
            // Verify boat exists
            var boatExists = await VerifyBoatExistsAsync(boatId);
            if (!boatExists)
            {
                _logger.LogWarning("Broker inquiry attempted for non-existent boat {BoatId}", boatId);
                return new BrokerInquiryResult(false, string.Format(BoatNotFoundFormat, boatId), null);
            }

            var inquiry = new BrokerInquiry
            {
                UserId = userId,
                BoatListingId = boatId,
                UserName = request.UserName,
                UserEmail = request.UserEmail,
                UserPhone = request.UserPhone,
                PreferredContactMethod = request.PreferredContactMethod,
                Message = request.Message,
                SentDate = DateTime.UtcNow,
                IsForwarded = false
            };

            // Use execution strategy to wrap transaction for SQL Server retry support
            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    _context.BrokerInquiries.Add(inquiry);
                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });

            _logger.LogInformation(
                "Broker inquiry {InquiryId} created for boat {BoatId} by {UserEmail}",
                inquiry.Id, boatId, request.UserEmail);

            await BroadcastInquiryEventAsync(
                userId,
                boatId,
                $"{EventIdInquiryPrefix}{inquiry.Id}",
                JourneyEventType.BrokerInquirySent,
                inquiry.SentDate,
                BrokerInquiryTitle,
                request.PreferredContactMethod);

            return new BrokerInquiryResult(
                true,
                BrokerInquirySuccessMessage,
                inquiry.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating broker inquiry for boat {BoatId}", boatId);
            return new BrokerInquiryResult(false, BrokerInquiryFailureMessage, null);
        }
    }

    /// <inheritdoc />
    public async Task<ShowingRequestResult> ScheduleShowingAsync(int boatId, ScheduleShowingRequest request, int? userId, CancellationToken cancellationToken = default)
    {
        try
        {
            // Verify boat exists
            var boatExists = await VerifyBoatExistsAsync(boatId);
            if (!boatExists)
            {
                _logger.LogWarning("Showing request attempted for non-existent boat {BoatId}", boatId);
                return new ShowingRequestResult(false, string.Format(BoatNotFoundFormat, boatId), null);
            }

            var showingRequest = new ShowingRequest
            {
                UserId = userId,
                BoatListingId = boatId,
                ContactName = request.ContactName,
                ContactEmail = request.ContactEmail,
                ContactPhone = request.ContactPhone,
                PreferredDate1 = request.PreferredDate1,
                PreferredDate2 = request.PreferredDate2,
                PreferredDate3 = request.PreferredDate3,
                PreferredTimeSlot = request.PreferredTimeSlot,
                Notes = request.Notes,
                Status = StatusPending,
                RequestDate = DateTime.UtcNow
            };

            // Use execution strategy to wrap transaction for SQL Server retry support
            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    _context.ShowingRequests.Add(showingRequest);
                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });

            _logger.LogInformation(
                "Showing request {RequestId} created for boat {BoatId} by {ContactEmail}",
                showingRequest.Id, boatId, request.ContactEmail);

            await BroadcastInquiryEventAsync(
                userId,
                boatId,
                $"{EventIdShowingPrefix}{showingRequest.Id}",
                JourneyEventType.ShowingRequested,
                showingRequest.RequestDate,
                ShowingTitle,
                showingRequest.PreferredTimeSlot,
                new Dictionary<string, object?>
                {
                    [JourneyEventMetadataKeys.Status] = showingRequest.Status
                });

            return new ShowingRequestResult(
                true,
                ShowingSuccessMessage,
                showingRequest.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating showing request for boat {BoatId}", boatId);
            return new ShowingRequestResult(false, ShowingFailureMessage, null);
        }
    }

    /// <inheritdoc />
    public async Task<SurveyRequestResult> RequestSurveyAsync(int boatId, SurveyRequestDto request, int? userId, CancellationToken cancellationToken = default)
    {
        try
        {
            // Verify boat exists
            var boatExists = await VerifyBoatExistsAsync(boatId);
            if (!boatExists)
            {
                _logger.LogWarning("Survey request attempted for non-existent boat {BoatId}", boatId);
                return new SurveyRequestResult(false, string.Format(BoatNotFoundFormat, boatId), null);
            }

            var surveyRequest = new SurveyRequest
            {
                UserId = userId,
                BoatListingId = boatId,
                ContactName = request.ContactName,
                ContactEmail = request.ContactEmail,
                ContactPhone = request.ContactPhone,
                SurveyType = request.SurveyType,
                PreferredSurveyor = request.PreferredSurveyor,
                PreferredStartDate = request.PreferredStartDate,
                PreferredEndDate = request.PreferredEndDate,
                SpecialRequirements = request.SpecialRequirements,
                Status = StatusPending,
                RequestDate = DateTime.UtcNow
            };

            // Use execution strategy to wrap transaction for SQL Server retry support
            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    _context.SurveyRequests.Add(surveyRequest);
                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });

            _logger.LogInformation(
                "Survey request {RequestId} created for boat {BoatId} by {ContactEmail}",
                surveyRequest.Id, boatId, request.ContactEmail);

            await BroadcastInquiryEventAsync(
                userId,
                boatId,
                $"{EventIdSurveyPrefix}{surveyRequest.Id}",
                JourneyEventType.SurveyRequested,
                surveyRequest.RequestDate,
                SurveyTitle,
                $"{surveyRequest.SurveyType} survey",
                new Dictionary<string, object?>
                {
                    [MetadataKeySurveyType] = surveyRequest.SurveyType,
                    [JourneyEventMetadataKeys.Status] = surveyRequest.Status
                });

            return new SurveyRequestResult(
                true,
                SurveySuccessMessage,
                surveyRequest.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating survey request for boat {BoatId}", boatId);
            return new SurveyRequestResult(false, SurveyFailureMessage, null);
        }
    }

    /// <inheritdoc />
    public async Task<(FinancingInquiryResult InquiryResult, FinancingCalculationResult Calculation)> SubmitFinancingInquiryAsync(
        int boatId, FinancingInquiryRequest request, int? userId, CancellationToken cancellationToken = default)
    {
        try
        {
            // Get boat price for calculation
            var boatPrice = await GetBoatPriceAsync(boatId);
            if (!boatPrice.HasValue)
            {
                _logger.LogWarning("Financing inquiry attempted for non-existent boat {BoatId}", boatId);
                var failedResult = new FinancingInquiryResult(false, string.Format(BoatNotFoundFormat, boatId), null);
                var emptyCalculation = new FinancingCalculationResult();
                return (failedResult, emptyCalculation);
            }

            // Use provided price or fall back to listing price
            var priceToUse = request.BoatPrice > 0 ? request.BoatPrice : boatPrice.Value;

            // Calculate financing using the engine
            var calculation = _financingEngine.CalculateFinancing(
                priceToUse,
                request.DownPaymentPercent,
                request.LoanTermMonths,
                request.CreditScoreRange);

            // Create the inquiry record
            var inquiry = new FinancingInquiry
            {
                UserId = userId,
                BoatListingId = boatId,
                ContactName = request.ContactName,
                ContactEmail = request.ContactEmail,
                ContactPhone = request.ContactPhone,
                BoatPrice = priceToUse,
                DownPaymentPercent = request.DownPaymentPercent,
                LoanTermMonths = request.LoanTermMonths,
                CreditScoreRange = request.CreditScoreRange,
                EstimatedMonthlyPayment = calculation.MonthlyPayment,
                EstimatedAPR = calculation.EstimatedAPR,
                WantsPartnerContact = request.WantsPartnerContact,
                RequestDate = DateTime.UtcNow
            };

            // Use execution strategy to wrap transaction for SQL Server retry support
            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    _context.FinancingInquiries.Add(inquiry);
                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });

            _logger.LogInformation(
                "Financing inquiry {InquiryId} created for boat {BoatId} by {ContactEmail}",
                inquiry.Id, boatId, request.ContactEmail);

            await BroadcastInquiryEventAsync(
                userId,
                boatId,
                $"{EventIdFinancingPrefix}{inquiry.Id}",
                JourneyEventType.FinancingInquirySent,
                inquiry.RequestDate,
                FinancingTitle,
                $"{inquiry.LoanTermMonths} mo · {inquiry.CreditScoreRange}",
                new Dictionary<string, object?>
                {
                    [MetadataKeyMonthlyPayment] = calculation.MonthlyPayment,
                    [MetadataKeyApr] = calculation.EstimatedAPR,
                    [MetadataKeyTermMonths] = inquiry.LoanTermMonths
                });

            // Update notes based on whether user wants partner contact
            if (request.WantsPartnerContact)
            {
                calculation.Notes = FinancingPartnerNotesPrefix + calculation.Notes;
            }

            var inquiryResult = new FinancingInquiryResult(
                true,
                request.WantsPartnerContact
                    ? FinancingPartnerContactMessage
                    : FinancingCalculationOnlyMessage,
                inquiry.Id);

            return (inquiryResult, calculation);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating financing inquiry for boat {BoatId}", boatId);
            var failedResult = new FinancingInquiryResult(false, FinancingFailureMessage, null);
            var emptyCalculation = new FinancingCalculationResult();
            return (failedResult, emptyCalculation);
        }
    }

    /// <inheritdoc />
    public async Task<FinancingCalculationResult> CalculateFinancingAsync(int boatId, FinancingCalculationRequest request)
    {
        // Get boat price if not provided
        decimal priceToUse;
        if (request.BoatPrice > 0)
        {
            priceToUse = request.BoatPrice;
        }
        else
        {
            var boatPrice = await GetBoatPriceAsync(boatId);
            if (!boatPrice.HasValue)
            {
                _logger.LogWarning("Financing calculation attempted for non-existent boat {BoatId}", boatId);
                return new FinancingCalculationResult
                {
                    Notes = string.Format(BoatNotFoundFormat, boatId)
                };
            }
            priceToUse = boatPrice.Value;
        }

        // Use the engine for pure calculation
        var result = _financingEngine.CalculateFinancing(
            priceToUse,
            request.DownPaymentPercent,
            request.LoanTermMonths,
            request.CreditScoreRange);

        _logger.LogDebug(
            "Financing calculated for boat {BoatId}: Price={Price}, Monthly={Monthly}",
            boatId, priceToUse, result.MonthlyPayment);

        return result;
    }

    /// <inheritdoc />
    public async Task<bool> VerifyBoatExistsAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .AnyAsync(b => b.Id == boatId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<decimal?> GetBoatPriceAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .Where(b => b.Id == boatId)
            .Select(b => (decimal?)b.Price)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
