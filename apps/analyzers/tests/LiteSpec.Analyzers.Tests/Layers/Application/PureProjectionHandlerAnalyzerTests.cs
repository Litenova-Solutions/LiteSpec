using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2051, the pure projection handler rule.</summary>
public sealed class PureProjectionHandlerAnalyzerTests
{
    /// <summary>LS2051 reports a session held by a projection.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports a session held by a projection")]
    public Task ReportsASessionHeldByAProjection() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed class ExpenseSummary
            {
            }

            public sealed class ExpenseSubmitted
            {
                public Guid Id { get; }
            }

            public interface IProjection<TReadModel, TKey, TEvent>
            {
            }

            public interface IDocumentSession
            {
            }

            internal sealed class ExpenseSummaryOnExpenseSubmittedProjection({|LS2051:IDocumentSession|} session)
                : IProjection<ExpenseSummary, Guid, ExpenseSubmitted>
            {
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 reports a repository held by a projection.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports a repository held by a projection")]
    public Task ReportsARepositoryHeldByAProjection() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed class ExpenseSummary
            {
            }

            public sealed class ExpenseSubmitted
            {
                public Guid Id { get; }
            }

            public interface IProjection<TReadModel, TKey, TEvent>
            {
            }

            public interface IExpenseSummaryRepository
            {
                ExpenseSummary? Find(Guid id);
            }

            internal sealed class ExpenseSummaryOnExpenseSubmittedProjection({|LS2051:IExpenseSummaryRepository|} summaryRepository)
                : IProjection<ExpenseSummary, Guid, ExpenseSubmitted>
            {
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 reports a database context held by a projection.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports a database context held by a projection")]
    public Task ReportsADatabaseContextHeldByAProjection() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed class ExpenseSummary
            {
            }

            public sealed class ExpenseSubmitted
            {
                public Guid Id { get; }
            }

            public interface IProjection<TReadModel, TKey, TEvent>
            {
            }

            public abstract class DbContext
            {
            }

            public sealed class ExpenseDocuments : DbContext
            {
            }

            internal sealed class ExpenseSummaryOnExpenseSubmittedProjection({|LS2051:ExpenseDocuments|} documents)
                : IProjection<ExpenseSummary, Guid, ExpenseSubmitted>
            {
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 reports a mediator held by a stateful projection.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports a mediator held by a stateful projection")]
    public Task ReportsAMediatorHeldByAStatefulProjection() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed class ExpenseSummary
            {
            }

            public sealed class ExpenseSubmitted
            {
                public Guid Id { get; }
            }

            public interface IStatefulProjection<TReadModel, TKey, TEvent>
            {
            }

            public interface IQueryMediator
            {
            }

            internal sealed class ExpenseSummaryOnExpenseSubmittedProjection({|LS2051:IQueryMediator|} queryMediator)
                : IStatefulProjection<ExpenseSummary, Guid, ExpenseSubmitted>
            {
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 reports a port held by a projection.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports a port held by a projection")]
    public Task ReportsAPortHeldByAProjection() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>(
            [("Shop.Spending/ReadModels/ExpenseSummaries/Projection.cs", """
                using System;
                using Shop.Loans.Ports;

                namespace Shop.Loans;

                public sealed class ExpenseSummary
                {
                }

                public sealed class ExpenseSubmitted
                {
                    public Guid Id { get; }
                }

                public interface IProjection<TReadModel, TKey, TEvent>
                {
                }

                internal sealed class ExpenseSummaryOnExpenseSubmittedProjection({|LS2051:ILoanPort|} loanPort)
                    : IProjection<ExpenseSummary, Guid, ExpenseSubmitted>
                {
                }
                """),
            ("Shop.Spending/ReadModels/ExpenseSummaries/Ports.cs", """
                namespace Shop.Loans.Ports;

                public interface ILoanPort
                {
                    decimal ReadLimit();
                }
                """)]);

    /// <summary>LS2051 accepts a projection computing from the event alone.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 accepts a projection computing from the event alone")]
    public Task AcceptsAProjectionComputingFromTheEventAlone() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            using System;
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class ExpenseSummary
            {
                public decimal Total { get; }

                public ExpenseSummary(decimal total)
                {
                    Total = total;
                }
            }

            public sealed class ExpenseSubmitted
            {
                public Guid Id { get; }

                public decimal Amount { get; }
            }

            public interface IProjection<TReadModel, TKey, TEvent>
            {
                IReadOnlyList<TReadModel> Project(TEvent @event);
            }

            internal sealed class ExpenseSummaryOnExpenseSubmittedProjection
                : IProjection<ExpenseSummary, Guid, ExpenseSubmitted>
            {
                public IReadOnlyList<ExpenseSummary> Project(ExpenseSubmitted @event) =>
                    [new ExpenseSummary(@event.Amount)];
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 reports a session held by a plain read model type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports a session held by a plain read model type")]
    public Task ReportsASessionHeldByAPlainReadModelType() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            namespace Shop.Loans;

            public interface IDocumentSession
            {
            }

            internal sealed class ExpenseSummaryReader({|LS2051:IDocumentSession|} session)
            {
                public void Read()
                {
                }
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 reports an event handler contract on a plain read model type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports an event handler contract on a plain read model type")]
    public Task ReportsAnEventHandlerContractOnAPlainReadModelType() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            namespace Shop.Loans;

            public interface IEventHandler<TEvent>
            {
            }

            public sealed class ExpenseSubmitted
            {
            }

            internal sealed class {|LS2051:ExpenseSummaryCatcher|} : IEventHandler<ExpenseSubmitted>
            {
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 reports a read context held by a plain read model type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports a read context held by a plain read model type")]
    public Task ReportsAReadContextHeldByAPlainReadModelType() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            namespace Shop.Loans;

            public interface IReadDbContext
            {
            }

            internal sealed class ExpenseSummaryReader({|LS2051:IReadDbContext|} context)
            {
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 reports an entity framework reference held by a plain read model type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports an entity framework reference held by a plain read model type")]
    public Task ReportsAnEntityFrameworkReferenceHeldByAPlainReadModelType() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            namespace Microsoft.EntityFrameworkCore
            {
                public abstract class DbContext
                {
                }
            }

            namespace Shop.Loans
            {
                using Microsoft.EntityFrameworkCore;

                internal sealed class ExpenseSummaryReader({|LS2051:DbContext|} context)
                {
                }
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 reports a repository held by a plain read model type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports a repository held by a plain read model type")]
    public Task ReportsARepositoryHeldByAPlainReadModelType() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IExpenseRepository
            {
                int Count();
            }

            internal sealed class ExpenseSummaryReader({|LS2051:IExpenseRepository|} expenseRepository)
            {
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 reports a static writer class under read models.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 reports a static writer class under read models")]
    public Task ReportsAStaticWriterClassUnderReadModels() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            namespace Shop.Loans;

            internal static class {|LS2051:ExpenseSummaryWriter|}
            {
                public static int Count() => 0;
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 accepts a plain read model type with no dependencies.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 accepts a plain read model type with no dependencies")]
    public Task AcceptsAPlainReadModelTypeWithNoDependencies() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            namespace Shop.Loans;

            internal sealed class ExpenseSummaryReader
            {
                public int Count() => 0;
            }
            """, path: "Shop.Spending/ReadModels/ExpenseSummaries/Source.cs");

    /// <summary>LS2051 stays silent outside ReadModels.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</proves>
    [Fact(DisplayName = "LS2051 stays silent outside ReadModels")]
    public Task StaysSilentOutsideReadModels() =>
        Verify.AnalyzerAsync<PureProjectionHandlerAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed class ExpenseSummary
            {
            }

            public sealed class ExpenseSubmitted
            {
                public Guid Id { get; }
            }

            public interface IProjection<TReadModel, TKey, TEvent>
            {
            }

            public interface IDocumentSession
            {
            }

            internal sealed class ExpenseSummaryOnExpenseSubmittedProjection(IDocumentSession session)
                : IProjection<ExpenseSummary, Guid, ExpenseSubmitted>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");
}
