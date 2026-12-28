using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The closed-world resolution of a consumer project's .NET persistence pairing
///     (<c>postgresql</c> or <c>sqlite</c> + <c>litepersist</c>).
/// </summary>
internal sealed record PersistenceResolution(string Provider, string Orm)
{
    /// <summary>Gets a value indicating whether the ORM is LitePersist.</summary>
    public bool IsLitePersist => string.Equals(Orm, "litepersist", StringComparison.Ordinal);

    /// <summary>Gets a value indicating whether the database provider is PostgreSQL.</summary>
    public bool IsPostgreSql => string.Equals(Provider, "postgresql", StringComparison.Ordinal);

    /// <summary>Gets a value indicating whether the database provider is SQLite.</summary>
    public bool IsSqlite => string.Equals(Provider, "sqlite", StringComparison.Ordinal);

    /// <summary>Gets the normalized sync target dialect string (<c>litepersist</c>).</summary>
    public string Dialect => Orm;

    /// <summary>Resolves and validates the persistence binding for <paramref name="model"/> and optional <paramref name="target"/>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">Optional sync target whose declared dialect must agree with the project ORM when present.</param>
    /// <returns>The validated <see cref="PersistenceResolution"/>.</returns>
    public static PersistenceResolution Resolve(ProjectModel model, SyncTarget? target = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        return Resolve(model.Config, target);
    }

    /// <summary>Resolves and validates the persistence binding for <paramref name="config"/> and optional <paramref name="target"/>.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="target">Optional sync target whose declared dialect must agree with the project ORM when present.</param>
    /// <returns>The validated <see cref="PersistenceResolution"/>.</returns>
    /// <exception cref="InvalidOperationException">The provider/ORM pairing is not postgresql+litepersist or sqlite+litepersist, or the target dialect disagrees with litepersist.</exception>
    public static PersistenceResolution Resolve(ConsumerConfig config, SyncTarget? target = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        var provider = (string.IsNullOrWhiteSpace(config.DotnetPersistenceProvider)
            ? "postgresql"
            : config.DotnetPersistenceProvider.Trim()).ToLowerInvariant();
        var orm = (string.IsNullOrWhiteSpace(config.DotnetPersistenceOrm)
            ? "litepersist"
            : config.DotnetPersistenceOrm.Trim()).ToLowerInvariant();

        var isClosedBinding = (provider, orm) is ("postgresql" or "sqlite", "litepersist");

        if (!isClosedBinding)
        {
            throw new InvalidOperationException(
                $"Unsupported .NET persistence binding '{provider}' with '{orm}'. Allowed closed bindings: postgresql+litepersist, sqlite+litepersist.");
        }

        if (target is not null && !string.IsNullOrWhiteSpace(target.PersistenceDialect))
        {
            var rawDialect = target.PersistenceDialect.Trim().ToLowerInvariant();
            var normalizedDialect = rawDialect.StartsWith("litepersist", StringComparison.Ordinal)
                ? "litepersist"
                : rawDialect;

            if (!string.Equals(normalizedDialect, orm, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Sync target '{target.Kind}' declares persistence dialect '{target.PersistenceDialect}', which disagrees with project ORM '{orm}' (provider '{provider}').");
            }
        }

        return new PersistenceResolution(provider, orm);
    }
}
