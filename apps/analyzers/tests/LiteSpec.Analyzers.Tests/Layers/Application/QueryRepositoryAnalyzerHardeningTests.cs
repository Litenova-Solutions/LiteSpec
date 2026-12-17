using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for the LS2011 hardening: fields, properties, locals, method bodies, and reactions.</summary>
public sealed class QueryRepositoryAnalyzerHardeningTests
{
    /// <summary>LS2011 reports a repository field held by a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a repository field held by a query handler")]
    public Task ReportsARepositoryFieldHeldByAQueryHandler() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface ILoanRepository
            {
                object GetById(object id);
            }

            internal sealed class ListLoansQueryHandler
            {
                private readonly {|LS2011:ILoanRepository|} loanRepository = null!;
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a repository property held by a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a repository property held by a query handler")]
    public Task ReportsARepositoryPropertyHeldByAQueryHandler() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface ILoanRepository
            {
                object GetById(object id);
            }

            internal sealed class ListLoansQueryHandler
            {
                public {|LS2011:ILoanRepository|} LoanRepository { get; init; }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a repository local declared in a query handler method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a repository local in a query handler method")]
    public Task ReportsARepositoryLocalInAQueryHandlerMethod() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface ILoanRepository
            {
                object GetById(object id);
            }

            public sealed record ListLoansQuery(int Page);

            public static class LoanRepositories
            {
                public static ILoanRepository Create() => null!;
            }

            internal sealed class ListLoansQueryHandler
            {
                public object Handle(ListLoansQuery query)
                {
                    {|LS2011:ILoanRepository|} local = LoanRepositories.Create();
                    return local.GetById(query.Page);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a repository method parameter in a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a repository method parameter in a query handler")]
    public Task ReportsARepositoryMethodParameterInAQueryHandler() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface ILoanRepository
            {
                object GetById(object id);
            }

            public sealed record ListLoansQuery(int Page);

            internal sealed class ListLoansQueryHandler
            {
                public object Handle(ListLoansQuery query, {|LS2011:ILoanRepository|} loanRepository) =>
                    loanRepository.GetById(query.Page);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a document session held by a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a document session held by a query handler")]
    public Task ReportsADocumentSessionHeldByAQueryHandler() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IDocumentSession
            {
            }

            internal sealed class ListLoansQueryHandler({|LS2011:IDocumentSession|} session)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a repository held by a reaction.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a repository held by a reaction")]
    public Task ReportsARepositoryHeldByAReaction() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IEventHandler<TEvent>
            {
            }

            public sealed record LoanBorrowedEvent(string LoanId);

            public interface ILoanRepository
            {
                void Store(object loan);
            }

            internal sealed class BorrowCopyOnLoanBorrowedEventHandler({|LS2011:ILoanRepository|} loanRepository)
                : IEventHandler<LoanBorrowedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts a reaction holding the command mediator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts a reaction holding the command mediator")]
    public Task AcceptsAReactionHoldingTheCommandMediator() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IEventHandler<TEvent>
            {
            }

            public interface ICommandMediator
            {
            }

            public sealed record LoanBorrowedEvent(string LoanId);

            internal sealed class BorrowCopyOnLoanBorrowedEventHandler(ICommandMediator commands)
                : IEventHandler<LoanBorrowedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts a read context held by a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts a read context held by a query handler")]
    public Task AcceptsAReadContextHeldByAQueryHandler() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IReadDbContext
            {
            }

            internal sealed class ListLoansQueryHandler(IReadDbContext readContext)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts a read session local in a query handler method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts a read session local in a query handler method")]
    public Task AcceptsAReadSessionLocalInAQueryHandlerMethod() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IQuerySession
            {
                object Query(object query);
            }

            public sealed record ListLoansQuery(int Page);

            internal sealed class ListLoansQueryHandler
            {
                public object Handle(ListLoansQuery query, IQuerySession session)
                {
                    IQuerySession local = session;
                    return local.Query(query);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");
}
