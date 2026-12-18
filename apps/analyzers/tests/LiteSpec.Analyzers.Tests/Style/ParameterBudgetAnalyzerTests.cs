using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Style;

/// <summary>Tests for LS3006, the parameter budget on methods, constructors and records.</summary>
public sealed class ParameterBudgetAnalyzerTests
{
    /// <summary>LS3006 reports a method with six parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a method with six parameters")]
    public Task ReportsAMethodWithSixParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void {|LS3006:ApproveExpense|}(string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports the same breach in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports the same breach in Application")]
    public Task ReportsTheSameBreachInApplication() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal sealed class ExpenseDrafts
                    {
                        public void {|LS3006:SaveDraft|}(string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 accepts a method with five parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 accepts a method with five parameters")]
    public Task AcceptsAMethodWithFiveParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public void ApproveExpense(string employee, string department, string project, string currency, decimal amount)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 excludes the cancellation token from the method count.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 excludes the cancellation token from the method count")]
    public Task ExcludesTheCancellationTokenFromTheMethodCount() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;

                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        public Task ApproveExpenseAsync(string employee, string department, string project, string currency, decimal amount, CancellationToken cancellationToken) => Task.CompletedTask;
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports a non-DI constructor with six parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a non-DI constructor with six parameters")]
    public Task ReportsANonDependencyConstructorWithSixParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseReport.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpenseReport
                    {
                        public {|LS3006:ExpenseReport|}(string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 ignores a dependency constructor with seven services.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 ignores a dependency constructor with seven services")]
    public Task IgnoresADependencyConstructorWithSevenServices() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    namespace Claimwick.Spending.Application.SubmitExpense;

                    internal interface IExpenseRepository;

                    internal interface IEmployeeDirectory;

                    internal interface IProjectLedger;

                    internal interface ICurrencyRates;

                    internal interface IReceiptStore;

                    internal interface IAuditLog;

                    internal interface INotificationCenter;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        public SubmitExpenseCommandHandler(
                            IExpenseRepository expenses,
                            IEmployeeDirectory directory,
                            IProjectLedger ledger,
                            ICurrencyRates rates,
                            IReceiptStore receipts,
                            IAuditLog audit,
                            INotificationCenter notifications)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 ignores a dependency constructor that takes concrete and abstract service classes beside interfaces.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 ignores a dependency constructor with service classes")]
    public Task IgnoresADependencyConstructorWithServiceClasses() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Application/ApproveExpense/ApproveExpenseCommandHandler.cs", """
                    namespace Claimwick.Spending.Application.ApproveExpense;

                    internal interface IExpenseRepository;

                    internal interface IEmployeeDirectory;

                    internal abstract class Clock;

                    internal sealed class ApprovalLimits;

                    internal sealed class ReimbursementCalculation;

                    internal sealed class CurrencyCatalog;

                    internal sealed class ApproveExpenseCommandHandler
                    {
                        public ApproveExpenseCommandHandler(
                            IExpenseRepository expenses,
                            IEmployeeDirectory directory,
                            Clock clock,
                            ApprovalLimits limits,
                            ReimbursementCalculation reimbursement,
                            CurrencyCatalog currencies)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports a constructor that takes a value beside its services.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a constructor that takes a value beside its services")]
    public Task ReportsAConstructorThatTakesAValueBesideItsServices() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Application/ApproveExpense/ExpenseApproval.cs", """
                    namespace Claimwick.Spending.Application.ApproveExpense;

                    internal interface IExpenseRepository;

                    internal interface IEmployeeDirectory;

                    internal sealed class ApprovalLimits;

                    internal sealed class ReimbursementCalculation;

                    internal sealed record ExpenseNote(string Text);

                    internal sealed class ExpenseApproval
                    {
                        public {|LS3006:ExpenseApproval|}(
                            IExpenseRepository expenses,
                            IEmployeeDirectory directory,
                            ApprovalLimits limits,
                            ReimbursementCalculation reimbursement,
                            ExpenseNote note,
                            string reviewer)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports a record with seven positional parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a record with seven positional parameters")]
    public Task ReportsARecordWithSevenPositionalParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseReport.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed record {|LS3006:ExpenseReport|}(string Employee, string Department, string Project, string Currency, decimal Amount, string Note, string Reviewer);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports a record struct with seven positional parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a record struct with seven positional parameters")]
    public Task ReportsARecordStructWithSevenPositionalParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseTotal.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal readonly record struct {|LS3006:ExpenseTotal|}(string Employee, string Department, string Project, string Currency, decimal Amount, string Note, string Reviewer);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 accepts a record with six positional parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 accepts a record with six positional parameters")]
    public Task AcceptsARecordWithSixPositionalParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseReport.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed record ExpenseReport(string Employee, string Department, string Project, string Currency, decimal Amount, string Note);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 ignores a breach in a file the layer rules cannot place.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 ignores a breach in a file the layer rules cannot place")]
    public Task IgnoresABreachInAnUnplacedFile() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Unknown/Scratch/ExpensePolicies.cs", """
                    namespace Claimwick.Unknown.Scratch;

                    internal sealed class ExpensePolicies
                    {
                        public void ApproveExpense(string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Unknown");

    /// <summary>LS3006 ignores framework-injected parameters on an endpoint handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 ignores framework-injected parameters on an endpoint handler")]
    public Task IgnoresFrameworkInjectedParametersOnAnEndpointHandler() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/SubmitExpense/HttpStubs.cs", """
                    namespace Microsoft.AspNetCore.Http;

                    public sealed class HttpContext
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    using Microsoft.AspNetCore.Http;

                    namespace Claimwick.Spending.WebApi.SubmitExpense;

                    public interface IEndpoint
                    {
                    }

                    internal interface IExpenseRepository;

                    internal interface IAuditLog;

                    internal sealed class SubmitExpenseEndpoint : IEndpoint
                    {
                        public void Handle(HttpContext context, IExpenseRepository expenses, IAuditLog audit, string employee, string department, string project, string currency, decimal amount)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports an endpoint handler with six business parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports an endpoint handler with six business parameters")]
    public Task ReportsAnEndpointHandlerWithSixBusinessParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/SubmitExpense/HttpStubs.cs", """
                    namespace Microsoft.AspNetCore.Http;

                    public sealed class HttpContext
                    {
                    }
                    """),
                ("Claimwick.Spending/WebApi/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    using Microsoft.AspNetCore.Http;

                    namespace Claimwick.Spending.WebApi.SubmitExpense;

                    public interface IEndpoint
                    {
                    }

                    internal interface IExpenseRepository;

                    internal sealed class SubmitExpenseEndpoint : IEndpoint
                    {
                        public void {|LS3006:Handle|}(HttpContext context, IExpenseRepository expenses, string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 ignores injected services and the session on a middleware invoke.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 ignores injected services and the session on a middleware invoke")]
    public Task IgnoresInjectedServicesAndTheSessionOnAMiddlewareInvoke() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Pipeline/HttpStubs.cs", """
                    namespace Microsoft.AspNetCore.Http;

                    public sealed class HttpContext
                    {
                    }
                    """),
                ("Claimwick.Spending/Infrastructure/Pipeline/SessionMiddleware.cs", """
                    using System.Threading.Tasks;
                    using Microsoft.AspNetCore.Http;

                    namespace Claimwick.Spending.Infrastructure.Pipeline;

                    internal interface IVerifiedSessionStore;

                    internal sealed class VerifiedSession
                    {
                    }

                    internal sealed class SessionMiddleware
                    {
                        public Task InvokeAsync(HttpContext context, IVerifiedSessionStore sessions, VerifiedSession session, string tenant, string workspace, string actor, string trace, string channel)
                        {
                            return Task.CompletedTask;
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports a middleware invoke with six business parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a middleware invoke with six business parameters")]
    public Task ReportsAMiddlewareInvokeWithSixBusinessParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Pipeline/HttpStubs.cs", """
                    namespace Microsoft.AspNetCore.Http;

                    public sealed class HttpContext
                    {
                    }
                    """),
                ("Claimwick.Spending/Infrastructure/Pipeline/SessionMiddleware.cs", """
                    using System.Threading.Tasks;
                    using Microsoft.AspNetCore.Http;

                    namespace Claimwick.Spending.Infrastructure.Pipeline;

                    internal sealed class SessionMiddleware
                    {
                        public Task {|LS3006:InvokeAsync|}(HttpContext context, string tenant, string workspace, string actor, string trace, string channel, string region)
                        {
                            return Task.CompletedTask;
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 ignores a security principal beside five business parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 ignores a security principal beside five business parameters")]
    public Task IgnoresASecurityPrincipalBesideFiveBusinessParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Application/ApproveExpense/ExpensePolicies.cs", """
                    using System.Security.Claims;

                    namespace Claimwick.Spending.Application.ApproveExpense;

                    internal sealed class ExpensePolicies
                    {
                        public void ApproveExpense(ClaimsPrincipal principal, string employee, string department, string project, string currency, decimal amount)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 ignores a record in an adapter Models folder, whose shape the card feed sets.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 ignores a wire type of an external system")]
    public Task IgnoresAWireTypeOfAnExternalSystem() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/CardFeed/Models/CardFeedTransaction.cs", """
                    namespace Claimwick.Spending.Infrastructure.CardFeed;

                    internal sealed record CardFeedTransaction(string CardNumber, string Merchant, string MerchantCategory, decimal Amount, string Currency, string AuthorizationCode, string PostedOn, string Reference);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports the same record outside Models, where the adapter owns its shape.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports the same record in an adapter Parts folder")]
    public Task ReportsTheSameRecordInAnAdapterPartsFolder() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/CardFeed/Parts/CardFeedTransaction.cs", """
                    namespace Claimwick.Spending.Infrastructure.CardFeed;

                    internal sealed record {|LS3006:CardFeedTransaction|}(string CardNumber, string Merchant, string MerchantCategory, decimal Amount, string Currency, string AuthorizationCode, string PostedOn, string Reference);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports a record under Persistence, whose rows the module designs.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports a record in a Persistence Models folder")]
    public Task ReportsARecordInAPersistenceModelsFolder() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Models/CardFeedTransaction.cs", """
                    namespace Claimwick.Spending.Infrastructure.CardFeed;

                    internal sealed record {|LS3006:CardFeedTransaction|}(string CardNumber, string Merchant, string MerchantCategory, decimal Amount, string Currency, string AuthorizationCode, string PostedOn, string Reference);
                    """),
            ],
            assemblyName: "Claimwick.Spending");

/// <summary>LS3006 excludes the this receiver from the extension method count.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 excludes the this receiver from the extension method count")]
    public Task AcceptsAnExtensionMethodWithFiveParametersBesideItsThisReceiver() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseText.cs", """
                    using System;

                    namespace Claimwick.Spending.Domain;

                    internal static class ExpenseTextExtensions
                    {
                        public static string Format(this string employee, string department, string project, string currency, decimal amount, string note) =>
                            string.Join(" ", employee, department, project, currency);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 reports an extension method with six parameters beside its this receiver.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 reports an extension method with six parameters beside its this receiver")]
    public Task ReportsAnExtensionMethodWithSixParametersBesideItsThisReceiver() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseText.cs", """
                    using System;

                    namespace Claimwick.Spending.Domain;

                    internal static class ExpenseTextExtensions
                    {
                        public static string {|LS3006:Format|}(this string employee, string department, string project, string currency, decimal amount, string note, string reviewer) =>
                            string.Join(" ", employee, department, project, currency);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 ignores a private reconstruction constructor with seven parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 ignores a private reconstruction constructor with seven parameters")]
    public Task IgnoresAPrivateReconstructionConstructorWithSevenParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expense.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed record ExpenseDraftData(string Employee, string Department, string Project, string Currency, decimal Amount, string Note);

                    internal sealed class Expense
                    {
                        private Expense(string employee, string department, string project, string currency, decimal amount, string note, string reviewer)
                        {
                        }

                        public static Expense Restore(ExpenseDraftData draft) =>
                            new(draft.Employee, draft.Department, draft.Project, draft.Currency, draft.Amount, draft.Note, "audit");
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 still reports a private method with six parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 still reports a private method with six parameters")]
    public Task ReportsAPrivateMethodWithSixParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpensePolicies.cs", """
                    namespace Claimwick.Spending.Domain;

                    internal sealed class ExpensePolicies
                    {
                        private void {|LS3006:ApproveExpense|}(string employee, string department, string project, string currency, decimal amount, string note)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3006 exempts the Platform NotificationEnvelope record carrying seven positional parameters.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 exempts Platform NotificationEnvelope with seven positional parameters")]
    public Task ExemptsPlatformNotificationEnvelopeWithSevenPositionalParameters() =>
        Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Platform/Notifications/NotificationEnvelope.cs", """
                    using System.Collections.Generic;

                    namespace Claimwick.Platform.Notifications;

                    public sealed record NotificationEnvelope(
                        string TemplateKey,
                        string[] Channels,
                        string ConsentRule,
                        string Locale,
                        string DeduplicationKey,
                        string Audience,
                        Dictionary<string, object?> Parameters);
                    """),
            ],
            assemblyName: "Claimwick.Platform");

    /// <summary>LS3006 still reports another seven-parameter Platform record and a non-Platform NotificationEnvelope.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#keep-implementation-style-consistent</proves>
    [Fact(DisplayName = "LS3006 still reports non-exempt seven-parameter records")]
    public async Task ReportsNonExemptSevenParameterRecords()
    {
        await Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Platform/Notifications/OtherEnvelope.cs", """
                    namespace Claimwick.Platform.Notifications;

                    public sealed record {|LS3006:OtherEnvelope|}(string One, string Two, string Three, string Four, string Five, string Six, string Seven);
                    """),
            ],
            assemblyName: "Claimwick.Platform");

        await Verify.AnalyzerAsync<ParameterBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Application/Notifications/NotificationEnvelope.cs", """
                    namespace Claimwick.Spending.Application.Notifications;

                    public sealed record {|LS3006:NotificationEnvelope|}(string One, string Two, string Three, string Four, string Five, string Six, string Seven);
                    """),
            ],
            assemblyName: "Claimwick.Spending");
    }
}
