using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Abstract;
using SailNexus.Models;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.Users;

/// <summary>
/// User-side boat-model submission lifecycle + boat-model matcher.
/// Narrow implementation of <see cref="IUserBoatModelSubmissionService"/>
/// — one of the four services that replaced the
/// <c>UserSubmissionService</c> god-class (T-0688 Wave D). Hosts the
/// suggestion + analyze paths because they share the
/// <see cref="IBoatMatchingEngine"/> / <see cref="IBoatMatchingRepository"/>
/// candidate-fetch pipeline with the create-new-model code path
/// surfaced through the SPA's submit-listing wizard.
/// </summary>
public class UserBoatModelSubmissionService : IUserBoatModelSubmissionService
{
    private readonly SailboatNexusContext _context;
    private readonly IBoatMatchingEngine _boatMatchingEngine;
    private readonly IBoatMatchingRepository _boatMatchingRepository;
    private readonly ILogger<UserBoatModelSubmissionService> _logger;
    private readonly IWebHostEnvironment _environment;

    public UserBoatModelSubmissionService(
        SailboatNexusContext context,
        IBoatMatchingEngine boatMatchingEngine,
        IBoatMatchingRepository boatMatchingRepository,
        ILogger<UserBoatModelSubmissionService> logger,
        IWebHostEnvironment environment)
    {
        _context = context;
        _boatMatchingEngine = boatMatchingEngine;
        _boatMatchingRepository = boatMatchingRepository;
        _logger = logger;
        _environment = environment;
    }

    public async Task<List<BoatModelSuggestionDto>> GetBoatModelSuggestionsAsync(BoatModelMatchRequest request)
    {
        _logger.LogDebug("Getting boat model suggestions for {Make} {Model}", request.Make, request.Model);

        var input = new BoatMatchingInput
        {
            Make = request.Make,
            Model = request.Model,
            Year = request.Year,
            LengthOverall = request.LengthOverall,
            Designer = request.Designer
        };

        var candidateData = await FetchBoatMatchingCandidatesAsync(input);
        var result = _boatMatchingEngine.FindBestMatch(input, candidateData);

        var suggestions = new List<BoatModelSuggestionDto>();

        if (result.MatchedBoat != null)
        {
            suggestions.Add(UserSubmissionMappers.MapToSuggestionDto(result.MatchedBoat, result.ConfidenceScore, result.MatchMethod.ToString(), result.MatchReason, input));
        }

        foreach (var candidate in result.AlternativeCandidates.Take(request.MaxSuggestions - suggestions.Count))
        {
            suggestions.Add(UserSubmissionMappers.MapToSuggestionDto(candidate.Boat, candidate.ConfidenceScore, candidate.MatchMethod.ToString(), candidate.MatchReason, input));
        }

        return suggestions;
    }

    public async Task<BoatMatchingResult> AnalyzeBoatMatchAsync(BoatMatchingInput input)
    {
        var candidateData = await FetchBoatMatchingCandidatesAsync(input);
        return _boatMatchingEngine.FindBestMatch(input, candidateData);
    }

