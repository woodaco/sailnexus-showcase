using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Models;
using SailNexus.Models.Listings;
using SailNexus.Services.Notifications;

namespace SailNexus.Services.Users;

/// <summary>
/// User-side listing submission lifecycle: create, update, delete,
/// list, retrieve, and image management for the submitter's own
/// listings. Narrow implementation of <see cref="IUserListingSubmissionService"/>
/// — one of the four services that replaced the
/// <c>UserSubmissionService</c> god-class (T-0688 Wave D). Shares
/// <see cref="UserSubmissionQuality"/> / <see cref="UserSubmissionMappers"/>
/// / <see cref="UserSubmissionListingHelpers"/> with the other three
/// submission services.
/// </summary>
public class UserListingSubmissionService : IUserListingSubmissionService
{
    private readonly SailboatNexusContext _context;
    private readonly ITransactionalEmailService _notificationService;
    private readonly ILogger<UserListingSubmissionService> _logger;
    private readonly IWebHostEnvironment _environment;

    public UserListingSubmissionService(
        SailboatNexusContext context,
        ITransactionalEmailService notificationService,
        ILogger<UserListingSubmissionService> logger,
        IWebHostEnvironment environment)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
        _environment = environment;
    }

    public async Task<SubmissionResultDto> SubmitListingAsync(UserSubmittedListingRequest request, int userId)
    {
        _logger.LogInformation("User {UserId} submitting listing for {Make} {Model}", userId, request.Make, request.Model);

        try
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return new SubmissionResultDto
                {
                    Success = false,
                    Message = "User not found"
                };
            }

            // Handle boat model matching/creation
            int? boatId = request.MatchedBoatId;

            if (request.CreateNewModel && request.NewBoatModel != null)
            {
                var newBoat = await CreateBoatFromInlineRequestAsync(request.NewBoatModel, userId);
                boatId = newBoat.Id;
            }

            // Determine if auto-approve
            var shouldAutoApprove = await UserSubmissionQuality.ShouldAutoApproveAsync(_context, userId);
            var qualityScore = UserSubmissionQuality.CalculateSubmissionQualityScore(request);

            // Auto-approve if trusted user OR high quality + verified
            var status = shouldAutoApprove ? "Approved" : "Pending";

            var listing = new BoatListing
            {
                Title = request.Title ?? string.Empty,
                BoatId = boatId,

                Source = "User Submitted",
                SourceUrl = $"/app/my-submissions/listings",
                IsUserSubmitted = true,
                SubmittedByUserId = userId,
                SubmissionStatus = status,
                ApprovedDate = shouldAutoApprove ? DateTime.UtcNow : null,

                ConfidenceScore = qualityScore,

                // Timestamps
                FirstSeenDate = DateTime.UtcNow,
                LastSeenDate = DateTime.UtcNow,
                LastUpdatedDate = DateTime.UtcNow,
                IsActive = status == "Approved"
            };

            UserSubmissionListingHelpers.ApplyRequestToListing(listing, request);

            _context.BoatListings.Add(listing);

            user.SubmissionCount++;
            if (shouldAutoApprove)
            {
                user.ApprovedSubmissionCount++;
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("Created listing {ListingId} with status {Status} for user {UserId}",
                listing.Id, status, userId);

            try
            {
                var userEmail = user.Email ?? "";
                var userName = $"{user.FirstName} {user.LastName}".Trim();
                if (string.IsNullOrEmpty(userName)) userName = user.DisplayName ?? "Sailor";

                if (!string.IsNullOrEmpty(userEmail))
                {
                    await _notificationService.SendSubmissionReceivedNotificationAsync(
                        userEmail,
                        userName,
                        "Listing",
                        listing.Title ?? $"{listing.Make} {listing.Model}",
                        listing.Id
                    );
                }
            }
            catch (Exception notifyEx)
            {
                _logger.LogWarning(notifyEx, "Failed to send submission notification for listing {ListingId}", listing.Id);
            }

            return new SubmissionResultDto
            {
                Success = true,
                EntityId = listing.Id,
                Message = status == "Approved"
                    ? "Your listing has been published!"
                    : "Your listing has been submitted and is awaiting review.",
                Status = new SubmissionStatusDto
                {
                    Status = status,
                    SubmittedDate = listing.FirstSeenDate,
                    ApprovedDate = listing.ApprovedDate,
                    CanEdit = status == "Pending",
                    CanDelete = true
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting listing for user {UserId}", userId);
            return new SubmissionResultDto
            {
                Success = false,
                Message = "An error occurred while submitting your listing. Please try again."
            };
        }
    }

    public async Task<SubmissionResultDto> UpdateUserListingAsync(int listingId, UserSubmittedListingRequest request, int userId)
    {
        var listing = await _context.BoatListings
            .FirstOrDefaultAsync(l => l.Id == listingId && l.SubmittedByUserId == userId);

        if (listing == null)
        {
            return new SubmissionResultDto
            {
                Success = false,
                Message = "Listing not found or you don't have permission to edit it"
            };
        }

        // Only allow editing pending or rejected submissions
        if (listing.SubmissionStatus != "Pending" && listing.SubmissionStatus != "Rejected")
        {
            return new SubmissionResultDto
            {
                Success = false,
                Message = "Only pending or rejected submissions can be edited"
            };
        }

        // If editing a rejected submission, reset to pending for re-review
        var wasRejected = listing.SubmissionStatus == "Rejected";

        UserSubmissionListingHelpers.ApplyRequestToListing(listing, request);
        listing.LastUpdatedDate = DateTime.UtcNow;

        if (request.MatchedBoatId.HasValue)
        {
            listing.BoatId = request.MatchedBoatId;
        }
        else if (request.CreateNewModel && request.NewBoatModel != null)
        {
            var newBoat = await CreateBoatFromInlineRequestAsync(request.NewBoatModel, userId);
            listing.BoatId = newBoat.Id;
        }

        if (wasRejected)
        {
            listing.SubmissionStatus = "Pending";
            listing.ModerationNotes = null;
            listing.IsActive = false;
        }

        await _context.SaveChangesAsync();

        return new SubmissionResultDto
        {
            Success = true,
            EntityId = listing.Id,
            Message = wasRejected
                ? "Your listing has been resubmitted and is awaiting review."
                : "Your listing has been updated",
            Status = new SubmissionStatusDto
            {
                Status = listing.SubmissionStatus,
                SubmittedDate = listing.FirstSeenDate,
                CanEdit = true,
                CanDelete = true
            }
        };
    }

    public async Task<bool> DeleteUserListingAsync(int listingId, int userId)
    {
        var listing = await _context.BoatListings
            .FirstOrDefaultAsync(l => l.Id == listingId && l.SubmittedByUserId == userId);

        if (listing == null)
        {
            return false;
        }

        // Soft delete
        listing.IsDeleted = true;
        listing.IsActive = false;
        listing.LastUpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<PagedResult<BoatListingDto>> GetUserListingsAsync(int userId, int page = 1, int pageSize = 20, string? status = null)
    {
        var query = _context.BoatListings
            .Include(l => l.Boat)
            .Include(l => l.Images)
            .Where(l => l.SubmittedByUserId == userId && !l.IsDeleted);

        if (!string.IsNullOrEmpty(status))
        {
            query = query.Where(l => l.SubmissionStatus == status);
        }

        var totalCount = await query.CountAsync();

        var listings = await query
            .OrderByDescending(l => l.FirstSeenDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<BoatListingDto>
        {
            Items = listings.Select(UserSubmissionMappers.MapToListingDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<BoatListingDto?> GetUserListingByIdAsync(int listingId, int userId)
    {
        var listing = await _context.BoatListings
            .Include(l => l.Boat)
            .Include(l => l.Images)
            .FirstOrDefaultAsync(l => l.Id == listingId && l.SubmittedByUserId == userId);

        return listing != null ? UserSubmissionMappers.MapToListingDto(listing) : null;
    }

    public async Task<List<string>> UploadListingImagesAsync(int listingId, List<Microsoft.AspNetCore.Http.IFormFile> images, int userId)
    {
        var listing = await _context.BoatListings
            .Include(l => l.Images)
            .FirstOrDefaultAsync(l => l.Id == listingId && l.SubmittedByUserId == userId);

        if (listing == null)
        {
            throw new UnauthorizedAccessException("Listing not found or you don't have permission");
        }

        var uploadedUrls = new List<string>();
        var uploadPath = Path.Combine(_environment.WebRootPath, "uploads", "listings", listingId.ToString());
        Directory.CreateDirectory(uploadPath);

        var displayOrder = listing.Images.Count;

        foreach (var image in images)
        {
            if (image.Length > 10 * 1024 * 1024) // 10MB limit
            {
                continue;
            }

            var extension = Path.GetExtension(image.FileName).ToLowerInvariant();
            if (!new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(extension))
            {
                continue;
            }

            var fileName = $"{Guid.NewGuid()}{extension}";
            var filePath = Path.Combine(uploadPath, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await image.CopyToAsync(stream);
            }

            var url = $"/uploads/listings/{listingId}/{fileName}";

            var listingImage = new ListingImage
            {
                BoatListingId = listingId,
                Url = url,
                StoragePath = filePath,
                DisplayOrder = displayOrder++,
                IsPrimary = listing.Images.Count == 0, // First image is primary
                CreatedDate = DateTime.UtcNow,
                LastUpdatedDate = DateTime.UtcNow,
                IsActive = true,
                BoatListing = listing
            };

            _context.ListingImages.Add(listingImage);
            uploadedUrls.Add(url);
        }

        // Set main image URL
        if (listing.MainImageUrl == null && uploadedUrls.Any())
        {
            listing.MainImageUrl = uploadedUrls.First();
        }

        await _context.SaveChangesAsync();
        return uploadedUrls;
    }

    public async Task<bool> DeleteListingImageAsync(int listingId, int imageId, int userId)
    {
        var image = await _context.ListingImages
            .Include(i => i.BoatListing)
            .FirstOrDefaultAsync(i => i.Id == imageId && i.BoatListingId == listingId && i.BoatListing!.SubmittedByUserId == userId);

        if (image == null)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(image.StoragePath) && File.Exists(image.StoragePath))
        {
            File.Delete(image.StoragePath);
        }

        _context.ListingImages.Remove(image);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SetPrimaryImageAsync(int listingId, int imageId, int userId)
    {
        var listing = await _context.BoatListings
            .Include(l => l.Images)
            .FirstOrDefaultAsync(l => l.Id == listingId && l.SubmittedByUserId == userId);

        if (listing == null)
        {
            return false;
        }

        var image = listing.Images.FirstOrDefault(i => i.Id == imageId);
        if (image == null)
        {
            return false;
        }

        foreach (var img in listing.Images)
        {
            img.IsPrimary = img.Id == imageId;
        }

        listing.MainImageUrl = image.ContentUrl ?? image.Url;
        await _context.SaveChangesAsync();
        return true;
    }

    /// <summary>
    /// Inline boat-model creation triggered from the listing-submit
    /// wizard when the user can't find a match. Boat is always created
    /// Pending (regardless of the user's trust state for listings)
    /// because boat-model creation is a separate moderation concern.
    /// </summary>
    private async Task<Boat> CreateBoatFromInlineRequestAsync(InlineBoatModelRequest request, int userId)
    {
        var qualityScore = UserSubmissionQuality.CalculateInlineModelQualityScore(request);

        var boat = new Boat
        {
            Make = request.Make,
            Model = request.Model,
            LengthOverall = request.LengthOverall,
            Beam = request.Beam,
            Draft = request.Draft,
            Displacement = request.Displacement,
            Designer = request.Designer,
            YearIntroduced = request.YearIntroduced,
            YearDiscontinued = request.YearDiscontinued,
            HullMaterial = request.HullMaterial,
            HullType = request.HullType,
            RigType = request.RigType,
            KeelType = request.KeelType,
            Berths = request.Berths,
            Cabins = request.Cabins,
            Heads = request.Heads,

            // Inline creation is always pending
            IsUserSubmitted = true,
            SubmittedByUserId = userId,
            SubmissionStatus = "Pending",
            DataQualityScore = qualityScore,
            EnrichmentSource = "User Submission (Inline)",
            CreatedDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow,
            LastEnrichedDate = DateTime.UtcNow,
            IsActive = false // Will be activated when approved
        };

        _context.Boats.Add(boat);
        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Created inline boat model {Make} {Model} with quality score {Score:P0}",
            request.Make, request.Model, qualityScore);

        return boat;
    }
}
