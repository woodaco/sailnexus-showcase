using System.Linq.Expressions;

namespace SailNexus.Extensions;

public static class RangeFilterExtensions
{
    public static IQueryable<T> WhereInRange<T, TKey>(
        this IQueryable<T> source,
        Expression<Func<T, TKey?>> selector,
        TKey? min,
        TKey? max)
        where TKey : struct, IComparable<TKey>
    {
        if (min is null && max is null) return source;

        var parameter = selector.Parameters[0];
        var body = selector.Body;
        Expression? predicate = null;

        if (min is not null)
        {
            var minConst = Expression.Constant(min, typeof(TKey?));
            var ge = Expression.GreaterThanOrEqual(body, minConst);
            predicate = ge;
        }

        if (max is not null)
        {
            var maxConst = Expression.Constant(max, typeof(TKey?));
            var le = Expression.LessThanOrEqual(body, maxConst);
            predicate = predicate is null ? le : Expression.AndAlso(predicate, le);
        }

        var lambda = Expression.Lambda<Func<T, bool>>(predicate!, parameter);
        return source.Where(lambda);
    }

    public static IQueryable<T> WhereInRange<T, TKey>(
        this IQueryable<T> source,
        Expression<Func<T, TKey>> selector,
        TKey? min,
        TKey? max)
        where TKey : struct, IComparable<TKey>
    {
        if (min is null && max is null) return source;

        var parameter = selector.Parameters[0];
        var body = selector.Body;
        Expression? predicate = null;

        if (min is not null)
        {
            var minConst = Expression.Constant(min.Value, typeof(TKey));
            predicate = Expression.GreaterThanOrEqual(body, minConst);
        }

        if (max is not null)
        {
            var maxConst = Expression.Constant(max.Value, typeof(TKey));
            var le = Expression.LessThanOrEqual(body, maxConst);
            predicate = predicate is null ? le : Expression.AndAlso(predicate, le);
        }

        var lambda = Expression.Lambda<Func<T, bool>>(predicate!, parameter);
        return source.Where(lambda);
    }
}
