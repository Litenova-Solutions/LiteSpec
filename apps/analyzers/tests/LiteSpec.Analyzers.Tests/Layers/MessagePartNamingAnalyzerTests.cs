using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2009, message part names.</summary>
public sealed class MessagePartNamingAnalyzerTests
{
    /// <summary>LS2009 reports a command part with a bare name in its inputs namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a command part with a bare name")]
    public Task ReportsACommandPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.SubmitExpense.Inputs
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.Application.SubmitExpense
            {
                public sealed record SubmitExpenseCommand(Inputs.ExpenseLine Line);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 accepts a command part named after its command.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a command part named after its command")]
    public Task AcceptsACommandPartNamedAfterItsCommand() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.SubmitExpense.Inputs
            {
                public sealed record SubmitExpenseCommandLine(decimal Amount);
            }

            namespace Shop.Spending.Application.SubmitExpense
            {
                public sealed record SubmitExpenseCommand(Inputs.SubmitExpenseCommandLine Line);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 reports a command result part with a bare name in its outputs namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a command result part with a bare name")]
    public Task ReportsACommandResultPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.SubmitExpense.Outputs
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.Application.SubmitExpense
            {
                public sealed record SubmitExpenseCommandResult(Outputs.ExpenseLine Line);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 accepts a command result part named after its result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a command result part named after its result")]
    public Task AcceptsACommandResultPartNamedAfterItsResult() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.SubmitExpense.Outputs
            {
                public sealed record SubmitExpenseCommandResultLine(decimal Amount);
            }

            namespace Shop.Spending.Application.SubmitExpense
            {
                public sealed record SubmitExpenseCommandResult(Outputs.SubmitExpenseCommandResultLine Line);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 reports a query part with a bare name in its inputs namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a query part with a bare name")]
    public Task ReportsAQueryPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.ListExpenses.Inputs
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.Application.ListExpenses
            {
                public sealed record ListExpensesQuery(Inputs.ExpenseLine Filter);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 accepts a query part named after its query.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a query part named after its query")]
    public Task AcceptsAQueryPartNamedAfterItsQuery() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.ListExpenses.Inputs
            {
                public sealed record ListExpensesQueryLine(decimal Amount);
            }

            namespace Shop.Spending.Application.ListExpenses
            {
                public sealed record ListExpensesQuery(Inputs.ListExpensesQueryLine Filter);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 reports a query result part with a bare name in its outputs namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a query result part with a bare name")]
    public Task ReportsAQueryResultPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.ListExpenses.Outputs
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.Application.ListExpenses
            {
                public sealed record ListExpensesQueryResult(Outputs.ExpenseLine[] Lines);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 accepts a query result part named after its result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a query result part named after its result")]
    public Task AcceptsAQueryResultPartNamedAfterItsResult() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.ListExpenses.Outputs
            {
                public sealed record ListExpensesQueryResultLine(decimal Amount);
            }

            namespace Shop.Spending.Application.ListExpenses
            {
                public sealed record ListExpensesQueryResult(Outputs.ListExpensesQueryResultLine[] Lines);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 ignores a domain event part with a bare name in its models namespace, because LS1022 owns Domain prefixes.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 ignores a domain event part with a bare name")]
    public Task IgnoresADomainEventPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Domain.Expenses.Events.Models
            {
                public sealed record ExpenseReceipt(string Number);
            }

            namespace Shop.Spending.Domain.Expenses.Events
            {
                public sealed record ExpenseSubmittedDomainEvent(Models.ExpenseReceipt Receipt);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS2009 accepts a domain event part named after its event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a domain event part named after its event")]
    public Task AcceptsADomainEventPartNamedAfterItsEvent() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Domain.Expenses.Events.Models
            {
                public sealed record ExpenseSubmittedDomainEventReceipt(string Number);
            }

            namespace Shop.Spending.Domain.Expenses.Events
            {
                public sealed record ExpenseSubmittedDomainEvent(Models.ExpenseSubmittedDomainEventReceipt Receipt);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS2009 reports a module event part with a bare name in its models namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a module event part with a bare name")]
    public Task ReportsAModuleEventPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Contracts.Expenses.Events.Models
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.Contracts.Expenses.Events
            {
                public sealed record ExpenseReimbursedModuleEvent(Models.ExpenseLine Line);
            }
            """, path: "Shop.Spending/Contracts/Source.cs");

    /// <summary>LS2009 accepts a module event part named after its event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a module event part named after its event")]
    public Task AcceptsAModuleEventPartNamedAfterItsEvent() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Contracts.Expenses.Events.Models
            {
                public sealed record ExpenseReimbursedModuleEventLine(decimal Amount);
            }

            namespace Shop.Spending.Contracts.Expenses.Events
            {
                public sealed record ExpenseReimbursedModuleEvent(Models.ExpenseReimbursedModuleEventLine Line);
            }
            """, path: "Shop.Spending/Contracts/Source.cs");

    /// <summary>LS2009 reports an integration event part with a bare name in its models namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports an integration event part with a bare name")]
    public Task ReportsAnIntegrationEventPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Contracts.Expenses.Events.Models
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.Contracts.Expenses.Events
            {
                public sealed record ExpenseSubmittedIntegrationEvent(Models.ExpenseLine Line);
            }
            """, path: "Shop.Spending/Contracts/Source.cs");

    /// <summary>LS2009 accepts an integration event part named after its event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts an integration event part named after its event")]
    public Task AcceptsAnIntegrationEventPartNamedAfterItsEvent() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Contracts.Expenses.Events.Models
            {
                public sealed record ExpenseSubmittedIntegrationEventLine(decimal Amount);
            }

            namespace Shop.Spending.Contracts.Expenses.Events
            {
                public sealed record ExpenseSubmittedIntegrationEvent(Models.ExpenseSubmittedIntegrationEventLine Line);
            }
            """, path: "Shop.Spending/Contracts/Source.cs");

    /// <summary>LS2009 reports a read model part with a bare name in its models namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a read model part with a bare name")]
    public Task ReportsAReadModelPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.ReadModels.ExpenseSummaries.Models
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.ReadModels.ExpenseSummaries
            {
                public sealed record ExpenseSummary(Models.ExpenseLine Line);
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2009 accepts a read model part named after its read model.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a read model part named after its read model")]
    public Task AcceptsAReadModelPartNamedAfterItsReadModel() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.ReadModels.ExpenseSummaries.Models
            {
                public sealed record ExpenseSummaryLine(decimal Amount);
            }

            namespace Shop.Spending.ReadModels.ExpenseSummaries
            {
                public sealed record ExpenseSummary(Models.ExpenseSummaryLine Line);
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2009 reports a request part with a bare name in its requests namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a request part with a bare name")]
    public Task ReportsARequestPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.WebApi.SubmitExpense.Requests
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.WebApi.SubmitExpense
            {
                public sealed record SubmitExpenseRequest(Requests.ExpenseLine Line);
            }
            """, path: "Shop.Spending/WebApi/Source.cs");

    /// <summary>LS2009 accepts a request part named after its request.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a request part named after its request")]
    public Task AcceptsARequestPartNamedAfterItsRequest() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.WebApi.SubmitExpense.Requests
            {
                public sealed record SubmitExpenseRequestLine(decimal Amount);
            }

            namespace Shop.Spending.WebApi.SubmitExpense
            {
                public sealed record SubmitExpenseRequest(Requests.SubmitExpenseRequestLine Line);
            }
            """, path: "Shop.Spending/WebApi/Source.cs");

    /// <summary>LS2009 reports a response part with a bare name in its responses namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a response part with a bare name")]
    public Task ReportsAResponsePartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.WebApi.SubmitExpense.Responses
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.WebApi.SubmitExpense
            {
                public sealed record SubmitExpenseResponse(Responses.ExpenseLine Line);
            }
            """, path: "Shop.Spending/WebApi/Source.cs");

    /// <summary>LS2009 accepts a response part named after its response.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a response part named after its response")]
    public Task AcceptsAResponsePartNamedAfterItsResponse() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.WebApi.SubmitExpense.Responses
            {
                public sealed record SubmitExpenseResponseLine(decimal Amount);
            }

            namespace Shop.Spending.WebApi.SubmitExpense
            {
                public sealed record SubmitExpenseResponse(Responses.SubmitExpenseResponseLine Line);
            }
            """, path: "Shop.Spending/WebApi/Source.cs");

    /// <summary>LS2009 reports a tool input part with a bare name in its inputs namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a tool input part with a bare name")]
    public Task ReportsAToolInputPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Mcp.SubmitExpense.Inputs
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.Mcp.SubmitExpense
            {
                public sealed record SubmitExpenseMcpToolInput(Inputs.ExpenseLine Line);
            }
            """, path: "Shop.Spending/Mcp/Source.cs");

    /// <summary>LS2009 accepts a tool input part named after its input.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a tool input part named after its input")]
    public Task AcceptsAToolInputPartNamedAfterItsInput() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Mcp.SubmitExpense.Inputs
            {
                public sealed record SubmitExpenseMcpToolInputLine(decimal Amount);
            }

            namespace Shop.Spending.Mcp.SubmitExpense
            {
                public sealed record SubmitExpenseMcpToolInput(Inputs.SubmitExpenseMcpToolInputLine Line);
            }
            """, path: "Shop.Spending/Mcp/Source.cs");

    /// <summary>LS2009 reports a tool output part with a bare name in its outputs namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a tool output part with a bare name")]
    public Task ReportsAToolOutputPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Mcp.SubmitExpense.Outputs
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.Mcp.SubmitExpense
            {
                public sealed record SubmitExpenseMcpToolOutput(Outputs.ExpenseLine Line);
            }
            """, path: "Shop.Spending/Mcp/Source.cs");

    /// <summary>LS2009 accepts a tool output part named after its output.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a tool output part named after its output")]
    public Task AcceptsAToolOutputPartNamedAfterItsOutput() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Mcp.SubmitExpense.Outputs
            {
                public sealed record SubmitExpenseMcpToolOutputLine(decimal Amount);
            }

            namespace Shop.Spending.Mcp.SubmitExpense
            {
                public sealed record SubmitExpenseMcpToolOutput(Outputs.SubmitExpenseMcpToolOutputLine Line);
            }
            """, path: "Shop.Spending/Mcp/Source.cs");

    /// <summary>LS2009 ignores a helper the owner does not reach.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 ignores a helper the owner does not reach")]
    public Task IgnoresAHelperTheOwnerDoesNotReach() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.SubmitExpense
            {
                public sealed record SubmitExpenseCommand(int ExpenseId);

                internal sealed class ExpensePageReader
                {
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 ignores a part in an unrelated namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 ignores a part in an unrelated namespace")]
    public Task IgnoresAPartInAnUnrelatedNamespace() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.Other
            {
                public sealed record ExpenseLine(int LineId);
            }

            namespace Shop.Spending.Application.SubmitExpense
            {
                public sealed record SubmitExpenseCommand(Other.ExpenseLine Line);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 reports a bare part beside its top-level command in the same inputs namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a bare part beside its top-level command in the same inputs namespace")]
    public Task ReportsABarePartBesideItsTopLevelCommandInTheSameInputsNamespace() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.SubmitExpense.Inputs
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);

                public sealed record SubmitExpenseCommand(ExpenseLine Line);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 accepts a part named after its top-level command in the same inputs namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a part named after its top-level command in the same inputs namespace")]
    public Task AcceptsAPartNamedAfterItsTopLevelCommandInTheSameInputsNamespace() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.Application.SubmitExpense.Inputs
            {
                public sealed record SubmitExpenseCommandLine(decimal Amount);

                public sealed record SubmitExpenseCommand(SubmitExpenseCommandLine Line);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2009 reports a route part with a bare name in its requests namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a route part with a bare name")]
    public Task ReportsARoutePartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.WebApi.ReadExpense.Requests
            {
                public sealed record {|LS2009:ExpenseKey|}(string Value);
            }

            namespace Shop.Spending.WebApi.ReadExpense
            {
                public sealed record ReadExpenseRoute(Requests.ExpenseKey Key);
            }
            """, path: "Shop.Spending/WebApi/Source.cs");

    /// <summary>LS2009 accepts a route part named after its route.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a route part named after its route")]
    public Task AcceptsARoutePartNamedAfterItsRoute() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.WebApi.ReadExpense.Requests
            {
                public sealed record ReadExpenseRouteKey(string Value);
            }

            namespace Shop.Spending.WebApi.ReadExpense
            {
                public sealed record ReadExpenseRoute(Requests.ReadExpenseRouteKey Key);
            }
            """, path: "Shop.Spending/WebApi/Source.cs");

    /// <summary>LS2009 reports a query string part with a bare name in its requests namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a query string part with a bare name")]
    public Task ReportsAQueryStringPartWithABareName() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.WebApi.ListExpenses.Requests
            {
                public sealed record {|LS2009:PageRange|}(int Page);
            }

            namespace Shop.Spending.WebApi.ListExpenses
            {
                public sealed record ListExpensesQueryString(Requests.PageRange Page);
            }
            """, path: "Shop.Spending/WebApi/Source.cs");

    /// <summary>LS2009 accepts a query string part named after its query string.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a query string part named after its query string")]
    public Task AcceptsAQueryStringPartNamedAfterItsQueryString() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.WebApi.ListExpenses.Requests
            {
                public sealed record ListExpensesQueryStringRange(int Page);
            }

            namespace Shop.Spending.WebApi.ListExpenses
            {
                public sealed record ListExpensesQueryString(Requests.ListExpensesQueryStringRange Page);
            }
            """, path: "Shop.Spending/WebApi/Source.cs");

    /// <summary>LS2009 reports a read model part with a bare name beside its suffixed read model.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 reports a read model part with a bare name beside its suffixed read model")]
    public Task ReportsAReadModelPartWithABareNameBesideItsSuffixedReadModel() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.ReadModels.ExpenseSummaries.Models
            {
                public sealed record {|LS2009:ExpenseLine|}(decimal Amount);
            }

            namespace Shop.Spending.ReadModels.ExpenseSummaries
            {
                public sealed record ExpenseSummaryReadModel(Models.ExpenseLine Line);
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2009 accepts a read model part named after its suffixed read model.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-result-parts-after-their-result</proves>
    [Fact(DisplayName = "LS2009 accepts a read model part named after its suffixed read model")]
    public Task AcceptsAReadModelPartNamedAfterItsSuffixedReadModel() =>
        Verify.AnalyzerAsync<MessagePartNamingAnalyzer>("""
            namespace Shop.Spending.ReadModels.ExpenseSummaries.Models
            {
                public sealed record ExpenseSummaryReadModelLine(decimal Amount);
            }

            namespace Shop.Spending.ReadModels.ExpenseSummaries
            {
                public sealed record ExpenseSummaryReadModel(Models.ExpenseSummaryReadModelLine Line);
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");
}
