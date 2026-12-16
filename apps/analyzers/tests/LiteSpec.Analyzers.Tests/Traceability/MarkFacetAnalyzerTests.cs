using LiteSpec.Analyzers.Rules.Traceability;
using LiteSpec.Analyzers.Tests.Support;
using static LiteSpec.Analyzers.Tests.Support.TraceabilityFixtures;

namespace LiteSpec.Analyzers.Tests.Traceability;

/// <summary>Tests for LS5016, the mark facet.</summary>
public sealed class MarkFacetAnalyzerTests
{
    /// <summary>LS5016 reports a facet on a handler, which carries a bare mark only.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 reports a facet on a handler")]
    public Task ReportsAFacetOnAHandler() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Claimwick.Spending;

                public interface ICommandHandler<TCommand, TResult>;

                public sealed class SubmitExpenseCommand;

                public sealed class SubmitExpenseCommandResult;

                /// <implements>{|LS5016:use-case/spending.submit-expense#inputs|}</implements>
                internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 reports a facet on a handler carrying an attribute mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 reports a facet on a handler attribute mark")]
    public Task ReportsAFacetOnAHandlerAttributeMark() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Claimwick.Spending;

                public interface ICommandHandler<TCommand, TResult>;

                public sealed class SubmitExpenseCommand;

                public sealed class SubmitExpenseCommandResult;

                internal sealed class ImplementsAttribute : Attribute
                {
                    public ImplementsAttribute(string id) { }
                }

