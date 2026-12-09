using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2055, the module reference in a Platform file.</summary>
public sealed class PlatformModuleReferenceAnalyzerTests
{
    /// <summary>LS2055 reports a Platform file naming a module type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#name-no-business-identifier-in-the-platform</proves>
    [Fact(DisplayName = "LS2055 reports a Platform file naming a module type")]
    public Task ReportsAPlatformFileNamingAModuleType() =>
        Verify.AnalyzerAsync<PlatformModuleReferenceAnalyzer>(
            [
                ("Claimwick.Modules/Spending/Contracts/Identifiers/ExpenseId.cs", """
                    namespace Claimwick.Spending;

                    internal readonly record struct ExpenseId(System.Guid Value);
                    """),
                ("Claimwick.Platform/Persistence/PlatformRegistry.cs", """
                    using Claimwick.Spending;

                    namespace Claimwick.Platform.Persistence;

                    internal sealed class PlatformRegistry
                    {
                        internal {|LS2055:ExpenseId|} Current() => default;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2055 reports a Platform table map hard-coding a module name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#name-no-business-identifier-in-the-platform</proves>
    [Fact(DisplayName = "LS2055 reports a Platform table map hard-coding a module name")]
    public Task ReportsAPlatformTableMapHardCodingAModuleName() =>
        Verify.AnalyzerAsync<PlatformModuleReferenceAnalyzer>(
            [
                ("Claimwick.Modules/Spending/Contracts/Identifiers/ExpenseId.cs", """
                    namespace Claimwick.Spending;

                    internal readonly record struct ExpenseId(System.Guid Value);
                    """),
                ("Claimwick.Platform/Persistence/ExpenseTableMap.cs", """
                    namespace Claimwick.Platform.Persistence;

                    internal sealed class EntityTypeBuilder
                    {
                        internal EntityTypeBuilder ToTable(string name) => this;
                    }

                    internal sealed class ExpenseTableMap
                    {
                        internal EntityTypeBuilder Map(EntityTypeBuilder builder) =>
                            builder.ToTable({|LS2055:"Spending_ExpenseSummaries"|});
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2055 accepts a Platform file that names only the tenant.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#name-no-business-identifier-in-the-platform</proves>
    [Fact(DisplayName = "LS2055 accepts a Platform file that names only the tenant")]
    public Task AcceptsAPlatformFileThatNamesOnlyTheTenant() =>
        Verify.AnalyzerAsync<PlatformModuleReferenceAnalyzer>(
            [
                ("Claimwick.Spending/Contracts/Identifiers/ExpenseId.cs", """
                    namespace Claimwick.Spending;

                    internal readonly record struct ExpenseId(System.Guid Value);
                    """),
                ("Claimwick.Platform/Persistence/PlatformRegistry.cs", """
                    namespace Claimwick.Platform.Persistence;

                    internal sealed class PlatformRegistry
                    {
                        internal string Current(string tenant) => tenant;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Platform");

    /// <summary>LS2055 ignores a module literal outside a table, constraint or map.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#name-no-business-identifier-in-the-platform</proves>
    [Fact(DisplayName = "LS2055 ignores a module literal outside a table, constraint or map")]
    public Task IgnoresAModuleLiteralOutsideATableConstraintOrMap() =>
        Verify.AnalyzerAsync<PlatformModuleReferenceAnalyzer>(
            [
                ("Claimwick.Spending/Contracts/Identifiers/ExpenseId.cs", """
                    namespace Claimwick.Spending;

                    internal readonly record struct ExpenseId(System.Guid Value);
                    """),
                ("Claimwick.Platform/Messaging/ExpenseNotifier.cs", """
                    namespace Claimwick.Platform.Messaging;

                    internal sealed class ExpenseNotifier
                    {
                        internal string Message() => "Spending_ExpenseSummaries";
                    }
                    """),
            ],
            assemblyName: "Claimwick.Platform");

    /// <summary>LS2055 ignores a module file naming its own module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#name-no-business-identifier-in-the-platform</proves>
    [Fact(DisplayName = "LS2055 ignores a module file naming its own module")]
    public Task IgnoresAModuleFileNamingItsOwnModule() =>
        Verify.AnalyzerAsync<PlatformModuleReferenceAnalyzer>(
            [
                ("Claimwick.Spending/Contracts/Identifiers/ExpenseId.cs", """
                    namespace Claimwick.Spending;

                    internal readonly record struct ExpenseId(System.Guid Value);
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommand
                    {
                        internal Claimwick.Spending.ExpenseId Id() => default;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
