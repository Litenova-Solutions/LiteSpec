using System.Collections.Immutable;
using System.Text;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Rules.Traceability;
using LiteSpec.Analyzers.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Tests.Rules;

/// <summary>Tests for LS1027, LS2073 to LS2077, LS3009, LS5015, and LS5017.</summary>
public sealed class NewApplicationAnalyzersTests
{
    /// <summary>Shared Domain stubs for the aggregate dummy overload tests.</summary>
    private const string DomainStubs = """
        namespace Claimwick.Spending.Domain;

        public abstract class AggregateRoot<TId>;

        public readonly record struct ExpenseId(System.Guid Value);
        """;

    /// <summary>The project file that claims an own Implementation and LiteSpec's Proof.</summary>
    private const string OwnImplementationProject =
        "schemaVersion: 1\nlayers:\n  intent: litespec\n  behavior: litespec\n  implementation: own\n  proof: litespec\n";

    /// <summary>An Application-declared draft type for the dummy overload tests.</summary>
    private const string ExpenseDraft = """
        namespace Claimwick.Spending.Application.Drafts;

        public sealed record ExpenseDraft(string Description);
        """;

    /// <summary>LS1027 reports a pass-through overload that casts its argument.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1027 reports a pass-through overload that casts its argument")]
    public Task ReportsAPassThroughOverloadThatCastsItsArgument() =>
        Verify.AnalyzerAsync<AggregateDummyOverloadAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", DomainStubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private string _name = string.Empty;

                        private Expense()
                        {
                        }

                        public void Rename(string name)
                        {
                            _name = name;
                        }

                        public void {|LS1027:Rename|}(object name) => Rename((string)name);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1027 reports a public aggregate method that takes an Application type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1027 reports a public aggregate method that takes an Application type")]
    public Task ReportsAPublicMethodThatTakesAnApplicationType() =>
        Verify.AnalyzerAsync<AggregateDummyOverloadAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", DomainStubs),
                ("Claimwick.Spending/Application/Drafts/ExpenseDraft.cs", ExpenseDraft),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Application.Drafts;
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private Expense()
                        {
                        }

                        public void {|LS1027:AttachDraft|}(ExpenseDraft draft)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS1027 accepts a plain forwarding overload and a Domain-typed parameter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</proves>
    [Fact(DisplayName = "LS1027 accepts a plain forwarding overload and a Domain-typed parameter")]
    public Task AcceptsAPlainForwardingOverload() =>
        Verify.AnalyzerAsync<AggregateDummyOverloadAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Stubs.cs", DomainStubs),
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Domain;

                    namespace Claimwick.Spending.Domain.Expenses;

                    public sealed class Expense : AggregateRoot<ExpenseId>
                    {
                        private string _name = string.Empty;

                        private Expense()
                        {
                        }

                        public void Rename(string name)
                        {
                            _name = name;
                        }

                        public void Rename(string firstName, string secondName) => Rename(firstName);

                        public bool Matches(ExpenseId id) => true;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2073 reports a handler that injects a two-repository dependency bag.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2073 reports a handler that injects a two-repository dependency bag")]
    public Task ReportsAHandlerThatInjectsADependencyBag() =>
        Verify.AnalyzerAsync<HandlerDependencyBagAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IExpenseRepository
            {
            }

            public interface IEmployeeRepository
            {
            }

            public interface IExpenseAccess
            {
                IExpenseRepository Expenses { get; }

                IEmployeeRepository Employees { get; }
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public SubmitExpenseCommandHandler({|LS2073:IExpenseAccess|} expenseAccess)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2073 reports a handler that injects a dependency declared in an Application namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2073 reports a handler that injects an Application dependency")]
    public Task ReportsAHandlerThatInjectsAnApplicationDependency() =>
        Verify.AnalyzerAsync<HandlerDependencyBagAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/IExpenseSubmissionService.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    public interface IExpenseSubmissionService
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    using Claimwick.Spending.Application.SubmitExpense;

