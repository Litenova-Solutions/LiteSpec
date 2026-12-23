using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// Maps each aggregate root as a hybrid document: a shadow payload column carries the aggregate
/// state as JSON through <see cref="StoreJson" />, beside mapped scalar columns for the identity
/// and the indexed fields, so queries filter on columns while the payload restores the remaining
/// state. The generated entity configurations call these extensions; handlers never save changes
/// themselves, so staging only prepares the tracked entry the pipeline commit writes once.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document</follows>
public static class HybridAggregateMappingExtensions
{
    /// <summary>Maps the aggregate to its table and adds the shadow payload column.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="builder">The entity type builder of the aggregate.</param>
    /// <param name="tableName">The table name in snake_case.</param>
    /// <param name="schemaName">The schema name, or null for the default schema.</param>
    /// <param name="payloadColumnType">The payload column type; TEXT on SQLite and jsonb on PostgreSQL.</param>
    /// <returns>The builder, for chaining.</returns>
    public static EntityTypeBuilder<T> MapHybridAggregate<T>(
        this EntityTypeBuilder<T> builder,
        string tableName,
        string? schemaName = null,
        string payloadColumnType = "TEXT")
        where T : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        ArgumentException.ThrowIfNullOrWhiteSpace(payloadColumnType);

        if (!string.IsNullOrWhiteSpace(schemaName))
        {
            builder.ToTable(tableName, schemaName);
        }
        else
        {
            builder.ToTable(tableName);
        }

        builder.Property<string>("Payload")
            .HasColumnName("payload")
            .HasColumnType(payloadColumnType)
            .IsRequired();

        return builder;
    }

    /// <summary>Ignores every CLR property of the aggregate that no configuration line maps explicitly, so only
    /// the explicitly mapped scalar columns and the shadow payload persist as columns; the generated
    /// configuration then maps the identity, the indexed fields, and the state explicitly. A property the
    /// conventions discovered alone counts as unmapped, because the property discovery convention runs
    /// before the configuration body and would otherwise leave every property mapped.</summary>
    /// <typeparam name="T">The aggregate root type.</typeparam>
    /// <param name="builder">The entity type builder of the aggregate.</param>
    public static void IgnoreUnmappedProperties<T>(this EntityTypeBuilder<T> builder)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(builder);

        foreach (var property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            var mapped = builder.Metadata.FindProperty(property.Name);

            if (mapped is null || ((IConventionPropertyBase)mapped).GetConfigurationSource() == ConfigurationSource.Convention)
            {
                builder.Ignore(property.Name);
            }
        }
    }
}
