using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models;
using SailNexus.Models.Auth;

namespace SailNexus.Services;

/// <summary>
/// Simple User service that follows the ProjectTeamPlus pattern:
/// - Identity database has AspNetUsers (authentication only)
/// - Main database has Users table with AspNetUserId column (profile data)
/// - No FK constraints between databases
/// - Simple app-level lookup: get User by AspNetUserId, create if not exists
/// </summary>
public class UserService : IUserService
{
    private readonly SailboatNexusContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public UserService(SailboatNexusContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<User> GetOrCreateUserAsync(string aspNetUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            throw new ArgumentException("AspNetUserId cannot be null or empty", nameof(aspNetUserId));
        }

        // First check if user exists in main database
        var existingUser = await _context.Users
            .FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId, cancellationToken);

        if (existingUser != null)
        {
            return existingUser;
        }

        // Get basic info from Identity database for user creation
        var identityUser = await _userManager.FindByIdAsync(aspNetUserId);
        if (identityUser == null)
        {
            throw new InvalidOperationException($"User with AspNetUserId {aspNetUserId} not found in Identity database");
        }

        // Profile data will be stored in the User entity, not ApplicationUser
        var newUser = new User
        {
            AspNetUserId = aspNetUserId,
            Email = identityUser.Email ?? string.Empty,
            DisplayName = identityUser.Email ?? $"User-{aspNetUserId[..8]}",
            FirstName = string.Empty,
            LastName = string.Empty,
            IsActive = identityUser.IsActive,
            CreatedDate = DateTime.UtcNow
        };

        try
        {
            _context.Users.Add(newUser);
            await _context.SaveChangesAsync(cancellationToken);
            return newUser;
        }
        catch (DbUpdateException ex) when (IsDuplicateKeyException(ex))
        {
            // Race condition: another request created the user between our check and insert
            // Detach the failed entity and fetch the existing one
            _context.Entry(newUser).State = EntityState.Detached;

            var concurrentlyCreatedUser = await _context.Users
                .FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId, cancellationToken);

            if (concurrentlyCreatedUser != null)
            {
                return concurrentlyCreatedUser;
            }

            // Should never happen, but rethrow if we still can't find the user
            throw new InvalidOperationException($"Failed to create or retrieve user with AspNetUserId {aspNetUserId}", ex);
        }
    }

    private static bool IsDuplicateKeyException(DbUpdateException ex)
    {
        // SQL Server duplicate key error codes
        return ex.InnerException?.Message?.Contains("duplicate key", StringComparison.OrdinalIgnoreCase) == true ||
               ex.InnerException?.Message?.Contains("IX_Users_AspNetUserId", StringComparison.OrdinalIgnoreCase) == true;
    }

    public async Task<int> GetUserIdAsync(string aspNetUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            throw new ArgumentException("AspNetUserId cannot be null or empty", nameof(aspNetUserId));
        }

        // First try to get existing user
        var user = await _context.Users
            .Where(u => u.AspNetUserId == aspNetUserId)
            .Select(u => new { u.Id })
            .FirstOrDefaultAsync(cancellationToken);

        if (user != null)
        {
            return user.Id;
        }

        // User doesn't exist, create them
        var newUser = await GetOrCreateUserAsync(aspNetUserId, cancellationToken);
        return newUser.Id;
    }

    public async Task<User?> GetUserAsync(string aspNetUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            return null;
        }

        return await _context.Users
            .FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId, cancellationToken);
    }

    public async Task<string> GetAspNetUserIdAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .Where(u => u.Id == userId)
            .Select(u => u.AspNetUserId)
            .FirstOrDefaultAsync(cancellationToken);

        return user ?? throw new InvalidOperationException($"User with Id {userId} not found");
    }
}
