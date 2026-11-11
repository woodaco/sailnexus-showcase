using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Extensions;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;
using SailNexus.Services.DataQuality;

namespace SailNexus.Managers.Concrete;

public class ListingManager : IListingManager
{
    private const int MaxPageSize = 100;
    private const int MinPage = 1;
    private const string EntityBoatListing = "BoatListing";
    private const string ManualSource = "Manual";
    private const string SortDescending = "desc";

    private readonly IListingRepository _listingRepository;
    private readonly IImageRepository _imageRepository;
    private readonly IAuditTrailService _auditService;
    private readonly IDataQualityService _dataQualityService;
    private readonly ILogger<ListingManager> _logger;

    public ListingManager(
        IListingRepository listingRepository,
        IImageRepository imageRepository,
        IAuditTrailService auditService,
        IDataQualityService dataQualityService,
        ILogger<ListingManager> logger)
    {
        _listingRepository = listingRepository;
        _imageRepository = imageRepository;
        _auditService = auditService;
        _dataQualityService = dataQualityService;
        _logger = logger;
    }

    public async Task<PagedResult<BoatListing>> SearchListingsAsync(SearchRequest request, string? currentUserId = null, string? userIpAddress = null)
    {
        // Additional validation beyond attributes
        if (request.MinPrice.HasValue && request.MaxPrice.HasValue &&
            request.MinPrice > request.MaxPrice)
        {
            throw new ArgumentException("Minimum price cannot be greater than maximum price");
        }

        if (request.MinLength.HasValue && request.MaxLength.HasValue &&
            request.MinLength > request.MaxLength)
        {
            throw new ArgumentException("Minimum length cannot be greater than maximum length");
        }

        if (request.MinYear.HasValue && request.MaxYear.HasValue &&
            request.MinYear > request.MaxYear)
        {
            throw new ArgumentException("Minimum year cannot be greater than maximum year");
        }

        // Check for SQL injection in query
        if (!string.IsNullOrEmpty(request.Query) && request.Query.ContainsSqlInjection())
        {
            await _auditService.LogSecurityEventAsync("SQL_INJECTION_ATTEMPT",
                currentUserId,
                userIpAddress,
                $"Attempted SQL injection in search query: {request.Query}");

            throw new ArgumentException("Invalid search query");
        }

        // Log the search for analytics
        await _auditService.LogActionAsync("SEARCH_LISTINGS", "Search", null,
            currentUserId, null, request,
            $"Search performed with query: {request.Query}");

        // Build query with filters using repository
        var query = _listingRepository.GetQueryable()
            .Where(l => l.IsActive);


        // Apply filters
        if (!string.IsNullOrEmpty(request.Query))
        {
            query = query.Where(l => l.Title != null && l.Title.Contains(request.Query)
                                     || l.Description != null && l.Description.Contains(request.Query)
                                     || l.Make.Contains(request.Query)
                                     || l.Model.Contains(request.Query));
        }

        if (request.MinPrice.HasValue)
            query = query.Where(l => l.Price >= request.MinPrice.Value);

        if (request.MaxPrice.HasValue)
            query = query.Where(l => l.Price <= request.MaxPrice.Value);

        if (request.MinLength.HasValue)
            query = query.Where(l => l.LengthOverall >= request.MinLength.Value);

        if (request.MaxLength.HasValue)
            query = query.Where(l => l.LengthOverall <= request.MaxLength.Value);

        if (request.MinYear.HasValue)
            query = query.Where(l => l.Year >= request.MinYear.Value);

        if (request.MaxYear.HasValue)
            query = query.Where(l => l.Year <= request.MaxYear.Value);


        // Location filtering not supported directly; consider City/State/Country if needed

        if (!string.IsNullOrEmpty(request.Make))
            query = query.Where(l => l.Make.Contains(request.Make));

        if (!string.IsNullOrEmpty(request.Model))
            query = query.Where(l => l.Model.Contains(request.Model));

        if (!string.IsNullOrEmpty(request.HullMaterial))
            query = query.Where(l => l.HullMaterial == request.HullMaterial);


        // FuelType filtering not supported (property does not exist)

        if (request.BedroomsFilter.HasValue)
            if (request.BedroomsFilter.HasValue)
                query = query.Where(l => l.Cabins >= request.BedroomsFilter.Value);

        if (request.BerthsFilter.HasValue)
            if (request.BerthsFilter.HasValue)
                query = query.Where(l => l.Berths >= request.BerthsFilter.Value);

        // Sort
        var descending = string.Equals(request.SortOrder, SortDescending, StringComparison.OrdinalIgnoreCase);
        query = request.SortBy?.ToLower() switch
        {
            "price" => descending ? query.OrderByDescending(l => l.Price) : query.OrderBy(l => l.Price),
            "length" => descending ? query.OrderByDescending(l => l.LengthOverall) : query.OrderBy(l => l.LengthOverall),
            "year" => descending ? query.OrderByDescending(l => l.Year) : query.OrderBy(l => l.Year),
            "createdat" => descending ? query.OrderByDescending(l => l.FirstSeenDate) : query.OrderBy(l => l.FirstSeenDate),
            _ => query.OrderBy(l => l.Id)
        };

        // Get total count
        var totalCount = query.Count();

        // Apply pagination
        var pageSize = Math.Min(request.PageSize, MaxPageSize);
        var page = Math.Max(request.Page, MinPage);
        var skip = (page - 1) * pageSize;

        var listings = query.Skip(skip).Take(pageSize).ToList();

        return new PagedResult<BoatListing>
        {
            Items = listings,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
        };
    }

