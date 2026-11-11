using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Notifications;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class UserDeviceRepository : GenericRepository<UserDeviceEntity>, IUserDeviceRepository
{
    public UserDeviceRepository(SailboatNexusContext context) : base(context)
    {
    }

    public async Task<UserDeviceEntity?> GetUserDeviceAsync(string userId, string deviceId, CancellationToken cancellationToken = default)
    {
        return await _dbSet.FirstOrDefaultAsync(d => d.UserId == userId && d.DeviceId == deviceId, cancellationToken);
    }

    public async Task<List<UserDeviceEntity>> GetUserDevicesAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(d => d.UserId == userId && d.IsActive).ToListAsync(cancellationToken);
    }

    public async Task<UserDeviceEntity> CreateUserDeviceAsync(UserDeviceEntity device, CancellationToken cancellationToken = default)
    {
        _dbSet.Add(device);
        await _context.SaveChangesAsync(cancellationToken);
        return device;
    }

    public async Task<UserDeviceEntity> UpdateUserDeviceAsync(UserDeviceEntity device, CancellationToken cancellationToken = default)
    {
        _context.Entry(device).State = EntityState.Modified;
        await _context.SaveChangesAsync(cancellationToken);
        return device;
    }

    public async Task<List<UserDeviceEntity>> GetInactiveUserDevicesAsync(string userId, int daysInactive, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-daysInactive);
        return await _dbSet
            .Where(d => d.UserId == userId && d.IsActive && d.LastSeen < cutoffDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<UserDeviceEntity>> GetAllInactiveUserDevicesAsync(int daysInactive, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-daysInactive);
        return await _dbSet
            .Where(d => d.IsActive && d.LastSeen < cutoffDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetTotalDeviceCountAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.CountAsync(cancellationToken);
    }

    public async Task<int> GetActiveDeviceCountAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.CountAsync(d => d.IsActive, cancellationToken);
    }

    public async Task<int> GetDevicesLastXDaysAsync(int days, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-days);
        return await _dbSet.CountAsync(d => d.LastSeen >= cutoffDate, cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetDevicesByTypeAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(d => d.IsActive)
            .GroupBy(d => d.DeviceType)
            .Select(g => new { DeviceType = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.DeviceType, x => x.Count, cancellationToken);
    }

    public async Task<int> GetNewDevicesLastXDaysAsync(int days, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-days);
        return await _dbSet.CountAsync(d => d.CreatedAt >= cutoffDate, cancellationToken);
    }

    public async Task<int> GetInactiveDeviceCountAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.CountAsync(d => !d.IsActive, cancellationToken);
    }

}
