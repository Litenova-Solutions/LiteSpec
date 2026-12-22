using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for the LS2022 event translation purity check.</summary>
public sealed class EventTranslationPurityTests
{
    /// <summary>LS2022 accepts a translator copying only from its domain event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#stage-declared-module-and-integration-events-in-the-commit</proves>
    [Fact(DisplayName = "LS2022 accepts a translator copying only from its domain event")]
    public Task AcceptsATranslatorCopyingOnlyFromItsDomainEvent() =>
        Verify.AnalyzerAsync<EventPublishedByUserCodeAnalyzer>("""
            namespace Shop.Loans;

            public sealed record ExpenseApprovedDomainEvent(string ExpenseId, string ApprovedBy);

            public sealed class ExpenseApprovedModuleEvent
            {
                public string ExpenseId { get; init; } = string.Empty;

                public string ApprovedBy { get; init; } = string.Empty;

                public static ExpenseApprovedModuleEvent From(ExpenseApprovedDomainEvent domainEvent) => new()
                {
                    ExpenseId = domainEvent.ExpenseId,
                    ApprovedBy = domainEvent.ApprovedBy,
                };
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2022 reports a translator copying from outside its domain event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#stage-declared-module-and-integration-events-in-the-commit</proves>
    [Fact(DisplayName = "LS2022 reports a translator copying from outside its domain event")]
    public Task ReportsATranslatorCopyingFromOutsideItsDomainEvent() =>
        Verify.AnalyzerAsync<EventPublishedByUserCodeAnalyzer>("""
            namespace Shop.Loans;

            public sealed record ExpenseApprovedDomainEvent(string ExpenseId, string ApprovedBy);

            public sealed class Expense
            {
                public string Id { get; } = string.Empty;
            }

            public sealed class ExpenseApprovedModuleEvent
            {
                public string ExpenseId { get; init; } = string.Empty;

                public string ApprovedBy { get; init; } = string.Empty;

                public static ExpenseApprovedModuleEvent From(ExpenseApprovedDomainEvent domainEvent, Expense expense) => new()
                {
                    ExpenseId = expense.{|LS2022:Id|},
                    ApprovedBy = domainEvent.ApprovedBy,
                };
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2022 reports a translator leaving a published field unassigned.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#stage-declared-module-and-integration-events-in-the-commit</proves>
    [Fact(DisplayName = "LS2022 reports a translator leaving a published field unassigned")]
    public Task ReportsATranslatorLeavingAFieldUnassigned() =>
        Verify.AnalyzerAsync<EventPublishedByUserCodeAnalyzer>("""
            namespace Shop.Loans;

            public sealed record ExpenseApprovedDomainEvent(string ExpenseId, string ApprovedBy);

            public sealed class ExpenseApprovedModuleEvent
            {
                public string ExpenseId { get; init; } = string.Empty;

                public string ApprovedBy { get; init; } = string.Empty;

                public static ExpenseApprovedModuleEvent From(ExpenseApprovedDomainEvent domainEvent) => new {|LS2022:ExpenseApprovedModuleEvent|}()
                {
                    ExpenseId = domainEvent.ExpenseId,
                };
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2022 accepts a From method on a type that is no event translator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#stage-declared-module-and-integration-events-in-the-commit</proves>
    [Fact(DisplayName = "LS2022 accepts a From method on a non-translator type")]
    public Task AcceptsAFromMethodOnANonTranslatorType() =>
        Verify.AnalyzerAsync<EventPublishedByUserCodeAnalyzer>("""
            namespace Shop.Loans;

            public sealed record ExpenseApprovedDomainEvent(string ExpenseId, string ApprovedBy);

            public sealed class Expense
            {
                public string Id { get; } = string.Empty;
            }

            public sealed class ExpenseView
            {
                public string ExpenseId { get; init; } = string.Empty;

                public static ExpenseView From(ExpenseApprovedDomainEvent domainEvent, Expense expense) => new()
                {
                    ExpenseId = expense.Id,
                };
            }
            """, path: "Shop.Spending/Application/Source.cs");
}
