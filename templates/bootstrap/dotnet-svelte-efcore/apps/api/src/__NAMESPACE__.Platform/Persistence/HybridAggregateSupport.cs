using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// Metadata, predicate, payload hydration, and column synchronization helpers backing
/// <see cref="HybridAggregateDbContextExtensions" />.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document</follows>
internal static class HybridAggregateSupport
{
    /// <summary>The reflection handle of the generic <c>EF.Property</c> accessor, for shadow property predicates.</summary>
    private static readonly MethodInfo EfPropertyMethod = typeof(EF)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(method => method.Name == nameof(EF.Property)
            && method.IsGenericMethodDefinition
            && method.GetParameters().Length == 2);

    /// <summary>The tenant property names a tenant-scoped aggregate maps, in preference order.</summary>
    private static readonly string[] TenantPropertyNames =
    [
        "TenantId",
        "WorkspaceId",
        "Tenant",
        "Workspace",
    ];

    /// <summary>The store serializer options shared by every payload read and write.</summary>
    internal static readonly JsonSerializerOptions StoreOptions = CreateStoreOptions();

    /// <summary>Builds the store serializer options once.</summary>
    /// <returns>The configured options.</returns>
    private static JsonSerializerOptions CreateStoreOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        StoreJson.Configure(options);
        return options;
    }

    /// <summary>Finds the mapped entity type of one aggregate, failing loud when the model holds none.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <returns>The entity type of the aggregate.</returns>
    internal static IReadOnlyEntityType EntityTypeOf<T>(DbContext dbContext)
        where T : class =>
        dbContext.Model.FindEntityType(typeof(T))
        ?? throw new InvalidOperationException(
            $"The aggregate '{typeof(T).Name}' is not part of the model of '{dbContext.GetType().Name}'.");

    /// <summary>Finds the identity property of an aggregate: the named property, else the single primary key property.</summary>
    /// <param name="entityType">The entity type of the aggregate.</param>
    /// <param name="name">The identity property name.</param>
    /// <returns>The identity property.</returns>
    internal static IReadOnlyProperty IdPropertyOf(IReadOnlyEntityType entityType, string name)
    {
        var byName = entityType.FindProperty(name);
        if (byName is not null)
        {
            return byName;
        }

        var key = entityType.FindPrimaryKey();
        if (key is { Properties.Count: 1 })
        {
            return key.Properties[0];
        }

        throw new InvalidOperationException(
            $"The aggregate '{entityType.ClrType.Name}' maps no identity property named '{name}'.");
    }

    /// <summary>Finds the mapped tenant property of an aggregate.</summary>
    /// <param name="entityType">The entity type of the aggregate.</param>
    /// <param name="tenantType">The tenant identity type.</param>
    /// <returns>The tenant property, or null when the aggregate maps none.</returns>
    internal static IReadOnlyProperty? TenantPropertyOf(IReadOnlyEntityType entityType, Type tenantType)
    {
        foreach (var name in TenantPropertyNames)
        {
            if (entityType.FindProperty(name) is { } property)
            {
                return property;
            }
        }

        return entityType.GetProperties().FirstOrDefault(property =>
            property.ClrType == tenantType
            && (property.Name.Contains("Tenant", StringComparison.OrdinalIgnoreCase)
                || property.Name.Contains("Workspace", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Builds the load predicate over the identity property and optional tenant property.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="entityType">The entity type of the aggregate.</param>
    /// <param name="identity">The identity property name, value, and value type.</param>
    /// <param name="tenant">The tenant property name, value, and value type, or null.</param>
    /// <returns>The predicate expression.</returns>
    internal static Expression<Func<T, bool>> BuildPredicate<T>(
        IReadOnlyEntityType entityType,
        (string Name, object? Value, Type ValueType) identity,
        (string Name, object? Value, Type ValueType)? tenant)
        where T : class
    {
        var parameter = Expression.Parameter(typeof(T), "entity");
        Expression body = EqualToProperty(parameter, IdPropertyOf(entityType, identity.Name), identity.Value, identity.ValueType);

        if (tenant is { } scope && entityType.FindProperty(scope.Name) is { } tenantProperty)
        {
            body = Expression.AndAlso(body, EqualToProperty(parameter, tenantProperty, scope.Value, scope.ValueType));
        }

        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    /// <summary>Builds an equality comparison over one mapped property.</summary>
    /// <param name="parameter">The entity parameter of the predicate.</param>
    /// <param name="property">The mapped property to compare.</param>
    /// <param name="value">The value to compare with.</param>
    /// <param name="valueType">The type of the value.</param>
    /// <returns>The equality expression.</returns>
    internal static BinaryExpression EqualToProperty(
        ParameterExpression parameter,
        IReadOnlyProperty property,
        object? value,
        Type valueType)
    {
        Expression access = property.PropertyInfo is { } info
            ? Expression.Property(parameter, info)
            : Expression.Call(
                EfPropertyMethod.MakeGenericMethod(property.ClrType),
                Expression.Convert(parameter, typeof(object)),
                Expression.Constant(property.Name));

        return Expression.Equal(access, Expression.Constant(ConvertValue(value, valueType, property.ClrType), property.ClrType));
    }

    /// <summary>Converts one identity or tenant value to the CLR type a mapped property carries.</summary>
    /// <param name="value">The value to convert.</param>
    /// <param name="valueType">The type of the value.</param>
    /// <param name="targetType">The CLR type of the mapped property.</param>
    /// <returns>The converted value.</returns>
    internal static object? ConvertValue(object? value, Type valueType, Type targetType)
    {
        if (value is null)
        {
            return targetType.IsValueType ? Activator.CreateInstance(targetType) : null;
        }

        if (targetType.IsAssignableFrom(valueType))
        {
            return value;
        }

        if (targetType == typeof(Guid))
        {
            if (value is ITypedId typed)
            {
                return typed.Value;
            }

            if (valueType.GetProperty("Value", BindingFlags.Public | BindingFlags.Instance)?.GetValue(value) is Guid guid)
            {
                return guid;
            }
        }

        if (value is Guid guidValue)
        {
            var from = targetType.GetMethod("From", BindingFlags.Public | BindingFlags.Static, null, [typeof(Guid)], null);
            if (from is not null && targetType.IsAssignableFrom(from.ReturnType))
            {
                return from.Invoke(null, [guidValue]);
            }

            var constructor = targetType.GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, [typeof(Guid)], null);
            if (constructor is not null)
            {
                return constructor.Invoke([guidValue]);
            }
        }

        return Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }

    /// <summary>Queries one tracked aggregate by the load predicate and restores it from its payload.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="predicate">The identity predicate.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The restored aggregate attached for update, or null when no row matches.</returns>
    internal static async Task<T?> LoadTrackedAsync<T>(
        DbContext dbContext,
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken)
        where T : class
    {
        var tracked = await dbContext.Set<T>().FirstOrDefaultAsync(predicate, cancellationToken).ConfigureAwait(false);
        return tracked is null ? null : RestoreFromPayload(dbContext, tracked);
    }

    /// <summary>Restores one tracked aggregate from its shadow payload and preserves its stored Version concurrency token.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="dbContext">The product context.</param>
    /// <param name="tracked">The column-materialized tracked aggregate.</param>
    /// <returns>The restored aggregate attached for update.</returns>
    private static T RestoreFromPayload<T>(DbContext dbContext, T tracked)
        where T : class
    {
        var entry = dbContext.Entry(tracked);
        if (entry.Metadata.FindProperty("Payload") is null
            || entry.Property("Payload").CurrentValue is not string payload
            || string.IsNullOrWhiteSpace(payload))
        {
            return tracked;
        }

        var restored = JsonSerializer.Deserialize<T>(payload, StoreOptions);
        if (restored is null)
        {
            return tracked;
        }

        var version = entry.Metadata.FindProperty("Version");
        var storedVersion = version is null ? null : entry.Property("Version").CurrentValue;
        entry.State = EntityState.Detached;
        var attached = dbContext.Attach(restored);
        if (version is not null)
        {
            attached.Property("Version").CurrentValue = storedVersion;
            attached.Property("Version").OriginalValue = storedVersion;
        }

        return restored;
    }

    /// <summary>Syncs every mapped CLR column of the entry from the aggregate properties.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="aggregate">The staged aggregate.</param>
    /// <param name="entry">The tracked entry of the aggregate.</param>
    internal static void SyncMappedColumns<T>(T aggregate, EntityEntry entry)
        where T : class
    {
        foreach (var property in entry.Metadata.GetProperties())
        {
            if (property.PropertyInfo is not { } info
                || string.Equals(property.Name, "Payload", StringComparison.Ordinal)
                || string.Equals(property.Name, "Version", StringComparison.Ordinal))
            {
                continue;
            }

            entry.Property(property.Name).CurrentValue = info.GetValue(aggregate);
        }
    }

    /// <summary>Advances the version concurrency token of the entry by one when mapped.</summary>
    /// <param name="entry">The tracked entry of the aggregate.</param>
    internal static void IncrementVersion(EntityEntry entry)
    {
        var version = entry.Metadata.FindProperty("Version");
        if (version is null)
        {
            return;
        }

        var property = entry.Property("Version");
        if (property.CurrentValue is null)
        {
            return;
        }

        var next = Convert.ToUInt64(property.CurrentValue, CultureInfo.InvariantCulture) + 1UL;
        property.CurrentValue = Convert.ChangeType(next, version.ClrType, CultureInfo.InvariantCulture);
    }
}
