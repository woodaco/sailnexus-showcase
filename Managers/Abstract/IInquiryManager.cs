using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Boat listing inquiries: broker contacts, showing requests, survey
/// requests, and financing inquiries.
/// </summary>
public interface IInquiryManager
{
    Task<BrokerInquiryResult> SubmitBrokerInquiryAsync(int boatId, ContactBrokerRequest request, int? userId, CancellationToken cancellationToken = default);

    Task<ShowingRequestResult> ScheduleShowingAsync(int boatId, ScheduleShowingRequest request, int? userId, CancellationToken cancellationToken = default);

    Task<SurveyRequestResult> RequestSurveyAsync(int boatId, SurveyRequestDto request, int? userId, CancellationToken cancellationToken = default);

    Task<(FinancingInquiryResult InquiryResult, FinancingCalculationResult Calculation)> SubmitFinancingInquiryAsync(
        int boatId, FinancingInquiryRequest request, int? userId, CancellationToken cancellationToken = default);

    /// <summary>Financing calculation that does not persist an inquiry — used for previews.</summary>
    Task<FinancingCalculationResult> CalculateFinancingAsync(int boatId, FinancingCalculationRequest request);

    Task<bool> VerifyBoatExistsAsync(int boatId, CancellationToken cancellationToken = default);

    Task<decimal?> GetBoatPriceAsync(int boatId, CancellationToken cancellationToken = default);
}
