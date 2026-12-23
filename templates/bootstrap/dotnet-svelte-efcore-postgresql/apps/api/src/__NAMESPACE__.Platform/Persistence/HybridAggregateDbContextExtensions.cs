using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// Loads, stages, and erases hybrid aggregates through the single product context on PostgreSQL:
/// a load queries the mapped identity column and restores state from the jsonb payload; a guard
/// load acquires a row-level <c>FOR SHARE</c> lock inside the ambient transaction; a stage
/// serializes into the payload and syncs mapped scalar columns while PostgreSQL <c>xmin</c>
/// carries optimistic concurrency; an erase deletes by the mapped tenant column without saving.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document</follows>
public static class HybridAggregateDbContextExtensions
{
    /// <summary>Loads one aggregate by its identity for writing, restoring its state from the payload.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <typeparam name="TId">The identity type of the aggregate.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="id">The identity of the aggregate.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The tracked aggregate attached for update, or null when no row carries the identity.</returns>
    public static Task<T?> LoadForWriteAsync<T, TId>(
        this DbContext dbContext,
        TId id,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var entityType = HybridAggregateSupport.EntityTypeOf<T>(dbContext);
        var predicate = HybridAggregateSupport.BuildPredicate<T>(entityType, ("Id", (object?)id, typeof(TId)), tenant: null);

        return HybridAggregateSupport.LoadTrackedAsync(dbContext, predicate, cancellationToken);
    }

    /// <summary>Loads one aggregate by its boxed identity for writing.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="id">The boxed identity of the aggregate.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The tracked aggregate attached for update, or null when no row carries the identity.</returns>
    public static Task<T?> LoadForWriteAsync<T>(
        this DbContext dbContext,
        object id,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(id);

        return LoadForWriteAsync<T, object>(dbContext, id, cancellationToken);
    }

    /// <summary>Loads one aggregate by its identity inside one tenant for writing, restoring its state from the payload.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <typeparam name="TTenantId">The tenant identity type.</typeparam>
    /// <typeparam name="TId">The identity type of the aggregate.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="tenantId">The identity of the tenant the aggregate belongs to.</param>
    /// <param name="id">The identity of the aggregate.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The tracked aggregate attached for update, or null when no row carries the identity inside the tenant.</returns>
    public static Task<T?> LoadForWriteAsync<T, TTenantId, TId>(
        this DbContext dbContext,
        TTenantId tenantId,
        TId id,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var entityType = HybridAggregateSupport.EntityTypeOf<T>(dbContext);
        var tenantProperty = HybridAggregateSupport.TenantPropertyOf(entityType, typeof(TTenantId));
        (string Name, object? Value, Type ValueType)? tenant = tenantProperty is null
            ? null
            : (tenantProperty.Name, (object?)tenantId, typeof(TTenantId));
        var predicate = HybridAggregateSupport.BuildPredicate<T>(entityType, ("Id", (object?)id, typeof(TId)), tenant);

        return HybridAggregateSupport.LoadTrackedAsync(dbContext, predicate, cancellationToken);
    }

    /// <summary>Loads one aggregate by its boxed tenant identity and boxed identity for writing.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="tenantId">The boxed identity of the tenant the aggregate belongs to.</param>
    /// <param name="id">The boxed identity of the aggregate.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The tracked aggregate attached for update, or null when no row carries the identity inside the tenant.</returns>
    public static Task<T?> LoadForWriteAsync<T>(
        this DbContext dbContext,
        object tenantId,
        object id,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(id);

        return LoadForWriteAsync<T, object, object>(dbContext, tenantId, id, cancellationToken);
    }

