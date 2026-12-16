using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2024, platform-owned capability code inside a module.</summary>
public sealed class PlatformOwnershipAnalyzerTests
{
    private const string Stubs = """
        namespace PlatformStubs;

        public sealed class StoreOptions;

        public abstract class DeclarationGuard<TMessage, TValue>;

        public abstract class JsonConverter;

        public interface IDocumentSession;
        """;

    /// <summary>LS2024 reports store setup inside a module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</proves>
    [Fact(DisplayName = "LS2024 reports store setup inside a module")]
    public Task ReportsStoreSetupInsideAModule() =>
        Verify.AnalyzerAsync<PlatformOwnershipAnalyzer>(
            [
                ("Claimwick.Spending.Contracts/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/SpendingStoreSetup.cs", """
                    using PlatformStubs;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal static class SpendingStoreSetup
                    {
                        internal static {|LS2024:StoreOptions|} Options()
                        {
                            return new {|LS2024:StoreOptions|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2024 reports a guard inside a module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</proves>
    [Fact(DisplayName = "LS2024 reports a guard inside a module")]
    public Task ReportsAGuardInsideAModule() =>
        Verify.AnalyzerAsync<PlatformOwnershipAnalyzer>(
            [
                ("Claimwick.Spending.Contracts/Stubs.cs", Stubs),
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    public sealed class SubmitExpenseCommand;
                    """),
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseGuard.cs", """
                    using PlatformStubs;

                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class {|LS2024:SubmitExpenseGuard|} : DeclarationGuard<SubmitExpenseCommand, int>
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2024 reports a converter inside a module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</proves>
    [Fact(DisplayName = "LS2024 reports a converter inside a module")]
    public Task ReportsAConverterInsideAModule() =>
        Verify.AnalyzerAsync<PlatformOwnershipAnalyzer>(
            [
                ("Claimwick.Spending.Contracts/Stubs.cs", Stubs),
                ("Claimwick.Spending/WebApi/SubmitExpense/MoneyConverter.cs", """
                    using PlatformStubs;

                    namespace Claimwick.Spending.WebApi.SubmitExpense;

                    internal sealed class {|LS2024:MoneyConverter|} : JsonConverter
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2024 accepts store setup in the platform.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</proves>
    [Fact(DisplayName = "LS2024 accepts store setup in the platform")]
    public Task AcceptsStoreSetupInThePlatform() =>
        Verify.AnalyzerAsync<PlatformOwnershipAnalyzer>(
            [
                ("Claimwick.Platform/Persistence/Stubs.cs", Stubs),
                ("Claimwick.Platform/Persistence/PlatformStoreSetup.cs", """
                    using PlatformStubs;

                    namespace Claimwick.Platform.Persistence;

                    internal static class PlatformStoreSetup
                    {
                        internal static StoreOptions Options()
                        {
                            return new StoreOptions();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Platform");

    /// <summary>LS2024 reports SQLite connection construction inside a module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</proves>
    [Fact(DisplayName = "LS2024 reports SQLite connection construction inside a module")]
    public Task ReportsSqliteConnectionInsideAModule() =>
        Verify.AnalyzerAsync<PlatformOwnershipAnalyzer>(
            [
                ("Claimwick.Spending.Contracts/SqliteStubs.cs", """
                    namespace Microsoft.Data.Sqlite;

                    public sealed class SqliteConnection
                    {
                        public SqliteConnection(string connectionString) { }
                    }

                    public sealed class SqliteConnectionStringBuilder
                    {
                        public string DataSource { get; set; } = string.Empty;
                    }
                    """),
                ("Claimwick.Spending/Infrastructure/Persistence/SpendingSqliteStore.cs", """
                    using Microsoft.Data.Sqlite;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal static class SpendingSqliteStore
                    {
                        internal static {|LS2024:SqliteConnection|} Open()
                        {
                            var builder = new {|LS2024:SqliteConnectionStringBuilder|}();
                            _ = builder;
                            return new {|LS2024:SqliteConnection|}("Data Source=spending.db");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2024 accepts SQLite connection construction in the platform.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</proves>
    [Fact(DisplayName = "LS2024 accepts SQLite connection construction in the platform")]
    public Task AcceptsSqliteConnectionInThePlatform() =>
        Verify.AnalyzerAsync<PlatformOwnershipAnalyzer>(
            [
                ("Claimwick.Platform/Persistence/SqliteStubs.cs", """
                    namespace Microsoft.Data.Sqlite;

                    public sealed class SqliteConnection
                    {
                        public SqliteConnection(string connectionString) { }
                    }

                    public sealed class SqliteConnectionStringBuilder
                    {
                        public string DataSource { get; set; } = string.Empty;
                    }
                    """),
                ("Claimwick.Platform/Persistence/PlatformSqliteSetup.cs", """
                    using Microsoft.Data.Sqlite;

                    namespace Claimwick.Platform.Persistence;

                    internal static class PlatformSqliteSetup
                    {
                        internal static SqliteConnection Open()
                        {
                            var builder = new SqliteConnectionStringBuilder { DataSource = "claimwick.db" };
                            return new SqliteConnection(builder.DataSource);
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Platform");

    /// <summary>LS2024 accepts store use in a module repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</proves>
    [Fact(DisplayName = "LS2024 accepts store use in a module repository")]
    public Task AcceptsStoreUseInAModuleRepository() =>
        Verify.AnalyzerAsync<PlatformOwnershipAnalyzer>(
            [
                ("Claimwick.Spending.Contracts/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Persistence/ExpenseRepository.cs", """
                    using PlatformStubs;

                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class ExpenseRepository
                    {
                        private readonly IDocumentSession _session;

                        public ExpenseRepository(IDocumentSession session)
                        {
                            _session = session;
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2024 accepts store configuration inside an IModule entry type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions</proves>
    [Fact(DisplayName = "LS2024 accepts store configuration inside an IModule entry type")]
    public Task AcceptsStoreConfigurationInsideAModuleEntryType() =>
        Verify.AnalyzerWithMetadataAsync<PlatformOwnershipAnalyzer>(
            [
                ("Claimwick.Spending/SpendingModule.cs", """
                    using PlatformStubs;

                    namespace Claimwick.Spending;

                    public sealed class SpendingModule : IModule
                    {
                        public void ConfigureStore(StoreOptions options)
                        {
                            _ = options;
                        }
                    }
                    """),
            ],
            [
                new Verify.ReferencedAssembly(
                    "Claimwick.Platform",
                    [
                        ("Claimwick.Platform/Stubs.cs", Stubs + """

                            public interface IModule
                            {
                                void ConfigureStore(StoreOptions options);
                            }
                            """),
                    ]),
            ],
            assemblyName: "Claimwick.Spending");
}