                    namespace Claimwick.Spending;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public SubmitExpenseCommandHandler({|LS2073:IExpenseSubmissionService|} submissionService)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2073 accepts a handler that injects a generated notification dispatcher declared in Application.Notifications.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2073 accepts a handler that injects a generated notification dispatcher")]
    public Task AcceptsAHandlerThatInjectsAGeneratedNotificationDispatcher() =>
        Verify.AnalyzerAsync<HandlerDependencyBagAnalyzer>(
            [
                ("Claimwick.Spending/Application/Notifications/ExpenseApproved/ExpenseApprovedNotificationDispatcher.generated.cs", """
                    namespace Claimwick.Spending.Application.Notifications.ExpenseApproved;

                    internal sealed class ExpenseApprovedNotificationDispatcher
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Reactions/OnExpenseApproved/SendNoticeOnExpenseApprovedEventHandler.cs", """
                    using Claimwick.Spending.Application.Notifications.ExpenseApproved;

                    namespace Claimwick.Spending.Application.Reactions.OnExpenseApproved;

                    internal sealed class SendNoticeOnExpenseApprovedEventHandler
                    {
                        public SendNoticeOnExpenseApprovedEventHandler(ExpenseApprovedNotificationDispatcher dispatcher)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2073 accepts a handler that injects repositories directly and a single-member bag.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2073 accepts direct repositories and a single-member bag")]
    public Task AcceptsDirectRepositoriesAndASingleMemberBag() =>
        Verify.AnalyzerAsync<HandlerDependencyBagAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IExpenseRepository
            {
            }

            public interface IExecutionContext
            {
            }

            public interface IExpenseAccess
            {
                IExpenseRepository Expenses { get; }
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public SubmitExpenseCommandHandler(
                    IExecutionContext executionContext,
                    IExpenseRepository expenseRepository,
                    IExpenseAccess expenseAccess)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2073 reports a job that injects a two-repository dependency bag.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2073 reports a job that injects a dependency bag")]
    public Task ReportsAJobThatInjectsADependencyBag() =>
        Verify.AnalyzerAsync<HandlerDependencyBagAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IExpenseRepository
            {
            }

            public interface IEmployeeRepository
            {
            }

            public interface IExpenseAccess
            {
                IExpenseRepository Expenses { get; }

                IEmployeeRepository Employees { get; }
            }

            internal sealed class EraseExpiredExpensesJob
            {
                public EraseExpiredExpensesJob({|LS2073:IExpenseAccess|} expenseAccess)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/EraseExpiredExpenses/EraseExpiredExpensesJob.cs");

    /// <summary>LS2074 reports a HandleAsync past the default statement budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2074 reports a HandleAsync past the statement budget")]
    public Task ReportsAHandleAsyncPastTheStatementBudget() =>
        Verify.AnalyzerAsync<ThinHandlerBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
                public int {|LS2074:HandleAsync|}()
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
                    return total;
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2074 reports a HandleAsync past the default complexity budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2074 reports a HandleAsync past the complexity budget")]
    public Task ReportsAHandleAsyncPastTheComplexityBudget() =>
        Verify.AnalyzerAsync<ThinHandlerBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
                public int {|LS2074:HandleAsync|}(int amount)
                {
                    if (amount == 1) { }
                    if (amount == 2) { }
                    if (amount == 3) { }
                    if (amount == 4) { }
                    if (amount == 5) { }
                    if (amount == 6) { }
                    if (amount == 7) { }
                    if (amount == 8) { }
                    if (amount == 9) { }
                    if (amount == 10) { }
                    if (amount == 11) { }
                    return amount;
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2074 reports a handler past the default private helper budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2074 reports a handler past the private helper budget")]
    public Task ReportsAHandlerPastThePrivateHelperBudget() =>
        Verify.AnalyzerAsync<ThinHandlerBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class {|LS2074:SubmitExpenseCommandHandler|}
            {
                public int HandleAsync(int amount) => amount;

                private int FirstHelper(int amount) => amount + 1;

                private int SecondHelper(int amount) => amount + 2;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2074 accepts a thin handler inside every budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2074 accepts a thin handler")]
    public Task AcceptsAThinHandler() =>
        Verify.AnalyzerAsync<ThinHandlerBudgetAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
                public int HandleAsync(int amount)
                {
                    if (amount < 0)
                    {
                        return 0;
                    }

                    return amount;
                }

                private int Helper(int amount) => amount;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2074 accepts a generated handler past the statement budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2074 accepts a generated handler past the statement budget")]
    public Task AcceptsAGeneratedHandlerPastTheStatementBudget() =>
        Verify.AnalyzerAsync<ThinHandlerBudgetAnalyzer>("""
            namespace Claimwick.Spending;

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
                    return total;
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.generated.cs");

    /// <summary>LS2075 reports a handler that builds a summary with ten inline members.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2075 reports a handler that builds a summary with ten inline members")]
    public Task ReportsAHandlerThatBuildsTenInlineMembers() =>
        Verify.AnalyzerAsync<InlineMappingBagAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class ExpenseSummary
            {
                public int Amount { get; init; }

                public string Description { get; init; } = string.Empty;

                public int Category { get; init; }

                public int Employee { get; init; }

                public int Currency { get; init; }

                public int Total { get; init; }

                public int Tax { get; init; }

                public int Net { get; init; }

                public int Count { get; init; }

                public int Year { get; init; }
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public ExpenseSummary HandleAsync()
                {
                    return {|LS2075:new ExpenseSummary
                    {
                        Amount = 1,
                        Description = "x",
                        Category = 2,
                        Employee = 3,
                        Currency = 4,
                        Total = 5,
                        Tax = 6,
                        Net = 7,
                        Count = 8,
                        Year = 2026,
                    }|};
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2075 reports a handler that nests object initializers three levels deep.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2075 reports a handler that nests initializers three levels deep")]
    public Task ReportsAHandlerThatNestsInitializersThreeLevelsDeep() =>
        Verify.AnalyzerAsync<InlineMappingBagAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class InnerSummary
            {
                public string Name { get; init; } = string.Empty;
            }

            public sealed class MiddleSummary
            {
                public InnerSummary Child { get; init; } = new InnerSummary();
            }

            public sealed class OuterSummary
            {
                public MiddleSummary Child { get; init; } = new MiddleSummary();
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public OuterSummary HandleAsync() => new OuterSummary
                {
                    Child = new MiddleSummary
                    {
                        Child = {|LS2075:new InnerSummary { Name = "x" }|},
                    },
                };
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2075 accepts a one-line returned result and a small inline initializer.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2075 accepts a one-line returned result and a small initializer")]
    public Task AcceptsAReturnedResultAndASmallInitializer() =>
        Verify.AnalyzerAsync<InlineMappingBagAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed record SubmitExpenseResult(int ExpenseId, string Description);

            public sealed class ExpenseSummary
            {
                public int Amount { get; init; }

                public string Description { get; init; } = string.Empty;

                public int Category { get; init; }
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public SubmitExpenseResult HandleAsync()
                {
                    var summary = new ExpenseSummary { Amount = 1, Description = "x", Category = 2 };
                    return new SubmitExpenseResult(summary.Amount, summary.Description);
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2076 reports a handler that resolves a service through a service provider.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2076 reports a service provider resolution in a handler")]
    public Task ReportsAServiceProviderResolutionInAHandler() =>
        Verify.AnalyzerAsync<ApplicationImperativeLeakAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IServiceProvider
            {
                object? GetService(System.Type serviceType);
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                private readonly IServiceProvider _serviceProvider;

                public SubmitExpenseCommandHandler(IServiceProvider serviceProvider)
                {
                    _serviceProvider = serviceProvider;
                }

                public object? Resolve() => _serviceProvider.{|LS2076:GetService|}(typeof(string));
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2076 reports a handler that parses a hard-coded identity literal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2076 reports a hard-coded identity literal in a handler")]
    public Task ReportsAHardCodedIdentityLiteralInAHandler() =>
        Verify.AnalyzerAsync<ApplicationImperativeLeakAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
                public System.Guid ReadId() => System.Guid.Parse({|LS2076:"8f14e45f-ea5c-4a4d-9c3f-2d1b6a7e5f44"|});
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2076 reports a handler that reads the random number generator directly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2076 reports direct random generator use in a handler")]
    public Task ReportsDirectRandomGeneratorUseInAHandler() =>
        Verify.AnalyzerAsync<ApplicationImperativeLeakAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
                public int ReadToken() => System.Security.Cryptography.{|LS2076:RandomNumberGenerator|}.GetInt32(1000);
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2076 reports a handler that reads a system time zone by id.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2076 reports a system time zone read in a handler")]
    public Task ReportsASystemTimeZoneReadInAHandler() =>
        Verify.AnalyzerAsync<ApplicationImperativeLeakAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
                public System.TimeZoneInfo ReadZone() => System.TimeZoneInfo.{|LS2076:FindSystemTimeZoneById|}("Customized Time");
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2076 reports a permission literal written outside a permissions class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2076 reports a permission literal in a handler")]
    public Task ReportsAPermissionLiteralInAHandler() =>
        Verify.AnalyzerAsync<ApplicationImperativeLeakAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
                public string Permission() => {|LS2076:"permission/expenses/submit"|};
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2076 reports a handler that throws InvalidOperationException.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2076 reports an InvalidOperationException throw in a handler")]
    public Task ReportsAnInvalidOperationThrowInAHandler() =>
        Verify.AnalyzerAsync<ApplicationImperativeLeakAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
                public void Reject() => throw new {|LS2076:System.InvalidOperationException|}("The expense cannot be submitted.");
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2076 accepts injected collaborators and a permission literal in a permissions class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2076 accepts injected collaborators and a permissions class literal")]
    public Task AcceptsInjectedCollaboratorsAndAPermissionsLiteral() =>
        Verify.AnalyzerAsync<ApplicationImperativeLeakAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IClock
            {
                System.DateTimeOffset Now { get; }
            }

            public static class ExpensePermissions
            {
                public const string Submit = "permission/expenses/submit";
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                private readonly IClock _clock;

                public SubmitExpenseCommandHandler(IClock clock)
                {
                    _clock = clock;
                }

                public System.DateTimeOffset ReadNow() => _clock.Now;

                public System.Guid NewId() => System.Guid.NewGuid();
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2077 reports a command handler that takes a read context in its constructor.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2077 reports a command handler that takes a read context")]
    public Task ReportsACommandHandlerThatTakesAReadContext() =>
        Verify.AnalyzerAsync<CommandHandlerReadContextAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IReadDbContext
            {
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public SubmitExpenseCommandHandler({|LS2077:IReadDbContext|} readDbContext)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2077 reports a command handler that holds a query session in a field.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2077 reports a command handler that holds a query session")]
    public Task ReportsACommandHandlerThatHoldsAQuerySession() =>
        Verify.AnalyzerAsync<CommandHandlerReadContextAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IQuerySession
            {
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                private readonly {|LS2077:IQuerySession|} _querySession;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2077 reports a list query handler that loads the full list and then pages in memory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2077 reports a list query handler that pages in memory")]
    public Task ReportsAListQueryHandlerThatPagesInMemory() =>
        Verify.AnalyzerAsync<CommandHandlerReadContextAnalyzer>("""
            using System.Linq;

            namespace Claimwick.Spending;

            public interface IExpenseReadSession
            {
                System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<int>> LoadListAsync(string orderBy, System.Threading.CancellationToken cancellationToken);
            }

            internal sealed class ListExpensesQueryHandler
            {
                public async System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<int>> HandleAsync(
                    IExpenseReadSession session,
                    System.Threading.CancellationToken cancellationToken)
                {
                    var all = await session.LoadListAsync("amount", cancellationToken);
                    return all.{|LS2077:Skip|}(10).Take(10).ToList();
                }
            }
            """, path: "Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs");

    /// <summary>LS2077 accepts a query handler that takes a read context and a command handler that takes a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2077 accepts a query handler read context and a command handler repository")]
    public Task AcceptsAQueryHandlerReadContextAndACommandHandlerRepository() =>
        Verify.AnalyzerAsync<CommandHandlerReadContextAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IReadDbContext
            {
            }

            public interface IExpenseRepository
            {
            }

            internal sealed class ListExpensesQueryHandler
            {
                public ListExpensesQueryHandler(IReadDbContext readDbContext)
                {
                }
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public SubmitExpenseCommandHandler(IExpenseRepository expenseRepository)
                {
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2077 accepts a list query handler that returns the loaded list without paging.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact(DisplayName = "LS2077 accepts a list query handler without in-memory paging")]
    public Task AcceptsAListQueryHandlerWithoutInMemoryPaging() =>
        Verify.AnalyzerAsync<CommandHandlerReadContextAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IExpenseReadSession
            {
                System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<int>> LoadListAsync(string orderBy, System.Threading.CancellationToken cancellationToken);
            }

            internal sealed class ListExpensesQueryHandler
            {
                public async System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<int>> HandleAsync(
                    IExpenseReadSession session,
                    System.Threading.CancellationToken cancellationToken)
                {
                    var all = await session.LoadListAsync("amount", cancellationToken);
                    return all;
                }
            }
            """, path: "Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs");

    /// <summary>LS3009 reports an output record that declares a non-trivial method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 reports an output record with a non-trivial method")]
    public Task ReportsAnOutputRecordWithANonTrivialMethod() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense.Outputs;

            public sealed record SubmitExpenseResult(int Amount)
            {
                public int {|LS3009:Doubled|}()
                {
                    var doubled = Amount * 2;
                    return doubled;
                }
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Outputs/SubmitExpenseResult.cs");

    /// <summary>LS3009 reports an input type that injects a repository service.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 reports an input type that injects a service")]
    public Task ReportsAnInputTypeThatInjectsAService() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/IExpenseRepository.cs", """
                    namespace Claimwick.Spending.Domain.Expenses;

                    public interface IExpenseRepository
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/SubmitExpense/Inputs/SubmitExpenseInput.cs", """
                    using Claimwick.Spending.Domain.Expenses;

                    namespace Claimwick.Spending.Application.SubmitExpense.Inputs;

                    public sealed class SubmitExpenseInput
                    {
                        private readonly IExpenseRepository _repository;

                        public SubmitExpenseInput({|LS3009:IExpenseRepository|} repository)
                        {
                            _repository = repository;
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3009 accepts a pure output record with a trivial expression method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3009 accepts a pure output record")]
    public Task AcceptsAPureOutputRecord() =>
        Verify.AnalyzerAsync<PureMessagePartRecordAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense.Outputs;

            public sealed record SubmitExpenseResult(int Amount)
            {
                public int Doubled() => Amount * 2;
            }

            public sealed record SubmitExpenseLine(int ExpenseId, string Description);
            """, path: "Claimwick.Spending/Application/SubmitExpense/Outputs/SubmitExpenseResult.cs");

    /// <summary>LS5017 reports an Application type with no recognized role.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5017 reports an Application type with no recognized role")]
    public Task ReportsAnApplicationTypeWithNoRecognizedRole() =>
        Verify.AnalyzerAsync<UnclassifiedApplicationRoleAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class {|LS5017:ExpenseReportBuilder|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseReportBuilder.cs");

    /// <summary>LS5017 accepts a handler and a mappings class in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5017 accepts handler and mappings roles in Application")]
    public Task AcceptsHandlerAndMappingsRoles() =>
        Verify.AnalyzerAsync<UnclassifiedApplicationRoleAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class SubmitExpenseCommandHandler
            {
            }

            internal sealed class SubmitExpenseMappings
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS5017 accepts a role-less type inside the Inputs folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5017 accepts a role-less type in the Inputs folder")]
    public Task AcceptsARoleLessTypeInTheInputsFolder() =>
        Verify.AnalyzerAsync<UnclassifiedApplicationRoleAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class ExpenseReportBuilder
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/Inputs/ExpenseReportBuilder.cs");

    /// <summary>LS5017 accepts Context and ContextLoader types in a single use-case folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5017 accepts Context and ContextLoader in a use-case folder")]
    public Task AcceptsContextAndContextLoaderInAUseCaseFolder() =>
        Verify.AnalyzerAsync<UnclassifiedApplicationRoleAnalyzer>(
            [
                ("Claimwick.Spending/Application/UseCases/Expenses/SubmitExpense/SubmitExpenseContext.cs", """
                    namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseContext
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/UseCases/Expenses/SubmitExpense/SubmitExpenseContextLoader.cs", """
                    namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseContextLoader
                    {
                    }
                    """),
            ]);

    /// <summary>LS5017 reports a role-less type under a Contexts folder, since Contexts holds no exemption.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5017 reports a role-less type in the Contexts folder")]
    public Task ReportsARoleLessTypeInTheContextsFolder() =>
        Verify.AnalyzerAsync<UnclassifiedApplicationRoleAnalyzer>("""
            namespace Claimwick.Spending.Application.Contexts.Expenses;

            internal sealed class {|LS5017:ExpenseApprovalSnapshot|}
            {
            }
            """, path: "Claimwick.Spending/Application/Contexts/Expenses/ExpenseApprovalSnapshot.cs");

    /// <summary>LS5017 reports a role-less type in an Application file outside an Application folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5017 reports a role-less type in an Application file outside an Application folder")]
    public Task ReportsARoleLessTypeInAnApplicationFileOutsideAnApplicationFolder() =>
        Verify.AnalyzerAsync<UnclassifiedApplicationRoleAnalyzer>("""
            namespace Claimwick.Spending;

            internal sealed class {|LS5017:ExpenseReportBuilder|}
            {
            }
            """, path: "Claimwick.Spending/Expenses/SubmitExpenseCommandHandler.cs");

    /// <summary>LS5017 reports a role-less type in a Contracts folder of a module assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5017 reports a role-less type in a Contracts folder")]
    public Task ReportsARoleLessTypeInAContractsFolder() =>
        Verify.AnalyzerAsync<UnclassifiedApplicationRoleAnalyzer>("""
            namespace Claimwick.Spending.Contracts.Expenses;

            internal sealed class {|LS5017:ExpenseDetailBuilder|}
            {
            }
            """, assemblyName: "Claimwick.Spending", path: "Claimwick.Spending/Contracts/Expenses/ExpenseDetail.cs");

    /// <summary>LS5017 stays silent on Contracts and Platform assemblies.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5017 stays silent on Contracts and Platform assemblies")]
    public async Task StaysSilentOnContractsAndPlatformAssemblies()
    {
        await Verify.AnalyzerAsync<UnclassifiedApplicationRoleAnalyzer>(
            """
            namespace Claimwick.Spending.Contracts.Expenses;

            public sealed record ExpenseSummaryDto(string Title);
            """,
            assemblyName: "Claimwick.Spending.Contracts",
            path: "Claimwick.Spending.Contracts/Expenses/ExpenseSummaryDto.cs");

        await Verify.AnalyzerAsync<UnclassifiedApplicationRoleAnalyzer>(
            """
            namespace Claimwick.Platform.Access.Contracts;

            public sealed class AccessPolicy
            {
            }
            """,
            assemblyName: "Claimwick.Platform",
            path: "Claimwick.Platform/Access/Contracts/AccessPolicy.cs");
    }

    /// <summary>LS5015 reports a file under the src root with no layer folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports a file under the src root with no layer folder")]
    public Task ReportsAFileUnderTheSrcRootWithNoLayerFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("apps/api/src/Helpers/Expense.cs",
                "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 reports a file under a Hosts root with no layer folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports a file under a Hosts root with no layer folder")]
    public Task ReportsAFileUnderAHostsRootWithNoLayerFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Hosts/CustomHost/Expense.cs",
                "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 reports a file under a Modules root with no layer folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports a file under a Modules root with no layer folder")]
    public Task ReportsAFileUnderAModulesRootWithNoLayerFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Modules/CustomModule/Expense.cs",
                "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 reports flat refusal code and permission files at a module root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports flat refusal codes and permissions at a module root")]
    public Task ReportsFlatRefusalCodesAndPermissionsAtAModuleRoot() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [
                ("Claimwick.Spending/RefusalCodes.cs",
                    "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal static class RefusalCodes\n{\n}\n"),
                ("Claimwick.Spending/Permissions.cs",
                    "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal static class Permissions\n{\n}\n"),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 reports prefixed decision set, closed set, refusal code, and permission files at a module root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports prefixed decision set, closed set, refusal codes, and permissions at a module root")]
    public Task ReportsPrefixedDecisionSetClosedSetRefusalCodesAndPermissionsAtAModuleRoot() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [
                ("Claimwick.Spending/ExpenseEventDecisions.cs",
                    "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal static class ExpenseEventDecisions\n{\n}\n"),
                ("Claimwick.Spending/ExpenseClosedSets.cs",
                    "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal static class ExpenseClosedSets\n{\n}\n"),
                ("Claimwick.Spending/LendingRefusalCodes.cs",
                    "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal static class LendingRefusalCodes\n{\n}\n"),
                ("Claimwick.Spending/LendingPermissions.cs",
                    "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal static class LendingPermissions\n{\n}\n"),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 reports an AssemblyInfo file inside a case-drifted layer folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports an AssemblyInfo file inside a case-drifted layer folder")]
    public Task ReportsAnAssemblyInfoFileInACaseDriftedLayerFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [
                ("Claimwick.Spending/domain/AssemblyInfo.cs",
                    "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal sealed class DomainAssemblyInfoMarker\n{\n}\n"),
                ("Claimwick.Spending/application/AssemblyInfo.cs",
                    "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal sealed class ApplicationAssemblyInfoMarker\n{\n}\n"),
                ("Claimwick.Spending/DOMAIN/AssemblyInfo.cs",
                    "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal sealed class UpperDomainAssemblyInfoMarker\n{\n}\n"),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 stays silent on a src file when Implementation follows the project's own practice.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 stays silent on a src file with an own implementation")]
    public Task StaysSilentForASrcFileWithAnOwnImplementation() =>
        Verify.AnalyzerWithRecordsAsync<UnclassifiedCodeFileAnalyzer>(
            [("apps/api/src/Helpers/Expense.cs",
                "namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n")],
            [("Claimwick/.litespec/project.yaml", OwnImplementationProject)],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 reports a file when the declared LiteSpecLayer value names no known layer.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports a file with an unknown declared LiteSpecLayer")]
    public async Task ReportsAFileWithAnUnknownDeclaredLayer()
    {
        const string source = "namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n";

        var outsideClaimedRoot = await AnalyzeWithDeclaredLayerAsync(
            source,
            "/shared/Helpers/Expense.cs",
            "Claimwick.Spending",
            "Banana");

        var diagnostic = Assert.Single(outsideClaimedRoot);
        Assert.Equal("LS5015", diagnostic.Id);
        Assert.Equal(0, diagnostic.Location.SourceSpan.Start);
        Assert.Equal(0, diagnostic.Location.SourceSpan.Length);
        Assert.Equal("/shared/Helpers/Expense.cs", diagnostic.Location.SourceTree?.FilePath);

        var generated = await AnalyzeWithDeclaredLayerAsync(
            source,
            "Claimwick.Spending/Domain/Expense.generated.cs",
            "Claimwick.Spending",
            "Banana");

        Assert.Empty(generated);
    }

    /// <summary>Runs LS5015 over one source under a declared LiteSpecLayer build property.</summary>
    /// <param name="source">The C# source text to run the analyzer over.</param>
    /// <param name="path">The file path, whose layer folder places the file.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <param name="declaredLayer">The declared layer the build property states.</param>
    /// <returns>The diagnostics the analyzer reported.</returns>
    private static async Task<ImmutableArray<Diagnostic>> AnalyzeWithDeclaredLayerAsync(
        string source,
        string path,
        string assemblyName,
        string declaredLayer)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Parse);
        var tree = CSharpSyntaxTree.ParseText(SourceText.From(source, Encoding.UTF8), parseOptions, path);
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [tree],
            LoadReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, "The test source does not compile:\n" + string.Join("\n", errors));

        var build = new Dictionary<string, string> { [ClaimGate.LayerKey] = declaredLayer };
        var options = new AnalyzerOptions(
            ImmutableArray<AdditionalText>.Empty,
            new DeclaredLayerOptionsProvider(build));

        return await compilation
            .WithAnalyzers([new UnclassifiedCodeFileAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The running .NET assemblies, enough to compile any BCL-only test source.</summary>
    /// <returns>The metadata references of the running .NET assemblies.</returns>
    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return [.. paths
            .Where(path => Path.GetFileName(path) is var name
                && (name.StartsWith("System.", StringComparison.Ordinal) || name is "System.dll" or "netstandard.dll" or "mscorlib.dll"))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];
    }

    /// <summary>Supplies the build properties a test sets; a property the test leaves out is absent.</summary>
    private sealed class DeclaredLayerOptionsProvider : AnalyzerConfigOptionsProvider
    {
        /// <summary>Initializes a new instance of the <see cref="DeclaredLayerOptionsProvider"/> class.</summary>
        /// <param name="build">The build properties the test sets.</param>
        public DeclaredLayerOptionsProvider(IReadOnlyDictionary<string, string> build)
        {
            GlobalOptions = new BuildOptions(build);
        }

        /// <inheritdoc />
        public override AnalyzerConfigOptions GlobalOptions { get; }

        /// <inheritdoc />
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        /// <inheritdoc />
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;

        /// <summary>Reads build properties by key.</summary>
        private sealed class BuildOptions : AnalyzerConfigOptions
        {
            /// <summary>The build properties the test set.</summary>
            private readonly IReadOnlyDictionary<string, string> build;

            /// <summary>Initializes a new instance of the <see cref="BuildOptions"/> class.</summary>
            /// <param name="build">The build properties the test sets.</param>
            public BuildOptions(IReadOnlyDictionary<string, string> build)
            {
                this.build = build;
            }

            /// <inheritdoc />
            public override bool TryGetValue(string key, out string value)
            {
                if (build.TryGetValue(key, out var found))
                {
                    value = found;
                    return true;
                }

                value = string.Empty;
                return false;
            }
        }
    }
}
