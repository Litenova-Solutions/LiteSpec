using LiteBus.Outbox.Storage.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using __NAMESPACE__.Platform.Modules;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// The scoped EF Core context of the product: one context per command pipeline
/// and per query, holding every aggregate root this host runs and the
/// transactional outbox rows staged in the same commit. Each module registers
/// its entity configurations as model configuration actions, and the context
/// applies every registered action, the outbox mapping, and <c>snake_case</c>
/// naming to tables, columns, and indexes. The single LiteBus EF Core unit of
/// work registered by <see cref="PlatformComposition" /> commits this context
/// once per command, so no handler or repository saves changes itself.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document</follows>
/// <follows>litespec/core/backend-persistence#commit-each-command-pipeline-once</follows>
public class __NAMESPACE__DbContext : DbContext, IReadDbContext, IOutboxDbContext
{
    private readonly IReadOnlyList<Action<ModelBuilder>> _modelConfigurations;

    /// <summary>Creates the context over its options and the registered module model configurations.</summary>
    /// <param name="options">The context options, holding the provider and connection string.</param>
    /// <param name="modelConfigurations">The module model configuration actions registered at composition.</param>
    public __NAMESPACE__DbContext(
        DbContextOptions<__NAMESPACE__DbContext> options,
        IEnumerable<Action<ModelBuilder>>? modelConfigurations = null)
        : base(options)
    {
        _modelConfigurations = modelConfigurations?.ToList() ?? [];
    }

    /// <summary>The transactional outbox rows staged by the LiteBus EF Core outbox store.</summary>
    public DbSet<OutboxMessageEntity> OutboxMessages => Set<OutboxMessageEntity>();

    /// <inheritdoc />
    IQueryable<T> IReadDbContext.Set<T>() => base.Set<T>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        foreach (var configure in _modelConfigurations)
        {
            configure(modelBuilder);
        }

        modelBuilder.GetModelBuilderConfiguration(
            new EntityFrameworkCoreOutboxStoreOptions(),
            LiteBus.Storage.EntityFrameworkCore.EfCoreStorageProvider.Sqlite);
        ApplySnakeCaseNames(modelBuilder);
    }

    /// <summary>Names every table, column, and index in <c>snake_case</c> after module configurations run.</summary>
    /// <param name="modelBuilder">The model being built.</param>
    private static void ApplySnakeCaseNames(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var tableName = entityType.GetTableName() ?? entityType.ClrType.Name;
            entityType.SetTableName(ToSnakeCase(tableName));

            foreach (var property in entityType.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.GetColumnName()));
            }

            foreach (var index in entityType.GetIndexes())
            {
                index.SetDatabaseName(ToSnakeCase(index.GetDatabaseName() ?? index.GetName() ?? string.Empty));
            }
        }
    }

    /// <summary>Converts one PascalCase or camelCase name to <c>snake_case</c>.</summary>
    /// <param name="name">The name to convert.</param>
    /// <returns>The <c>snake_case</c> form of the name.</returns>
    private static string ToSnakeCase(string name)
    {
        if (name.Length == 0)
        {
            return name;
        }

        var builder = new System.Text.StringBuilder();

        for (var index = 0; index < name.Length; index++)
        {
            var current = name[index];

            if (char.IsUpper(current))
            {
                if (index > 0
                    && (char.IsLower(name[index - 1]) || char.IsDigit(name[index - 1])
                        || (index + 1 < name.Length && char.IsLower(name[index + 1]))))
                {
                    builder.Append('_');
                }

                builder.Append(char.ToLowerInvariant(current));
            }
            else
            {
                builder.Append(current);
            }
        }

        return builder.ToString();
    }
}
