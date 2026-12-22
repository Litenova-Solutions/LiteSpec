using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2070, the typed identifier load mismatch rule.</summary>
public sealed class TypedIdentifierLoadMismatchAnalyzerTests
{
    /// <summary>The Marten sessions, domain aggregates, and identifiers the test sources name.</summary>
    private const string Prefix = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Marten
        {
            public interface IQuerySession
            {
                Task<T> LoadAsync<T>(object id, CancellationToken cancellationToken);

                T Load<T>(object id);

                Task<bool> CheckExistsAsync<T>(object id, CancellationToken cancellationToken);
            }

            public interface IDocumentSession : IQuerySession
            {
                void Delete<T>(object id);

                void Delete<T>(T entity);
            }
        }

        namespace Claimwick.Spending.Domain.Expenses
        {
            public readonly record struct ExpenseId(Guid Value);

            public readonly record struct MemberId(Guid Value);

            public abstract class AggregateRoot<TId>
            {
                public TId Id { get; set; } = default!;
            }

            public class Expense
            {
                public ExpenseId Id { get; set; }
            }

            public sealed class SpecialExpense : Expense
            {
            }

            public sealed class Loan
            {
                public MemberId Id { get; set; }
            }

            public sealed class ExpenseArchive
            {
                public Guid Id { get; set; }
            }

            public sealed class InheritedExpense : AggregateRoot<ExpenseId>
            {
            }
        }

