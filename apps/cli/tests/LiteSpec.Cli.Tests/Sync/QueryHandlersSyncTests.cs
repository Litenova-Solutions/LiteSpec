using System.Runtime.Loader;
using System.Text;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one deterministic sealed query handler per supported query across the closed <c>efcore</c> and <c>marten</c> dialects, declares the partial <c>ExecuteAsync</c> hook only with <c>customHandler: true</c>, and refuses every unsupported shape.</summary>
public sealed class QueryHandlersSyncTests
{
    /// <summary>An EF Core ReadById handler reads one row through the read context, applies the tenant filter in the queryable, and throws the aggregate not-found exception when absent.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core ReadById handler renders through the read context with tenant filter and not-found exception")]
    public void EfCoreReadByIdGeneratesHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson()));

        var plan = BuildPlan(model);
        var again = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Equal(file.Content, Assert.Single(again.Files).Content);
        Assert.EndsWith(
            Path.Combine("Application", "UseCases", "Loans", "ReadLoan", "ReadLoanQueryHandler.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.ReadLoan;", file.Content);
        Assert.Contains("/// <implements>use-case/lending.read-loan</implements>", file.Content);
        Assert.Contains("internal sealed class ReadLoanQueryHandler : IQueryHandler<ReadLoanQuery, ReadLoanQueryResult>", file.Content);
        Assert.Contains("private readonly IReadDbContext _readContext;", file.Content);
        Assert.Contains("var source = _readContext.Set<Loan>().AsNoTracking();", file.Content);
        Assert.Contains("source = source.Where(candidate => candidate.Id == query.LoanId);", file.Content);
        Assert.Contains("candidate.TenantId == query.TenantId", file.Content);
        Assert.DoesNotContain("ApplyCustomFilter", file.Content);
        Assert.DoesNotContain("partial void", file.Content);
        Assert.Contains("throw new LoanNotFoundDomainException();", file.Content);
        Assert.Contains("return new ReadLoanQueryResult(loan.Id, loan.Code, loan.DueDate, loan.Branch);", file.Content);
        Assert.DoesNotContain("partial Task", file.Content);
        Assert.DoesNotContain('\r', file.Content);
    }

    /// <summary>An EF Core ListPaged handler orders by the paging order member with the identity tie-breaker and slices with Skip and Take.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core ListPaged handler orders with tie-breaker and slices with Skip and Take")]
    public void EfCoreListPagedGeneratesOffsetHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ListLoansRecord(temp.Path)));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Application", "UseCases", "Loans", "ListLoans", "ListLoansQueryHandler.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("var limit = Math.Min(query.Limit ?? 25, 100);", file.Content);
        Assert.Contains("var offset = query.Offset ?? 0;", file.Content);
        Assert.Contains("candidate.State.Code == query.State", file.Content);
        Assert.Contains("source = source.OrderBy(candidate => candidate.DueDate).ThenBy(candidate => candidate.Id);", file.Content);
        Assert.Contains("source.Skip(offset).Take(limit)", file.Content);
        Assert.Contains("new ListLoansQueryResultLoanRow(candidate.Code, candidate.DueDate)", file.Content);
        Assert.DoesNotContain("Take(limit + 1)", file.Content);
    }

    /// <summary>An EF Core ListPaged opaque-cursor handler applies every declared filter in the queryable before materialization and slices with the opaque cursor; no post-load or custom filter hook exists.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core handler applies all filters in the queryable and slices with the opaque cursor")]
    public void EfCoreAppliesAllFiltersInQueryable()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "hybrid-sqlite");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ListLoansRecord(
                temp.Path,
                extraInputs: ",{\"name\":\"dueDate\",\"meaning\":\"The due date.\",\"type\":\"date\",\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"},{\"name\":\"code\",\"meaning\":\"The loan code.\",\"type\":\"text\",\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"},{\"name\":\"cursor\",\"meaning\":\"The page cursor.\",\"type\":\"text\",\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"}",
                cursorPaging: true)));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        var content = file.Content;
        var dueDateFilter = content.IndexOf("candidate.DueDate == query.DueDate", StringComparison.Ordinal);
        var codeFilter = content.IndexOf("candidate.Code == query.Code", StringComparison.Ordinal);
        var materialize = content.IndexOf("await source.Take(limit + 1).ToListAsync(cancellationToken)", StringComparison.Ordinal);

        Assert.True(dueDateFilter >= 0 && materialize > dueDateFilter, "The due-date predicate must run in the queryable before materialization.");
        Assert.True(codeFilter >= 0 && codeFilter < materialize, "The code predicate must run in the queryable before materialization.");
        Assert.DoesNotContain("ApplyPostLoadFilter", content);
        Assert.DoesNotContain("ApplyCustomFilter", content);
        Assert.DoesNotContain("partial void", content);
        Assert.Contains("DecodeCursor(query.Cursor)", content);
        Assert.Contains("Take(limit + 1)", content);
    }

    /// <summary>An EF Core ReadById handler is sealed with no post-load filter hook: the loaded row returns as mapped, and the generated handler compiles and runs against the read context.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core ReadById handler returns the loaded row with no post-load filter")]
    public async Task EfCoreReadByIdReturnsLoadedRowWithoutPostLoadFilter()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "hybrid-sqlite");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files).Content;
        Assert.Contains("internal sealed class ReadLoanQueryHandler", generated);
        Assert.DoesNotContain("ApplyPostLoadFilter", generated);
        Assert.DoesNotContain("partial void", generated);

        const string runner = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs;
            using Library.Lending.Domain.Loans;
            using Library.Lending.Domain.Loans.Exceptions;
            using Library.Lending.Domain.Loans.Identifiers;
            using Library.Lending.Domain.Tenants.Identifiers;
            using Library.Platform.Persistence;

            namespace Probe
            {
                internal sealed class MemoryReadDbContext(params Loan[] loans) : IReadDbContext
                {
                    public IQueryable<T> Set<T>() where T : class => loans.Cast<T>().AsQueryable();
                }

                public static class ProbeRunner
                {
                    public static async Task<string> RunAsync(string branch)
                    {
                        var id = Guid.Parse("00000000-0000-0000-0000-000000000001");
                        var tenant = Guid.Parse("00000000-0000-0000-0000-000000000010");
                        var loan = new Loan
                        {
                            Id = new LoanId(id),
                            Code = "L-1",
                            DueDate = new DateOnly(2026, 5, 1),
                            TenantId = new TenantId(tenant),
                            Branch = branch,
                        };
                        var handler = new Library.Lending.Application.UseCases.Loans.ReadLoan.ReadLoanQueryHandler(new MemoryReadDbContext(loan));

                        try
                        {
                            var result = await handler.HandleAsync(new ReadLoanQuery(new LoanId(id), new TenantId(tenant)), CancellationToken.None);
                            return result.Code;
                        }
                        catch (LoanNotFoundDomainException)
                        {
                            return "NOT_FOUND";
                        }
                    }
                }
            }
            """;

        var compiled = CompileAssembly("EfCoreReadByIdProbe", SharedProbeContracts, generated, runner);
        Assert.True(compiled.Success, string.Join("\n", compiled.Diagnostics));

        var alc = new AssemblyLoadContext("EfCoreReadByIdProbe", isCollectible: true);
        try
        {
            using var stream = new MemoryStream(compiled.AssemblyBytes!);
            var assembly = alc.LoadFromStream(stream);
            var runnerType = assembly.GetType("Probe.ProbeRunner")!;
            var method = runnerType.GetMethod("RunAsync")!;
            var kept = await (Task<string>)method.Invoke(null, ["Allowed"])!;
            var blocked = await (Task<string>)method.Invoke(null, ["Blocked"])!;

            Assert.Equal("L-1", kept);
            Assert.Equal("L-1", blocked);
        }
        finally
        {
            alc.Unload();
        }
    }

    /// <summary>A descending ListPaged opaque-cursor handler orders by order member descending then identity ascending, and filters cursor ties with ascending identity.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Descending opaque-cursor handler uses ascending identity tie-breaker")]
    public async Task DescendingOpaqueCursorUsesAscendingIdentityTieBreaker()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ListLoansRecord(
                temp.Path,
                order: "Due date, latest first.",
                extraInputs: ",{\"name\":\"cursor\",\"meaning\":\"The page cursor.\",\"type\":\"text\",\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"}",
                cursorPaging: true)));

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files).Content;
        Assert.Contains("source = source.OrderByDescending(candidate => candidate.DueDate).ThenBy(candidate => candidate.Id);", generated);
        Assert.Contains("candidate.DueDate.CompareTo(cursorOrder) < 0 || (candidate.DueDate.CompareTo(cursorOrder) == 0 && candidate.Id.Value.CompareTo(cursorId) > 0)", generated);

        const string listProbeContracts = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Queries.Abstractions
            {
                public interface IQueryHandler<TQuery, TResult>
                {
                    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
                }
            }

            namespace Microsoft.EntityFrameworkCore
            {
                public static class EntityFrameworkQueryableExtensions
                {
                    public static IQueryable<T> AsNoTracking<T>(this IQueryable<T> source) where T : class => source;

                    public static Task<T?> FirstOrDefaultAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.FirstOrDefault());

                    public static Task<List<T>> ToListAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.ToList());
                }
            }

            namespace Library.Platform.Persistence
            {
                public interface IReadDbContext
                {
                    IQueryable<T> Set<T>() where T : class;
                }
            }

            namespace Library.Lending.Domain.Loans.Identifiers
            {
                public readonly record struct LoanId(Guid Value) : IComparable<LoanId>, IComparable
                {
                    public int CompareTo(LoanId other) => Value.CompareTo(other.Value);

                    public int CompareTo(object? obj) => obj is LoanId other
                        ? CompareTo(other)
                        : throw new ArgumentException("Object is not a LoanId.", nameof(obj));
                }
            }

            namespace Library.Lending.Domain.Loans
            {
                using Library.Lending.Domain.Loans.Identifiers;

                public sealed class LoanState(string code)
                {
                    public string Code { get; } = code;
                }

                public sealed class Loan
                {
                    public LoanId Id { get; init; }

                    public LoanState State { get; init; } = new("active");

                    public string Code { get; init; } = "";

                    public DateOnly DueDate { get; init; }
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ListLoans.Inputs
            {
                public sealed partial record ListLoansQuery(string? State, int? Limit, int? Offset, string? Cursor);
            }

            namespace Library.Lending.Application.UseCases.Loans.ListLoans.Outputs
            {
                public sealed partial record ListLoansQueryResultLoanRow(string Code, DateOnly DueDate);

                public sealed partial record ListLoansQueryResult(IReadOnlyList<ListLoansQueryResultLoanRow> Loans);
            }

            namespace Probe
            {
                using Library.Lending.Application.UseCases.Loans.ListLoans;
                using Library.Lending.Application.UseCases.Loans.ListLoans.Inputs;
                using Library.Lending.Domain.Loans;
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Platform.Persistence;

                internal sealed class MemoryReadDbContext(params Loan[] loans) : IReadDbContext
                {
                    public IQueryable<T> Set<T>() where T : class => loans.Cast<T>().AsQueryable();
                }

                public static class ProbeRunner
                {
                    public static async Task<string[]> RunAsync(string? cursor)
                    {
                        var id1 = Guid.Parse("00000000-0000-0000-0000-000000000001");
                        var id2 = Guid.Parse("00000000-0000-0000-0000-000000000002");
                        var id3 = Guid.Parse("00000000-0000-0000-0000-000000000003");
                        var context = new MemoryReadDbContext(
                            new Loan { Id = new LoanId(id2), Code = "L2", DueDate = new DateOnly(2026, 5, 1) },
                            new Loan { Id = new LoanId(id3), Code = "L3", DueDate = new DateOnly(2026, 4, 30) },
                            new Loan { Id = new LoanId(id1), Code = "L1", DueDate = new DateOnly(2026, 5, 1) });
                        var handler = new ListLoansQueryHandler(context);
                        var result = await handler.HandleAsync(new ListLoansQuery(null, 1, null, cursor), CancellationToken.None);
                        return result.Loans.Select(row => row.Code).ToArray();
                    }
                }
            }
            """;

        var compiled = CompileAssembly("DescendingCursorProbe", listProbeContracts, generated);
        Assert.True(compiled.Success, string.Join("\n", compiled.Diagnostics));

        var alc = new AssemblyLoadContext("DescendingCursorProbe", isCollectible: true);
        try
        {
            using var stream = new MemoryStream(compiled.AssemblyBytes!);
            var assembly = alc.LoadFromStream(stream);
            var runner = assembly.GetType("Probe.ProbeRunner")!;
            var method = runner.GetMethod("RunAsync")!;

            var page1 = await (Task<string[]>)method.Invoke(null, [null])!;
            var cursor1 = Convert.ToBase64String(Encoding.UTF8.GetBytes("2026-05-01|00000000-0000-0000-0000-000000000001"));
            var page2 = await (Task<string[]>)method.Invoke(null, [cursor1])!;
            var cursor2 = Convert.ToBase64String(Encoding.UTF8.GetBytes("2026-05-01|00000000-0000-0000-0000-000000000002"));
            var page3 = await (Task<string[]>)method.Invoke(null, [cursor2])!;

            Assert.Equal(["L1"], page1);
            Assert.Equal(["L2"], page2);
            Assert.Equal(["L3"], page3);
        }
        finally
        {
            alc.Unload();
        }
    }

    /// <summary>A Marten ReadById handler reads through the query session and throws the not-found exception.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Marten ReadById handler uses the query session")]
    public void MartenReadByIdUsesQuerySession()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "marten-standard");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("private readonly IQuerySession _queries;", file.Content);
        Assert.Contains("IMartenQueryable<Loan> source = _queries.Query<Loan>();", file.Content);
        Assert.DoesNotContain("ApplyCustomFilter", file.Content);
        Assert.DoesNotContain("partial void", file.Content);
        Assert.Contains("throw new LoanNotFoundDomainException();", file.Content);
        Assert.DoesNotContain("IReadDbContext", file.Content);
        Assert.DoesNotContain("AsNoTracking", file.Content);
    }

    /// <summary>A Marten ListPaged handler states single and set state filters through DocumentSql and returns an empty result for an empty in-list before querying.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Marten ListPaged handler uses DocumentSql state filters and short-circuits empty in-lists")]
    public void MartenListPagedUsesDocumentSqlStateFilters()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "marten-standard");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ListLoansRecord(
                temp.Path,
                tenant: "own",
                extraInputs: ",{\"name\":\"states\",\"meaning\":\"The loan states.\",\"type\":\"list\",\"items\":{\"type\":\"choice\",\"choices\":[\"active\",\"returned\"]},\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"},{\"name\":\"branches\",\"meaning\":\"The branches.\",\"type\":\"list\",\"items\":{\"type\":\"text\"},\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"}")));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        var content = file.Content;

        Assert.Contains("candidate.MatchesSql(DocumentSql.StateIs(query.State))", content);
        Assert.Contains("candidate.MatchesSql(DocumentSql.StateIsAnyOf(query.States))", content);
        Assert.DoesNotContain("candidate.State is", content);
        Assert.Contains("if (query.Branches is { Count: 0 })", content);
        Assert.Contains("return new ListLoansQueryResult([]);", content);
        Assert.True(
            content.IndexOf("Count: 0", StringComparison.Ordinal) < content.IndexOf("_queries.Query<Loan>()", StringComparison.Ordinal),
            "The empty in-list short-circuit must precede the PostgreSQL query.");
    }

    /// <summary>An EF Core ListPaged handler short-circuits an empty <c>in</c>-list before any query, on PostgreSQL and on SQLite alike, returning an empty page without a database round trip.</summary>
    /// <param name="dialect">The persistence binding under test: PostgreSQL with EF Core, or SQLite with EF Core.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("relational")]
    [InlineData("hybrid-sqlite")]
    [Trait("Category", "Sync")]
    public void EfCoreEmptyInListShortCircuitsBeforeQuery(string dialect)
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, dialect);
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ListLoansRecord(
                temp.Path,
                extraInputs: ",{\"name\":\"branches\",\"meaning\":\"The branches.\",\"type\":\"list\",\"items\":{\"type\":\"text\"},\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"}")));

        Assert.Empty(plan.Errors);
        var content = Assert.Single(plan.Files).Content;

        Assert.Contains("if (query.Branches is { Count: 0 })", content);
        Assert.Contains("return new ListLoansQueryResult([]);", content);
        Assert.True(
            content.IndexOf("Count: 0", StringComparison.Ordinal) < content.IndexOf("_readContext.Set<Loan>()", StringComparison.Ordinal),
            "The empty in-list short-circuit must precede the EF Core query.");
        Assert.DoesNotContain("_queries.Query", content);
    }

    /// <summary>An EF Core ReadById handler short-circuits an empty <c>in</c>-list filter with the not-found exception before any query.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core ReadById handler short-circuits an empty in-list with the not-found exception")]
    public void EfCoreReadByIdEmptyInListShortCircuitsWithNotFound()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(
                temp.Path,
                "use-case/lending.read-loan",
                "read-loan",
                """{"title": "Read Loan", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "public"}, "inputs": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "classification": "internal"}, {"name": "branches", "meaning": "The branches.", "type": "list", "items": {"type": "text"}, "required": false, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"loan": {"fields": [{"name": "id", "meaning": "The loan identity.", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "code", "meaning": "The loan code.", "type": "text"}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "none", "reason": "Reads one loan."}}""")));

        Assert.Empty(plan.Errors);
        var content = Assert.Single(plan.Files).Content;

        Assert.Contains("if (query.Branches is { Count: 0 })", content);
        Assert.True(
            content.IndexOf("Count: 0", StringComparison.Ordinal) < content.IndexOf("_readContext.Set<Loan>()", StringComparison.Ordinal),
            "The empty in-list short-circuit must precede the EF Core query.");
        Assert.Contains("throw new LoanNotFoundDomainException();", content);
    }

    /// <summary>PostgreSQL with EF Core generates the same ListPaged handler text as SQLite with EF Core: the provider never changes the rendered query handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "PostgreSQL EF Core handler matches the SQLite EF Core handler")]
    public void PostgreSqlEfCoreHandlerMatchesSqliteEfCoreHandler()
    {
        string Generate(string dialect)
        {
            using var temp = ModelFixture.Prepare("small");
            AppendSyncTarget(temp.Path, dialect);
            DeleteFixtureListLoansFolder(temp.Path);
            var plan = BuildPlan(TestModel.Model(
                TestModel.Config(temp.Path),
                LoanAggregate(temp.Path),
                ListLoansRecord(temp.Path)));

            Assert.Empty(plan.Errors);
            return Assert.Single(plan.Files).Content;
        }

        var postgresql = Generate("relational");
        var sqlite = Generate("hybrid-sqlite");

        Assert.Equal(sqlite, postgresql);
        Assert.Contains("var source = _readContext.Set<Loan>().AsNoTracking();", postgresql);
        Assert.Contains("candidate.State.Code == query.State", postgresql);
        Assert.Contains("source = source.OrderBy(candidate => candidate.DueDate).ThenBy(candidate => candidate.Id);", postgresql);
        Assert.Contains("source.Skip(offset).Take(limit)", postgresql);
    }

    /// <summary>An EF Core query filtering an aggregate on a field no index maps refuses with a sync error naming the field and aggregate; the same field indexed, or the same query under Marten, generates.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core unindexed aggregate filter refuses while indexed and Marten queries generate")]
    public void EfCoreUnindexedAggregateFilterRefusesWhileIndexedAndMartenGenerate()
    {
        const string branchInput = ",{\"name\":\"branch\",\"meaning\":\"The lending branch.\",\"type\":\"text\",\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"}";

        using (var temp = ModelFixture.Prepare("small"))
        {
            AppendSyncTarget(temp.Path, "relational");
            DeleteFixtureListLoansFolder(temp.Path);
            var plan = BuildPlan(TestModel.Model(
                TestModel.Config(temp.Path),
                LoanAggregateWithBranchIndex(temp.Path, indexed: false),
                ListLoansRecord(temp.Path, extraInputs: branchInput)));

            Assert.Empty(plan.Files);
            Assert.Contains(plan.Errors, error => error.Contains("unindexed field 'branch'", StringComparison.Ordinal)
                && error.Contains("'Branch'", StringComparison.Ordinal)
                && error.Contains("aggregate/lending.loan", StringComparison.Ordinal)
                && error.Contains("Add an index", StringComparison.Ordinal)
                && error.Contains("read model", StringComparison.Ordinal));
        }

        using (var temp = ModelFixture.Prepare("small"))
        {
            AppendSyncTarget(temp.Path, "relational");
            DeleteFixtureListLoansFolder(temp.Path);
            var plan = BuildPlan(TestModel.Model(
                TestModel.Config(temp.Path),
                LoanAggregateWithBranchIndex(temp.Path, indexed: true),
                ListLoansRecord(temp.Path, extraInputs: branchInput)));

            Assert.Empty(plan.Errors);
            Assert.Contains("candidate.Branch == query.Branch", Assert.Single(plan.Files).Content);
        }

        using (var temp = ModelFixture.Prepare("small"))
        {
            AppendSyncTarget(temp.Path, "marten-standard");
            DeleteFixtureListLoansFolder(temp.Path);
            var plan = BuildPlan(TestModel.Model(
                TestModel.Config(temp.Path),
                LoanAggregateWithBranchIndex(temp.Path, indexed: false),
                ListLoansRecord(temp.Path, extraInputs: branchInput)));

            Assert.Empty(plan.Errors);
            Assert.Contains("candidate.Branch == query.Branch", Assert.Single(plan.Files).Content);
        }
    }

    /// <summary>An EF Core list query ordering by a field no index maps refuses with a sync error; the same order over the indexed field generates the ordered handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core unindexed aggregate order refuses while the indexed order generates")]
    public void EfCoreUnindexedAggregateOrderRefusesWhileIndexedOrderGenerates()
    {
        using (var temp = ModelFixture.Prepare("small"))
        {
            AppendSyncTarget(temp.Path, "relational");
            DeleteFixtureListLoansFolder(temp.Path);
            var plan = BuildPlan(TestModel.Model(
                TestModel.Config(temp.Path),
                LoanAggregateWithBranchIndex(temp.Path, indexed: false),
                ListLoansRecord(temp.Path, order: "Branch, earliest first.")));

            Assert.Empty(plan.Files);
            Assert.Contains(plan.Errors, error => error.Contains("orders by unindexed field 'branch'", StringComparison.Ordinal)
                && error.Contains("aggregate/lending.loan", StringComparison.Ordinal)
                && error.Contains("read model", StringComparison.Ordinal));
        }

        using (var temp = ModelFixture.Prepare("small"))
        {
            AppendSyncTarget(temp.Path, "relational");
            DeleteFixtureListLoansFolder(temp.Path);
            var plan = BuildPlan(TestModel.Model(
                TestModel.Config(temp.Path),
                LoanAggregateWithBranchIndex(temp.Path, indexed: true),
                ListLoansRecord(temp.Path, order: "Branch, earliest first.")));

            Assert.Empty(plan.Errors);
            Assert.Contains(
                "source = source.OrderBy(candidate => candidate.Branch).ThenBy(candidate => candidate.Id);",
                Assert.Single(plan.Files).Content);
        }
    }

    /// <summary>An EF Core query filtering a read model on a field with no index generates, because every read-model field is a mapped column.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core read-model filter on a field without an index generates")]
    public void EfCoreReadModelFilterOnFieldWithoutIndexGenerates()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.loan-summary",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "loan-summary", "loan-summary.yaml"),
            """{"title": "Loan Summary", "summary": "The loan code by loan.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "from": "domain-event/lending.loan-issued#loanId", "classification": "internal"}, {"name": "code", "meaning": "The loan code.", "type": "text", "from": "domain-event/lending.loan-issued#code", "classification": "internal"}, {"name": "branch", "meaning": "The lending branch.", "type": "text", "from": "domain-event/lending.loan-issued#branch", "classification": "internal"}], "freshness": {"mode": "immediate"}}""");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            readModel,
            ReadLoanRecord(
                temp.Path,
                "use-case/lending.read-loan-summary",
                "read-loan-summary",
                """{"title": "Read Loan Summary", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "public"}, "inputs": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "classification": "internal"}, {"name": "branch", "meaning": "The lending branch.", "type": "text", "required": false, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"loan": {"fields": [{"name": "id", "meaning": "The loan identity.", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "code", "meaning": "The loan code.", "type": "text"}, {"name": "branch", "meaning": "The lending branch.", "type": "text"}], "classification": "internal", "reads": ["read-model/lending.loan-summary"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "none", "reason": "Reads one loan summary."}}""")));

        Assert.Empty(plan.Errors);
        var content = Assert.Single(plan.Files).Content;

        Assert.Contains("_readContext.Set<LoanSummary>().AsNoTracking();", content);
        Assert.Contains("candidate.Branch == query.Branch", content);
    }

    /// <summary>A Marten handler always resolves the standard query session; no module query session dialect remains.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Marten handler uses the standard query session")]
    public void MartenUsesStandardQuerySession()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "marten-module-store");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("private readonly IQuerySession _queries;", file.Content);
        Assert.DoesNotContain("ILendingQuerySession", file.Content);
        Assert.Contains("_queries.Query<Loan>()", file.Content);
    }

    /// <summary>An EF Core list query declaring tenant own without a matched tenant filter input refuses with a clear error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core tenancy without a tenant filter input refuses generation")]
    public void EfTenancyWithoutTenantInputRefuses()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ListLoansRecord(temp.Path, tenant: "own")));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("tenant", StringComparison.OrdinalIgnoreCase)
            && error.Contains("refuses to guess a tenant column", StringComparison.Ordinal));
    }

    /// <summary>A hand-written handler in the use-case subtree suppresses generation silently: no file and no error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hand-written handler suppresses generation silently")]
    public void HandWrittenHandlerSuppressesGeneration()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var folder = UseCaseFolder(temp.Path, "ReadLoan");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "ReadLoanQueryHandler.cs"),
            """
            using LiteBus.Queries.Abstractions;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan;

            internal sealed class ReadLoanQueryHandler : IQueryHandler<ReadLoanQuery, ReadLoanQueryResult>
            {
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Files);
        Assert.Empty(plan.Errors);
    }

    /// <summary>With <c>customHandler: true</c> and a companion implementing <c>ExecuteAsync</c>, the generated handler is partial, declares only that hook, and delegates <c>HandleAsync</c> to it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Custom handler ExecuteAsync hook is declared only with customHandler true")]
    public void CustomHandlerHookDeclaredOnlyWithOptIn()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var folder = UseCaseFolder(temp.Path, "ReadLoan");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "ReadLoanQueryHandler.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan;

            internal sealed partial class ReadLoanQueryHandler
            {
                private partial Task<ReadLoanQueryResult> ExecuteAsync(ReadLoanQuery query, CancellationToken cancellationToken) =>
                    throw new System.InvalidOperationException();
            }
            """);

        var customJson = ReadLoanJson().Replace(
            "\"kind\": \"query\"",
            "\"kind\": \"query\", \"customHandler\": true",
            StringComparison.Ordinal);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", customJson)));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("internal sealed partial class ReadLoanQueryHandler : IQueryHandler<ReadLoanQuery, ReadLoanQueryResult>", file.Content);
        Assert.Contains("private partial Task<ReadLoanQueryResult> ExecuteAsync(ReadLoanQuery query, CancellationToken cancellationToken);", file.Content);
        Assert.Contains("ExecuteAsync(query, cancellationToken)", file.Content);
        Assert.DoesNotContain("BeforeQueryAsync", file.Content);
        Assert.DoesNotContain("ApplyCustomFilter", file.Content);
        Assert.DoesNotContain("_readContext.Set<Loan>()", file.Content);
    }

    /// <summary>With <c>customHandler: true</c> and a full hand-written query handler owning its own constructor and <c>HandleAsync</c>, generation skips cleanly with no suppressed audit entry.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Custom full query handler with customHandler true skips generation without suppression")]
    public void CustomFullQueryHandlerWithOptInSkipsWithoutSuppression()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var folder = UseCaseFolder(temp.Path, "ReadLoan");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "ReadLoanQueryHandler.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using LiteBus.Queries.Abstractions;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan;

            internal sealed class ReadLoanQueryHandler : IQueryHandler<ReadLoanQuery, ReadLoanQueryResult>
            {
                public Task<ReadLoanQueryResult> HandleAsync(ReadLoanQuery query, CancellationToken cancellationToken = default) =>
                    throw new System.InvalidOperationException();
            }
            """);

        var customJson = ReadLoanJson().Replace(
            "\"kind\": \"query\"",
            "\"kind\": \"query\", \"customHandler\": true",
            StringComparison.Ordinal);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", customJson));
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions { AuditSink = audit });

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, f => f.AbsolutePath.EndsWith("ReadLoanQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(audit, entry => entry.Kind == "query-handlers" && entry.Status == "suppressed");
    }

    /// <summary>Without <c>customHandler: true</c> a companion defining <c>ExecuteAsync</c> suppresses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hand-written ExecuteAsync companion without customHandler suppresses generation")]
    public void CustomCompanionWithoutOptInSuppressesGeneration()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var folder = UseCaseFolder(temp.Path, "ReadLoan");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "ReadLoanQueryHandler.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan;

            internal sealed partial class ReadLoanQueryHandler
            {
                private partial Task<ReadLoanQueryResult> ExecuteAsync(ReadLoanQuery query, CancellationToken cancellationToken) =>
                    throw new System.InvalidOperationException();
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Files);
        Assert.Empty(plan.Errors);
    }

    /// <summary>A read-model source ReadById handler reads the read model and throws the keyed-by aggregate not-found exception.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Read-model source handler reads the read model and throws the keyed aggregate exception")]
    public void ReadModelSourceGeneratesReadById()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.loan-summary",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "loan-summary", "loan-summary.yaml"),
            """{"title": "Loan Summary", "summary": "The loan code by loan.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "from": "domain-event/lending.loan-issued#loanId", "classification": "internal"}, {"name": "code", "meaning": "The loan code.", "type": "text", "from": "domain-event/lending.loan-issued#code", "classification": "internal"}], "freshness": {"mode": "immediate"}}""");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            readModel,
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-summary", "read-loan-summary", ReadLoanJson(withTenant: false, reads: "read-model/lending.loan-summary", tenant: "public", withDueDate: false, withBranch: false))));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("_readContext.Set<LoanSummary>().AsNoTracking();", file.Content);
        Assert.Contains("candidate.LoanId == query.LoanId", file.Content);
        Assert.Contains("throw new LoanNotFoundDomainException();", file.Content);
        Assert.Contains("return new ReadLoanSummaryQueryResult(loanSummary.LoanId, loanSummary.Code);", file.Content);
    }

    /// <summary>Multi-source reads, visibleWhen groups, setting and rule-table sources, unmapped fields, classification drift and invalid limits each refuse with a named error and write no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Unsupported shapes refuse with named errors and write no files")]
    public void UnsupportedShapesRefuseWithErrors()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.loan-summary",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "loan-summary", "loan-summary.yaml"),
            """{"title": "Loan Summary", "summary": "The loan code by loan.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "from": "domain-event/lending.loan-issued#loanId", "classification": "internal"}, {"name": "code", "meaning": "The loan code.", "type": "text", "from": "domain-event/lending.loan-issued#code", "classification": "personal"}], "freshness": {"mode": "immediate"}}""");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            readModel,
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-multi", "read-loan-multi", ReadLoanJson(reads: "aggregate/lending.loan\", \"aggregate/lending.copy")),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-visible", "read-loan-visible", ReadLoanJson(visibleWhen: true)),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-setting", "read-loan-setting", ReadLoanJson(reads: "setting/lending.site-name")),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-rule-table", "read-loan-rule-table", ReadLoanJson(reads: "rule-table/lending.late-fee")),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-unmapped", "read-loan-unmapped", ReadLoanJson(extraField: "isbn")),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-drift", "read-loan-drift", ReadLoanJson(withTenant: false, reads: "read-model/lending.loan-summary", tenant: "public", withDueDate: false, withBranch: false)),
            ListLoansRecord(temp.Path, id: "use-case/lending.list-loans-bad-limits", stem: "list-loans-bad-limits", defaultLimit: 200, maxLimit: 100)));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("exactly one aggregate or read-model source", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("visibleWhen", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("setting", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("rule-table", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("isbn", StringComparison.Ordinal) && error.Contains("maps to no member", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("classification", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("1 <= defaultLimit <= maxLimit", StringComparison.Ordinal));
    }

    /// <summary>An unsupported persistence dialect refuses the whole target with one error naming the closed pair and writes no files.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Unsupported persistence dialect refuses the target")]
    public void UnsupportedDialectRefusesTarget()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson()));
        var files = new List<SyncPlan.SyncedFile>();
        var errors = new List<string>();
        var warnings = new List<string>();
        var target = new LiteSpec.Cli.Model.Configuration.SyncTarget(
            "query-handlers",
            "dotnet",
            "apps/api/src/Modules/Library.{Module}",
            "Library.{Module}",
            "mongo-documents");

        QueryHandlersRenderer.Collect(model, target, files, errors, warnings);

        Assert.Empty(files);
        Assert.Contains(errors, error => error.Contains("does not support persistenceDialect 'mongo-documents'; use efcore or marten", StringComparison.Ordinal));
    }

    /// <summary>A ReadById query without a single identifying aggregate input skips with a non-blocking warning and leaves sync --check green.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "ReadById without a single identifying input skips with warning and zero errors")]
    public void ReadByIdWithoutSingleIdentifyingInputWarnsAndSkips()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "marten-standard");
        DeleteFixtureListLoansFolder(temp.Path);

        var lookupWithoutKey = ReadLoanRecord(
            temp.Path,
            "use-case/lending.read-loan-by-code",
            "read-loan-by-code",
            """{"title": "Read Loan By Code", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "note", "meaning": "An unmapped note.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"loan": {"fields": [{"name": "id", "meaning": "The loan identity.", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "code", "meaning": "The loan code.", "type": "text"}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "none", "reason": "Reads one loan by code."}}""");

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            lookupWithoutKey));

        Assert.Empty(plan.Files);
        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Warnings, warning =>
            warning.Contains("use-case/lending.read-loan-by-code", StringComparison.Ordinal)
            && warning.Contains("ReadById requires exactly one", StringComparison.Ordinal));
    }

    /// <summary>The generated EF Core ReadById handler compiles with zero CS8795 errors and declares no partial hook.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Generated EF Core handler compiles with zero CS8795 errors without a companion")]
    public void GeneratedHandlerCompilesWithoutCs8795()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files).Content;
        Assert.Contains("internal sealed class ReadLoanQueryHandler", generated);
        Assert.DoesNotContain("partial", generated);

        var compiled = CompileSources("QueryHandlerProbeWithoutCompanion", SharedProbeContracts, generated);

        Assert.True(compiled.Success, string.Join("\n", compiled.Diagnostics));
        Assert.DoesNotContain(compiled.Diagnostics, diagnostic => diagnostic.Contains("CS8795", StringComparison.Ordinal));
    }

    /// <summary>When a Contracts Inputs folder exists on disk without Application Inputs, the query handler imports Contracts Inputs and Outputs.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DiskContractsInputsFolderImportsContractsInQueryHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var contractsInputs = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Contracts",
            "Loans",
            "ReadLoan",
            "Inputs");
        Directory.CreateDirectory(contractsInputs);
        File.WriteAllText(
            Path.Combine(contractsInputs, "ReadLoanQuery.cs"),
            "namespace Library.Lending.Contracts.Loans.ReadLoan.Inputs;\n\npublic sealed record ReadLoanQuery();\n");

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson()));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith("ReadLoanQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Contracts.Loans.ReadLoan.Inputs;", file.Content);
        Assert.Contains("using Library.Lending.Contracts.Loans.ReadLoan.Outputs;", file.Content);
        Assert.DoesNotContain("Application.UseCases.Loans.ReadLoan.Inputs", file.Content);
        Assert.DoesNotContain("Application.UseCases.Loans.ReadLoan.Outputs", file.Content);
    }

    /// <summary>When IReadDbContext declares Query&lt;T&gt;() and Platform provides LoadFirstOrDefaultAsync/LoadListAsync, the EF Core handler emits Query&lt;T&gt;() and those load helpers instead of Set&lt;T&gt;().AsNoTracking().</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core uses Query and Load helpers when IReadDbContext declares Query instead of Set")]
    public void EfCoreUsesQueryAndLoadMethodsWhenDeclared()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "hybrid-sqlite");
        DeleteFixtureListLoansFolder(temp.Path);
        var persistenceDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Persistence");
        Directory.CreateDirectory(persistenceDir);
        File.WriteAllText(
            Path.Combine(persistenceDir, "IReadDbContext.cs"),
            """
            using System.Linq;

            namespace Library.Platform.Persistence;

            public interface IReadDbContext
            {
                IQueryable<T> Query<T>() where T : class;
            }
            """);
        File.WriteAllText(
            Path.Combine(persistenceDir, "ReadDbContextExtensions.cs"),
            """
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Platform.Persistence.Queries;

            public static class ReadDbContextExtensions
            {
                public static Task<T?> LoadFirstOrDefaultAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) =>
                    Task.FromResult(source.FirstOrDefault());

                public static Task<List<T>> LoadListAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) =>
                    Task.FromResult(source.ToList());
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson()),
            ListLoansRecord(temp.Path)));

        Assert.Empty(plan.Errors);
        Assert.Equal(2, plan.Files.Count);

        var readHandler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReadLoanQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Platform.Persistence;", readHandler.Content);
        Assert.Contains("using Library.Platform.Persistence.Queries;", readHandler.Content);
        Assert.DoesNotContain("using Microsoft.EntityFrameworkCore;", readHandler.Content);
        Assert.Contains("var source = _readContext.Query<Loan>();", readHandler.Content);
        Assert.Contains("await source.LoadFirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);", readHandler.Content);
        Assert.DoesNotContain(".Set<", readHandler.Content);
        Assert.DoesNotContain("AsNoTracking", readHandler.Content);

        var listHandler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ListLoansQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain("using Microsoft.EntityFrameworkCore;", listHandler.Content);
        Assert.Contains("var source = _readContext.Query<Loan>();", listHandler.Content);
        Assert.Contains("await source.Skip(offset).Take(limit).LoadListAsync(cancellationToken).ConfigureAwait(false);", listHandler.Content);
        Assert.DoesNotContain(".Set<", listHandler.Content);
        Assert.DoesNotContain("AsNoTracking", listHandler.Content);

        const string customContextContracts = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Queries.Abstractions
            {
                public interface IQueryHandler<TQuery, TResult>
                {
                    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
                }
            }

            namespace Library.Platform.Persistence
            {
                public interface IReadDbContext
                {
                    IQueryable<T> Query<T>() where T : class;
                }
            }

            namespace Library.Platform.Persistence.Queries
            {
                public static class ReadDbContextExtensions
                {
                    public static Task<T?> LoadFirstOrDefaultAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) =>
                        Task.FromResult(source.FirstOrDefault());

                    public static Task<List<T>> LoadListAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) =>
                        Task.FromResult(source.ToList());
                }
            }

            namespace Library.Lending.Domain.Loans.Identifiers
            {
                public readonly record struct LoanId(Guid Value);
            }

            namespace Library.Lending.Domain.Tenants.Identifiers
            {
                public readonly record struct TenantId(Guid Value);
            }

            namespace Library.Lending.Domain.Loans
            {
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Lending.Domain.Tenants.Identifiers;

                public sealed class Loan
                {
                    public LoanId Id { get; init; }
                    public string Code { get; init; } = "";
                    public DateOnly DueDate { get; init; }
                    public TenantId TenantId { get; init; }
                    public string Branch { get; init; } = "";
                }
            }

            namespace Library.Lending.Domain.Loans.Exceptions
            {
                public sealed class LoanNotFoundDomainException : Exception { }
            }

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs
            {
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Lending.Domain.Tenants.Identifiers;

                public sealed partial record ReadLoanQuery(LoanId LoanId, TenantId? TenantId);
            }

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan.Outputs
            {
                using Library.Lending.Domain.Loans.Identifiers;

                public sealed partial record ReadLoanQueryResult(LoanId Id, string Code, DateOnly DueDate, string Branch);
            }
            """;

        var compiled = CompileSources("HybridCustomContextProbe", customContextContracts, readHandler.Content);
        Assert.True(compiled.Success, string.Join("\n", compiled.Diagnostics));
    }

    /// <summary>With no record-style target option, ReadById and ListPaged results with six or fewer fields use positional construction, and the Marten empty in-list short-circuit returns a positional empty result.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Automatic record style uses positional constructions for ReadById and ListPaged")]
    public void AutomaticRecordStyleUsesPositionalConstructions()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "marten-standard");
        DeleteFixtureListLoansFolder(temp.Path);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson()),
            ListLoansRecord(
                temp.Path,
                extraInputs: ",{\"name\":\"branches\",\"meaning\":\"The branches.\",\"type\":\"list\",\"items\":{\"type\":\"text\"},\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"}")));

        Assert.Empty(plan.Errors);
        var readHandler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReadLoanQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("return new ReadLoanQueryResult(loan.Id, loan.Code, loan.DueDate, loan.Branch);", readHandler.Content);

        var listHandler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ListLoansQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("return new ListLoansQueryResult([]);", listHandler.Content);
        Assert.Contains("new ListLoansQueryResultLoanRow(candidate.Code, candidate.DueDate)", listHandler.Content);
        Assert.DoesNotContain("Loans = rows.Select", listHandler.Content);
    }

    /// <summary>Tenant filter recognition matches the configured tenancy.tenant term (such as Workspace or Organizer) and allows the identifying input on the tenant aggregate itself to satisfy tenant scope.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Configured tenancy term matches tenant filter and satisfies scope on tenant aggregate reads")]
    public void ConfiguredTenancyTermRecognizedAndTenantAggregateReadSatisfiesScope()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """

            tenancy:
              criterion: Independent workspaces share one deployment.
              tenant: term/workspace

            """);
        AppendSyncTarget(temp.Path, "relational");

        var workspaceAggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.workspace",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "workspaces", "aggregate.yaml"),
            """{"title": "Workspace", "data": [{"name": "name", "meaning": "The workspace name.", "type": "text", "classification": "internal"}]}""");
        var loanWithWorkspace = TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan", "data": [{"name": "code", "meaning": "The loan code.", "type": "text", "classification": "internal"}, {"name": "workspaceId", "meaning": "The workspace.", "type": "id", "identifies": "aggregate/lending.workspace", "classification": "internal"}]}""");
        var readLoan = ReadLoanRecord(
            temp.Path,
            "use-case/lending.read-loan",
            "read-loan",
            """{"title": "Read Loan", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "classification": "internal"}, {"name": "workspaceId", "meaning": "The workspace.", "type": "id", "identifies": "aggregate/lending.workspace", "required": true, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"loan": {"fields": [{"name": "id", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "code", "meaning": "The code.", "type": "text"}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "none", "reason": "Reads one loan."}}""");
        var readWorkspace = TestModel.Record(
            "use-case",
            "use-case/lending.read-workspace",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "workspaces", "use-cases", "read-workspace", "read-workspace.yaml"),
            """{"title": "Read Workspace", "kind": "query", "access": {"grant": "permission/read-workspace", "tenant": "own"}, "inputs": [{"name": "workspaceId", "meaning": "The workspace.", "type": "id", "identifies": "aggregate/lending.workspace", "required": true, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"workspace": {"fields": [{"name": "id", "meaning": "The workspace.", "type": "id", "identifies": "aggregate/lending.workspace"}, {"name": "name", "meaning": "The name.", "type": "text"}], "classification": "internal", "reads": ["aggregate/lending.workspace"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "none", "reason": "Reads one workspace."}}""");

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            workspaceAggregate,
            loanWithWorkspace,
            readLoan,
            readWorkspace));

        Assert.Empty(plan.Errors);
        var loanHandler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReadLoanQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("candidate.Id == query.LoanId", loanHandler.Content);
        Assert.Contains("candidate.WorkspaceId == query.WorkspaceId", loanHandler.Content);

        var workspaceHandler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReadWorkspaceQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("candidate.Id == query.WorkspaceId", workspaceHandler.Content);
        Assert.DoesNotContain("candidate.WorkspaceId == query.WorkspaceId", workspaceHandler.Content);
    }

    /// <summary>An unpaged list query with paging.mode none and a single row-list output generates across EF Core and Marten without paging, ordering, or hook clauses.</summary>
    /// <param name="dialect">The persistence dialect under test.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("efcore")]
    [InlineData("marten")]
    [Trait("Category", "Sync")]
    public void UnpagedListQueryGeneratesHandlerAcrossDialects(string dialect)
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, dialect);
        DeleteFixtureListLoansFolder(temp.Path);

        var unpagedList = ReadLoanRecord(
            temp.Path,
            "use-case/lending.list-loans",
            "list-loans",
            """{"title": "List Loans", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "required": true, "origin": "caller", "classification": "internal"}, {"name": "branch", "meaning": "Optional branch filter.", "type": "text", "required": false, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"rows": {"fields": [{"name": "loans", "meaning": "One row per loan.", "type": "list", "items": {"fields": [{"name": "code", "meaning": "The loan code.", "type": "text", "required": true}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "required": true}], "unique": ["code"]}}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "none", "reason": "Bounded per-tenant list."}}""");

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            unpagedList));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("candidate.TenantId == query.TenantId", file.Content);
        Assert.Contains("new ListLoansQueryResultLoanRow(candidate.Code, candidate.DueDate)", file.Content);
        Assert.DoesNotContain("Skip(", file.Content);
        Assert.DoesNotContain("Take(", file.Content);
        Assert.DoesNotContain("OrderBy", file.Content);

        Assert.Contains("candidate.Branch == query.Branch", file.Content);
        Assert.DoesNotContain("ApplyCustomFilter", file.Content);
        Assert.DoesNotContain("ApplyPostLoadFilter", file.Content);
        Assert.DoesNotContain("partial void", file.Content);
    }

    /// <summary>The loans aggregate with an object address, a loan-line child collection, an optional note collection, and a payment-method closed-set part.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="withNotes">Whether the aggregate also declares a note child collection.</param>
    /// <returns>The aggregate record.</returns>
    private static Record LoanAggregateWithChildren(string root, bool withNotes = false)
    {
        var notesField = withNotes
            ? ",{\"name\":\"notes\",\"meaning\":\"The loan notes.\",\"type\":\"list\",\"classification\":\"internal\",\"items\":{\"fields\":[{\"name\":\"body\",\"meaning\":\"The note body.\",\"type\":\"text\"}]}}"
            : "";

        return TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan", "states": [{"name": "active", "meaning": "The loan is active."}, {"name": "returned", "meaning": "The loan is returned."}], "data": [{"name": "code", "meaning": "The loan code.", "type": "text", "classification": "internal"}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "classification": "internal"}, {"name": "branch", "meaning": "The lending branch.", "type": "text", "classification": "internal"}, {"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "classification": "internal"}, {"name": "address", "meaning": "The postal address.", "type": "object", "classification": "internal", "fields": [{"name": "street", "meaning": "The street.", "type": "text"}, {"name": "city", "meaning": "The city.", "type": "text"}]}, {"name": "lines", "meaning": "The loan lines.", "type": "list", "classification": "internal", "items": {"fields": [{"name": "description", "meaning": "The line description.", "type": "text"}, {"name": "amount", "meaning": "The line amount.", "type": "integer"}]}}%%NOTES%%], "parts": [{"name": "payment-method", "choices": ["card", "bank-transfer"]}], "indexes": [{"name": "by-due-date", "fields": ["dueDate"]}, {"name": "by-code", "fields": ["code"]}, {"name": "by-branch", "fields": ["branch"]}, {"name": "by-payment-method", "fields": ["paymentMethod"]}]}"""
                .Replace("%%NOTES%%", notesField, StringComparison.Ordinal));
    }

    /// <summary>The JSON fields of a ReadById query projecting a nested postal address.</summary>
    /// <returns>The record JSON fields.</returns>
    private static string NestedLoanJson() =>
        """{"title": "Read Loan", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "classification": "internal"}, {"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "required": false, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"loan": {"fields": [{"name": "id", "meaning": "The loan identity.", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "code", "meaning": "The loan code.", "type": "text"}, {"name": "address", "meaning": "The postal address.", "type": "object", "fields": [{"name": "street", "meaning": "The street.", "type": "text"}, {"name": "city", "meaning": "The city.", "type": "text"}]}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "none", "reason": "Reads one loan."}}""";

    /// <summary>The JSON fields of a ReadById query projecting the loan-line child collection.</summary>
    /// <returns>The record JSON fields.</returns>
    private static string ChildListLoanJson() =>
        """{"title": "Read Loan", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "classification": "internal"}, {"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "required": false, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"loan": {"fields": [{"name": "id", "meaning": "The loan identity.", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "code", "meaning": "The loan code.", "type": "text"}, {"name": "lines", "meaning": "The loan lines.", "type": "list", "items": {"fields": [{"name": "description", "meaning": "The line description.", "type": "text"}, {"name": "amount", "meaning": "The line amount.", "type": "integer"}]}}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "none", "reason": "Reads one loan."}}""";

    /// <summary>The JSON fields of a list query flattening loan-line children beside the parent loan code.</summary>
    /// <param name="paged">Whether the query declares paging mode pages instead of an unpaged list.</param>
    /// <returns>The record JSON fields.</returns>
    private static string FlattenedListLoanJson(bool paged)
    {
        var inputs = paged
            ? """[{"name": "limit", "meaning": "The page limit.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}, {"name": "offset", "meaning": "The row offset.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}]"""
            : """[{"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "required": true, "origin": "caller", "classification": "internal"}]""";
        var tenant = paged ? "public" : "own";
        var paging = paged
            ? """{"mode": "pages", "order": "Due date, earliest first.", "offset": "The row offset.", "defaultLimit": 25, "maxLimit": 100}"""
            : """{"mode": "none", "reason": "Bounded per-tenant list."}""";

        const string template = """
            {"title": "List Loans", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "%%TENANT%%"}, "inputs": %%INPUTS%%, "outputs": {"include": {"rows": {"fields": [{"name": "lines", "meaning": "One row per loan line.", "type": "list", "items": {"fields": [{"name": "code", "meaning": "The loan code.", "type": "text", "required": true}, {"name": "description", "meaning": "The line description.", "type": "text", "required": true}, {"name": "amount", "meaning": "The line amount.", "type": "integer", "required": true}], "unique": ["description"]}}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": %%PAGING%%}
            """;

        return template
            .Replace("%%TENANT%%", tenant, StringComparison.Ordinal)
            .Replace("%%INPUTS%%", inputs, StringComparison.Ordinal)
            .Replace("%%PAGING%%", paging, StringComparison.Ordinal);
    }

    /// <summary>The JSON fields of a paged list query filtering by a closed-set payment method code and code list.</summary>
    /// <returns>The record JSON fields.</returns>
    private static string ClosedSetFilterListJson() =>
        """{"title": "List Loans", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "public"}, "inputs": [{"name": "state", "meaning": "The loan state.", "type": "choice", "choices": ["active", "returned"], "required": false, "origin": "caller", "classification": "internal"}, {"name": "limit", "meaning": "The page limit.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}, {"name": "offset", "meaning": "The row offset.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}, {"name": "paymentMethod", "meaning": "The payment method code.", "type": "text", "required": false, "origin": "caller", "classification": "internal"}, {"name": "paymentMethods", "meaning": "The payment method codes.", "type": "list", "items": {"type": "text"}, "required": false, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"rows": {"fields": [{"name": "loans", "meaning": "One row per loan.", "type": "list", "items": {"fields": [{"name": "code", "meaning": "The loan code.", "type": "text", "required": true}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "required": true}], "unique": ["code"]}}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "pages", "order": "Due date, earliest first.", "offset": "The row offset.", "defaultLimit": 25, "maxLimit": 100}}""";

    /// <summary>The JSON fields of a ReadById query whose include groups each read a slice of one loan.</summary>
    /// <param name="groupCount">The number of include groups to declare, from one to four.</param>
    /// <param name="stemTitle">The record title as written.</param>
    /// <returns>The record JSON fields.</returns>
    private static string MultiGroupLoanJson(int groupCount, string stemTitle = "Read Loan")
    {
        string[] groups =
        [
            """
            "coreGroup": {"fields": [{"name": "id", "meaning": "The loan identity.", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "code", "meaning": "The loan code.", "type": "text"}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}
            """,
            """
            "dueGroup": {"fields": [{"name": "dueDate", "meaning": "The due date.", "type": "date"}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}
            """,
            """
            "branchGroup": {"fields": [{"name": "branch", "meaning": "The lending branch.", "type": "text"}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}
            """,
            """
            "tenantGroup": {"fields": [{"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant"}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}
            """,
        ];

        var groupsText = string.Join(", ", groups[..groupCount]);

        const string template = """
            {"title": "%%TITLE%%", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "classification": "internal"}, {"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "required": false, "origin": "caller", "classification": "internal"}], "outputs": {"include": { %%GROUPS%% }}, "paging": {"mode": "none", "reason": "Reads one loan."}}
            """;

        return template
            .Replace("%%TITLE%%", stemTitle, StringComparison.Ordinal)
            .Replace("%%GROUPS%%", groupsText, StringComparison.Ordinal);
    }

    /// <summary>The loans aggregate record with a due-date index and, when <paramref name="indexed" /> stands, a branch index covering the branch field.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="indexed">Whether the branch field carries an index.</param>
    /// <returns>The aggregate record.</returns>
    private static Record LoanAggregateWithBranchIndex(string root, bool indexed) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan", "states": [{"name": "active", "meaning": "The loan is active."}, {"name": "returned", "meaning": "The loan is returned."}], "data": [{"name": "code", "meaning": "The loan code.", "type": "text", "classification": "internal"}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "classification": "internal"}, {"name": "branch", "meaning": "The lending branch.", "type": "text", "classification": "internal"}, {"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "classification": "internal"}], "indexes": [{"name": "by-due-date", "fields": ["dueDate"]}%%BRANCH_INDEX%%]}"""
                .Replace("%%BRANCH_INDEX%%", indexed ? ", {\"name\": \"by-branch\", \"fields\": [\"branch\"]}" : "", StringComparison.Ordinal));

    /// <summary>The loans aggregate record every fixture reads, with data fields, a tenant identity field, lifecycle states and code, branch and due-date indexes.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The aggregate record.</returns>
    private static Record LoanAggregate(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan", "states": [{"name": "active", "meaning": "The loan is active."}, {"name": "returned", "meaning": "The loan is returned."}], "data": [{"name": "code", "meaning": "The loan code.", "type": "text", "classification": "internal"}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "classification": "internal"}, {"name": "branch", "meaning": "The lending branch.", "type": "text", "classification": "internal"}, {"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "classification": "internal"}], "indexes": [{"name": "by-due-date", "fields": ["dueDate"]}, {"name": "by-code", "fields": ["code"]}, {"name": "by-branch", "fields": ["branch"]}]}""");

    /// <summary>The ReadById query record under the loans aggregate, with switchable tenant input, reads, group facts and output fields.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="id">The use-case identifier.</param>
    /// <param name="stem">The kebab-case stem folder name.</param>
    /// <param name="json">The record JSON fields.</param>
    /// <returns>The query record.</returns>
    private static Record ReadLoanRecord(string root, string id, string stem, string json) =>
        TestModel.Record(
            "use-case",
            id,
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", stem, stem + ".yaml"),
            json);

    /// <summary>The JSON fields of a ReadById query over one source.</summary>
    /// <param name="withTenant">Whether the tenant filter input stands.</param>
    /// <param name="reads">The reads fragment of the output group, without surrounding brackets.</param>
    /// <param name="extraField">An extra output field name to declare, or empty for none.</param>
    /// <param name="visibleWhen">Whether the output group states visibleWhen.</param>
    /// <param name="tenant">The access tenant scope as written.</param>
    /// <param name="withDueDate">Whether the dueDate output field stands.</param>
    /// <param name="withBranch">Whether the branch output field stands.</param>
    /// <returns>The record JSON fields.</returns>
    private static string ReadLoanJson(
        bool withTenant = true,
        string reads = "aggregate/lending.loan",
        string extraField = "",
        bool visibleWhen = false,
        string tenant = "own",
        bool withDueDate = true,
        bool withBranch = true)
    {
        var tenantInput = withTenant
            ? ",{\"name\":\"tenantId\",\"meaning\":\"The tenant.\",\"type\":\"id\",\"identifies\":\"aggregate/lending.tenant\",\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"}"
            : "";
        var dueDate = withDueDate
            ? ",{\"name\":\"dueDate\",\"meaning\":\"The due date.\",\"type\":\"date\"}"
            : "";
        var extra = extraField.Length > 0
            ? ",{\"name\":\"" + extraField + "\",\"meaning\":\"The extra field.\",\"type\":\"text\"}"
            : "";
        var branch = withBranch
            ? ",{\"name\":\"branch\",\"meaning\":\"The lending branch.\",\"type\":\"text\"}"
            : "";
        var visible = visibleWhen ? "\"visibleWhen\":\"The caller may see the loan.\"," : "";

        const string template = """
            {"title": "Read Loan", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "%%TENANT%%"}, "inputs": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "classification": "internal"}%%TENANT_INPUT%%], "outputs": {"include": {"loan": {%%VISIBLE%%"fields": [{"name": "id", "meaning": "The loan identity.", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "code", "meaning": "The loan code.", "type": "text"}%%DUE_DATE%%%%EXTRA%%%%BRANCH%%], "classification": "internal", "reads": ["%%READS%%"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "none", "reason": "Reads one loan."}}
            """;
        return template
            .Replace("%%TENANT%%", tenant, StringComparison.Ordinal)
            .Replace("%%TENANT_INPUT%%", tenantInput, StringComparison.Ordinal)
            .Replace("%%VISIBLE%%", visible, StringComparison.Ordinal)
            .Replace("%%DUE_DATE%%", dueDate, StringComparison.Ordinal)
            .Replace("%%EXTRA%%", extra, StringComparison.Ordinal)
            .Replace("%%BRANCH%%", branch, StringComparison.Ordinal)
            .Replace("%%READS%%", reads, StringComparison.Ordinal);
    }

    /// <summary>The ListPaged query record under the loans aggregate, with state, limit and offset inputs.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="id">The use-case identifier.</param>
    /// <param name="stem">The kebab-case stem folder name.</param>
    /// <param name="tenant">The access tenant scope as written.</param>
    /// <param name="defaultLimit">The paging default limit.</param>
    /// <param name="maxLimit">The paging maximum limit.</param>
    /// <param name="extraInputs">An inputs fragment appended after the offset input, without surrounding brackets.</param>
    /// <param name="order">The paging order text as written.</param>
    /// <param name="cursorPaging">Whether the paging object declares a cursor instead of an offset.</param>
    /// <returns>The query record.</returns>
    private static Record ListLoansRecord(
        string root,
        string id = "use-case/lending.list-loans",
        string stem = "list-loans",
        string tenant = "public",
        int defaultLimit = 25,
        int maxLimit = 100,
        string extraInputs = "",
        string order = "Due date, earliest first.",
        bool cursorPaging = false)
    {
        const string template = """
            {"title": "List Loans", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "%%TENANT%%"}, "inputs": [{"name": "state", "meaning": "The loan state.", "type": "choice", "choices": ["active", "returned"], "required": false, "origin": "caller", "classification": "internal"}, {"name": "limit", "meaning": "The page limit.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}, {"name": "offset", "meaning": "The row offset.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}%%EXTRA_INPUTS%%], "outputs": {"include": {"rows": {"fields": [{"name": "loans", "meaning": "One row per loan.", "type": "list", "items": {"fields": [{"name": "code", "meaning": "The loan code.", "type": "text", "required": true}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "required": true}], "unique": ["code"]}}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "pages", "order": "%%ORDER%%", %%PAGING_KIND%%, "defaultLimit": %%DEFAULT_LIMIT%%, "maxLimit": %%MAX_LIMIT%%}}
            """;
        var json = template
            .Replace("%%TENANT%%", tenant, StringComparison.Ordinal)
            .Replace("%%EXTRA_INPUTS%%", extraInputs, StringComparison.Ordinal)
            .Replace("%%ORDER%%", order, StringComparison.Ordinal)
            .Replace("%%PAGING_KIND%%", cursorPaging ? "\"cursor\": \"The page cursor.\"" : "\"offset\": \"The row offset.\"", StringComparison.Ordinal)
            .Replace("%%DEFAULT_LIMIT%%", defaultLimit.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("%%MAX_LIMIT%%", maxLimit.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        return ReadLoanRecord(root, id, stem, json);
    }

    /// <summary>Builds the sync plan of one model filtered to query-handlers.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(ProjectModel model) =>
        SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "query-handlers"));

    /// <summary>Builds the sync plan of one model under explicit build options, filtered to query-handlers.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The sync build options.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(ProjectModel model, SyncPlan.SyncBuildOptions options) =>
        SyncPlan.Build(model, options with { FilterKind = options.FilterKind ?? "query-handlers" });

    /// <summary>Sets the derived persistence dialect of the prepared project through <c>stackConfig.dotnet.persistence</c>: legacy dialect names map onto the closed <c>efcore</c> and <c>marten</c> pair, and the pagingStyle and notFoundException options are unused legacy parameters.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="dialect">The persistence dialect as written by the caller.</param>
    /// <param name="pagingStyle">Unused legacy parameter; paging style derives from the paging object.</param>
    /// <param name="notFoundException">Unused legacy parameter; the not-found exception derives from the aggregate refusal set.</param>
    private static void AppendSyncTarget(string root, string dialect, string? pagingStyle = null, string? notFoundException = null)
    {
        _ = pagingStyle;
        _ = notFoundException;
        var (orm, provider) = dialect switch
        {
            "marten-standard" or "marten-module-store" or "marten" => ("marten", "postgresql"),
            "hybrid-sqlite" => ("efcore", "sqlite"),
            _ => ("efcore", "postgresql"),
        };
        var path = Path.Combine(root, ".litespec", "project.yaml");
        var text = File.ReadAllText(path);

        foreach (var prior in new[]
        {
            "    persistence:\n      provider: postgresql\n      orm: efcore\n",
            "    persistence:\n      provider: sqlite\n      orm: efcore\n",
            "    persistence:\n      provider: postgresql\n      orm: marten\n",
        })
        {
            text = text.Replace(prior, "", StringComparison.Ordinal);
        }

        var anchor = "  dotnet:\n";
        var index = text.IndexOf(anchor, StringComparison.Ordinal);
        Assert.True(index >= 0, "project.yaml must declare stackConfig dotnet");
        text = text[..(index + anchor.Length)]
            + $"    persistence:\n      provider: {provider}\n      orm: {orm}\n"
            + text[(index + anchor.Length)..];
        File.WriteAllText(path, text);
    }

    /// <summary>Deletes the small fixture hand-written ListLoans handler folder so generation is not suppressed.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void DeleteFixtureListLoansFolder(string root)
    {
        var folder = UseCaseFolder(root, "ListLoans");

        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>The Application use-case folder of one stem under the loans aggregate.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="stem">The PascalCase stem folder name.</param>
    /// <returns>The absolute use-case folder path.</returns>
    private static string UseCaseFolder(string root, string stem) =>
        Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", stem);

    /// <summary>The stub contracts the generated relational handler compiles against: the LiteBus query contract, the read context, the EF Core extensions it calls, the loan source, its identifiers and exception, and the query and result messages.</summary>
    private const string SharedProbeContracts = """
        #pragma warning disable CS1591
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading;
        using System.Threading.Tasks;

        namespace LiteBus.Queries.Abstractions
        {
            public interface IQueryHandler<TQuery, TResult>
            {
                Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
            }
        }

        namespace Microsoft.EntityFrameworkCore
        {
            public static class EntityFrameworkQueryableExtensions
            {
                public static IQueryable<T> AsNoTracking<T>(this IQueryable<T> source) where T : class => source;

                public static Task<T?> FirstOrDefaultAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.FirstOrDefault());

                public static Task<List<T>> ToListAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.ToList());
            }
        }

        namespace Library.Platform.Persistence
        {
            public interface IReadDbContext
            {
                IQueryable<T> Set<T>() where T : class;
            }
        }

        namespace Library.Lending.Domain.Loans.Identifiers
        {
            public readonly record struct LoanId(Guid Value);
        }

        namespace Library.Lending.Domain.Tenants.Identifiers
        {
            public readonly record struct TenantId(Guid Value);
        }

        namespace Library.Lending.Domain.Loans
        {
            using Library.Lending.Domain.Loans.Identifiers;
            using Library.Lending.Domain.Tenants.Identifiers;

            public sealed class Loan
            {
                public LoanId Id { get; init; }

                public string Code { get; init; } = "";

                public DateOnly DueDate { get; init; }

                public TenantId TenantId { get; init; }

                public string Branch { get; init; } = "";
            }
        }

        namespace Library.Lending.Domain.Loans.Exceptions
        {
            public sealed class LoanNotFoundDomainException : Exception
            {
            }
        }

        namespace Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs
        {
            using Library.Lending.Domain.Loans.Identifiers;
            using Library.Lending.Domain.Tenants.Identifiers;

            public sealed partial record ReadLoanQuery(LoanId LoanId, TenantId? TenantId);
        }

        namespace Library.Lending.Application.UseCases.Loans.ReadLoan.Outputs
        {
            using Library.Lending.Domain.Loans.Identifiers;

            public sealed partial record ReadLoanQueryResult(LoanId Id, string Code, DateOnly DueDate, string Branch);
        }
        """;

    /// <summary>A read-by-id query throws the source aggregate refusal-set not-found exception; no target option overrides it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "ReadById throws the refusal-set not-found exception")]
    public void ReadByIdThrowsRefusalSetNotFoundException()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational", notFoundException: "UnknownLoanDomainException");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("throw new LoanNotFoundDomainException();", file.Content);
        Assert.Contains("using Library.Lending.Domain.Loans.Exceptions;", file.Content);
        Assert.DoesNotContain("UnknownLoanDomainException", file.Content);
    }

    /// <summary>A Marten read-by-id query throws the refusal-set not-found exception through the standard query session.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Marten ReadById throws the refusal-set not-found exception")]
    public void MartenReadByIdThrowsRefusalSetNotFoundException()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "marten-standard", notFoundException: "Library.Lending.Domain.Loans.Exceptions.UnknownLoanDomainException");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("throw new LoanNotFoundDomainException();", file.Content);
        Assert.Contains("private readonly IQuerySession _queries;", file.Content);
        Assert.DoesNotContain("partial Task", file.Content);
        Assert.DoesNotContain("UnknownLoanDomainException", file.Content);
    }

    /// <summary>A read-by-id nested object output constructs the result part from the child members of the source object member.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Nested object output projects child members of the source object")]
    public void NestedObjectOutputProjectsChildMembers()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateWithChildren(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", NestedLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains(
            "return new ReadLoanQueryResult(loan.Id, loan.Code, new ReadLoanQueryResultAddress(loan.Address.Street, loan.Address.City));",
            file.Content);
        Assert.DoesNotContain("partial Task", file.Content);
    }

    /// <summary>The same nested object projection renders through the EF Core read context and the Marten query session.</summary>
    /// <param name="dialect">The persistence dialect under test.</param>
    /// <param name="expectedFragment">The dialect-specific code fragment expected in the generated handler.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("efcore", "private readonly IReadDbContext _readContext;")]
    [InlineData("marten", "private readonly IQuerySession _queries;")]
    [Trait("Category", "Sync")]
    public void NestedObjectOutputRendersAcrossDialects(string dialect, string expectedFragment)
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, dialect);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateWithChildren(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", NestedLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains(expectedFragment, file.Content);
        Assert.Contains(
            "new ReadLoanQueryResultAddress(loan.Address.Street, loan.Address.City)",
            file.Content);
    }

    /// <summary>A nested object field naming no child member of its source object refuses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Nested object field with an unmapped child refuses generation")]
    public void NestedObjectUnmappedChildRefuses()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var json = NestedLoanJson().Replace(
            "{\"name\": \"city\", \"meaning\": \"The city.\", \"type\": \"text\"}",
            "{\"name\": \"isbn\", \"meaning\": \"The extra field.\", \"type\": \"text\"}",
            StringComparison.Ordinal);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateWithChildren(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", json)));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("isbn", StringComparison.Ordinal)
            && error.Contains("maps to no member", StringComparison.Ordinal));
    }

    /// <summary>A read-by-id child-collection output selects one result row per child of the loaded aggregate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "ReadById child-collection output selects one row per child")]
    public void ReadByIdChildCollectionSelectsChildRows()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateWithChildren(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ChildListLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains(
            "(loan.Lines ?? []).Select(child => new ReadLoanQueryResultLineRow(child.Description, child.Amount)).ToList()",
            file.Content);
    }

    /// <summary>An unpaged list whose row fields name child members flattens the child collection with SelectMany over the loaded parents.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Unpaged list flattens child rows with SelectMany")]
    public void UnpagedListFlattensChildrenWithSelectMany()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateWithChildren(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.list-loans", "list-loans", FlattenedListLoanJson(paged: false))));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains(
            "rows.SelectMany(candidate => candidate.Lines ?? [], (candidate, child) => new ListLoansQueryResultLineRow(candidate.Code, child.Description, child.Amount)).ToList()",
            file.Content);
        Assert.DoesNotContain("Skip(", file.Content);
    }

    /// <summary>A paged list flattens child rows with SelectMany after the parent page loads and slices.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Paged list flattens child rows with SelectMany after paging")]
    public void PagedListFlattensChildrenWithSelectMany()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateWithChildren(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.list-loans", "list-loans", FlattenedListLoanJson(paged: true))));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("candidate.Lines ?? []", file.Content);
        Assert.Contains("SelectMany(candidate =>", file.Content);
        Assert.Contains("Take(limit)", file.Content);
    }

    /// <summary>A flattened list whose row fields draw children from two collections refuses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Flattened list over two child collections refuses generation")]
    public void FlattenedListOverTwoCollectionsRefuses()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        DeleteFixtureListLoansFolder(temp.Path);
        var aggregate = LoanAggregateWithChildren(temp.Path, withNotes: true);
        var json = FlattenedListLoanJson(paged: false).Replace(
            "{\"name\": \"amount\", \"meaning\": \"The line amount.\", \"type\": \"integer\", \"required\": true}",
            "{\"name\": \"amount\", \"meaning\": \"The line amount.\", \"type\": \"integer\", \"required\": true}, {\"name\": \"body\", \"meaning\": \"The note body.\", \"type\": \"text\", \"required\": true}",
            StringComparison.Ordinal);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            aggregate,
            ReadLoanRecord(temp.Path, "use-case/lending.list-loans", "list-loans", json)));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("one child collection", StringComparison.Ordinal));
    }

    /// <summary>A text filter against a closed-set part member converts through FromCode on EF Core and Marten, for scalar and list inputs.</summary>
    /// <param name="dialect">The persistence dialect under test.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("efcore")]
    [InlineData("marten")]
    [Trait("Category", "Sync")]
    public void ClosedSetTextFilterConvertsThroughFromCode(string dialect)
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, dialect);
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateWithChildren(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.list-loans", "list-loans", ClosedSetFilterListJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("candidate.PaymentMethod == PaymentMethod.FromCode(query.PaymentMethod)", file.Content);
        Assert.Contains("query.PaymentMethods.Select(value => PaymentMethod.FromCode(value)).Contains(candidate.PaymentMethod)", file.Content);
        Assert.Contains("using Library.Lending.Domain.Loans.Values;", file.Content);
        Assert.DoesNotContain("candidate.PaymentMethod == query.PaymentMethod", file.Content);
    }

    /// <summary>Three include groups reading one source combine their fields into one read-by-id result.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Three include groups from one source combine into one result")]
    public void ThreeIncludeGroupsFromOneSourceCombine()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", MultiGroupLoanJson(groupCount: 3))));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("return new ReadLoanQueryResult(loan.Id, loan.Code, loan.DueDate, loan.Branch);", file.Content);

        var compiled = CompileSources("MultiGroupProbe", SharedProbeContracts, file.Content);
        Assert.True(compiled.Success, string.Join("\n", compiled.Diagnostics));
        Assert.DoesNotContain(compiled.Diagnostics, diagnostic => diagnostic.Contains("CS8795", StringComparison.Ordinal));
    }

    /// <summary>Four include groups from one source generate, while include groups reading different sources refuse with a named error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Four include groups generate and split-source groups refuse generation")]
    public void FourGroupsGenerateAndSplitSourcesRefuse()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var splitJson = MultiGroupLoanJson(groupCount: 3).Replace("\"aggregate/lending.loan\"], \"freshness\": {\"mode\": \"immediate\"}}, \"branchGroup\"", "\"aggregate/lending.copy\"], \"freshness\": {\"mode\": \"immediate\"}}, \"branchGroup\"", StringComparison.Ordinal);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-four", "read-loan-four", MultiGroupLoanJson(groupCount: 4, stemTitle: "Read Loan Four")),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-split", "read-loan-split", splitJson)));

        var fourFile = Assert.Single(plan.Files);
        Assert.EndsWith("ReadLoanFourQueryHandler.generated.cs", fourFile.AbsolutePath);
        Assert.Contains("return new ReadLoanFourQueryResult(loan.Id, loan.Code, loan.DueDate, loan.Branch, loan.TenantId);", fourFile.Content);
        var splitError = Assert.Single(plan.Errors);
        Assert.Contains("different sources", splitError, StringComparison.Ordinal);
        Assert.Contains("single loaded aggregate or read-model source", splitError, StringComparison.Ordinal);
    }

    /// <summary>A suppressed hand-written handler records a suppressed audit entry, bypassing suppression records a generated entry and writes the file, and a refused shape records a shape-refused entry.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Audit sink records suppressed, generated, and shape-refused outcomes and bypass writes the suppressed file")]
    public void AuditSinkAndBypassSuppression()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var folder = UseCaseFolder(temp.Path, "ReadLoan");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "ReadLoanQueryHandler.cs"),
            """
            using LiteBus.Queries.Abstractions;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan;

            internal sealed class ReadLoanQueryHandler : IQueryHandler<ReadLoanQuery, ReadLoanQueryResult>
            {
            }
            """);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson()),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-visible", "read-loan-visible", ReadLoanJson(visibleWhen: true)));

        var suppressedAudit = new List<SyncPlan.SyncAuditEntry>();
        var suppressedPlan = BuildPlan(model, new SyncPlan.SyncBuildOptions(AuditSink: suppressedAudit));

        Assert.Empty(suppressedPlan.Files);
        var suppressedEntry = Assert.Single(suppressedAudit, entry => entry.RecordId == "use-case/lending.read-loan");
        Assert.Equal("suppressed", suppressedEntry.Status);
        Assert.Equal("non-partial-type", suppressedEntry.Trigger);
        Assert.EndsWith("ReadLoanQueryHandler.cs", suppressedEntry.SuppressorPath);
        Assert.Equal("query-handlers", suppressedEntry.Kind);
        var refusedEntry = Assert.Single(suppressedAudit, entry => entry.RecordId == "use-case/lending.read-loan-visible");
        Assert.Equal("shape-refused", refusedEntry.Status);
        Assert.Contains("visibleWhen", refusedEntry.Reason);

        var bypassAudit = new List<SyncPlan.SyncAuditEntry>();
        var bypassPlan = BuildPlan(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true, AuditSink: bypassAudit));

        var bypassed = Assert.Single(bypassPlan.Files);
        Assert.EndsWith("ReadLoanQueryHandler.generated.cs", bypassed.AbsolutePath);
        var generatedEntry = Assert.Single(bypassAudit, entry => entry.RecordId == "use-case/lending.read-loan" && entry.Status == "generated");
        Assert.Equal("lending", generatedEntry.Module);
        Assert.Contains("ReadLoanQueryHandler.generated.cs", generatedEntry.TargetPath);
    }

    /// <summary>The generated nested-object handler resolves the child members of the loaded address and returns them.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Generated nested-object handler compiles and returns the nested address")]
    public async Task GeneratedNestedObjectHandlerCompilesAndReturnsAddress()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateWithChildren(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", NestedLoanJson())));

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files).Content;

        const string contracts = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Queries.Abstractions
            {
                public interface IQueryHandler<TQuery, TResult>
                {
                    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
                }
            }

            namespace Microsoft.EntityFrameworkCore
            {
                public static class EntityFrameworkQueryableExtensions
                {
                    public static IQueryable<T> AsNoTracking<T>(this IQueryable<T> source) where T : class => source;

                    public static Task<T?> FirstOrDefaultAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.FirstOrDefault());
                }
            }

            namespace Library.Platform.Persistence
            {
                public interface IReadDbContext
                {
                    IQueryable<T> Set<T>() where T : class;
                }
            }

            namespace Library.Lending.Domain.Loans.Identifiers
            {
                public readonly record struct LoanId(Guid Value);
            }

            namespace Library.Lending.Domain.Tenants.Identifiers
            {
                public readonly record struct TenantId(Guid Value);
            }

            namespace Library.Lending.Domain.Loans
            {
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Lending.Domain.Tenants.Identifiers;

                public sealed class Address
                {
                    public string Street { get; init; } = "";

                    public string City { get; init; } = "";
                }

                public sealed class Loan
                {
                    public LoanId Id { get; init; }

                    public string Code { get; init; } = "";

                    public TenantId TenantId { get; init; }

                    public Address Address { get; init; } = new();
                }
            }

            namespace Library.Lending.Domain.Loans.Exceptions
            {
                public sealed class LoanNotFoundDomainException : Exception
                {
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs
            {
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Lending.Domain.Tenants.Identifiers;

                public sealed partial record ReadLoanQuery(LoanId LoanId, TenantId? TenantId);
            }

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan.Outputs
            {
                using Library.Lending.Domain.Loans.Identifiers;

                public sealed partial record ReadLoanQueryResultAddress(string Street, string City);

                public sealed partial record ReadLoanQueryResult(LoanId Id, string Code, ReadLoanQueryResultAddress Address);
            }

            namespace Probe
            {
                using Library.Lending.Application.UseCases.Loans.ReadLoan;
                using Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs;
                using Library.Lending.Domain.Loans;
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Lending.Domain.Tenants.Identifiers;
                using Library.Platform.Persistence;

                internal sealed class MemoryReadDbContext(params Loan[] loans) : IReadDbContext
                {
                    public IQueryable<T> Set<T>() where T : class => loans.Cast<T>().AsQueryable();
                }

                public static class ProbeRunner
                {
                    public static async Task<string> RunAsync()
                    {
                        var id = Guid.Parse("00000000-0000-0000-0000-000000000001");
                        var tenant = Guid.Parse("00000000-0000-0000-0000-000000000010");
                        var loan = new Loan
                        {
                            Id = new LoanId(id),
                            Code = "L-1",
                            TenantId = new TenantId(tenant),
                            Address = new Address { Street = "1 Library Way", City = "Centerville" },
                        };
                        var handler = new ReadLoanQueryHandler(new MemoryReadDbContext(loan));
                        var result = await handler.HandleAsync(new ReadLoanQuery(new LoanId(id), new TenantId(tenant)), CancellationToken.None);
                        return result.Address.Street + "|" + result.Address.City;
                    }
                }
            }
            """;

        var compiled = CompileAssembly("NestedObjectProbe", contracts, generated);
        Assert.True(compiled.Success, string.Join("\n", compiled.Diagnostics));
        Assert.DoesNotContain(compiled.Diagnostics, diagnostic => diagnostic.Contains("CS8795", StringComparison.Ordinal));

        var alc = new AssemblyLoadContext("NestedObjectProbe", isCollectible: true);
        try
        {
            using var stream = new MemoryStream(compiled.AssemblyBytes!);
            var assembly = alc.LoadFromStream(stream);
            var runner = assembly.GetType("Probe.ProbeRunner")!;
            var method = runner.GetMethod("RunAsync")!;
            var outcome = await (Task<string>)method.Invoke(null, [])!;

            Assert.Equal("1 Library Way|Centerville", outcome);
        }
        finally
        {
            alc.Unload();
        }
    }

    /// <summary>The generated SelectMany flattening handler returns one row per child with its parent code.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Generated SelectMany handler compiles and returns one row per child")]
    public async Task GeneratedSelectManyHandlerCompilesAndFlattensChildren()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateWithChildren(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.list-loans", "list-loans", FlattenedListLoanJson(paged: false))));

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files).Content;

        const string contracts = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Queries.Abstractions
            {
                public interface IQueryHandler<TQuery, TResult>
                {
                    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
                }
            }

            namespace Microsoft.EntityFrameworkCore
            {
                public static class EntityFrameworkQueryableExtensions
                {
                    public static IQueryable<T> AsNoTracking<T>(this IQueryable<T> source) where T : class => source;

                    public static Task<T?> FirstOrDefaultAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.FirstOrDefault());

                    public static Task<List<T>> ToListAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.ToList());
                }
            }

            namespace Library.Platform.Persistence
            {
                public interface IReadDbContext
                {
                    IQueryable<T> Set<T>() where T : class;
                }
            }

            namespace Library.Lending.Domain.Loans.Identifiers
            {
                public readonly record struct LoanId(Guid Value);
            }

            namespace Library.Lending.Domain.Tenants.Identifiers
            {
                public readonly record struct TenantId(Guid Value);
            }

            namespace Library.Lending.Domain.Loans
            {
                using Library.Lending.Domain.Tenants.Identifiers;

                public sealed class LoanLine
                {
                    public string Description { get; init; } = "";

                    public int Amount { get; init; }
                }

                public sealed class Loan
                {
                    public Guid Id { get; init; }

                    public string Code { get; init; } = "";

                    public TenantId TenantId { get; init; }

                    public List<LoanLine> Lines { get; init; } = [];
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ListLoans.Inputs
            {
                using Library.Lending.Domain.Tenants.Identifiers;

                public sealed partial record ListLoansQuery(TenantId TenantId);
            }

            namespace Library.Lending.Application.UseCases.Loans.ListLoans.Outputs
            {
                public sealed partial record ListLoansQueryResultLineRow(string Code, string Description, int Amount);

                public sealed partial record ListLoansQueryResult(IReadOnlyList<ListLoansQueryResultLineRow> Lines);
            }

            namespace Probe
            {
                using Library.Lending.Application.UseCases.Loans.ListLoans;
                using Library.Lending.Application.UseCases.Loans.ListLoans.Inputs;
                using Library.Lending.Domain.Loans;
                using Library.Lending.Domain.Tenants.Identifiers;
                using Library.Platform.Persistence;

                internal sealed class MemoryReadDbContext(params Loan[] loans) : IReadDbContext
                {
                    public IQueryable<T> Set<T>() where T : class => loans.Cast<T>().AsQueryable();
                }

                public static class ProbeRunner
                {
                    public static async Task<string> RunAsync()
                    {
                        var tenant = new TenantId(Guid.Parse("00000000-0000-0000-0000-000000000010"));
                        var context = new MemoryReadDbContext(
                            new Loan
                            {
                                Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
                                Code = "L1",
                                TenantId = tenant,
                                Lines =
                                [
                                    new LoanLine { Description = "First", Amount = 10 },
                                    new LoanLine { Description = "Second", Amount = 20 },
                                ],
                            },
                            new Loan
                            {
                                Id = Guid.Parse("00000000-0000-0000-0000-000000000002"),
                                Code = "L2",
                                TenantId = tenant,
                                Lines = [new LoanLine { Description = "Third", Amount = 30 }],
                            });
                        var handler = new ListLoansQueryHandler(context);
                        var result = await handler.HandleAsync(new ListLoansQuery(tenant), CancellationToken.None);
                        return string.Join(";", result.Lines.Select(row => row.Code + ":" + row.Description + ":" + row.Amount));
                    }
                }
            }
            """;

        var compiled = CompileAssembly("SelectManyProbe", contracts, generated);
        Assert.True(compiled.Success, string.Join("\n", compiled.Diagnostics));

        var alc = new AssemblyLoadContext("SelectManyProbe", isCollectible: true);
        try
        {
            using var stream = new MemoryStream(compiled.AssemblyBytes!);
            var assembly = alc.LoadFromStream(stream);
            var runner = assembly.GetType("Probe.ProbeRunner")!;
            var method = runner.GetMethod("RunAsync")!;
            var outcome = await (Task<string>)method.Invoke(null, [])!;

            Assert.Equal("L1:First:10;L1:Second:20;L2:Third:30", outcome);
        }
        finally
        {
            alc.Unload();
        }
    }

    /// <summary>The generated closed-set filter handler converts the text input through FromCode and returns only matching loans.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Generated FromCode filter handler compiles and filters by the converted value")]
    public async Task GeneratedFromCodeFilterHandlerCompilesAndFilters()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateWithChildren(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.list-loans", "list-loans", ClosedSetFilterListJson())));

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files).Content;

        const string contracts = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Domain.Loans.Values;

            namespace LiteBus.Queries.Abstractions
            {
                public interface IQueryHandler<TQuery, TResult>
                {
                    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
                }
            }

            namespace Microsoft.EntityFrameworkCore
            {
                public static class EntityFrameworkQueryableExtensions
                {
                    public static IQueryable<T> AsNoTracking<T>(this IQueryable<T> source) where T : class => source;

                    public static Task<T?> FirstOrDefaultAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.FirstOrDefault());

                    public static Task<List<T>> ToListAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.ToList());
                }
            }

            namespace Library.Platform.Persistence
            {
                public interface IReadDbContext
                {
                    IQueryable<T> Set<T>() where T : class;
                }
            }

            namespace Library.Lending.Domain.Loans.Identifiers
            {
                public readonly record struct LoanId(Guid Value);
            }

            namespace Library.Lending.Domain.Loans.Values
            {
                public sealed record PaymentMethod(string Code)
                {
                    public static PaymentMethod FromCode(string code) => code is "card" or "bank-transfer"
                        ? new PaymentMethod(code)
                        : throw new ArgumentException("Unknown payment method code.", nameof(code));
                }
            }

            namespace Library.Lending.Domain.Loans
            {
                public sealed class LoanState(string code)
                {
                    public string Code { get; } = code;
                }

                public sealed class Loan
                {
                    public Guid Id { get; init; }

                    public string Code { get; init; } = "";

                    public DateOnly DueDate { get; init; }

                    public LoanState State { get; init; } = new("active");

                    public PaymentMethod PaymentMethod { get; init; } = PaymentMethod.FromCode("card");
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ListLoans.Inputs
            {
                public sealed partial record ListLoansQuery(string? State, int? Limit, int? Offset, string? PaymentMethod, IReadOnlyList<string>? PaymentMethods);
            }

            namespace Library.Lending.Application.UseCases.Loans.ListLoans.Outputs
            {
                public sealed partial record ListLoansQueryResultLoanRow(string Code, DateOnly DueDate);

                public sealed partial record ListLoansQueryResult(IReadOnlyList<ListLoansQueryResultLoanRow> Loans);
            }

            namespace Probe
            {
                using Library.Lending.Application.UseCases.Loans.ListLoans;
                using Library.Lending.Application.UseCases.Loans.ListLoans.Inputs;
                using Library.Lending.Domain.Loans;
                using Library.Lending.Domain.Loans.Values;
                using Library.Platform.Persistence;

                internal sealed class MemoryReadDbContext(params Loan[] loans) : IReadDbContext
                {
                    public IQueryable<T> Set<T>() where T : class => loans.Cast<T>().AsQueryable();
                }

                public static class ProbeRunner
                {
                    public static async Task<string[]> RunAsync(string? paymentMethod)
                    {
                        var context = new MemoryReadDbContext(
                            new Loan { Id = Guid.Parse("00000000-0000-0000-0000-000000000001"), Code = "L-BANK", DueDate = new DateOnly(2026, 4, 30), PaymentMethod = PaymentMethod.FromCode("bank-transfer") },
                            new Loan { Id = Guid.Parse("00000000-0000-0000-0000-000000000002"), Code = "L-CARD", DueDate = new DateOnly(2026, 5, 1), PaymentMethod = PaymentMethod.FromCode("card") });
                        var handler = new ListLoansQueryHandler(context);
                        var result = await handler.HandleAsync(new ListLoansQuery(null, null, null, paymentMethod, null), CancellationToken.None);
                        return result.Loans.Select(row => row.Code).ToArray();
                    }
                }
            }
            """;

        var compiled = CompileAssembly("FromCodeProbe", contracts, generated);
        Assert.True(compiled.Success, string.Join("\n", compiled.Diagnostics));

        var alc = new AssemblyLoadContext("FromCodeProbe", isCollectible: true);
        try
        {
            using var stream = new MemoryStream(compiled.AssemblyBytes!);
            var assembly = alc.LoadFromStream(stream);
            var runner = assembly.GetType("Probe.ProbeRunner")!;
            var method = runner.GetMethod("RunAsync")!;
            var cardOnly = await (Task<string[]>)method.Invoke(null, ["card"])!;
            var both = await (Task<string[]>)method.Invoke(null, [null])!;

            Assert.Equal(["L-CARD"], cardOnly);
            Assert.Equal(["L-BANK", "L-CARD"], both);
        }
        finally
        {
            alc.Unload();
        }
    }

    /// <summary>Case-insensitive use-case folder matching suppresses duplicate query handlers when acronyms differ in casing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Case-insensitive folder matching suppresses acronym query handlers")]
    public void CaseInsensitiveUseCaseFolderSuppressesDuplicateQueryHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");

        var handFolder = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Application",
            "UseCases",
            "WhatsAppConnections",
            "ReadWhatsAppConnection");
        Directory.CreateDirectory(handFolder);
        File.WriteAllText(
            Path.Combine(handFolder, "ReadWhatsAppConnectionQueryHandler.cs"),
            """
            namespace Library.Lending.Application.UseCases.WhatsAppConnections.ReadWhatsAppConnection;

            internal sealed class ReadWhatsAppConnectionQueryHandler
            {
            }
            """);

        var aggRecord = TestModel.Record(
            "aggregate",
            "aggregate/lending.whatsapp-connection",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "whatsapp-connections", "aggregate.yaml"),
            """
            {
              "title": "WhatsApp Connection",
              "members": [{"name": "connectionId", "type": "id", "identifies": "aggregate/lending.whatsapp-connection"}]
            }
            """);
        var queryRecord = TestModel.Record(
            "use-case",
            "use-case/lending.read-whatsapp-connection",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "whatsapp-connections", "use-cases", "read-whatsapp-connection", "read-whatsapp-connection.yaml"),
            """
            {
              "title": "Read WhatsApp Connection",
              "kind": "query",
              "paging": {"mode": "none"},
              "inputs": [{"name": "connectionId", "type": "id", "identifies": "aggregate/lending.whatsapp-connection", "required": true}],
              "output": {"include": [{"reads": ["aggregate/lending.whatsapp-connection"], "fields": [{"name": "connectionId", "type": "id", "identifies": "aggregate/lending.whatsapp-connection"}]}]}
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), aggRecord, queryRecord);
        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, f => f.AbsolutePath.Contains("ReadWhatsappConnectionQueryHandler", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Compiles the given sources against the trusted platform assemblies and reports success with each diagnostic at warning severity or above.</summary>
    /// <param name="name">The probe assembly name.</param>
    /// <param name="sources">The C# sources to compile.</param>
    /// <returns>Whether compilation emitted cleanly, and the diagnostics.</returns>
    private static (bool Success, List<string> Diagnostics) CompileSources(string name, params string[] sources)
    {
        var result = CompileAssembly(name, sources);
        return (result.Success, result.Diagnostics);
    }

    /// <summary>Compiles the given sources against the trusted platform assemblies and returns the emitted bytes alongside diagnostics.</summary>
    /// <param name="name">The probe assembly name.</param>
    /// <param name="sources">The C# sources to compile.</param>
    /// <returns>Whether compilation emitted cleanly, the diagnostics, and the emitted assembly bytes when successful.</returns>
    private static (bool Success, List<string> Diagnostics, byte[]? AssemblyBytes) CompileAssembly(string name, params string[] sources)
    {
        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Diagnose);
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: TestContext.Current.CancellationToken))
            .ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            name,
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        using var stream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emit = compilation.Emit(stream, xmlDocumentationStream: xmlStream, cancellationToken: TestContext.Current.CancellationToken);
        var diagnostics = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        var success = emit.Success && diagnostics.Count == 0;
        return (success, diagnostics, success ? stream.ToArray() : null);
    }
}
