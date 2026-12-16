using LiteSpec.Analyzers.CodeFixes;
using LiteSpec.Analyzers.Rules.Traceability;
using LiteSpec.Analyzers.Tests.Support;
using static LiteSpec.Analyzers.Tests.Support.TraceabilityFixtures;

namespace LiteSpec.Analyzers.Tests.Traceability;

/// <summary>Tests for the LS5016 code fix: the facet it appends, corrects and removes, and its Fix All.</summary>
public sealed class AddFacetCodeFixTests
{
    /// <summary>Add facet appends the tenancy facet to a documentation tag mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Add facet appends the tenancy facet to a documentation tag mark")]
    public Task AddFacetAppendsToATagMark() =>
        Verify.CodeFixAsync<MarkFacetAnalyzer, AddFacetCodeFixProvider>(
            """
            namespace Claimwick.Spending;

            public interface ITenancyDefinition<TMessage>;

            public sealed class SubmitExpenseCommand;

            /// <implements>use-case/spending.submit-expense</implements>
            internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
            {
            }
            """,
            """
            namespace Claimwick.Spending;

            public interface ITenancyDefinition<TMessage>;

            public sealed class SubmitExpenseCommand;

            /// <implements>use-case/spending.submit-expense#tenancy</implements>
            internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
            {
            }
            """,
            "Add facet '#tenancy' to mark",
            [ProjectFile(), UseCase()],
            "Shop.Spending", path: "Shop.Spending/Application/Source.cs");

    /// <summary>Add facet appends the tenancy facet to an attribute mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Add facet appends the tenancy facet to an attribute mark")]
    public Task AddFacetAppendsToAnAttributeMark() =>
        Verify.CodeFixAsync<MarkFacetAnalyzer, AddFacetCodeFixProvider>(
            """
            using System;

            namespace Claimwick.Spending;

            public interface ITenancyDefinition<TMessage>;

            public sealed class SubmitExpenseCommand;

            internal sealed class ImplementsAttribute : Attribute
            {
                public ImplementsAttribute(string id) { }
            }

            [Implements("use-case/spending.submit-expense")]
            internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
            {
            }
            """,
            """
            using System;

            namespace Claimwick.Spending;

            public interface ITenancyDefinition<TMessage>;

            public sealed class SubmitExpenseCommand;

            internal sealed class ImplementsAttribute : Attribute
            {
                public ImplementsAttribute(string id) { }
            }

            [Implements("use-case/spending.submit-expense#tenancy")]
            internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
            {
            }
            """,
            "Add facet '#tenancy' to mark",
            [ProjectFile(marks: "attribute"), UseCase()],
            "Shop.Spending", path: "Shop.Spending/Application/Source.cs");

    /// <summary>Add facet corrects a wrong facet on a documentation tag mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Add facet corrects a wrong facet on a documentation tag mark")]
    public Task AddFacetCorrectsAWrongFacet() =>
        Verify.CodeFixAsync<MarkFacetAnalyzer, AddFacetCodeFixProvider>(
            """
            namespace Claimwick.Spending;

            public interface ITenancyDefinition<TMessage>;

            public sealed class SubmitExpenseCommand;

            /// <implements>use-case/spending.submit-expense#audit</implements>
            internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
            {
            }
            """,
            """
            namespace Claimwick.Spending;

            public interface ITenancyDefinition<TMessage>;

            public sealed class SubmitExpenseCommand;

            /// <implements>use-case/spending.submit-expense#tenancy</implements>
            internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
            {
            }
            """,
            "Correct mark facet to '#tenancy'",
            [ProjectFile(), UseCase()],
            "Shop.Spending", path: "Shop.Spending/Application/Source.cs");

    /// <summary>Add facet removes the facet from a handler mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Add facet removes the facet from a handler mark")]
    public Task AddFacetRemovesAFacetFromAHandler() =>
        Verify.CodeFixAsync<MarkFacetAnalyzer, AddFacetCodeFixProvider>(
            """
            using System;

            namespace Claimwick.Spending;

            public interface ICommandHandler<TCommand, TResult>;

            public sealed class SubmitExpenseCommand;

            public sealed class SubmitExpenseCommandResult;

            /// <implements>use-case/spending.submit-expense#inputs</implements>
            internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
            {
            }
            """,
            """
            using System;

            namespace Claimwick.Spending;

            public interface ICommandHandler<TCommand, TResult>;

            public sealed class SubmitExpenseCommand;

            public sealed class SubmitExpenseCommandResult;

            /// <implements>use-case/spending.submit-expense</implements>
            internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
            {
            }
            """,
            "Remove facet from mark",
            [ProjectFile(), UseCase()],
            "Shop.Spending", path: "Shop.Spending/Application/Source.cs");