    /// <summary>Loads one aggregate for a guard read: takes a shared row lock inside the ambient transaction, then loads it for writing.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <typeparam name="TId">The identity type of the aggregate.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="id">The identity of the aggregate.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The tracked aggregate attached for update, or null when no row carries the identity.</returns>
    public static async Task<T?> LoadForGuardAsync<T, TId>(
        this DbContext dbContext,
        TId id,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var entityType = HybridAggregateSupport.EntityTypeOf<T>(dbContext);
        var tableName = entityType.GetTableName()
            ?? throw new InvalidOperationException($"The aggregate '{typeof(T).Name}' maps no table to lock.");
        var schemaName = entityType.GetSchema() ?? "public";
        var keyColumn = HybridAggregateSupport.IdPropertyOf(entityType, "Id").GetColumnName()
            ?? throw new InvalidOperationException($"The aggregate '{typeof(T).Name}' maps no identity column to lock.");
        var keyValue = HybridAggregateSupport.ConvertValue(id, typeof(TId), typeof(Guid)) as Guid?
            ?? throw new InvalidOperationException($"The aggregate '{typeof(T).Name}' identity is not a GUID column value.");

        if (dbContext.Database.CurrentTransaction is null)
        {
            await dbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        }

        var sql = string.Concat("SELECT 1 FROM \"", schemaName, "\".\"", tableName, "\" WHERE \"", keyColumn, "\" = @id FOR SHARE");
        await dbContext.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("id", keyValue)], cancellationToken).ConfigureAwait(false);

        return await LoadForWriteAsync<T, TId>(dbContext, id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Loads every aggregate of the identities for writing, restoring each state from its payload.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <typeparam name="TId">The identity type of the aggregate.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="ids">The identities to load, in order.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The loaded aggregates in identity order, skipping identities no row carries.</returns>
    public static async Task<IReadOnlyList<T>> LoadManyAsync<T, TId>(
        this DbContext dbContext,
        IReadOnlyList<TId> ids,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(ids);

        var loaded = new List<T>(ids.Count);

        foreach (var id in ids)
        {
            var aggregate = await LoadForWriteAsync<T, TId>(dbContext, id, cancellationToken)
                .ConfigureAwait(false);

            if (aggregate is not null)
            {
                loaded.Add(aggregate);
            }
        }

        return loaded;
    }

    /// <summary>Stages one aggregate for the pipeline commit: serializes it into the shadow payload and syncs mapped scalar columns.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="aggregate">The aggregate to stage.</param>
    public static void StageHybrid<T>(this DbContext dbContext, T aggregate)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(aggregate);

        var entry = dbContext.Entry(aggregate);

        if (entry.State == EntityState.Detached)
        {
            dbContext.Add(aggregate);
            entry = dbContext.Entry(aggregate);
        }

        if (entry.Metadata.FindProperty("Payload") is not null)
        {
            entry.Property("Payload").CurrentValue =
                JsonSerializer.Serialize(aggregate, HybridAggregateSupport.StoreOptions);
        }

        HybridAggregateSupport.SyncMappedColumns(aggregate, entry);

        if (entry.State == EntityState.Unchanged)
        {
            entry.State = EntityState.Modified;
        }
    }

    /// <summary>Stages the removal of one aggregate for the pipeline commit.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="aggregate">The aggregate to remove.</param>
    public static void RemoveHybrid<T>(this DbContext dbContext, T aggregate)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(aggregate);

        if (dbContext.Entry(aggregate).State == EntityState.Detached)
        {
            dbContext.Attach(aggregate);
        }

        dbContext.Remove(aggregate);
    }

    /// <summary>Erases every aggregate of one tenant by a set-based delete over the mapped tenant column inside the ambient transaction.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <typeparam name="TTenantId">The tenant identity type.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="tenantId">The identity of the tenant to erase.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The number of aggregates removed.</returns>
    public static async Task<int> EraseWorkspaceAsync<T, TTenantId>(
        this DbContext dbContext,
        TTenantId tenantId,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var entityType = HybridAggregateSupport.EntityTypeOf<T>(dbContext);
        var tenantProperty = HybridAggregateSupport.TenantPropertyOf(entityType, typeof(TTenantId))
            ?? throw new InvalidOperationException(
                $"The aggregate '{typeof(T).Name}' maps no tenant column, so a workspace erase cannot target one tenant.");

        var parameter = Expression.Parameter(typeof(T), "entity");
        var predicate = Expression.Lambda<Func<T, bool>>(
            HybridAggregateSupport.EqualToProperty(parameter, tenantProperty, tenantId, typeof(TTenantId)),
            parameter);

        return await dbContext.Set<T>()
            .Where(predicate)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Erases every aggregate of one tenant by its boxed tenant identity.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="tenantId">The boxed identity of the tenant to erase.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The number of aggregates removed.</returns>
    public static Task<int> EraseWorkspaceAsync<T>(
        this DbContext dbContext,
        object tenantId,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(tenantId);

        return EraseWorkspaceAsync<T, object>(dbContext, tenantId, cancellationToken);
    }
}
