using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Infrastructure;

/// <summary>Tests for LS2066, optimistic concurrency on stored aggregate configurations.</summary>
public sealed class OptimisticConcurrencyAnalyzerTests
{
    /// <summary>The persistence builder surface the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        namespace Marten
        {
            public sealed class DocumentBuilder
            {
                public DocumentBuilder UseOptimisticConcurrency(bool enabled) => this;
            }
        }

        namespace Microsoft.EntityFrameworkCore
        {
            public sealed class PropertyBuilder
            {
                public PropertyBuilder IsConcurrencyToken() => this;

                public PropertyBuilder IsRowVersion() => this;
            }

            public sealed class EntityBuilder<T>
            {
                public PropertyBuilder Property<TProperty>(string name) => new();
            }

            public interface IEntityTypeConfiguration<T>
            {
            }
        }

        namespace Claimwick.Spending.Platform.Persistence
        {
            public static class HybridAggregateMappingExtensions
            {
                public static Microsoft.EntityFrameworkCore.EntityBuilder<T> MapHybridAggregate<T>(
                    this Microsoft.EntityFrameworkCore.EntityBuilder<T> builder,
                    string tableName,
                    string? schemaName = null,
                    string payloadColumnType = "jsonb") => builder;
            }
        }
        """;

    /// <summary>The expense aggregate the test sources configure, declared in one file of each project.</summary>
    private const string Expense = """
        namespace Claimwick.Spending.Domain.Expenses
        {
            public sealed class Expense
            {
                public int Version { get; set; }
            }
        }
        """;

    /// <summary>LS2066 reports a Marten store configuration without UseOptimisticConcurrency.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 reports a Marten store configuration without UseOptimisticConcurrency")]
    public Task ReportsAStoreConfigurationWithoutOptimisticConcurrency() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseStoreConfiguration.cs", """
                    using Marten;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class {|LS2066:ExpenseStoreConfiguration|}
                    {
                        internal void Configure(DocumentBuilder builder)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 reports an EF Core entity configuration without a concurrency token.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 reports an EF Core entity configuration without a concurrency token")]
    public Task ReportsAnEntityConfigurationWithoutAConcurrencyToken() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseConfiguration.cs", """
                    using Claimwick.Spending.Domain.Expenses;
                    using Microsoft.EntityFrameworkCore;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class {|LS2066:ExpenseConfiguration|} : IEntityTypeConfiguration<Expense>
                    {
                        internal void Configure(EntityBuilder<Expense> builder)
                        {
                            builder.Property<int>("Version");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 accepts a store configuration that calls UseOptimisticConcurrency with true.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 accepts a store configuration that calls UseOptimisticConcurrency with true")]
    public Task AcceptsUseOptimisticConcurrencyTrue() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseStoreConfiguration.cs", """
                    using Marten;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseStoreConfiguration
                    {
                        internal void Configure(DocumentBuilder builder)
                        {
                            builder.UseOptimisticConcurrency(true);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 accepts an entity configuration that marks its version property a concurrency token.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 accepts an entity configuration that marks its version property a concurrency token")]
    public Task AcceptsAConcurrencyTokenProperty() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseConfiguration.cs", """
                    using Claimwick.Spending.Domain.Expenses;
                    using Microsoft.EntityFrameworkCore;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
                    {
                        internal void Configure(EntityBuilder<Expense> builder)
                        {
                            builder.Property<int>("Version").IsConcurrencyToken();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 reports a store configuration that disables optimistic concurrency.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 reports a store configuration that disables optimistic concurrency")]
    public Task ReportsUseOptimisticConcurrencyFalse() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseStoreConfiguration.cs", """
                    using Marten;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class {|LS2066:ExpenseStoreConfiguration|}
                    {
                        internal void Configure(DocumentBuilder builder)
                        {
                            builder.UseOptimisticConcurrency(false);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 reports a configuration whose UseOptimisticConcurrency call resolves to a non-Marten, non-EF type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 reports a UseOptimisticConcurrency call on a non-Marten builder")]
    public Task ReportsAUseOptimisticConcurrencyCallOnANonMartenBuilder() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseStoreConfiguration.cs", """
                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class FakeBuilder
                    {
                        public FakeBuilder UseOptimisticConcurrency(bool enabled) => this;
                    }

                    internal sealed class {|LS2066:ExpenseStoreConfiguration|}
                    {
                        internal void Configure(FakeBuilder builder)
                        {
                            builder.UseOptimisticConcurrency(true);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 accepts an entity configuration that marks its version property a row version.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 accepts a row version property")]
    public Task AcceptsARowVersionProperty() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseConfiguration.cs", """
                    using Claimwick.Spending.Domain.Expenses;
                    using Microsoft.EntityFrameworkCore;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
                    {
                        internal void Configure(EntityBuilder<Expense> builder)
                        {
                            builder.Property<int>("Version").IsRowVersion();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 accepts a UseOptimisticConcurrency call that resolves to no symbol, counting by name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 accepts an unresolved UseOptimisticConcurrency call by name")]
    public Task AcceptsAnUnresolvedUseOptimisticConcurrencyCall() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseStoreConfiguration.cs", """
                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseStoreConfiguration
                    {
                        internal void Configure(dynamic builder)
                        {
                            builder.UseOptimisticConcurrency(true);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 stays quiet for a type that is no configuration.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 stays quiet for a type that is no configuration")]
    public Task StaysQuietForANonConfigurationType() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs", """
                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseRepository
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 accepts an entity configuration that maps the aggregate through the hybrid aggregate helper.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 accepts a MapHybridAggregate entity configuration")]
    public Task AcceptsAMapHybridAggregateConfiguration() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseConfiguration.cs", """
                    using Claimwick.Spending.Domain.Expenses;
                    using Claimwick.Spending.Platform.Persistence;
                    using Microsoft.EntityFrameworkCore;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
                    {
                        internal void Configure(EntityBuilder<Expense> builder)
                        {
                            builder.MapHybridAggregate("expenses", "spending");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 accepts an explicit xmin shadow property marked as a concurrency token.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 accepts an explicit xmin concurrency token")]
    public Task AcceptsAnExplicitXminConcurrencyToken() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseConfiguration.cs", """
                    using Claimwick.Spending.Domain.Expenses;
                    using Microsoft.EntityFrameworkCore;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
                    {
                        internal void Configure(EntityBuilder<Expense> builder)
                        {
                            builder.Property<uint>("xmin").IsConcurrencyToken();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 reports an explicit xmin shadow property without a concurrency token marking.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 reports an xmin property without IsConcurrencyToken")]
    public Task ReportsAnXminPropertyWithoutAConcurrencyToken() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseConfiguration.cs", """
                    using Claimwick.Spending.Domain.Expenses;
                    using Microsoft.EntityFrameworkCore;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class {|LS2066:ExpenseConfiguration|} : IEntityTypeConfiguration<Expense>
                    {
                        internal void Configure(EntityBuilder<Expense> builder)
                        {
                            builder.Property<uint>("xmin");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2066 reports a MapHybridAggregate call on a builder that is not the hybrid aggregate helper.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-persistence#version-every-stored-aggregate</proves>
    [Fact(DisplayName = "LS2066 reports a MapHybridAggregate call on a non-hybrid builder")]
    public Task ReportsAMapHybridAggregateCallOnANonHybridBuilder() =>
        Verify.AnalyzerAsync<OptimisticConcurrencyAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", Expense),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseConfiguration.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class FakeBuilder
                    {
                        public FakeBuilder MapHybridAggregate(string tableName) => this;
                    }

                    internal sealed class {|LS2066:ExpenseConfiguration|}
                    {
                        internal void Configure(FakeBuilder builder)
                        {
                            builder.MapHybridAggregate("expenses");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
