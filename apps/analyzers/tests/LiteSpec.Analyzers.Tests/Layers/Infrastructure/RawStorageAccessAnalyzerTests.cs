using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Infrastructure;

/// <summary>Tests for LS2090, raw storage access outside sanctioned Persistence slots.</summary>
public sealed class RawStorageAccessAnalyzerTests
{
    /// <summary>The raw SQL and command surface the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        using System.Threading;
        using System.Threading.Tasks;

        namespace Claimwick.Spending.Infrastructure.Persistence
        {
            public sealed class RawOps
            {
                public void FromSqlRaw(string sql)
                {
                }

                public Task<int> ExecuteSqlRawAsync(string sql, CancellationToken cancellationToken = default) => Task.FromResult(0);
            }
        }

        namespace Npgsql
        {
            public sealed class NpgsqlCommand
            {
                public NpgsqlCommand(string commandText)
                {
                }
            }
        }
        """;

    /// <summary>LS2090 reports a Marten document table literal in a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2090 reports a mt_doc_ literal outside a Persistence slot")]
    public Task ReportsAMartenDocumentTableLiteral() =>
        Verify.AnalyzerAsync<RawStorageAccessAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal string TableName()
                        {
                            return {|LS2090:"mt_doc_expenses"|};
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2090 reports an interpolated Marten document table literal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2090 reports an interpolated mt_doc_ literal")]
    public Task ReportsAnInterpolatedMartenDocumentTableLiteral() =>
        Verify.AnalyzerAsync<RawStorageAccessAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal string TableName()
                        {
                            return {|LS2090:$"mt_doc_expenses"|};
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2090 reports a FromSqlRaw call outside a Persistence slot.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2090 reports FromSqlRaw outside a Persistence slot")]
    public Task ReportsFromSqlRawOutsideAPersistenceSlot() =>
        Verify.AnalyzerAsync<RawStorageAccessAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal void Handle(RawOps ops)
                        {
                            ops.{|LS2090:FromSqlRaw|}("SELECT 1");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2090 reports an ExecuteSqlRawAsync call outside a Persistence slot.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2090 reports ExecuteSqlRawAsync outside a Persistence slot")]
    public Task ReportsExecuteSqlRawOutsideAPersistenceSlot() =>
        Verify.AnalyzerAsync<RawStorageAccessAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Infrastructure.Persistence;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal Task<int> Handle(RawOps ops)
                        {
                            return ops.{|LS2090:ExecuteSqlRawAsync|}("DELETE FROM expenses");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2090 reports an NpgsqlCommand creation outside a Persistence slot.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2090 reports NpgsqlCommand outside a Persistence slot")]
    public Task ReportsNpgsqlCommandOutsideAPersistenceSlot() =>
        Verify.AnalyzerAsync<RawStorageAccessAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    using Npgsql;

                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal NpgsqlCommand Handle()
                        {
                            return new {|LS2090:NpgsqlCommand|}("SELECT 1");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2090 accepts raw storage access inside Infrastructure/Persistence.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2090 accepts raw storage access in Infrastructure/Persistence")]
    public Task AcceptsRawAccessInInfrastructurePersistence() =>
        Verify.AnalyzerAsync<RawStorageAccessAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRawAccess.cs", """
                    using Npgsql;

                    namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

                    internal sealed class ExpenseRawAccess
                    {
                        internal string TableName()
                        {
                            return "mt_doc_expenses";
                        }

                        internal NpgsqlCommand Handle()
                        {
                            return new NpgsqlCommand("SELECT 1");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2090 accepts raw storage access inside Platform/Persistence.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2090 accepts raw storage access in Platform/Persistence")]
    public Task AcceptsRawAccessInPlatformPersistence() =>
        Verify.AnalyzerAsync<RawStorageAccessAnalyzer>(
            [
                ("Claimwick.Spending.Platform/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending.Platform/Persistence/RawAccess.cs", """
                    namespace Claimwick.Spending.Platform.Persistence;

                    internal sealed class RawAccess
                    {
                        internal string TableName()
                        {
                            return "mt_doc_expenses";
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending.Platform");

    /// <summary>LS2090 skips generated files.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2090 skips generated files")]
    public Task SkipsGeneratedFiles() =>
        Verify.AnalyzerAsync<RawStorageAccessAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.generated.cs", """
                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal string TableName()
                        {
                            return "mt_doc_expenses";
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2090 skips test projects.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2090 skips test projects")]
    public Task SkipsTestProjects() =>
        Verify.AnalyzerAsync<RawStorageAccessAnalyzer>(
            [
                ("Claimwick.Spending.Tests/Stubs.cs", Stubs),
                ("Claimwick.Spending.Tests/Application/RawAccess.cs", """
                    namespace Claimwick.Spending.Tests.Application;

                    internal sealed class RawAccess
                    {
                        internal string TableName()
                        {
                            return "mt_doc_expenses";
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending.Tests");

    /// <summary>LS2090 stays quiet for ordinary string literals and calls.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2090 stays quiet for ordinary literals and calls")]
    public Task StaysQuietForOrdinaryCode() =>
        Verify.AnalyzerAsync<RawStorageAccessAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/Expenses/ListExpenses/ListExpensesQueryHandler.cs", """
                    namespace Claimwick.Spending.Application.Expenses.ListExpenses;

                    internal sealed class ListExpensesQueryHandler
                    {
                        internal string TableName()
                        {
                            return "expenses";
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
