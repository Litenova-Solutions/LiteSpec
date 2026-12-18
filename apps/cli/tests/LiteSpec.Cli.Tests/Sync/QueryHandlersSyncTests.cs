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

/// <summary>Proves <c>litespec sync</c> writes one deterministic query handler per supported query across the relational, hybrid-sqlite, marten-standard and marten-module-store dialects, and refuses every unsupported shape.</summary>
public sealed class QueryHandlersSyncTests
{
    /// <summary>A relational ReadById handler reads one row through the read context, applies the tenant filter, invokes the custom filter hook, and throws the aggregate not-found exception when absent.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Relational ReadById handler renders through the read context with tenant filter and not-found exception")]
    public void RelationalReadByIdGeneratesHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson()));

        var plan = SyncPlan.Build(model);
        var again = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Equal(file.Content, Assert.Single(again.Files).Content);
        Assert.EndsWith(
            Path.Combine("Application", "UseCases", "Loans", "ReadLoan", "ReadLoanQueryHandler.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.ReadLoan;", file.Content);
        Assert.Contains("/// <implements>use-case/lending.read-loan</implements>", file.Content);
        Assert.Contains("internal sealed partial class ReadLoanQueryHandler : IQueryHandler<ReadLoanQuery, ReadLoanQueryResult>", file.Content);
        Assert.Contains("private readonly IReadDbContext _readContext;", file.Content);
        Assert.Contains("var source = _readContext.Set<Loan>().AsNoTracking();", file.Content);
        Assert.Contains("source = source.Where(candidate => candidate.Id == query.LoanId);", file.Content);
        Assert.Contains("candidate.TenantId == query.TenantId", file.Content);
        Assert.Contains("ApplyCustomFilter(query, ref source);", file.Content);
        Assert.Contains("partial void ApplyCustomFilter(ReadLoanQuery query, ref IQueryable<Loan> source);", file.Content);
        Assert.Contains("throw new LoanNotFoundDomainException();", file.Content);
        Assert.Contains("return new ReadLoanQueryResult(loan.Id, loan.Code, loan.DueDate, loan.Branch);", file.Content);
        Assert.DoesNotContain("partial Task", file.Content);
        Assert.DoesNotContain('\r', file.Content);
    }

    /// <summary>A relational ListPaged handler orders by the paging order member with the identity tie-breaker and slices with Skip and Take.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Relational ListPaged handler orders with tie-breaker and slices with Skip and Take")]
    public void RelationalListPagedGeneratesOffsetHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = SyncPlan.Build(TestModel.Model(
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

    /// <summary>A hybrid-sqlite ListPaged handler applies the indexed due-date predicate in SQL before materialization, the unindexed code predicate in memory after load, then the post-load hook and opaque-cursor slicing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hybrid-sqlite handler splits indexed SQL and payload filters and slices with the opaque cursor")]
    public void HybridSqliteSplitsIndexedAndPayloadFilters()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "hybrid-sqlite", "opaque-cursor");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ListLoansRecord(
                temp.Path,
                extraInputs: ",{\"name\":\"dueDate\",\"meaning\":\"The due date.\",\"type\":\"date\",\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"},{\"name\":\"code\",\"meaning\":\"The loan code.\",\"type\":\"text\",\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"},{\"name\":\"cursor\",\"meaning\":\"The page cursor.\",\"type\":\"text\",\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"}")));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        var content = file.Content;
        var sqlFilter = content.IndexOf("candidate.DueDate == query.DueDate", StringComparison.Ordinal);
        var materialize = content.IndexOf("await source.ToListAsync(cancellationToken)", StringComparison.Ordinal);
        var payloadFilter = content.IndexOf("rows = rows.Where(candidate => candidate.Code == query.Code).ToList();", StringComparison.Ordinal);

        Assert.True(sqlFilter >= 0 && materialize > sqlFilter, "The indexed predicate must run in SQL before materialization.");
        Assert.True(payloadFilter > materialize, "The payload predicate must run in memory after materialization.");
        Assert.Contains("IEnumerable<Loan> loaded = rows;", content);
        Assert.Contains("ApplyPostLoadFilter(query, ref loaded);", content);
        Assert.Contains("partial void ApplyPostLoadFilter(ListLoansQuery query, ref IEnumerable<Loan> rows);", content);
        Assert.Contains("DecodeCursor(query.Cursor)", content);
        Assert.Contains("Take(limit + 1)", content);
        Assert.DoesNotContain("ApplyCustomFilter", content);
    }

    /// <summary>A hybrid-sqlite ReadById handler wraps the loaded row for ApplyPostLoadFilter and throws the not-found exception when the companion hook filters it out.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hybrid-sqlite ReadById invokes ApplyPostLoadFilter and throws not-found when filtered out")]
    public async Task HybridSqliteReadByIdInvokesApplyPostLoadFilter()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "hybrid-sqlite");
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files).Content;
        Assert.Contains("IEnumerable<Loan> loaded = [loan];", generated);
        Assert.Contains("ApplyPostLoadFilter(query, ref loaded);", generated);
        Assert.Contains("loan = loaded.FirstOrDefault();", generated);
        Assert.Contains("partial void ApplyPostLoadFilter(ReadLoanQuery query, ref IEnumerable<Loan> rows);", generated);

        const string companionAndRunner = """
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

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan
            {
                internal sealed partial class ReadLoanQueryHandler
                {
                    partial void ApplyPostLoadFilter(ReadLoanQuery query, ref IEnumerable<Loan> rows) =>
                        rows = rows.Where(loan => loan.Branch == "Allowed");
                }
            }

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

        var compiled = CompileAssembly("HybridReadByIdProbe", SharedProbeContracts, generated, companionAndRunner);
        Assert.True(compiled.Success, string.Join("\n", compiled.Diagnostics));

        var alc = new AssemblyLoadContext("HybridReadByIdProbe", isCollectible: true);
        try
        {
            using var stream = new MemoryStream(compiled.AssemblyBytes!);
            var assembly = alc.LoadFromStream(stream);
            var runner = assembly.GetType("Probe.ProbeRunner")!;
            var method = runner.GetMethod("RunAsync")!;
            var kept = await (Task<string>)method.Invoke(null, ["Allowed"])!;
            var filtered = await (Task<string>)method.Invoke(null, ["Blocked"])!;

            Assert.Equal("L-1", kept);
            Assert.Equal("NOT_FOUND", filtered);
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
        AppendSyncTarget(temp.Path, "relational", "opaque-cursor");
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ListLoansRecord(
                temp.Path,
                order: "Due date, latest first.",
                extraInputs: ",{\"name\":\"cursor\",\"meaning\":\"The page cursor.\",\"type\":\"text\",\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"}")));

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

    /// <summary>A marten-standard ReadById handler reads through the query session and throws the not-found exception.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Marten-standard ReadById handler uses the query session")]
    public void MartenStandardReadByIdUsesQuerySession()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "marten-standard");
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("private readonly IQuerySession _queries;", file.Content);
        Assert.Contains("IMartenQueryable<Loan> source = _queries.Query<Loan>();", file.Content);
        Assert.Contains("partial void ApplyCustomFilter(ReadLoanQuery query, ref IMartenQueryable<Loan> source);", file.Content);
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
        var plan = SyncPlan.Build(TestModel.Model(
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

    /// <summary>A marten-module-store handler resolves the module query session instead of refusing the dialect.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Marten-module-store handler uses the module query session")]
    public void MartenModuleStoreUsesModuleQuerySession()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "marten-module-store");
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("private readonly ILendingQuerySession _queries;", file.Content);
        Assert.Contains("_queries.Query<Loan>()", file.Content);
    }

    /// <summary>An EF Core query declaring tenant own without a matched tenant filter input refuses with a clear error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core tenancy without a tenant filter input refuses generation")]
    public void EfTenancyWithoutTenantInputRefuses()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson(withTenant: false))));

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

        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Files);
        Assert.Empty(plan.Errors);
    }

    /// <summary>A partial companion defining BeforeQueryAsync keeps generation and makes the handler await it, without any declaration-only partial Task method.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Companion BeforeQueryAsync is invoked and no partial Task method is emitted")]
    public void CompanionBeforeQueryHookIsInvoked()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var folder = UseCaseFolder(temp.Path, "ReadLoan");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "ReadLoanQueryHandler.Custom.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs;

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan;

            internal sealed partial class ReadLoanQueryHandler
            {
                public Task BeforeQueryAsync(ReadLoanQuery query, CancellationToken cancellationToken) => Task.CompletedTask;
            }
            """);

        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("await BeforeQueryAsync(query, cancellationToken).ConfigureAwait(false);", file.Content);
        Assert.DoesNotContain("partial Task", file.Content);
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
        var plan = SyncPlan.Build(TestModel.Model(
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
        var parserFolder = UseCaseFolder(temp.Path, "ReadLoanParsed");
        Directory.CreateDirectory(parserFolder);
        File.WriteAllText(
            Path.Combine(parserFolder, "ReadLoanParsedQueryParser.cs"),
            """
            namespace Library.Lending.Application.UseCases.Loans.ReadLoanParsed;

            internal sealed class ReadLoanParsedQueryParser : IParsedMessage
            {
            }
            """);

        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            readModel,
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-multi", "read-loan-multi", ReadLoanJson(reads: "aggregate/lending.loan\", \"aggregate/lending.copy")),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-visible", "read-loan-visible", ReadLoanJson(visibleWhen: true)),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-setting", "read-loan-setting", ReadLoanJson(reads: "setting/lending.site-name")),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-rule-table", "read-loan-rule-table", ReadLoanJson(reads: "rule-table/lending.late-fee")),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-unmapped", "read-loan-unmapped", ReadLoanJson(extraField: "isbn")),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-drift", "read-loan-drift", ReadLoanJson(withTenant: false, reads: "read-model/lending.loan-summary", tenant: "public", withDueDate: false, withBranch: false)),
            ListLoansRecord(temp.Path, id: "use-case/lending.list-loans-bad-limits", stem: "list-loans-bad-limits", defaultLimit: 200, maxLimit: 100),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-parsed", "read-loan-parsed", ReadLoanJson())));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("exactly one aggregate or read-model source", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("visibleWhen", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("setting", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("rule-table", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("isbn", StringComparison.Ordinal) && error.Contains("maps to no member", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("classification", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("1 <= defaultLimit <= maxLimit", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("parser-backed", StringComparison.Ordinal));
    }

    /// <summary>An unsupported persistence dialect refuses the whole target with one error and writes no files.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Unsupported persistence dialect refuses the target")]
    public void UnsupportedDialectRefusesTarget()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "mongo-documents");
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("does not support persistenceDialect 'mongo-documents'", StringComparison.Ordinal));
    }

    /// <summary>A ReadById query without a single identifying aggregate input skips with a non-blocking warning and leaves sync --check green.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "ReadById without a single identifying input skips with warning and zero errors")]
    public void ReadByIdWithoutSingleIdentifyingInputWarnsAndSkips()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "marten-standard");
        DeleteFixtureListLoansFolder(temp.Path);

        var lookupByCode = ReadLoanRecord(
            temp.Path,
            "use-case/lending.read-loan-by-code",
            "read-loan-by-code",
            """{"title": "Read Loan By Code", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "code", "meaning": "The loan code.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"loan": {"fields": [{"name": "id", "meaning": "The loan identity.", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "code", "meaning": "The loan code.", "type": "text"}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "none", "reason": "Reads one loan by code."}}""");

        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            lookupByCode));

        Assert.Empty(plan.Files);
        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Warnings, warning =>
            warning.Contains("use-case/lending.read-loan-by-code", StringComparison.Ordinal)
            && warning.Contains("ReadById requires exactly one", StringComparison.Ordinal));
    }

    /// <summary>The generated relational ReadById handler compiles with zero CS8795 errors both without a companion and with a companion defining BeforeQueryAsync and ApplyCustomFilter.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Generated relational handler compiles with zero CS8795 errors with and without a companion")]
    public void GeneratedHandlerCompilesWithoutCs8795()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files).Content;
        var withoutCompanion = CompileSources("QueryHandlerProbeWithoutCompanion", SharedProbeContracts, generated);

        Assert.True(withoutCompanion.Success, string.Join("\n", withoutCompanion.Diagnostics));
        Assert.DoesNotContain(withoutCompanion.Diagnostics, diagnostic => diagnostic.Contains("CS8795", StringComparison.Ordinal));

        const string companion = """
            #nullable enable
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs;
            using Library.Lending.Domain.Loans;

            namespace Library.Lending.Application.UseCases.Loans.ReadLoan;

            internal sealed partial class ReadLoanQueryHandler
            {
                public Task BeforeQueryAsync(ReadLoanQuery query, CancellationToken cancellationToken) => Task.CompletedTask;

                partial void ApplyCustomFilter(ReadLoanQuery query, ref IQueryable<Loan> source) => source = source.Where(candidate => candidate.Code != null);
            }
            """;
        var withCompanion = CompileSources("QueryHandlerProbeWithCompanion", SharedProbeContracts, generated, companion);

        Assert.True(withCompanion.Success, string.Join("\n", withCompanion.Diagnostics));
        Assert.DoesNotContain(withCompanion.Diagnostics, diagnostic => diagnostic.Contains("CS8795", StringComparison.Ordinal));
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

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith("ReadLoanQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Contracts.Loans.ReadLoan.Inputs;", file.Content);
        Assert.Contains("using Library.Lending.Contracts.Loans.ReadLoan.Outputs;", file.Content);
        Assert.DoesNotContain("Application.UseCases.Loans.ReadLoan.Inputs", file.Content);
        Assert.DoesNotContain("Application.UseCases.Loans.ReadLoan.Outputs", file.Content);
    }

    /// <summary>When IReadDbContext declares Query&lt;T&gt;() and Platform provides LoadFirstOrDefaultAsync/LoadListAsync, hybrid-sqlite emits Query&lt;T&gt;() and those load helpers instead of Set&lt;T&gt;().AsNoTracking().</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hybrid-sqlite uses Query and Load helpers when IReadDbContext declares Query instead of Set")]
    public void HybridSqliteUsesQueryAndLoadMethodsWhenDeclared()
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

        var plan = SyncPlan.Build(TestModel.Model(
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
        Assert.Contains("await source.LoadListAsync(cancellationToken).ConfigureAwait(false);", listHandler.Content);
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

    /// <summary>When use-case-messages selects recordStyle init-properties, ReadById, ListPaged, and Marten short-circuits emit object initializers even when Outputs.Count &lt;= 6.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Init-properties record style emits object initializers for ReadById and ListPaged with six or fewer fields")]
    public void InitPropertiesRecordStyleEmitsObjectInitializers()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              recordStyle: init-properties
            - kind: query-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              persistenceDialect: marten-standard
            """);
        DeleteFixtureListLoansFolder(temp.Path);

        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson()),
            ListLoansRecord(
                temp.Path,
                extraInputs: ",{\"name\":\"branches\",\"meaning\":\"The branches.\",\"type\":\"list\",\"items\":{\"type\":\"text\"},\"required\":false,\"origin\":\"caller\",\"classification\":\"internal\"}")));

        Assert.Empty(plan.Errors);
        var readHandler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReadLoanQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("return new ReadLoanQueryResult\n        {\n            Id = loan.Id,\n            Code = loan.Code,\n            DueDate = loan.DueDate,\n            Branch = loan.Branch,\n        };", readHandler.Content);

        var listHandler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ListLoansQueryHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("return new ListLoansQueryResult { Loans = [] };", listHandler.Content);
        Assert.Contains("return new ListLoansQueryResult\n        {\n            Loans = rows.Select(candidate => new ListLoansQueryResultLoanRow\n            {\n                Code = candidate.Code,\n                DueDate = candidate.DueDate,\n            }).ToList(),\n        };", listHandler.Content);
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

        var plan = SyncPlan.Build(TestModel.Model(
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

    /// <summary>An unpaged list query with paging.mode none and a single row-list output generates across relational, hybrid-sqlite, and Marten without paging or ordering clauses.</summary>
    /// <param name="dialect">The persistence dialect under test.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("relational")]
    [InlineData("hybrid-sqlite")]
    [InlineData("marten-standard")]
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

        var plan = SyncPlan.Build(TestModel.Model(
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

        if (dialect == "hybrid-sqlite")
        {
            Assert.Contains("ApplyPostLoadFilter(query, ref loaded);", file.Content);
            Assert.Contains("rows = rows.Where(candidate => candidate.Branch == query.Branch).ToList();", file.Content);
        }
        else
        {
            Assert.Contains("ApplyCustomFilter(query, ref source);", file.Content);
            Assert.Contains("candidate.Branch == query.Branch", file.Content);
        }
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
            """{"title": "Loan", "states": [{"name": "active", "meaning": "The loan is active."}, {"name": "returned", "meaning": "The loan is returned."}], "data": [{"name": "code", "meaning": "The loan code.", "type": "text", "classification": "internal"}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "classification": "internal"}, {"name": "branch", "meaning": "The lending branch.", "type": "text", "classification": "internal"}, {"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "classification": "internal"}, {"name": "address", "meaning": "The postal address.", "type": "object", "classification": "internal", "fields": [{"name": "street", "meaning": "The street.", "type": "text"}, {"name": "city", "meaning": "The city.", "type": "text"}]}, {"name": "lines", "meaning": "The loan lines.", "type": "list", "classification": "internal", "items": {"fields": [{"name": "description", "meaning": "The line description.", "type": "text"}, {"name": "amount", "meaning": "The line amount.", "type": "integer"}]}}%%NOTES%%], "parts": [{"name": "payment-method", "choices": ["card", "bank-transfer"]}], "indexes": [{"name": "by-due-date", "fields": ["dueDate"]}]}"""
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

    /// <summary>The loans aggregate record every fixture reads, with data fields, a tenant identity field, lifecycle states and a due-date index.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The aggregate record.</returns>
    private static Record LoanAggregate(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan", "states": [{"name": "active", "meaning": "The loan is active."}, {"name": "returned", "meaning": "The loan is returned."}], "data": [{"name": "code", "meaning": "The loan code.", "type": "text", "classification": "internal"}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "classification": "internal"}, {"name": "branch", "meaning": "The lending branch.", "type": "text", "classification": "internal"}, {"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "classification": "internal"}], "indexes": [{"name": "by-due-date", "fields": ["dueDate"]}]}""");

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
    /// <returns>The query record.</returns>
    private static Record ListLoansRecord(
        string root,
        string id = "use-case/lending.list-loans",
        string stem = "list-loans",
        string tenant = "public",
        int defaultLimit = 25,
        int maxLimit = 100,
        string extraInputs = "",
        string order = "Due date, earliest first.")
    {
        const string template = """
            {"title": "List Loans", "kind": "query", "access": {"grant": "permission/read-loans", "tenant": "%%TENANT%%"}, "inputs": [{"name": "state", "meaning": "The loan state.", "type": "choice", "choices": ["active", "returned"], "required": false, "origin": "caller", "classification": "internal"}, {"name": "limit", "meaning": "The page limit.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}, {"name": "offset", "meaning": "The row offset.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}%%EXTRA_INPUTS%%], "outputs": {"include": {"rows": {"fields": [{"name": "loans", "meaning": "One row per loan.", "type": "list", "items": {"fields": [{"name": "code", "meaning": "The loan code.", "type": "text", "required": true}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "required": true}], "unique": ["code"]}}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "pages", "order": "%%ORDER%%", "offset": "The row offset.", "defaultLimit": %%DEFAULT_LIMIT%%, "maxLimit": %%MAX_LIMIT%%}}
            """;
        var json = template
            .Replace("%%TENANT%%", tenant, StringComparison.Ordinal)
            .Replace("%%EXTRA_INPUTS%%", extraInputs, StringComparison.Ordinal)
            .Replace("%%ORDER%%", order, StringComparison.Ordinal)
            .Replace("%%DEFAULT_LIMIT%%", defaultLimit.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("%%MAX_LIMIT%%", maxLimit.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        return ReadLoanRecord(root, id, stem, json);
    }

    /// <summary>Appends the query-handlers sync target under test to the prepared project declaration.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="dialect">The persistence dialect as written.</param>
    /// <param name="pagingStyle">The paging style as written, or null for the default.</param>
    /// <param name="notFoundException">The configured not-found exception type name, or null for none.</param>
    private static void AppendSyncTarget(string root, string dialect, string? pagingStyle = null, string? notFoundException = null)
    {
        var pagingLine = pagingStyle is null ? "" : $"  pagingStyle: {pagingStyle}\n";
        var notFoundLine = notFoundException is null ? "" : $"  notFoundException: {notFoundException}\n";
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "sync:\n- kind: query-handlers\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n  persistenceDialect: " + dialect + "\n" + pagingLine + notFoundLine);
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

    /// <summary>A read-by-id query throws the not-found exception the query-handlers target names instead of the refusal-set exception.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Configured notFoundException replaces the refusal-set exception on read-by-id queries")]
    public void ConfiguredNotFoundExceptionReplacesRefusalSetException()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational", notFoundException: "UnknownLoanDomainException");
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("throw new UnknownLoanDomainException();", file.Content);
        Assert.Contains("using Library.Lending.Domain.Loans.Exceptions;", file.Content);
        Assert.DoesNotContain("LoanNotFoundDomainException", file.Content);
    }

    /// <summary>A qualified configured not-found exception names its own namespace on a Marten read-by-id query.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Qualified notFoundException supplies its namespace on Marten read-by-id queries")]
    public void QualifiedNotFoundExceptionSuppliesNamespaceOnMarten()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "marten-standard", notFoundException: "Library.Lending.Domain.Loans.Exceptions.UnknownLoanDomainException");
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("throw new UnknownLoanDomainException();", file.Content);
        Assert.Contains("private readonly IQuerySession _queries;", file.Content);
        Assert.DoesNotContain("partial Task", file.Content);
    }

    /// <summary>A configured not-found exception that is not a type name refuses generation with a named error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Invalid notFoundException refuses generation")]
    public void InvalidNotFoundExceptionRefusesGeneration()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational", notFoundException: "\"not a type!\"");
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan", "read-loan", ReadLoanJson())));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("notFoundException", StringComparison.Ordinal)
            && error.Contains("is not a type name", StringComparison.Ordinal));
    }

    /// <summary>A read-by-id nested object output constructs the result part from the child members of the source object member.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Nested object output projects child members of the source object")]
    public void NestedObjectOutputProjectsChildMembers()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var plan = SyncPlan.Build(TestModel.Model(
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

    /// <summary>The same nested object projection renders through the hybrid-sqlite post-load pipeline and the Marten query session.</summary>
    /// <param name="dialect">The persistence dialect under test.</param>
    /// <param name="expectedFragment">The dialect-specific code fragment expected in the generated handler.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("hybrid-sqlite", "ApplyPostLoadFilter(query, ref loaded);")]
    [InlineData("marten-standard", "private readonly IQuerySession _queries;")]
    [Trait("Category", "Sync")]
    public void NestedObjectOutputRendersAcrossDialects(string dialect, string expectedFragment)
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, dialect);
        var plan = SyncPlan.Build(TestModel.Model(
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
        var plan = SyncPlan.Build(TestModel.Model(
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
        var plan = SyncPlan.Build(TestModel.Model(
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
        var plan = SyncPlan.Build(TestModel.Model(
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
        var plan = SyncPlan.Build(TestModel.Model(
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
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            aggregate,
            ReadLoanRecord(temp.Path, "use-case/lending.list-loans", "list-loans", json)));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("one child collection", StringComparison.Ordinal));
    }

    /// <summary>A text filter against a closed-set part member converts through FromCode on relational and Marten, for scalar and list inputs.</summary>
    /// <param name="dialect">The persistence dialect under test.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("relational")]
    [InlineData("marten-standard")]
    [Trait("Category", "Sync")]
    public void ClosedSetTextFilterConvertsThroughFromCode(string dialect)
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, dialect);
        DeleteFixtureListLoansFolder(temp.Path);
        var plan = SyncPlan.Build(TestModel.Model(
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
        var plan = SyncPlan.Build(TestModel.Model(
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

    /// <summary>Four include groups refuse, and include groups reading different sources refuse, each with a named error and no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Four include groups and split-source groups refuse generation")]
    public void FourGroupsAndSplitSourcesRefuse()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        var splitJson = MultiGroupLoanJson(groupCount: 3).Replace("\"aggregate/lending.loan\"], \"freshness\": {\"mode\": \"immediate\"}}, \"branchGroup\"", "\"aggregate/lending.copy\"], \"freshness\": {\"mode\": \"immediate\"}}, \"branchGroup\"", StringComparison.Ordinal);
        var plan = SyncPlan.Build(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-four", "read-loan-four", MultiGroupLoanJson(groupCount: 4, stemTitle: "Read Loan Four")),
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-split", "read-loan-split", splitJson)));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("one to three include groups", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("different sources", StringComparison.Ordinal)
            && error.Contains("single loaded aggregate or read-model source", StringComparison.Ordinal));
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
            ReadLoanRecord(temp.Path, "use-case/lending.read-loan-four", "read-loan-four", MultiGroupLoanJson(groupCount: 4, stemTitle: "Read Loan Four")));

        var suppressedAudit = new List<SyncPlan.SyncAuditEntry>();
        var suppressedPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: suppressedAudit));

        Assert.Empty(suppressedPlan.Files);
        var suppressedEntry = Assert.Single(suppressedAudit, entry => entry.RecordId == "use-case/lending.read-loan");
        Assert.Equal("suppressed", suppressedEntry.Status);
        Assert.Equal("non-partial-type", suppressedEntry.Trigger);
        Assert.EndsWith("ReadLoanQueryHandler.cs", suppressedEntry.SuppressorPath);
        Assert.Equal("query-handlers", suppressedEntry.Kind);
        var refusedEntry = Assert.Single(suppressedAudit, entry => entry.RecordId == "use-case/lending.read-loan-four");
        Assert.Equal("shape-refused", refusedEntry.Status);
        Assert.Contains("one to three include groups", refusedEntry.Reason);

        var bypassAudit = new List<SyncPlan.SyncAuditEntry>();
        var bypassPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true, AuditSink: bypassAudit));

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
        var plan = SyncPlan.Build(TestModel.Model(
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
        var plan = SyncPlan.Build(TestModel.Model(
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
        var plan = SyncPlan.Build(TestModel.Model(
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
        var plan = SyncPlan.Build(model);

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
