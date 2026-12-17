using System;

namespace LiteSpec.Model;

/// <summary>Parses persistence dialect and Marten storage options from <c>sync[].persistenceDialect</c>, <c>martenTenancy</c>, and <c>indexStrategy</c>.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
public static class PersistenceDialects
{
    /// <summary>Parses the EF Core dialect value, defaulting to <see cref="EfCoreDialect.Relational" /> when omitted.</summary>
    /// <param name="value">The configured <c>persistenceDialect</c> string, or null.</param>
    /// <returns>The parsed EF Core dialect.</returns>
    /// <exception cref="ArgumentException">The value does not name a valid EF Core dialect.</exception>
    public static EfCoreDialect ParseEfCore(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || string.Equals(value, "relational", StringComparison.Ordinal))
        {
            return EfCoreDialect.Relational;
        }

        if (string.Equals(value, "hybrid-sqlite", StringComparison.Ordinal))
        {
            return EfCoreDialect.HybridSqlite;
        }

        throw new ArgumentException($"Unknown EF Core persistence dialect '{value}'. Expected 'relational' or 'hybrid-sqlite'.", nameof(value));
    }

    /// <summary>Parses the Marten dialect value, defaulting to <see cref="MartenDialect.Standard" /> when omitted.</summary>
    /// <param name="value">The configured <c>persistenceDialect</c> string, or null.</param>
    /// <returns>The parsed Marten dialect.</returns>
    /// <exception cref="ArgumentException">The value does not name a valid Marten dialect.</exception>
    public static MartenDialect ParseMarten(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || string.Equals(value, "marten-standard", StringComparison.Ordinal)
            || string.Equals(value, "standard", StringComparison.Ordinal))
        {
            return MartenDialect.Standard;
        }

        if (string.Equals(value, "marten-module-store", StringComparison.Ordinal)
            || string.Equals(value, "module-store", StringComparison.Ordinal))
        {
            return MartenDialect.ModuleStore;
        }

        throw new ArgumentException($"Unknown Marten persistence dialect '{value}'. Expected 'marten-standard' or 'marten-module-store'.", nameof(value));
    }

    /// <summary>Parses the Marten tenancy mode, defaulting to <see cref="MartenTenancyMode.RowLevel" /> when omitted.</summary>
    /// <param name="value">The configured <c>martenTenancy</c> string, or null.</param>
    /// <returns>The parsed Marten tenancy mode.</returns>
    /// <exception cref="ArgumentException">The value does not name a valid Marten tenancy mode.</exception>
    public static MartenTenancyMode ParseMartenTenancy(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || string.Equals(value, "row-level", StringComparison.Ordinal))
        {
            return MartenTenancyMode.RowLevel;
        }

        if (string.Equals(value, "session", StringComparison.Ordinal))
        {
            return MartenTenancyMode.Session;
        }

        throw new ArgumentException($"Unknown Marten tenancy mode '{value}'. Expected 'row-level' or 'session'.", nameof(value));
    }

    /// <summary>Parses the Marten index strategy, defaulting to <see cref="MartenIndexStrategy.Index" /> when omitted.</summary>
    /// <param name="value">The configured <c>indexStrategy</c> string, or null.</param>
    /// <returns>The parsed Marten index strategy.</returns>
    /// <exception cref="ArgumentException">The value does not name a valid Marten index strategy.</exception>
    public static MartenIndexStrategy ParseMartenIndexStrategy(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || string.Equals(value, "index", StringComparison.Ordinal))
        {
            return MartenIndexStrategy.Index;
        }

        if (string.Equals(value, "duplicate-field", StringComparison.Ordinal))
        {
            return MartenIndexStrategy.DuplicateField;
        }

        throw new ArgumentException($"Unknown Marten index strategy '{value}'. Expected 'index' or 'duplicate-field'.", nameof(value));
    }
}

/// <summary>The EF Core persistence dialect a consumer selects for <c>efcore-configurations</c> and <c>efcore-repositories</c> sync targets.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
public enum EfCoreDialect
{
    /// <summary>Standard relational EF Core column mapping and entity tracking.</summary>
    Relational,

    /// <summary>Hybrid SQLite aggregate storage mapping JSON payloads beside indexed scalar columns.</summary>
    HybridSqlite,
}

/// <summary>The Marten persistence dialect a consumer selects for <c>marten-configurations</c> and <c>marten-repositories</c> sync targets.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
public enum MartenDialect
{
    /// <summary>Standard per-aggregate <c>StoreOptions</c> configuration classes.</summary>
    Standard,

    /// <summary>One per-module <c>IStoreConfiguration</c> class configuring <c>IModuleDocumentStore</c>.</summary>
    ModuleStore,
}

/// <summary>The Marten tenancy mode controlling whether tenant scoping uses row-level composite indexes or session multi-tenancy.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
public enum MartenTenancyMode
{
    /// <summary>Row-level tenant isolation using explicit tenant fields and composite indexes.</summary>
    RowLevel,

    /// <summary>Marten conjoined session-level multi-tenancy (<c>MultiTenanted</c>).</summary>
    Session,
}

/// <summary>The Marten indexing strategy used for declared query indexes.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
public enum MartenIndexStrategy
{
    /// <summary>JSONB expression indexes via <c>.Index(...)</c>.</summary>
    Index,

    /// <summary>Duplicated PostgreSQL table columns via <c>.Duplicate(...)</c>.</summary>
    DuplicateField,
}
