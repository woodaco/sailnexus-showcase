using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Repositories.Abstract;
using System.Linq.Expressions;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Generic repository implementation providing CRUD operations and advanced querying
/// This serves as the base implementation for all entity repositories
/// </summary>
/// <typeparam name="T">The entity type</typeparam>
public class GenericRepository<T> : IGenericRepository<T> where T : class
{
    protected readonly SailboatNexusContext _context;
    protected readonly DbSet<T> _dbSet;

    public GenericRepository(SailboatNexusContext context)
    {
        _context = context;
        _dbSet = context.Set<T>();
    }

    // CORE CRUD OPERATIONS

    public virtual async Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet.FindAsync(id, cancellationToken);
    }

    // CancellationToken intentionally omitted: C# requires `params` to be the last parameter,
    // so this overload can't accept a token. Callers needing cancellation should use the
    // sibling overload that takes a CancellationToken.
    public virtual async Task<T?> GetByIdAsync(int id, params Expression<Func<T, object>>[] includes)
    {
        IQueryable<T> query = _dbSet;

        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.FirstOrDefaultAsync(GetIdPredicate(id), CancellationToken.None);
    }

    public virtual async Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.ToListAsync(cancellationToken);
    }

    // CancellationToken intentionally omitted: C# `params` must be last. See sibling overload.
    public virtual async Task<List<T>> GetAllAsync(params Expression<Func<T, object>>[] includes)
    {
        IQueryable<T> query = _dbSet;

        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.ToListAsync(CancellationToken.None);
    }

    public virtual IQueryable<T> GetQueryable()
    {
        return _dbSet.AsQueryable();
    }

    public virtual async Task<T> AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        await _dbSet.AddAsync(entity, cancellationToken);
        await SaveChangesAsync(cancellationToken);
        return entity;
    }

    public virtual async Task<T> UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        // Check if entity is already tracked to avoid "cannot be tracked because another instance" errors
        var entry = _context.Entry(entity);
        if (entry.State == EntityState.Detached)
        {
            _dbSet.Update(entity);
        }
        else
        {
            // Entity is already tracked, just mark as modified if not already
            if (entry.State != EntityState.Modified && entry.State != EntityState.Added)
            {
                entry.State = EntityState.Modified;
            }
        }
        await SaveChangesAsync(cancellationToken);
        return entity;
    }

    public virtual async Task DeleteAsync(T entity, CancellationToken cancellationToken = default)
    {
        _dbSet.Remove(entity);
        await SaveChangesAsync(cancellationToken);
    }

    public virtual async Task DeleteByIdAsync(int id)
    {
        var entity = await GetByIdAsync(id);
        if (entity != null)
        {
            await DeleteAsync(entity);
        }
    }

    // ADVANCED QUERYING

    public virtual async Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(predicate).ToListAsync(cancellationToken);
    }

    // CancellationToken intentionally omitted: C# `params` must be last. See sibling overload.
    public virtual async Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate, params Expression<Func<T, object>>[] includes)
    {
        IQueryable<T> query = _dbSet.Where(predicate);

        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.ToListAsync(CancellationToken.None);
    }

    public virtual async Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
    {
        return await _dbSet.FirstOrDefaultAsync(predicate, cancellationToken);
    }

    // CancellationToken intentionally omitted: C# `params` must be last. See sibling overload.
    public virtual async Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, params Expression<Func<T, object>>[] includes)
    {
        IQueryable<T> query = _dbSet;

        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.FirstOrDefaultAsync(predicate, CancellationToken.None);
    }

    public virtual async Task<int> CountAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
    {
        return await _dbSet.CountAsync(predicate, cancellationToken);
    }

    public virtual async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.CountAsync(cancellationToken);
    }

    public virtual async Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AnyAsync(predicate, cancellationToken);
    }

    // PAGINATION AND SORTING

    public virtual async Task<(List<T> Items, int TotalCount, int TotalPages)> GetPagedAsync<TKey>(
        int pageNumber,
        int pageSize,
        Expression<Func<T, TKey>> orderBy,
        bool ascending = true, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.AsQueryable();

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

        if (ascending)
        {
            query = query.OrderBy(orderBy);
        }
        else
        {
            query = query.OrderByDescending(orderBy);
        }

        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount, totalPages);
    }

    public virtual async Task<(List<T> Items, int TotalCount, int TotalPages)> GetPagedAsync<TKey>(
        Expression<Func<T, bool>> predicate,
        int pageNumber,
        int pageSize,
        Expression<Func<T, TKey>> orderBy,
        bool ascending = true, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.Where(predicate);

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

        if (ascending)
        {
            query = query.OrderBy(orderBy);
        }
        else
        {
            query = query.OrderByDescending(orderBy);
        }

        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount, totalPages);
    }

    // BULK OPERATIONS

    public virtual async Task AddRangeAsync(IEnumerable<T> entities)
    {
        await _dbSet.AddRangeAsync(entities);
        await SaveChangesAsync();
    }

    public virtual async Task UpdateRangeAsync(IEnumerable<T> entities)
    {
        _dbSet.UpdateRange(entities);
        await SaveChangesAsync();
    }

    public virtual async Task DeleteRangeAsync(IEnumerable<T> entities)
    {
        _dbSet.RemoveRange(entities);
        await SaveChangesAsync();
    }

    public virtual async Task DeleteWhereAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
    {
        var entities = await _dbSet.Where(predicate).ToListAsync(cancellationToken);
        if (entities.Any())
        {
            _dbSet.RemoveRange(entities);
            await SaveChangesAsync();
        }
    }

    // AGGREGATION OPERATIONS

    public virtual async Task<TResult?> MaxAsync<TResult>(Expression<Func<T, TResult>> selector, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Select(selector).DefaultIfEmpty().MaxAsync(cancellationToken);
    }

    public virtual async Task<TResult?> MinAsync<TResult>(Expression<Func<T, TResult>> selector, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Select(selector).DefaultIfEmpty().MinAsync(cancellationToken);
    }

    public virtual async Task<double> AverageAsync(Expression<Func<T, int>> selector, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Select(selector).DefaultIfEmpty().AverageAsync(cancellationToken);
    }

    public virtual async Task<decimal> AverageAsync(Expression<Func<T, decimal>> selector, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Select(selector).DefaultIfEmpty().AverageAsync(cancellationToken);
    }

    public virtual async Task<int> SumAsync(Expression<Func<T, int>> selector, CancellationToken cancellationToken = default)
    {
        return await _dbSet.SumAsync(selector, cancellationToken);
    }

    public virtual async Task<decimal> SumAsync(Expression<Func<T, decimal>> selector, CancellationToken cancellationToken = default)
    {
        return await _dbSet.SumAsync(selector, cancellationToken);
    }

    // SPECIALIZED OPERATIONS

    public virtual async Task<List<T>> FromSqlAsync(string sql, params object[] parameters)
    {
        return await _dbSet.FromSqlRaw(sql, parameters).ToListAsync();
    }

    public virtual async Task<List<T>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        if (!idList.Any())
            return new List<T>();

        return await _dbSet.Where(GetIdInPredicate(idList)).ToListAsync(cancellationToken);
    }

    public virtual async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AnyAsync(GetIdPredicate(id), cancellationToken);
    }

    public virtual async Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AnyAsync(predicate, cancellationToken);
    }

    // TRANSACTION SUPPORT

    /// <summary>
    /// Tracks an entity for addition without saving immediately.
    /// Use this when you need to add an entity within a transaction where
    /// SaveChangesAsync will be called later by the caller.
    /// </summary>
    public virtual async Task<T> TrackAsync(T entity)
    {
        await _dbSet.AddAsync(entity);
        return entity;
    }

    /// <summary>
    /// Tracks multiple entities for addition without saving immediately.
    /// Use this when you need to add entities within a transaction where
    /// SaveChangesAsync will be called later by the caller.
    /// </summary>
    public virtual async Task TrackRangeAsync(IEnumerable<T> entities)
    {
        await _dbSet.AddRangeAsync(entities);
    }

    public virtual async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    // HELPER METHODS

    /// <summary>
    /// Creates a predicate to find an entity by ID
    /// This method must be overridden in derived classes if the entity doesn't have an 'Id' property
    /// </summary>
    protected virtual Expression<Func<T, bool>> GetIdPredicate(int id)
    {
        var parameter = Expression.Parameter(typeof(T), "x");
        var property = Expression.Property(parameter, "Id");
        var constant = Expression.Constant(id);
        var equal = Expression.Equal(property, constant);
        return Expression.Lambda<Func<T, bool>>(equal, parameter);
    }

    /// <summary>
    /// Creates a predicate to find entities by multiple IDs
    /// This method must be overridden in derived classes if the entity doesn't have an 'Id' property
    /// </summary>
    protected virtual Expression<Func<T, bool>> GetIdInPredicate(List<int> ids)
    {
        var parameter = Expression.Parameter(typeof(T), "x");
        var property = Expression.Property(parameter, "Id");
        var constant = Expression.Constant(ids);
        var containsMethod = typeof(List<int>).GetMethod("Contains", new[] { typeof(int) });
        var contains = Expression.Call(constant, containsMethod!, property);
        return Expression.Lambda<Func<T, bool>>(contains, parameter);
    }
}