    /// <summary>Fix All adds every missing facet in scope.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Fix All adds every missing facet in scope")]
    public Task FixAllAddsEveryMissingFacet() =>
        Verify.CodeFixAllAsync<MarkFacetAnalyzer, AddFacetCodeFixProvider>(
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                public interface ITenancyDefinition<TMessage>;

                public interface IAuditDefinition<TMessage>;

                public sealed class SubmitExpenseCommand;

                /// <implements>use-case/spending.submit-expense</implements>
                internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
                {
                }

                /// <implements>use-case/spending.submit-expense</implements>
                internal sealed class SubmitExpenseAuditDefinition : IAuditDefinition<SubmitExpenseCommand>
                {
                }
                """)],
            [("Shop.Spending/Application/Source.cs", """
                namespace Claimwick.Spending;

                public interface ITenancyDefinition<TMessage>;

                public interface IAuditDefinition<TMessage>;

                public sealed class SubmitExpenseCommand;

                /// <implements>use-case/spending.submit-expense#tenancy</implements>
                internal sealed class SubmitExpenseTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
                {
                }

                /// <implements>use-case/spending.submit-expense#audit</implements>
                internal sealed class SubmitExpenseAuditDefinition : IAuditDefinition<SubmitExpenseCommand>
                {
                }
                """)],
            [ProjectFile(), UseCase()],
            "AddFacet");

    /// <summary>Remove plane strips an invalid proof plane from a scenario proves mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Remove plane strips an invalid proof plane from a scenario mark")]
    public Task RemovePlaneStripsAnInvalidPlaneFromAScenarioMark() =>
        Verify.CodeFixAsync<MarkFacetAnalyzer, AddFacetCodeFixProvider>(
            """
            using System;

            namespace Claimwick.Spending.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class ExpenseTests
            {
                /// <proves>scenario/submit-expense.submitting-with-a-receipt-succeeds#bogus</proves>
                [Fact]
                public void SubmittingWithAReceiptSucceeds()
                {
                }
            }
            """,
            """
            using System;

            namespace Claimwick.Spending.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class ExpenseTests
            {
                /// <proves>scenario/submit-expense.submitting-with-a-receipt-succeeds</proves>
                [Fact]
                public void SubmittingWithAReceiptSucceeds()
                {
                }
            }
            """,
            "Remove plane from mark",
            [ProjectFile(), Scenario()],
            "Shop.Spending", path: "Shop.Spending/Application/Source.cs");

    /// <summary>Remove plane strips a malformed proof plane from a scenario proves mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Remove plane strips a malformed proof plane from a scenario mark")]
    public Task RemovePlaneStripsAMalformedPlaneFromAScenarioMark() =>
        Verify.CodeFixAsync<MarkFacetAnalyzer, AddFacetCodeFixProvider>(
            """
            using System;

            namespace Claimwick.Spending.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class ExpenseTests
            {
                /// <proves>scenario/submit-expense.submitting-with-a-receipt-succeeds#1bad</proves>
                [Fact]
                public void SubmittingWithAReceiptSucceeds()
                {
                }
            }
            """,
            """
            using System;

            namespace Claimwick.Spending.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class ExpenseTests
            {
                /// <proves>scenario/submit-expense.submitting-with-a-receipt-succeeds</proves>
                [Fact]
                public void SubmittingWithAReceiptSucceeds()
                {
                }
            }
            """,
            "Remove plane from mark",
            [ProjectFile(), Scenario()],
            "Shop.Spending", path: "Shop.Spending/Application/Source.cs");

    /// <summary>Remove plane strips an invalid proof plane from a rule proves mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Remove plane strips an invalid proof plane from a rule mark")]
    public Task RemovePlaneStripsAnInvalidPlaneFromARuleMark() =>
        Verify.CodeFixAsync<MarkFacetAnalyzer, AddFacetCodeFixProvider>(
            """
            using System;

            namespace Claimwick.Spending.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class ExpenseTests
            {
                /// <proves>rule/spending.receipt-required#bogus</proves>
                [Fact]
                public void ReceiptIsRequired()
                {
                }
            }
            """,
            """
            using System;

            namespace Claimwick.Spending.Tests;

            public sealed class FactAttribute : Attribute;

            public sealed class ExpenseTests
            {
                /// <proves>rule/spending.receipt-required</proves>
                [Fact]
                public void ReceiptIsRequired()
                {
                }
            }
            """,
            "Remove plane from mark",
            [ProjectFile(), Rule()],
            "Shop.Spending", path: "Shop.Spending/Application/Source.cs");
}
