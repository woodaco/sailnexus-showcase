using SailNexus.Models.Common;

namespace SailNexus.Repositories.Abstract;

public interface IUserPreferencesRepository : IGenericRepository<UserPreferences>
{
    Task<UserPreferences?> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
}
