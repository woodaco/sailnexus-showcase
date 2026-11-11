using SailNexus.DTOs.Boats;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;
using SailNexus.Services.DataQuality;
using SailNexus.Services.Search;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// Mutating lifecycle of a BoatListing: create, update, soft-delete with
/// audit-trail + semantic vector index updates. Behavior-preserving lift
/// from <c>BoatListingsManager.Lifecycle.cs</c> as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatListingLifecycleManager : IBoatListingLifecycleManager
{
    private readonly IListingRepository _listingRepository;
    private readonly IDataQualityService _dataQualityService;
    private readonly IAuditTrailService _auditTrailService;
    private readonly IBoatIndexingService _indexingService;

    public BoatListingLifecycleManager(
        IListingRepository listingRepository,
        IDataQualityService dataQualityService,
        IAuditTrailService auditTrailService,
        IBoatIndexingService indexingService)
    {
        _listingRepository = listingRepository;
        _dataQualityService = dataQualityService;
        _auditTrailService = auditTrailService;
        _indexingService = indexingService;
    }

    public async Task<BoatListing> CreateListingAsync(CreateListingRequest request, string userId, CancellationToken ct = default)
    {
        var listing = new BoatListing
        {
            Title = request.Title,
            Description = request.Description,
            Price = request.Price,
            Make = request.Make,
            Model = request.Model,
            Year = request.Year ?? 0,
            LengthOverall = request.LengthOverall ?? 0m,
            Beam = request.Beam,
            Draft = request.Draft,
            City = request.City,
            State = request.State,
            Country = request.Country,
            BrokerName = request.BrokerName,
            BrokerCompany = request.BrokerCompany,
            BrokerPhone = request.BrokerPhone,
            BrokerEmail = request.BrokerEmail,
            Equipment = request.Equipment,
            Electronics = request.Electronics,
            Safety = request.Safety,
            SourceUrl = request.SourceUrl ?? "manual-entry://user-submitted",
            Source = string.IsNullOrEmpty(request.SourceUrl) ? "Manual Entry" : new Uri(request.SourceUrl).Host,
            IsActive = true,
            FirstSeenDate = DateTime.UtcNow,
            LastSeenDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow
        };

        var qualityReport = await _dataQualityService.ValidateListingAsync(listing);
        if (!qualityReport.PassesValidation)
        {
            throw new ArgumentException("Listing failed quality validation.");
        }

        await _listingRepository.AddAsync(listing);
        await _auditTrailService.LogActionAsync("CREATE_LISTING", "BoatListing", listing.Id, userId, null, listing, "Manual listing created");

        // Keep the semantic vector index in sync: enqueue a Hangfire job that embeds this
        // listing and upserts it into Qdrant. Fire-and-forget; search continues to work via
        // SQL fallback if the job or Python service is temporarily unavailable.
        await _indexingService.EnqueueIndexAsync(listing.Id);

        return listing;
    }

    public async Task<BoatListing> UpdateListingAsync(int id, UpdateListingRequest request, string userId, CancellationToken ct = default)
    {
        var listing = await _listingRepository.GetByIdAsync(id);
        if (listing == null)
        {
            throw new ArgumentException("Listing not found.");
        }

        var oldValues = new { listing.Title, listing.Price, listing.Description };

        listing.Title = request.Title;
        listing.Description = request.Description;
        listing.Price = request.Price;
        listing.LastUpdatedDate = DateTime.UtcNow;

        var qualityReport = await _dataQualityService.ValidateListingAsync(listing);
        if (!qualityReport.PassesValidation)
        {
            throw new ArgumentException("Listing failed quality validation.");
        }

        await _listingRepository.UpdateAsync(listing);
        await _auditTrailService.LogDataChangeAsync("BoatListing", id, "UPDATE", oldValues, listing, userId);

        // Re-embed: title/description/price changes meaningfully shift the vector.
        await _indexingService.EnqueueIndexAsync(id);

        return listing;
    }

    public async Task DeleteListingAsync(int id, string userId, CancellationToken ct = default)
    {
        var listing = await _listingRepository.GetByIdAsync(id);
        if (listing == null)
        {
            throw new ArgumentException("Listing not found.");
        }

        listing.IsActive = false;
        listing.LastUpdatedDate = DateTime.UtcNow;

        await _listingRepository.UpdateAsync(listing);
        await _auditTrailService.LogActionAsync("DELETE_LISTING", "BoatListing", id, userId, listing, null, "Listing soft deleted");

        // Remove from the semantic vector store so searches don't surface inactive listings.
        await _indexingService.EnqueueDeleteAsync(id);
    }
}