        """;

    /// <summary>LS2070 reports a LoadAsync keyed by the underlying Guid of a typed identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 reports a LoadAsync keyed by the underlying Guid of a typed identifier")]
    public Task ReportsALoadKeyedByTheUnderlyingValue() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadExpenseHandler
                    {
                        private readonly IDocumentSession _session;

                        public LoadExpenseHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<Expense?> HandleAsync(ExpenseId id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<Expense>({|LS2070:id.Value|}, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 reports a LoadAsync keyed by a plain Guid variable.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 reports a LoadAsync keyed by a plain Guid variable")]
    public Task ReportsALoadKeyedByAGuid() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadExpense
                {
                    using System;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadExpenseHandler
                    {
                        private readonly IDocumentSession _session;

                        public LoadExpenseHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<Expense?> HandleAsync(Guid id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<Expense>({|LS2070:id|}, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 reports a load keyed by a different typed identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 reports a load keyed by a different typed identifier")]
    public Task ReportsALoadKeyedByAWrongTypedIdentifier() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadLoan
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadLoanHandler
                    {
                        private readonly IDocumentSession _session;

                        public LoadLoanHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<Loan?> HandleAsync(ExpenseId id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<Loan>({|LS2070:id|}, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 reports a synchronous Load keyed by a string.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 reports a synchronous Load keyed by a string")]
    public Task ReportsASynchronousLoadKeyedByAString() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadExpense
                {
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadExpenseHandler
                    {
                        private readonly IQuerySession _session;

                        public LoadExpenseHandler(IQuerySession session)
                        {
                            _session = session;
                        }

                        public Expense? Handle(string id) =>
                            _session.Load<Expense>({|LS2070:id|});
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 reports a CheckExistsAsync keyed by the underlying value.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 reports a CheckExistsAsync keyed by the underlying value")]
    public Task ReportsACheckExistsKeyedByTheUnderlyingValue() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadExpenseHandler
                    {
                        private readonly IDocumentSession _session;

                        public LoadExpenseHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<bool> HandleAsync(ExpenseId id, CancellationToken cancellationToken) =>
                            _session.CheckExistsAsync<Expense>({|LS2070:id.Value|}, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 reports a Delete keyed by an integer literal.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 reports a Delete keyed by an integer literal")]
    public Task ReportsADeleteKeyedByAnInteger() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.DeleteExpense
                {
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class DeleteExpenseHandler
                    {
                        private readonly IDocumentSession _session;

                        public DeleteExpenseHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public void Handle()
                        {
                            _session.Delete<Expense>({|LS2070:42|});
                        }
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 reports a Guid key on a document whose identifier comes from AggregateRoot.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 reports a Guid key on a document whose identifier comes from AggregateRoot")]
    public Task ReportsALoadOnADocumentWhoseIdComesFromAggregateRoot() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadExpenseHandler
                    {
                        private readonly IDocumentSession _session;

                        public LoadExpenseHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<InheritedExpense?> HandleAsync(ExpenseId id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<InheritedExpense>({|LS2070:id.Value|}, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 accepts a load keyed by the typed identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 accepts a load keyed by the typed identifier")]
    public Task AcceptsALoadKeyedByTheTypedIdentifier() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadExpenseHandler
                    {
                        private readonly IDocumentSession _session;

                        public LoadExpenseHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<Expense?> HandleAsync(ExpenseId id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<Expense>(id, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 accepts a nullable typed identifier and its Value.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 accepts a nullable typed identifier and its Value")]
    public Task AcceptsANullableTypedIdentifier() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadExpenseHandler
                    {
                        private readonly IDocumentSession _session;

                        public LoadExpenseHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<Expense?> HandleAsync(ExpenseId? id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<Expense>(id, cancellationToken);

                        public Task<Expense?> HandleValueAsync(ExpenseId? id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<Expense>(id.Value, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 accepts a Delete by entity and by typed identifier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 accepts a Delete by entity and by typed identifier")]
    public Task AcceptsADeleteByEntityOrTypedIdentifier() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.DeleteExpense
                {
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class DeleteExpenseHandler
                    {
                        private readonly IDocumentSession _session;

                        public DeleteExpenseHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public void Handle(Expense expense, ExpenseId id)
                        {
                            _session.Delete<Expense>(expense);
                            _session.Delete<Expense>(id);
                            _session.Delete<Expense>(new SpecialExpense());
                        }
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 accepts a Guid key on a Guid-identified document.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 accepts a Guid key on a Guid-identified document")]
    public Task AcceptsAGuidKeyOnAGuidDocument() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadArchive
                {
                    using System;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadArchiveHandler
                    {
                        private readonly IDocumentSession _session;

                        public LoadArchiveHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<ExpenseArchive?> HandleAsync(Guid id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<ExpenseArchive>(id, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 accepts the typed identifier on a document whose identifier comes from AggregateRoot.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 accepts the typed identifier on a document whose identifier comes from AggregateRoot")]
    public Task AcceptsTheTypedIdentifierOnAnAggregateRootDocument() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadExpenseHandler
                    {
                        private readonly IDocumentSession _session;

                        public LoadExpenseHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<InheritedExpense?> HandleAsync(ExpenseId id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<InheritedExpense>(id, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 stays silent for an Entity Framework Core session call.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 stays silent for an Entity Framework Core session call")]
    public Task StaysSilentForAnEfCoreSession() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Microsoft.EntityFrameworkCore
                {
                    using System.Threading;
                    using System.Threading.Tasks;

                    public interface IDocumentSession
                    {
                        Task<T> LoadAsync<T>(object id, CancellationToken cancellationToken);
                    }
                }

                namespace Claimwick.Spending.Application.LoadExpense
                {
                    using System;
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;

                    internal sealed class LoadExpenseHandler
                    {
                        private readonly Microsoft.EntityFrameworkCore.IDocumentSession _session;

                        public LoadExpenseHandler(Microsoft.EntityFrameworkCore.IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<Expense?> HandleAsync(Guid id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<Expense>(id, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2070 stays silent outside Application, Infrastructure, and Worker.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</proves>
    [Fact(DisplayName = "LS2070 stays silent outside Application, Infrastructure, and Worker")]
    public Task StaysSilentOutsideItsLayers() =>
        Verify.AnalyzerAsync<TypedIdentifierLoadMismatchAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.LoadExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Domain.Expenses;
                    using Marten;

                    internal sealed class LoadExpenseHandler
                    {
                        private readonly IDocumentSession _session;

                        public LoadExpenseHandler(IDocumentSession session)
                        {
                            _session = session;
                        }

                        public Task<Expense?> HandleAsync(ExpenseId id, CancellationToken cancellationToken) =>
                            _session.LoadAsync<Expense>(id.Value, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Source.cs");
}
