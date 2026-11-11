using SailNexus.Models.Listings;
using System.Linq.Expressions;
using System.Reflection;

namespace SailNexus.Extensions;

public static class MultiValueFilterExtensions
{
    private static readonly MethodInfo StringToLower =
        typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;

    private static readonly MethodInfo StringContains =
        typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;

    public static IQueryable<T> WhereAnyMatches<T>(
        this IQueryable<T> source,
        IReadOnlyCollection<string>? values,
        Expression<Func<T, string?>> selector)
    {
        if (values is null || values.Count == 0) return source;

        var parameter = selector.Parameters[0];
        var body = selector.Body;
        Expression? predicate = null;

        foreach (var value in values)
        {
            var constant = Expression.Constant(value, typeof(string));
            var equals = Expression.Equal(body, constant);
            predicate = predicate is null ? equals : Expression.OrElse(predicate, equals);
        }

        var lambda = Expression.Lambda<Func<T, bool>>(predicate!, parameter);
        return source.Where(lambda);
    }

    public static IQueryable<T> WhereAnyMatches<T, TValue>(
        this IQueryable<T> source,
        IReadOnlyCollection<TValue>? values,
        Expression<Func<T, TValue?>> selector)
        where TValue : struct
    {
        if (values is null || values.Count == 0) return source;

        var parameter = selector.Parameters[0];
        var body = selector.Body;
        Expression? predicate = null;

        foreach (var value in values)
        {
            var constant = Expression.Constant((TValue?)value, typeof(TValue?));
            var equals = Expression.Equal(body, constant);
            predicate = predicate is null ? equals : Expression.OrElse(predicate, equals);
        }

        var lambda = Expression.Lambda<Func<T, bool>>(predicate!, parameter);
        return source.Where(lambda);
    }

    public static IQueryable<T> WhereAnyMatches<T, TValue>(
        this IQueryable<T> source,
        IReadOnlyCollection<TValue>? values,
        Expression<Func<T, TValue>> selector)
        where TValue : struct
    {
        if (values is null || values.Count == 0) return source;

        var parameter = selector.Parameters[0];
        var body = selector.Body;
        Expression? predicate = null;

        foreach (var value in values)
        {
            var constant = Expression.Constant(value, typeof(TValue));
            var equals = Expression.Equal(body, constant);
            predicate = predicate is null ? equals : Expression.OrElse(predicate, equals);
        }

        var lambda = Expression.Lambda<Func<T, bool>>(predicate!, parameter);
        return source.Where(lambda);
    }

    public static IQueryable<T> WhereAnyContainsCi<T>(
        this IQueryable<T> source,
        IReadOnlyCollection<string>? values,
        params Expression<Func<T, string?>>[] selectors)
    {
        if (values is null || values.Count == 0 || selectors.Length == 0) return source;

        var parameter = Expression.Parameter(typeof(T), "x");
        Expression? predicate = null;

        foreach (var value in values)
        {
            var lower = value.ToLowerInvariant();

            foreach (var selector in selectors)
            {
                var body = ParameterReplacer.Replace(selector.Body, selector.Parameters[0], parameter);
                var clause = BuildContainsClause(body, lower);
                predicate = predicate is null ? clause : Expression.OrElse(predicate, clause);
            }
        }

        if (predicate is null) return source;

        var lambda = Expression.Lambda<Func<T, bool>>(predicate, parameter);
        return source.Where(lambda);
    }

    public static IQueryable<BoatListing> WhereAnyContainsCiWithBoat(
        this IQueryable<BoatListing> source,
        IReadOnlyCollection<string>? values,
        Expression<Func<BoatListing, string?>> listingSelector,
        Expression<Func<Boat, string?>> boatSelector)
    {
        if (values is null || values.Count == 0) return source;

        var parameter = Expression.Parameter(typeof(BoatListing), "b");
        var boatProperty = Expression.Property(parameter, nameof(BoatListing.Boat));
        var boatNotNull = Expression.NotEqual(boatProperty, Expression.Constant(null, typeof(Boat)));
        Expression? predicate = null;

        foreach (var value in values)
        {
            var lower = value.ToLowerInvariant();

            var listingBody = ParameterReplacer.Replace(listingSelector.Body, listingSelector.Parameters[0], parameter);
            var listingClause = BuildContainsClause(listingBody, lower);

            var boatBody = ParameterReplacer.Replace(boatSelector.Body, boatSelector.Parameters[0], boatProperty);
            var boatClause = Expression.AndAlso(boatNotNull, BuildContainsClause(boatBody, lower));

            var combined = Expression.OrElse(listingClause, boatClause);
            predicate = predicate is null ? combined : Expression.OrElse(predicate, combined);
        }

        var lambda = Expression.Lambda<Func<BoatListing, bool>>(predicate!, parameter);
        return source.Where(lambda);
    }

    public static IQueryable<BoatListing> WhereAnyContainsCiBoatOnly(
        this IQueryable<BoatListing> source,
        IReadOnlyCollection<string>? values,
        Expression<Func<Boat, string?>> boatSelector)
    {
        if (values is null || values.Count == 0) return source;

        var parameter = Expression.Parameter(typeof(BoatListing), "b");
        var boatProperty = Expression.Property(parameter, nameof(BoatListing.Boat));
        var boatNotNull = Expression.NotEqual(boatProperty, Expression.Constant(null, typeof(Boat)));
        Expression? predicate = null;

        foreach (var value in values)
        {
            var lower = value.ToLowerInvariant();
            var boatBody = ParameterReplacer.Replace(boatSelector.Body, boatSelector.Parameters[0], boatProperty);
            var clause = Expression.AndAlso(boatNotNull, BuildContainsClause(boatBody, lower));
            predicate = predicate is null ? clause : Expression.OrElse(predicate, clause);
        }

        var lambda = Expression.Lambda<Func<BoatListing, bool>>(predicate!, parameter);
        return source.Where(lambda);
    }

    private static Expression BuildContainsClause(Expression propertyExpression, string lowerValue)
    {
        var notNull = Expression.NotEqual(propertyExpression, Expression.Constant(null, typeof(string)));
        var toLower = Expression.Call(propertyExpression, StringToLower);
        var contains = Expression.Call(toLower, StringContains, Expression.Constant(lowerValue));
        return Expression.AndAlso(notNull, contains);
    }

    private sealed class ParameterReplacer : ExpressionVisitor
    {
        private readonly ParameterExpression _old;
        private readonly Expression _new;

        private ParameterReplacer(ParameterExpression oldParam, Expression newExpr)
        {
            _old = oldParam;
            _new = newExpr;
        }

        public static Expression Replace(Expression expression, ParameterExpression oldParam, Expression newExpr)
            => new ParameterReplacer(oldParam, newExpr).Visit(expression);

        protected override Expression VisitParameter(ParameterExpression node)
            => node == _old ? _new : base.VisitParameter(node);
    }
}
