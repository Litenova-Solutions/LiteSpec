using System;
using LiteSpec.Model;

namespace LiteSpec.Model.Tests.Project;

/// <summary>Tests for <see cref="PersistenceDialects" /> dialect, tenancy, and index-strategy parsing.</summary>
public sealed class PersistenceDialectsTests
{
    /// <summary>EF Core dialect parsing defaults to Relational and parses hybrid-sqlite.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core dialect parser handles defaults, hybrid-sqlite, and rejects unknown values")]
    public void EfCoreDialectParsing()
    {
        Assert.Equal(EfCoreDialect.Relational, PersistenceDialects.ParseEfCore(null));
        Assert.Equal(EfCoreDialect.Relational, PersistenceDialects.ParseEfCore(""));
        Assert.Equal(EfCoreDialect.Relational, PersistenceDialects.ParseEfCore("relational"));
        Assert.Equal(EfCoreDialect.HybridSqlite, PersistenceDialects.ParseEfCore("hybrid-sqlite"));
        Assert.Throws<ArgumentException>(() => PersistenceDialects.ParseEfCore("marten-standard"));
    }

    /// <summary>Marten dialect parsing defaults to Standard and parses module-store variants.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Marten dialect parser handles defaults, module-store, and rejects unknown values")]
    public void MartenDialectParsing()
    {
        Assert.Equal(MartenDialect.Standard, PersistenceDialects.ParseMarten(null));
        Assert.Equal(MartenDialect.Standard, PersistenceDialects.ParseMarten("standard"));
        Assert.Equal(MartenDialect.Standard, PersistenceDialects.ParseMarten("marten-standard"));
        Assert.Equal(MartenDialect.ModuleStore, PersistenceDialects.ParseMarten("module-store"));
        Assert.Equal(MartenDialect.ModuleStore, PersistenceDialects.ParseMarten("marten-module-store"));
        Assert.Throws<ArgumentException>(() => PersistenceDialects.ParseMarten("hybrid-sqlite"));
    }

    /// <summary>Marten tenancy and index strategy parsers return safe defaults and reject unknown values.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Marten tenancy and index strategy parsers handle defaults and unknown values")]
    public void MartenTenancyAndIndexStrategyParsing()
    {
        Assert.Equal(MartenTenancyMode.RowLevel, PersistenceDialects.ParseMartenTenancy(null));
        Assert.Equal(MartenTenancyMode.RowLevel, PersistenceDialects.ParseMartenTenancy("row-level"));
        Assert.Equal(MartenTenancyMode.Session, PersistenceDialects.ParseMartenTenancy("session"));
        Assert.Throws<ArgumentException>(() => PersistenceDialects.ParseMartenTenancy("shared"));

        Assert.Equal(MartenIndexStrategy.Index, PersistenceDialects.ParseMartenIndexStrategy(null));
        Assert.Equal(MartenIndexStrategy.Index, PersistenceDialects.ParseMartenIndexStrategy("index"));
        Assert.Equal(MartenIndexStrategy.DuplicateField, PersistenceDialects.ParseMartenIndexStrategy("duplicate-field"));
        Assert.Throws<ArgumentException>(() => PersistenceDialects.ParseMartenIndexStrategy("btree"));
    }
}
