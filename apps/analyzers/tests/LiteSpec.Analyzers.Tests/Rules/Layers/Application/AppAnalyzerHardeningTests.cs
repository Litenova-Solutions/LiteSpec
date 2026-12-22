using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Tests.Rules.Layers.Application;

/// <summary>Regression tests for the Application and Architecture analyzer hardening: LS2074, LS2043, LS2065, LS2004, LS2077, and LS2020.</summary>
public sealed class AppAnalyzerHardeningTests
{
    /// <summary>LS2074 reports a bloated ExecuteAsync in the hand-written partial beside a generated partial declaration.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2074 reports a bloated ExecuteAsync beside a generated partial")]
    public Task ReportsABloatedExecuteAsyncBesideAGeneratedPartial() =>
        Verify.AnalyzerAsync<ThinHandlerBudgetAnalyzer>(
            [
                ("Shop.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.generated.cs", """
                    namespace Shop.Spending;

                    internal sealed partial class SubmitExpenseCommandHandler
                    {
                        public int HandleAsync(int amount) => amount;
                    }
                    """),
                ("Shop.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    namespace Shop.Spending;

                    internal sealed partial class SubmitExpenseCommandHandler
                    {
                        public int {|LS2074:ExecuteAsync|}()
                        {
                            var total = 0;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            return total;
                        }
                    }
                    """),
            ]);

    /// <summary>LS2074 reports a bloated event handler reaction.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2074 reports a bloated event handler reaction")]
    public Task ReportsABloatedEventHandlerReaction() =>
        Verify.AnalyzerAsync<ThinHandlerBudgetAnalyzer>("""
            namespace Shop.Spending;

            public interface IEventHandler<TEvent>
            {
                int HandleAsync(TEvent occurrence);
            }

            public sealed record ExpenseApproved(int ExpenseId);

            internal sealed class OnExpenseApprovedHandler : IEventHandler<ExpenseApproved>
            {
                public int {|LS2074:HandleAsync|}(ExpenseApproved occurrence)
                {
                    var total = 0;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    return total;
                }
            }
            """, path: "Shop.Spending/Application/Reactions/OnExpenseApproved/OnExpenseApprovedHandler.cs");

    /// <summary>LS2074 still reports a handler past the twice-default cap when max_statements configures 9999.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2074 clamps a configured statement budget to twice the default")]
    public async Task ReportsAHandlerPastTheClampedStatementBudget()
    {
        var source = """
            namespace Shop.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
                public int HandleAsync()
                {
                    var total = 0;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    total += 1;
                    return total;
                }
            }
            """;
        var trusted = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty;
        var references = trusted.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray();
        var tree = CSharpSyntaxTree.ParseText(source, path: "Shop.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create(
            "Shop.Spending",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var errors = compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, "The test source does not compile:\n" + string.Join("\n", errors));

        var diagnostics = await compilation
            .WithAnalyzers(
                [new ThinHandlerBudgetAnalyzer()],
                new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty, new BudgetOptionsProvider()))
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);

        var budget = Assert.Single(diagnostics.Where(diagnostic => diagnostic.Id == "LS2074"));
        Assert.Contains("exceeding the maximum of 70", budget.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Supplies the LS2074 statement budget the clamp test configures.</summary>
    private sealed class BudgetOptionsProvider : AnalyzerConfigOptionsProvider
    {
        /// <summary>The options carrying the configured statement budget.</summary>
        private static readonly AnalyzerConfigOptions OptionsInstance = new BudgetOptions();

        /// <summary>Gets the global options carrying the configured statement budget.</summary>
        public override AnalyzerConfigOptions GlobalOptions => OptionsInstance;

        /// <summary>Returns the options for one syntax tree.</summary>
        /// <param name="tree">The syntax tree under inspection.</param>
        /// <returns>The budget options.</returns>
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => OptionsInstance;

        /// <summary>Returns the options for one additional text.</summary>
        /// <param name="textFile">The additional text under inspection.</param>
        /// <returns>The budget options.</returns>
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => OptionsInstance;

        /// <summary>Carries the configured LS2074 statement budget of 9999.</summary>
        private sealed class BudgetOptions : AnalyzerConfigOptions
        {
            /// <summary>Returns the configured budget value for the statement budget key.</summary>
            /// <param name="key">The options key under inspection.</param>
            /// <param name="value">The configured value when the key matches.</param>
            /// <returns>True when the key is the LS2074 statement budget key; otherwise false.</returns>
            public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
            {
                if (key.Equals("litespec.LS2074.max_statements", StringComparison.Ordinal))
                {
                    value = "9999";
                    return true;
                }

                value = null;
                return false;
            }
        }
    }

    /// <summary>LS2043 reports an event handler reaction with seven constructor dependencies.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2043 reports a reaction with seven constructor dependencies")]
    public Task ReportsAReactionWithSevenDependencies() =>
        Verify.AnalyzerAsync<HandlerDependencyBudgetAnalyzer>("""
            namespace Shop.Spending;

            public interface IEventHandler<TEvent>
            {
                void HandleAsync(TEvent occurrence);
            }

            public sealed record ExpenseApproved(int ExpenseId);

            public interface IFirstDependency
            {
            }

            public interface ISecondDependency
            {
            }

            public interface IThirdDependency
            {
            }

            public interface IFourthDependency
            {
            }

            public interface IFifthDependency
            {
            }

            public interface ISixthDependency
            {
            }

            public interface ISeventhDependency
            {
            }

            internal sealed class {|LS2043:OnExpenseApprovedHandler|} : IEventHandler<ExpenseApproved>
            {
                public OnExpenseApprovedHandler(
                    IFirstDependency first,
                    ISecondDependency second,
                    IThirdDependency third,
                    IFourthDependency fourth,
                    IFifthDependency fifth,
                    ISixthDependency sixth,
                    ISeventhDependency seventh)
                {
                }

                public void HandleAsync(ExpenseApproved occurrence)
                {
                }
            }
            """, path: "Shop.Spending/Application/Reactions/OnExpenseApproved/OnExpenseApprovedHandler.cs");

    /// <summary>LS2074 reports a handler whose hand-written partial files sum past the class line budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2074 reports a handler whose partial files sum past the line budget")]
    public Task ReportsAHandlerWhosePartialsSumPastTheLineBudget() =>
        Verify.AnalyzerAsync<ThinHandlerBudgetAnalyzer>(
            [
                ("Shop.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    namespace Shop.Spending;

                    internal sealed partial class {|LS2074:SubmitExpenseCommandHandler|}
                    {
                        public int HandleAsync(int amount) => amount;

                        public int Describe(int amount)
                        {
                            var total = amount;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            return total;
                        }
                    }
                    """),
                ("Shop.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.Notes.cs", """
                    namespace Shop.Spending;

                    internal sealed partial class SubmitExpenseCommandHandler
                    {
                        public int DescribeNotes(int amount)
                        {
                            var total = amount;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            total += 1;
                            return total;
                        }
                    }
                    """),
            ]);

    /// <summary>LS2020 reports a module project naming another module type outside its Contracts assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</proves>
    [Fact(DisplayName = "LS2020 reports a cross-module reference in a module project")]
    public Task ReportsACrossModuleReferenceInAModuleProject() =>
        Verify.AnalyzerWithMetadataAsync<ModuleBoundaryAnalyzer>(
            [
                ("Shop.Billing/Application/CreateInvoice/CreateInvoiceHandler.cs", """
                    using Shop.Organizations.Domain.Team;

                    namespace Shop.Billing.Application.CreateInvoice;

                    internal sealed class CreateInvoiceHandler
                    {
                        internal void Handle({|LS2020:Team|} team)
                        {
                        }
                    }
                    """),
            ],
            [
                new Verify.ReferencedAssembly(
                    "Shop.Organizations",
                    [
                        ("Shop.Organizations/Domain/Team/Team.cs", """
                            namespace Shop.Organizations.Domain.Team;

                            public sealed class Team
                            {
                            }
                            """),
                    ]),
            ],
            assemblyName: "Shop.Billing");

    /// <summary>LS2004 reports an IDocumentStore field in a command handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2004 reports an IDocumentStore field in a command handler")]
    public Task ReportsADocumentStoreFieldInACommandHandler() =>
        Verify.AnalyzerAsync<CommandPipelineAnalyzer>("""
            namespace Shop.Orders;

            public interface IDocumentStore
            {
            }

            public sealed record PlaceOrderCommand(int Quantity);

            internal sealed class PlaceOrderCommandHandler
            {
                private readonly {|LS2004:IDocumentStore|} _store = null!;

                public void Handle(PlaceOrderCommand command)
                {
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2077 reports an ICommandSession constructor parameter in a command handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2077 reports an ICommandSession parameter in a command handler")]
    public Task ReportsACommandSessionParameterInACommandHandler() =>
        Verify.AnalyzerAsync<CommandHandlerReadContextAnalyzer>("""
            namespace Shop.Spending;

            public interface ICommandSession
            {
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public SubmitExpenseCommandHandler({|LS2077:ICommandSession|} commandSession)
                {
                }
            }
            """, path: "Shop.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2065 reports a property assignment on the root after its act.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a property assignment after the act on a root")]
    public Task ReportsAPropertyAssignmentAfterTheActOnARoot() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public string Status { get; set; } = string.Empty;

                        public void Approve()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            loan.Approve();
                            loan.{|LS2065:Status|} = "Approved";
                        }
                    }

                    """),
            ]);

    /// <summary>LS2065 reports a collection mutation on the root after its act.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2065 reports a collection mutation after the act on a root")]
    public Task ReportsACollectionMutationAfterTheActOnARoot() =>
        Verify.AnalyzerAsync<SingleAggregateActAnalyzer>(
            [
                ("Shop.Spending/Domain/Loans/Loan.cs", """
                    namespace Shop.Loans;

                    public sealed class Loan
                    {
                        public System.Collections.Generic.List<string> Items { get; } = new();

                        public void Approve()
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Application/Source.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.Loans;

                    public interface ILoanRepository
                    {
                        Task<Loan> LoadAsync(string id);
                    }

                    public sealed record ApproveLoanCommand(string LoanId);

                    internal sealed class ApproveLoanCommandHandler(ILoanRepository loanRepository)
                    {
                        public async Task Handle(ApproveLoanCommand command)
                        {
                            var loan = await loanRepository.LoadAsync(command.LoanId);
                            loan.Approve();
                            loan.Items.{|LS2065:Add|}("note");
                        }
                    }

                    """),
            ]);
}