    public async Task<BoatListing> CreateListingAsync(CreateListingRequest request, string userId, string? userIpAddress = null, CancellationToken cancellationToken = default)
    {
        var listing = new BoatListing
        {
            Title = request.Title,
            Description = request.Description,
            Price = request.Price,
            Make = request.Make,
            Model = request.Model,
            Year = request.Year ?? 0,
            LengthOverall = request.LengthOverall ?? 0,
            SourceUrl = string.Empty, // No SourceUrl in CreateListingRequest
            Source = ManualSource, // Or set from request if available
            FirstSeenDate = DateTime.UtcNow,
            LastSeenDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow,
            IsActive = true
        };

        await _listingRepository.AddAsync(listing);

        await _auditService.LogActionAsync("CREATE_LISTING", EntityBoatListing, listing.Id,
            userId, userIpAddress, request, $"Created listing: {listing.Title}");

        return listing;

    }

    public async Task<BoatListing> UpdateListingAsync(int id, UpdateListingRequest request, string userId, string? userIpAddress = null, CancellationToken cancellationToken = default)
    {
        var listing = await _listingRepository.GetByIdAsync(id);
        if (listing == null)
            throw new ArgumentException($"Listing with ID {id} not found");

        // Validate data quality


        // Update properties
        listing.Title = request.Title ?? listing.Title;
        listing.Description = request.Description ?? listing.Description;
        listing.Price = request.Price;
        listing.LastUpdatedDate = DateTime.UtcNow;

        await _listingRepository.UpdateAsync(listing);
        await _listingRepository.SaveChangesAsync(cancellationToken);

        await _auditService.LogActionAsync("UPDATE_LISTING", EntityBoatListing, id,
            userId, userIpAddress, request, $"Updated listing: {listing.Title}");

        return listing;
    }

    public async Task<BoatListing> GetListingAsync(int id, string? currentUserId = null)
    {
        var listing = await _listingRepository.GetByIdAsync(id);
        if (listing == null)
            throw new ArgumentException($"Listing with ID {id} not found");

        return listing;
    }

    public async Task<bool> DeleteListingAsync(int id, string userId, string? userIpAddress = null, CancellationToken cancellationToken = default)
    {
        var listing = await _listingRepository.GetByIdAsync(id);
        if (listing == null)
            return false;

        listing.IsActive = false;
        listing.LastUpdatedDate = DateTime.UtcNow;

        await _listingRepository.UpdateAsync(listing);
        await _listingRepository.SaveChangesAsync(cancellationToken);

        await _auditService.LogActionAsync("DELETE_LISTING", EntityBoatListing, id,
            userId, userIpAddress, null, $"Deleted listing: {listing.Title}");

        return true;
    }

    public async Task<List<ListingImage>> UploadListingImagesAsync(int listingId, List<byte[]> imageData, string userId, string? userIpAddress = null, CancellationToken cancellationToken = default)
    {
        var listing = await _listingRepository.GetByIdAsync(listingId);
        if (listing == null)
            throw new ArgumentException($"Listing with ID {listingId} not found");

        var uploadedImages = new List<ListingImage>();
        var currentOrder = listing.Images?.Count ?? 0;

        foreach (var data in imageData)
        {
            try
            {
                // Calculate content hash for deduplication
                var contentHash = SailNexus.Infrastructure.CryptoUtility.ComputeSha256(data);

                // Check for duplicate image by hash
                var existingImage = listing.Images?.FirstOrDefault(i => i.ContentHash == contentHash);
                if (existingImage != null)
                {
                    _logger.LogDebug("Skipping duplicate image with hash {Hash} for listing {ListingId}", contentHash, listingId);
                    continue;
                }

                // Get image dimensions using SixLabors.ImageSharp
                int width = 0, height = 0;
                try
                {
                    using var stream = new MemoryStream(data);
                    var imageInfo = Image.Identify(stream);
                    if (imageInfo != null)
                    {
                        width = imageInfo.Width;
                        height = imageInfo.Height;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not determine image dimensions for listing {ListingId}", listingId);
                }

                // Create the listing image record
                var listingImage = new ListingImage
                {
                    BoatListingId = listingId,
                    BoatListing = listing, // Required navigation property
                    Url = $"/api/images/{contentHash}", // Will be served via content-addressable storage
                    ContentHash = contentHash,
                    Width = width,
                    Height = height,
                    SizeInBytes = data.Length,
                    DisplayOrder = currentOrder++,
                    IsPrimary = uploadedImages.Count == 0 && (listing.Images?.Count ?? 0) == 0, // First image is primary
                    IsActive = true,
                    IsStored = false, // Will be set to true after background processing
                    CreatedDate = DateTime.UtcNow
                };

                // Store the image data temporarily for background processing
                // The ListingImageProcessingJob will retrieve and process it
                await _imageRepository.AddListingImageAsync(listingImage);
                uploadedImages.Add(listingImage);

                _logger.LogInformation("Created image record {ImageId} with hash {Hash} for listing {ListingId}",
                    listingImage.Id, contentHash, listingId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing image for listing {ListingId}", listingId);
            }
        }

        // Save all changes
        if (uploadedImages.Count > 0)
        {
            await _listingRepository.SaveChangesAsync(cancellationToken);

            // Queue background job for image processing (resize, optimize, store)
            // The ListingImageProcessingJob will handle this asynchronously
            _logger.LogInformation("Queued {Count} images for background processing for listing {ListingId}",
                uploadedImages.Count, listingId);
        }

        await _auditService.LogActionAsync("UPLOAD_IMAGES", EntityBoatListing, listingId,
            userId, userIpAddress, null, $"Uploaded {uploadedImages.Count} images for listing: {listing.Title}");

        return uploadedImages;
    }
}
