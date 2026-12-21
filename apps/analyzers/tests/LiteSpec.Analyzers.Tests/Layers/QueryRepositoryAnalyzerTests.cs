using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2011, the query handler repository rule.</summary>
public sealed class QueryRepositoryAnalyzerTests
{
    /// <summary>LS2011 reports a query handler constructor parameter typed as a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a query handler constructor parameter typed as a repository")]
    public Task ReportsARepositoryConstructorParameter() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface ILoanRepository
            {
                object GetById(object id);
            }

            internal sealed class ListLoansQueryHandler({|LS2011:ILoanRepository|} loanRepository)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a query handler detected through IQueryHandler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a query handler detected through IQueryHandler")]
    public Task ReportsAnInterfaceDetectedQueryHandler() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IQueryHandler<TQuery, TResult> { }

            public interface ILoanRepository
            {
                object GetById(object id);
            }

            public sealed record ListLoansQuery(int Page);

            internal sealed class ListLoansReader : IQueryHandler<ListLoansQuery, int>
            {
                public ListLoansReader({|LS2011:ILoanRepository|} loanRepository) { }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a nullable repository parameter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a nullable repository parameter")]
    public Task ReportsANullableRepositoryParameter() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface ILoanRepository
            {
                object GetById(object id);
            }

            internal sealed class ListLoansQueryHandler({|LS2011:ILoanRepository?|} loanRepository)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts a command handler taking a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts a command handler taking a repository")]
    public Task AcceptsACommandHandlerTakingARepository() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface ILoanRepository
            {
                void Store(object loan);
            }

            internal sealed class RenewLoanCommandHandler(ILoanRepository loanRepository)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts a query handler projecting through the read session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts a query handler projecting through the read session")]
    public Task AcceptsAQueryHandlerProjectingThroughTheReadSession() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IQuerySession
            {
                object Query(object query);
            }

            internal sealed class ListLoansQueryHandler(IQuerySession session)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts a concrete repository class parameter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts a concrete repository class parameter")]
    public Task AcceptsAConcreteRepositoryClass() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public sealed class LoanRepository
            {
            }

            internal sealed class ListLoansQueryHandler(LoanRepository loanRepository)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 stays silent outside Application and Infrastructure.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 stays silent outside Application and Infrastructure")]
    public Task StaysSilentOutsideItsLayers() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface ILoanRepository
            {
                object GetById(object id);
            }

            internal sealed class ListLoansQueryHandler(ILoanRepository loanRepository)
            {
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS2011 accepts an event handler reaction taking a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts an event handler reaction taking a repository")]
    public Task AcceptsAnEventHandlerReactionTakingARepository() =>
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

            internal sealed class BorrowCopyOnLoanBorrowedEventHandler(ILoanRepository loanRepository)
                : IEventHandler<LoanBorrowedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts an event handler reaction taking a document session.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts an event handler reaction taking a document session")]
    public Task AcceptsAnEventHandlerReactionTakingADocumentSession() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IEventHandler<TEvent>
            {
            }

            public interface IDocumentSession
            {
            }

            public sealed record LoanBorrowedEvent(string LoanId);

            internal sealed class BorrowCopyOnLoanBorrowedEventHandler(IDocumentSession session)
                : IEventHandler<LoanBorrowedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts an event handler reaction holding a repository field.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts an event handler reaction holding a repository field")]
    public Task AcceptsAnEventHandlerReactionHoldingARepositoryField() =>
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

            internal sealed class BorrowCopyOnLoanBorrowedEventHandler : IEventHandler<LoanBorrowedEvent>
            {
                private readonly ILoanRepository loanRepository = null!;
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts an event handler reaction with a repository local in a method.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts an event handler reaction with a repository local in a method")]
    public Task AcceptsAnEventHandlerReactionWithARepositoryLocal() =>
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

            public static class LoanRepositories
            {
                public static ILoanRepository Create() => null!;
            }

            internal sealed class BorrowCopyOnLoanBorrowedEventHandler : IEventHandler<LoanBorrowedEvent>
            {
                public void Handle(LoanBorrowedEvent loanBorrowed)
                {
                    ILoanRepository local = LoanRepositories.Create();
                    local.Store(loanBorrowed.LoanId);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 accepts a type implementing both IQueryHandler and IEventHandler taking a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 accepts a type implementing both IQueryHandler and IEventHandler taking a repository")]
    public Task AcceptsADualQueryAndEventHandlerTakingARepository() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IQueryHandler<TQuery, TResult>
            {
            }

            public interface IEventHandler<TEvent>
            {
            }

            public sealed record ListLoansQuery(int Page);

            public sealed record LoanBorrowedEvent(string LoanId);

            public interface ILoanRepository
            {
                object GetById(object id);
            }

            internal sealed class ListLoansQueryHandler(ILoanRepository loanRepository)
                : IQueryHandler<ListLoansQuery, int>, IEventHandler<LoanBorrowedEvent>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a name-only reaction taking a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a name-only reaction taking a repository")]
    public Task ReportsANameOnlyReactionTakingARepository() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface ILoanRepository
            {
                void Store(object loan);
            }

            internal sealed class BorrowCopyOnLoanBorrowedEventHandler({|LS2011:ILoanRepository|} loanRepository)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a domain event reaction taking a repository.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a domain event reaction taking a repository")]
    public Task ReportsADomainEventReactionTakingARepository() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IDomainEventReaction
            {
            }

            public interface ILoanRepository
            {
                void Store(object loan);
            }

            internal sealed class BorrowCopyOnLoanBorrowedEventHandler({|LS2011:ILoanRepository|} loanRepository)
                : IDomainEventReaction
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2011 reports a sealed class bag holding a document session field taken by a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2011 reports a sealed class bag holding a document session field taken by a query handler")]
    public Task ReportsASealedClassBagHoldingADocumentSessionField() =>
        Verify.AnalyzerAsync<QueryRepositoryAnalyzer>("""
            namespace Shop.Loans;

            public interface IDocumentSession
            {
            }

            public sealed class LoanAccess
            {
                private readonly IDocumentSession session;

                public LoanAccess(IDocumentSession session)
                {
                    this.session = session;
                }
            }

            internal sealed class ListLoansQueryHandler({|LS2011:LoanAccess|} loanAccess)
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");
}
