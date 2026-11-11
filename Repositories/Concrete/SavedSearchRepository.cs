using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;

namespace SailNexus.Repositories.Concrete;

public class SavedSearchRepository : GenericRepository<SavedSearch>, ISavedSearchRepository
{
    private readonly ILogger<SavedSearchRepository> _logger;
    private readonly IUserService _userService;

    public SavedSearchRepository(SailboatNexusContext context, ILogger<SavedSearchRepository> logger, IUserService userService)
        : base(context)
    {
        _logger = logger;
        _userService = userService;
    }

    /// <summary>
    /// Override AddAsync to set creation timestamps
    /// </summary>
    public override async Task<SavedSearch> AddAsync(SavedSearch search, CancellationToken cancellationToken = default)
    {
        try
        {
            search.CreatedDate = DateTime.UtcNow;
            search.LastExecutedDate = DateTime.UtcNow;

            var result = await base.AddAsync(search, cancellationToken);
            _logger.LogInformation("Added saved search {SearchName} for user {UserId}", search.Name, search.UserId);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding saved search for user {UserId}", search.UserId);
            throw;
        }
    }

    public override async Task<SavedSearch> UpdateAsync(SavedSearch savedSearch, CancellationToken cancellationToken = default)
    {
        try
        {
            var existing = await GetByIdAsync(savedSearch.Id, cancellationToken);
            if (existing == null)
            {
                throw new ArgumentException($"Saved search with ID {savedSearch.Id} not found");
            }

            existing.Name = savedSearch.Name;
            existing.SearchCriteria = savedSearch.SearchCriteria;
            existing.IsActive = savedSearch.IsActive;
            existing.NotificationEnabled = savedSearch.NotificationEnabled;
            existing.LastExecutedDate = DateTime.UtcNow;

            var result = await base.UpdateAsync(existing, cancellationToken);
            _logger.LogInformation("Updated saved search {SearchId} for user {UserId}", savedSearch.Id, savedSearch.UserId);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating saved search {SearchId}", savedSearch.Id);
            throw;
        }
    }

    /// <summary>
    /// Soft delete by setting IsActive to false instead of hard delete
    /// </summary>
    public async Task<bool> SoftDeleteAsync(int id)
    {
        try
        {
            var savedSearch = await GetByIdAsync(id);
            if (savedSearch == null) return false;

            savedSearch.IsActive = false;
            await SaveChangesAsync();
            _logger.LogInformation("Soft deleted saved search {SearchId}", id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting saved search {SearchId}", id);
            throw;
        }
    }

    public async Task<List<SavedSearch>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return new List<SavedSearch>();
        }

        try
        {
            // Convert AspNetUserId to internal User.Id
            var internalUserId = await _userService.GetUserIdAsync(userId);
            return await FindAsync(s => s.UserId == internalUserId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting saved searches for user {UserId}", userId);
            return new List<SavedSearch>(); // Return empty list instead of throwing
        }
    }

    // Specialized methods specific to saved searches
    public async Task<PagedResult<SavedSearch>> GetUserSavedSearchesAsync(string userId, int page = 1, int pageSize = 10, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return new PagedResult<SavedSearch>
            {
                Items = new List<SavedSearch>(),
                TotalCount = 0,
                Page = page,
                PageSize = pageSize,
                TotalPages = 0
            };
        }

        try
        {
            // Convert AspNetUserId to internal User.Id
            var internalUserId = await _userService.GetUserIdAsync(userId);

            var query = _dbSet
                .Where(s => s.UserId == internalUserId)
                .OrderByDescending(s => s.LastExecutedDate);

            var totalCount = await query.CountAsync(cancellationToken);
            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return new PagedResult<SavedSearch>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting saved searches for user {UserId}", userId);
            return new PagedResult<SavedSearch>
            {
                Items = new List<SavedSearch>(),
                TotalCount = 0,
                Page = page,
                PageSize = pageSize,
                TotalPages = 0
            };
        }
    }

    public async Task<List<SavedSearch>> GetActiveSavedSearchesAsync()
    {
        try
        {
            return await FindAsync(s => s.IsActive && s.NotificationEnabled);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active saved searches");
            throw;
        }
    }
}