                [Implements("{|LS5016:use-case/spending.submit-expense#inputs|}")]
                internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
                {
                }
                """)],
            [ProjectFile(marks: "attribute"), UseCase()]);

    /// <summary>LS5016 accepts a bare mark on a handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 accepts a bare mark on a handler")]
    public Task AcceptsABareMarkOnAHandler() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Claimwick.Spending;

                public interface ICommandHandler<TCommand, TResult>;

                public sealed class SubmitExpenseCommand;

                public sealed class SubmitExpenseCommandResult;

                /// <implements>use-case/spending.submit-expense</implements>
                internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 reports a malformed facet on a handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 reports a malformed facet on a handler")]
    public Task ReportsAMalformedFacetOnAHandler() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Claimwick.Spending;

                public interface ICommandHandler<TCommand, TResult>;

                public sealed class SubmitExpenseCommand;

                public sealed class SubmitExpenseCommandResult;

                /// <implements>{|LS5016:use-case/spending.submit-expense#Bad_Facet|}</implements>
                internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 reports a tenancy definition carrying no facet.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 reports a tenancy definition carrying no facet")]
    public Task ReportsATenancyDefinitionWithNoFacet() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                public interface ITenancyDefinition<TMessage>;

                public sealed class SubmitExpenseCommand;

                /// <implements>{|LS5016:use-case/spending.submit-expense|}</implements>
                internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 reports a tenancy definition carrying the audit facet.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 reports a tenancy definition carrying the audit facet")]
    public Task ReportsATenancyDefinitionWithTheAuditFacet() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                public interface ITenancyDefinition<TMessage>;

                public sealed class SubmitExpenseCommand;

                /// <implements>{|LS5016:use-case/spending.submit-expense#audit|}</implements>
                internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 accepts a tenancy definition carrying the tenancy facet.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 accepts a tenancy definition carrying the tenancy facet")]
    public Task AcceptsATenancyDefinitionWithTheTenancyFacet() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                public interface ITenancyDefinition<TMessage>;

                public sealed class SubmitExpenseCommand;

                /// <implements>use-case/spending.submit-expense#tenancy</implements>
                internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 reports a message definition requiring self carrying no facet.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 reports a message definition carrying no facet")]
    public Task ReportsAMessageDefinitionWithNoFacet() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                public interface IMessageDefinition<TMessage, TRequirement>;

                public sealed class RequiredSelf;

                public sealed class SubmitExpenseCommand;

                /// <implements>{|LS5016:use-case/spending.submit-expense|}</implements>
                internal sealed class SubmitExpenseMessageDefinition : IMessageDefinition<SubmitExpenseCommand, RequiredSelf>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 accepts a message definition carrying the authorization facet.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 accepts a message definition carrying the authorization facet")]
    public Task AcceptsAMessageDefinitionWithTheAuthorizationFacet() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                public interface IMessageDefinition<TMessage, TRequirement>;

                public sealed class RequiredSelf;

                public sealed class SubmitExpenseCommand;

                /// <implements>use-case/spending.submit-expense#authorization</implements>
                internal sealed class SubmitExpenseMessageDefinition : IMessageDefinition<SubmitExpenseCommand, RequiredSelf>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 reports a validator carrying no facet.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 reports a validator carrying no facet")]
    public Task ReportsAValidatorWithNoFacet() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                public interface IValidator<TMessage>;

                public sealed class SubmitExpenseCommand;

                /// <implements>{|LS5016:use-case/spending.submit-expense|}</implements>
                internal sealed class SubmitExpenseValidator : IValidator<SubmitExpenseCommand>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 accepts a validator carrying the validation facet.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 accepts a validator carrying the validation facet")]
    public Task AcceptsAValidatorWithTheValidationFacet() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                public interface IValidator<TMessage>;

                public sealed class SubmitExpenseCommand;

                /// <implements>use-case/spending.submit-expense#validation</implements>
                internal sealed class SubmitExpenseValidator : IValidator<SubmitExpenseCommand>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 reports a facet on a module entry, which carries a bare mark only.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 reports a facet on a module entry")]
    public Task ReportsAFacetOnAModuleEntry() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                public interface IModule;

                /// <implements>{|LS5016:module/spending#state|}</implements>
                internal sealed class SpendingModule : IModule
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 ignores a follows mark carrying a number sign.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 ignores a follows mark")]
    public Task IgnoresAFollowsMark() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Claimwick.Spending;

                public interface ICommandHandler<TCommand, TResult>;

                public sealed class SubmitExpenseCommand;

                public sealed class SubmitExpenseCommandResult;

                /// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
                /// <implements>use-case/spending.submit-expense</implements>
                internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
                {
                }
                """)],
            [ProjectFile(), UseCase()]);

    /// <summary>LS5016 ignores a proves mark carrying a number sign.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 ignores a proves mark")]
    public Task IgnoresAProvesMark() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Claimwick.Spending.Tests;

                public sealed class FactAttribute : Attribute;

                public sealed class ExpenseTests
                {
                    /// <proves>requirement/borrowing.borrow-latency#state</proves>
                    [Fact]
                    public void BorrowingStaysFast()
                    {
                    }
                }
                """)],
            [ProjectFile(), Requirement()]);

    /// <summary>LS5016 ignores a method operation anchor on a port.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5016 ignores a method operation anchor")]
    public Task IgnoresAMethodOperationAnchor() =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                /// <implements>external-system/payments</implements>
                public interface IPaymentPort
                {
                    /// <implements>external-system/payments#charge-card</implements>
                    void ChargeCard();
                }
                """)],
            [ProjectFile(), ExternalSystem()]);

    /// <summary>LS5016 accepts every valid proof plane on a scenario proves mark.</summary>
    /// <param name="claim">The proves claim under test.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Theory(DisplayName = "LS5016 accepts a valid proof plane on a scenario proves mark")]
    [InlineData("scenario/submit-expense.submitting-with-a-receipt-succeeds#domain")]
    [InlineData("scenario/submit-expense.submitting-with-a-receipt-succeeds#integration")]
    [InlineData("scenario/submit-expense.submitting-with-a-receipt-succeeds#http")]
    [InlineData("scenario/submit-expense.submitting-with-a-receipt-succeeds#live")]
    public Task AcceptsAValidProofPlaneOnAScenario(string claim) =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", ProvesSource(claim, reported: false))],
            [ProjectFile(), Scenario()]);

    /// <summary>LS5016 accepts every valid proof plane on a rule proves mark.</summary>
    /// <param name="claim">The proves claim under test.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Theory(DisplayName = "LS5016 accepts a valid proof plane on a rule proves mark")]
    [InlineData("rule/spending.receipt-required#domain")]
    [InlineData("rule/spending.receipt-required#integration")]
    [InlineData("rule/spending.receipt-required#http")]
    [InlineData("rule/spending.receipt-required#live")]
    public Task AcceptsAValidProofPlaneOnARule(string claim) =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", ProvesSource(claim, reported: false))],
            [ProjectFile(), Rule()]);

    /// <summary>LS5016 reports an invalid proof plane on a scenario proves mark.</summary>
    /// <param name="claim">The proves claim under test.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Theory(DisplayName = "LS5016 reports an invalid proof plane on a scenario proves mark")]
    [InlineData("scenario/submit-expense.submitting-with-a-receipt-succeeds#bogus")]
    [InlineData("scenario/submit-expense.submitting-with-a-receipt-succeeds#1bad")]
    public Task ReportsAnInvalidProofPlaneOnAScenario(string claim) =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", ProvesSource(claim, reported: true))],
            [ProjectFile(), Scenario()]);

    /// <summary>LS5016 reports an invalid proof plane on a rule proves mark.</summary>
    /// <param name="claim">The proves claim under test.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Theory(DisplayName = "LS5016 reports an invalid proof plane on a rule proves mark")]
    [InlineData("rule/spending.receipt-required#bogus")]
    [InlineData("rule/spending.receipt-required#1bad")]
    public Task ReportsAnInvalidProofPlaneOnARule(string claim) =>
        Verify.AnalyzerWithRecordsAsync<MarkFacetAnalyzer>(
            [("Shop.Spending/Application/Source.cs", ProvesSource(claim, reported: true))],
            [ProjectFile(), Rule()]);

    /// <summary>One test method source whose proves mark carries the claim, marked reported when LS5016 must fire on it.</summary>
    /// <param name="claim">The proves claim as written.</param>
    /// <param name="reported">Whether the claim carries the LS5016 span markup.</param>
    /// <returns>The test source text.</returns>
    private static string ProvesSource(string claim, bool reported)
    {
        var marked = reported ? "{|LS5016:" + claim + "|}" : claim;

        return $$"""
            using System;

            namespace Claimwick.Spending.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class ExpenseTests
            {
                /// <proves>{{marked}}</proves>
                [Fact]
                public void SubmittingWithAReceiptSucceeds()
                {
                }
            }
            """;
    }
}
