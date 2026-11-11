using SailNexus.Models;

namespace SailNexus.Services;

/// <summary>
/// Simple service for User lookup and creation - follows the pattern from ProjectTeamPlus
/// where we have separate Identity and main databases with no cross-database FK constraints
/// </summary>
public interface IUserService
{
    Task<User> GetOrCreateUserAsync(string aspNetUserId, CancellationToken cancellationToken = default);

    Task<int> GetUserIdAsync(string aspNetUserId, CancellationToken cancellationToken = default);

    Task<User?> GetUserAsync(string aspNetUserId, CancellationToken cancellationToken = default);

    Task<string> GetAspNetUserIdAsync(int userId, CancellationToken cancellationToken = default);
}
