using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace SailNexus.Services.Testing;

/// <summary>
/// Re-applies an entity's EF model seed data (<c>HasData</c>) to a database
/// whose rows were wiped by the E2E reset. Migrations normally insert those
/// rows once; after <c>TruncateAllDataAsync</c> nothing else brings them
/// back, and FK-bearing content (atlas topics → pillars, codex entries →
/// topics) needs the very same ids the migration assigned.
/// </summary>
public static class EfModelSeedApplier
{
    /// <summary>
    /// Inserts every seed row of <typeparamref name="TEntity"/> that is
    /// missing by primary key, preserving the seeded key values (identity
    /// insert on SQL Server). Returns the number of rows inserted.
    /// </summary>
    public static async Task<int> ApplyMissingAsync<TEntity>(DbContext ctx, CancellationToken ct)
        where TEntity : class, new()
    {
        // HasData rows live only on the design-time model; the runtime
        // (read-optimized) model throws on GetSeedData().
        var entityType = ctx.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"{typeof(TEntity).Name} is not part of the model");
        var key = entityType.FindPrimaryKey()
            ?? throw new InvalidOperationException($"{typeof(TEntity).Name} has no primary key");
        var keyProperty = key.Properties.Single();
        var properties = entityType.GetProperties()
            .Where(p => p.PropertyInfo is { CanWrite: true })
            .ToList();

        var existingKeys = new HashSet<object>(
            (await ctx.Set<TEntity>().AsNoTracking().ToListAsync(ct))
                .Select(e => keyProperty.PropertyInfo!.GetValue(e)!));

        var missing = new List<TEntity>();
        foreach (var row in entityType.GetSeedData())
        {
            if (!row.TryGetValue(keyProperty.Name, out var keyValue) || keyValue is null || existingKeys.Contains(keyValue))
                continue;
            var entity = new TEntity();
            foreach (var property in properties)
            {
                if (row.TryGetValue(property.Name, out var value))
                    property.PropertyInfo!.SetValue(entity, value);
            }
            missing.Add(entity);
        }
        if (missing.Count == 0) return 0;

        var identityInsert = ctx.Database.IsSqlServer();
        if (!identityInsert)
        {
            ctx.Set<TEntity>().AddRange(missing);
            await ctx.SaveChangesAsync(ct);
            ctx.ChangeTracker.Clear();
            return missing.Count;
        }

        var table = entityType.GetTableName()!;
        var schema = entityType.GetSchema() ?? "dbo";
        // The context runs SqlServerRetryingExecutionStrategy, which only
        // allows user transactions inside a retriable unit. IDENTITY_INSERT
        // is session-scoped, so ON / insert / OFF must share the connection
        // the transaction pins.
        var strategy = ctx.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await ctx.Database.BeginTransactionAsync(ct);
            await ctx.Database.ExecuteSqlRawAsync($"SET IDENTITY_INSERT [{schema}].[{table}] ON", ct);
            ctx.Set<TEntity>().AddRange(missing);
            await ctx.SaveChangesAsync(ct);
            await ctx.Database.ExecuteSqlRawAsync($"SET IDENTITY_INSERT [{schema}].[{table}] OFF", ct);
            await tx.CommitAsync(ct);
        });
        ctx.ChangeTracker.Clear();
        return missing.Count;
    }
}
