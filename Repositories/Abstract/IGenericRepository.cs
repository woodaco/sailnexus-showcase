using System.Linq.Expressions;

namespace SailNexus.Repositories.Abstract;

public interface IGenericRepository<T> where T : class
{
    // Core CRUD

    Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<T?> GetByIdAsync(int id, params Expression<Func<T, object>>[] includes);

    Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<List<T>> GetAllAsync(params Expression<Func<T, object>>[] includes);

    IQueryable<T> GetQueryable();

    Task<T> AddAsync(T entity, CancellationToken cancellationToken = default);

    Task<T> UpdateAsync(T entity, CancellationToken cancellationToken = default);

    Task DeleteAsync(T entity, CancellationToken cancellationToken = default);

    Task DeleteByIdAsync(int id);

    // Advanced querying

    Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate, params Expression<Func<T, object>>[] includes);

    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, params Expression<Func<T, object>>[] includes);

    Task<int> CountAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    Task<int> CountAsync(CancellationToken cancellationToken = default);

    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    // Pagination

    Task<(List<T> Items, int TotalCount, int TotalPages)> GetPagedAsync<TKey>(
        int pageNumber,
        int pageSize,
        Expression<Func<T, TKey>> orderBy,
        bool ascending = true,
        CancellationToken cancellationToken = default);

    Task<(List<T> Items, int TotalCount, int TotalPages)> GetPagedAsync<TKey>(
        Expression<Func<T, bool>> predicate,
        int pageNumber,
        int pageSize,
        Expression<Func<T, TKey>> orderBy,
        bool ascending = true,
        CancellationToken cancellationToken = default);

    // Bulk operations

    Task AddRangeAsync(IEnumerable<T> entities);

    Task UpdateRangeAsync(IEnumerable<T> entities);

    Task DeleteRangeAsync(IEnumerable<T> entities);

    Task DeleteWhereAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    // Aggregation

    Task<TResult?> MaxAsync<TResult>(Expression<Func<T, TResult>> selector, CancellationToken cancellationToken = default);

    Task<TResult?> MinAsync<TResult>(Expression<Func<T, TResult>> selector, CancellationToken cancellationToken = default);

    Task<double> AverageAsync(Expression<Func<T, int>> selector, CancellationToken cancellationToken = default);

    Task<decimal> AverageAsync(Expression<Func<T, decimal>> selector, CancellationToken cancellationToken = default);

    Task<int> SumAsync(Expression<Func<T, int>> selector, CancellationToken cancellationToken = default);

    Task<decimal> SumAsync(Expression<Func<T, decimal>> selector, CancellationToken cancellationToken = default);

    // Specialized

    Task<List<T>> FromSqlAsync(string sql, params object[] parameters);

    Task<List<T>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    // Transaction support

    /// <summary>
    /// Tracks an entity for addition without saving immediately. Use this
    /// when a caller-owned transaction will flush changes later.
    /// </summary>
    Task<T> TrackAsync(T entity);

    Task TrackRangeAsync(IEnumerable<T> entities);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
