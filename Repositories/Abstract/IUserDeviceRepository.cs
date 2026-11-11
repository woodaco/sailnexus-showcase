using SailNexus.Models.Notifications;

namespace SailNexus.Repositories.Abstract;

public interface IUserDeviceRepository : IGenericRepository<UserDeviceEntity>
{
    // Specialized methods for user device operations
    Task<UserDeviceEntity?> GetUserDeviceAsync(string userId, string deviceId, CancellationToken cancellationToken = default);
    Task<List<UserDeviceEntity>> GetUserDevicesAsync(string userId, CancellationToken cancellationToken = default);
    Task<UserDeviceEntity> CreateUserDeviceAsync(UserDeviceEntity device, CancellationToken cancellationToken = default);
    Task<UserDeviceEntity> UpdateUserDeviceAsync(UserDeviceEntity device, CancellationToken cancellationToken = default);
    Task<List<UserDeviceEntity>> GetInactiveUserDevicesAsync(string userId, int daysInactive, CancellationToken cancellationToken = default);
    Task<List<UserDeviceEntity>> GetAllInactiveUserDevicesAsync(int daysInactive, CancellationToken cancellationToken = default);
    Task<int> GetTotalDeviceCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetActiveDeviceCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetDevicesLastXDaysAsync(int days, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetDevicesByTypeAsync(CancellationToken cancellationToken = default);
    Task<int> GetNewDevicesLastXDaysAsync(int days, CancellationToken cancellationToken = default);
    Task<int> GetInactiveDeviceCountAsync(CancellationToken cancellationToken = default);
}