    public async Task<SubmissionResultDto> SubmitBoatModelAsync(UserSubmittedBoatModelRequest request, int userId)
    {
        _logger.LogInformation("User {UserId} submitting boat model {Make} {Model}", userId, request.Make, request.Model);

        try
        {
            var validationErrors = UserSubmissionValidation.ValidateBoatModelDecimalPrecision(request);
            if (validationErrors.Count > 0)
            {
                return new SubmissionResultDto
                {
                    Success = false,
                    Message = "Some values are out of the allowed range. Please correct them and try again.",
                    ValidationErrors = validationErrors
                };
            }

            var existingBoat = await _context.Boats
                .FirstOrDefaultAsync(b => b.Make == request.Make && b.Model == request.Model);

            if (existingBoat != null)
            {
                return new SubmissionResultDto
                {
                    Success = false,
                    Message = $"A boat model '{request.Make} {request.Model}' already exists. If you want to improve the existing data, please contact support."
                };
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return new SubmissionResultDto
                {
                    Success = false,
                    Message = "User not found"
                };
            }

            var shouldAutoApprove = await UserSubmissionQuality.ShouldAutoApproveAsync(_context, userId);
            var qualityScore = UserSubmissionQuality.CalculateBoatModelQualityScore(request);
            var status = shouldAutoApprove ? "Approved" : "Pending";

            var boat = new Boat
            {
                Make = request.Make,
                Model = request.Model,
                YearIntroduced = request.YearIntroduced,
                YearDiscontinued = request.YearDiscontinued,
                LengthOverall = request.LengthOverall,
                LengthWaterline = request.LengthWaterline,
                Beam = request.Beam,
                Draft = request.Draft,
                DraftMinimum = request.DraftMinimum,
                DraftMaximum = request.DraftMaximum,
                Displacement = request.Displacement,
                Ballast = request.Ballast,
                BallastType = request.BallastType,
                HullType = request.HullType,
                HullMaterial = request.HullMaterial,
                HullConfiguration = request.HullConfiguration,
                KeelType = request.KeelType,
                KeelOptions = request.KeelOptions,
                HullTypeDetailed = request.HullTypeDetailed,
                ConstructionMethod = request.ConstructionMethod,
                RigType = request.RigType,
                RiggingTypeDetailed = request.RiggingTypeDetailed,
                SailAreaMain = request.SailAreaMain,
                SailAreaJib = request.SailAreaJib,
                SailAreaTotal = request.SailAreaTotal,
                SailAreaSpinnaker = request.SailAreaSpinnaker,
                MastHeight = request.MastHeight,
                EngineStandard = request.EngineStandard,
                EngineMakeModel = request.EngineMakeModel,
                EngineHorsepowerStandard = request.EngineHorsepowerStandard,
                EngineFuelType = request.EngineFuelType,
                EngineOptions = request.EngineOptions,
                Berths = request.Berths,
                Cabins = request.Cabins,
                Heads = request.Heads,
                Showers = request.Showers,
                InteriorLayout = request.InteriorLayout,
                GalleyType = request.GalleyType,
                FuelCapacity = request.FuelCapacity,
                WaterCapacity = request.WaterCapacity,
                HoldingTankCapacity = request.HoldingTankCapacity,
                MaxSpeed = request.MaxSpeed,
                CruisingSpeed = request.CruisingSpeed,
                MotorRange = request.MotorRange,
                PHRFRating = request.PHRFRating,
                Designer = request.Designer,
                DesignerFull = request.DesignerFull,
                Builder = request.Builder,
                BuildQuality = request.BuildQuality,
                UnitsBuilt = request.UnitsBuilt,
                BuilderHistory = request.BuilderHistory,
                Category = request.Category,
                BoatType = request.BoatType,
                IntendedUse = request.IntendedUse,
                CECategory = request.CECategory,
                SailboatDataUrl = request.SailboatDataUrl,
                WikipediaUrl = request.WikipediaUrl,
                OfficialWebsite = request.OfficialWebsite,
                HistoricalNotes = request.HistoricalNotes,
                Notes = request.Notes,

                // User submission tracking
                IsUserSubmitted = true,
                SubmittedByUserId = userId,
                SubmissionStatus = status,
                ApprovedDate = shouldAutoApprove ? DateTime.UtcNow : null,

                // Data quality for user-submitted (lower initial score)
                DataQualityScore = qualityScore * 0.7m, // User submissions start at 70% of calculated quality
                EnrichmentSource = "User Submission",

                // Timestamps
                CreatedDate = DateTime.UtcNow,
                LastUpdatedDate = DateTime.UtcNow,
                LastEnrichedDate = DateTime.UtcNow,
                IsActive = status == "Approved"
            };

            _context.Boats.Add(boat);

            user.SubmissionCount++;
            if (shouldAutoApprove)
            {
                user.ApprovedSubmissionCount++;
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("Created boat model {BoatId} {Make} {Model} with status {Status} for user {UserId}",
                boat.Id, boat.Make, boat.Model, status, userId);

            return new SubmissionResultDto
            {
                Success = true,
                EntityId = boat.Id,
                Message = status == "Approved"
                    ? "Your boat model has been published!"
                    : "Your boat model has been submitted and is awaiting review.",
                Status = new SubmissionStatusDto
                {
                    Status = status,
                    SubmittedDate = boat.CreatedDate,
                    ApprovedDate = boat.ApprovedDate,
                    CanEdit = status == "Pending",
                    CanDelete = status == "Pending"
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting boat model for user {UserId}", userId);
            return new SubmissionResultDto
            {
                Success = false,
                Message = "An error occurred while submitting your boat model. Please try again."
            };
        }
    }

    public async Task<PagedResult<BoatDto>> GetUserBoatModelsAsync(int userId, int page = 1, int pageSize = 20, string? status = null)
    {
        var query = _context.Boats
            .Include(b => b.Images)
            .Where(b => b.SubmittedByUserId == userId);

        if (!string.IsNullOrEmpty(status))
        {
            query = query.Where(b => b.SubmissionStatus == status);
        }

        var totalCount = await query.CountAsync();

        var boats = await query
            .OrderByDescending(b => b.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<BoatDto>
        {
            Items = boats.Select(UserSubmissionMappers.MapToBoatDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<BoatDto?> GetUserBoatModelByIdAsync(int boatId, int userId)
    {
        var boat = await _context.Boats
            .Include(b => b.Images)
            .FirstOrDefaultAsync(b => b.Id == boatId && b.SubmittedByUserId == userId);

        return boat != null ? UserSubmissionMappers.MapToBoatDto(boat) : null;
    }

    public async Task<SubmissionResultDto> UpdateUserBoatModelAsync(int boatId, UserSubmittedBoatModelRequest request, int userId)
    {
        var boat = await _context.Boats
            .FirstOrDefaultAsync(b => b.Id == boatId && b.SubmittedByUserId == userId);

        if (boat == null)
        {
            return new SubmissionResultDto
            {
                Success = false,
                Message = "Boat model not found or you don't have permission to edit it"
            };
        }

        if (boat.SubmissionStatus != "Pending" && boat.SubmissionStatus != "Rejected")
        {
            return new SubmissionResultDto
            {
                Success = false,
                Message = "Only pending or rejected submissions can be edited"
            };
        }

        var validationErrors = UserSubmissionValidation.ValidateBoatModelDecimalPrecision(request);
        if (validationErrors.Count > 0)
        {
            return new SubmissionResultDto
            {
                Success = false,
                Message = "Some values are out of the allowed range. Please correct them and try again.",
                ValidationErrors = validationErrors
            };
        }

        var wasRejected = boat.SubmissionStatus == "Rejected";

        boat.Make = request.Make;
        boat.Model = request.Model;
        boat.YearIntroduced = request.YearIntroduced;
        boat.YearDiscontinued = request.YearDiscontinued;
        boat.LengthOverall = request.LengthOverall;
        boat.LengthWaterline = request.LengthWaterline;
        boat.Beam = request.Beam;
        boat.Draft = request.Draft;
        boat.DraftMinimum = request.DraftMinimum;
        boat.DraftMaximum = request.DraftMaximum;
        boat.Displacement = request.Displacement;
        boat.Ballast = request.Ballast;
        boat.BallastType = request.BallastType;
        boat.HullType = request.HullType;
        boat.HullMaterial = request.HullMaterial;
        boat.HullConfiguration = request.HullConfiguration;
        boat.KeelType = request.KeelType;
        boat.KeelOptions = request.KeelOptions;
        boat.HullTypeDetailed = request.HullTypeDetailed;
        boat.ConstructionMethod = request.ConstructionMethod;
        boat.RigType = request.RigType;
        boat.RiggingTypeDetailed = request.RiggingTypeDetailed;
        boat.SailAreaMain = request.SailAreaMain;
        boat.SailAreaJib = request.SailAreaJib;
        boat.SailAreaTotal = request.SailAreaTotal;
        boat.SailAreaSpinnaker = request.SailAreaSpinnaker;
        boat.MastHeight = request.MastHeight;
        boat.EngineStandard = request.EngineStandard;
        boat.EngineMakeModel = request.EngineMakeModel;
        boat.EngineHorsepowerStandard = request.EngineHorsepowerStandard;
        boat.EngineFuelType = request.EngineFuelType;
        boat.EngineOptions = request.EngineOptions;
        boat.Berths = request.Berths;
        boat.Cabins = request.Cabins;
        boat.Heads = request.Heads;
        boat.Showers = request.Showers;
        boat.InteriorLayout = request.InteriorLayout;
        boat.GalleyType = request.GalleyType;
        boat.FuelCapacity = request.FuelCapacity;
        boat.WaterCapacity = request.WaterCapacity;
        boat.HoldingTankCapacity = request.HoldingTankCapacity;
        boat.MaxSpeed = request.MaxSpeed;
        boat.CruisingSpeed = request.CruisingSpeed;
        boat.MotorRange = request.MotorRange;
        boat.PHRFRating = request.PHRFRating;
        boat.Designer = request.Designer;
        boat.DesignerFull = request.DesignerFull;
        boat.Builder = request.Builder;
        boat.BuildQuality = request.BuildQuality;
        boat.UnitsBuilt = request.UnitsBuilt;
        boat.BuilderHistory = request.BuilderHistory;
        boat.Category = request.Category;
        boat.BoatType = request.BoatType;
        boat.IntendedUse = request.IntendedUse;
        boat.CECategory = request.CECategory;
        boat.SailboatDataUrl = request.SailboatDataUrl;
        boat.WikipediaUrl = request.WikipediaUrl;
        boat.OfficialWebsite = request.OfficialWebsite;
        boat.HistoricalNotes = request.HistoricalNotes;
        boat.Notes = request.Notes;
        boat.LastUpdatedDate = DateTime.UtcNow;

        // Recalculate quality score
        var qualityScore = UserSubmissionQuality.CalculateBoatModelQualityScore(request);
        boat.DataQualityScore = qualityScore * 0.7m;

        if (wasRejected)
        {
            boat.SubmissionStatus = "Pending";
            boat.ModerationNotes = null;
            boat.ApprovedDate = null;
            boat.ApprovedByUserId = null;
            boat.IsActive = false;
        }

        await _context.SaveChangesAsync();

        _logger.LogInformation("Updated boat model {BoatId} {Make} {Model} for user {UserId}",
            boat.Id, boat.Make, boat.Model, userId);

        return new SubmissionResultDto
        {
            Success = true,
            EntityId = boat.Id,
            Message = wasRejected
                ? "Your boat model has been resubmitted and is awaiting review."
                : "Your boat model has been updated",
            Status = new SubmissionStatusDto
            {
                Status = boat.SubmissionStatus,
                SubmittedDate = boat.CreatedDate,
                CanEdit = true,
                CanDelete = true
            }
        };
    }

    public async Task<bool> DeleteUserBoatModelAsync(int boatId, int userId)
    {
        var boat = await _context.Boats
            .FirstOrDefaultAsync(b => b.Id == boatId && b.SubmittedByUserId == userId);

        if (boat == null)
        {
            return false;
        }

        // Only allow deleting pending or rejected submissions
        if (boat.SubmissionStatus != "Pending" && boat.SubmissionStatus != "Rejected")
        {
            return false;
        }

        _context.Boats.Remove(boat);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Deleted boat model {BoatId} for user {UserId}", boatId, userId);
        return true;
    }

    public async Task<List<string>> UploadBoatModelImagesAsync(int boatId, List<Microsoft.AspNetCore.Http.IFormFile> images, int userId)
    {
        var boat = await _context.Boats
            .Include(b => b.Images)
            .FirstOrDefaultAsync(b => b.Id == boatId && b.SubmittedByUserId == userId);

        if (boat == null)
        {
            throw new UnauthorizedAccessException("Boat model not found or you don't have permission");
        }

        var uploadedUrls = new List<string>();
        var uploadPath = Path.Combine(_environment.WebRootPath, "uploads", "boats", boatId.ToString());
        Directory.CreateDirectory(uploadPath);

        var displayOrder = boat.Images.Count;

        foreach (var image in images)
        {
            if (image.Length > 10 * 1024 * 1024)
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

            var url = $"/uploads/boats/{boatId}/{fileName}";

            var boatImage = new Models.Boats.BoatImage
            {
                BoatId = boatId,
                Url = url,
                LocalPath = filePath,
                DisplayOrder = displayOrder++,
                IsPrimary = boat.Images.Count == 0,
                CreatedDate = DateTime.UtcNow,
                LastUpdatedDate = DateTime.UtcNow,
                IsActive = true,
                Boat = boat
            };

            _context.BoatImages.Add(boatImage);
            uploadedUrls.Add(url);
        }

        await _context.SaveChangesAsync();
        return uploadedUrls;
    }

    private async Task<BoatMatchingCandidateData> FetchBoatMatchingCandidatesAsync(BoatMatchingInput input)
    {
        var normalized = _boatMatchingEngine.NormalizeBoatData(input);
        var candidateData = new BoatMatchingCandidateData();

        if (!string.IsNullOrWhiteSpace(normalized.Make) && !string.IsNullOrWhiteSpace(normalized.Model))
        {
            candidateData.ExactMatchBoats = await _boatMatchingRepository.FindByMakeAndModelAsync(normalized.Make, normalized.Model);
            var makePrefix = normalized.Make.Length >= 3 ? normalized.Make.Substring(0, 3) : normalized.Make;
            var modelPrefix = normalized.Model.Length >= 3 ? normalized.Model.Substring(0, 3) : normalized.Model;
            candidateData.FuzzyMatchBoats = await _boatMatchingRepository.FindByMakeOrModelPrefixAsync(makePrefix, modelPrefix);
        }

        if (!string.IsNullOrWhiteSpace(normalized.Designer))
        {
            candidateData.DesignerMatchBoats = await _boatMatchingRepository.FindByDesignerAsync(normalized.Designer);
        }

        if (normalized.LengthOverall.HasValue)
        {
            var lengthTolerance = normalized.LengthOverall.Value * 0.05m;
            candidateData.SpecificationMatchBoats = await _boatMatchingRepository.FindByLengthToleranceAsync(normalized.LengthOverall.Value, lengthTolerance);
        }

        return candidateData;
    }
}
