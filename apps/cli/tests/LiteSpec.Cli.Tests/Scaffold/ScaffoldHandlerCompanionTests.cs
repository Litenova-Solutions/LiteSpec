using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Cli.Tests.Model;

namespace LiteSpec.Cli.Tests.Scaffold;

/// <summary>Proves scaffold emits thin partial handler companions when handler sync targets are active, without suppressing generated handlers.</summary>
public sealed class ScaffoldHandlerCompanionTests
{
    /// <summary>When a command-handlers sync target is active, the command handler is a thin partial companion with commented hook stubs and no full implementation.</summary>
    [Fact]
    public void RenderCommandHandlerCompanionWhenCommandHandlersTargetActive()
    {
        using var temp = ModelFixture.Prepare("small");
        var built = ScaffoldPlan.TryBuild(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), "use-case/lending.borrow-copy", out var plan, out var error);

        Assert.True(built, error);
        Assert.NotNull(plan);

        var files = ScaffoldRender.Render(plan, temp.Path, [HandlerTarget("command-handlers")]);

        Assert.Single(files, file => file.RelativePath.EndsWith("BorrowCopyCommandHandler.cs", StringComparison.Ordinal));
        var handler = files.Single(file => file.RelativePath.EndsWith("BorrowCopyCommandHandler.cs", StringComparison.Ordinal)).Content;

        Assert.Contains("internal sealed partial class BorrowCopyCommandHandler", handler);
        Assert.Contains("// partial void OnAfterAct(BorrowCopyCommand command, Loan aggregate);", handler);
        Assert.Contains("// partial void ConfigureAudit(BorrowCopyCommand command, Loan aggregate, IAuditScope auditScope);", handler);
        Assert.DoesNotContain(": ICommandHandler<", handler);
        Assert.DoesNotContain("HandleAsync", handler);
        Assert.DoesNotContain("throw ", handler);
        Assert.DoesNotContain("partial Task", handler);
        Assert.DoesNotContain("_loanRepository", handler);
        AssertNoSuppressionConflict(handler);
    }

    /// <summary>When a query-handlers sync target is active, the query handler is a thin partial companion with a commented ApplyCustomFilter stub and no full stub class.</summary>
    [Fact]
    public void RenderQueryHandlerCompanionWhenQueryHandlersTargetActive()
    {
        using var temp = ModelFixture.Prepare("small");
        var built = ScaffoldPlan.TryBuild(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), "use-case/lending.list-loans", out var plan, out var error);

        Assert.True(built, error);
        Assert.NotNull(plan);

        var files = ScaffoldRender.Render(
            plan,
            temp.Path,
            [HandlerTarget("query-handlers", persistenceDialect: "marten-standard")]);

        Assert.Single(files, file => file.RelativePath.EndsWith("ListLoansQueryHandler.cs", StringComparison.Ordinal));
        var handler = files.Single(file => file.RelativePath.EndsWith("ListLoansQueryHandler.cs", StringComparison.Ordinal)).Content;

        Assert.Contains("internal sealed partial class ListLoansQueryHandler", handler);
        Assert.Contains("// partial void ApplyCustomFilter(ListLoansQuery query, ref IMartenQueryable<TSource> source);", handler);
        Assert.DoesNotContain("ApplyPostLoadFilter", handler);
        Assert.DoesNotContain(": IQueryHandler<", handler);
        Assert.DoesNotContain("HandleAsync", handler);
        Assert.DoesNotContain("throw ", handler);
        Assert.DoesNotContain("partial Task", handler);
        Assert.DoesNotContain("_session", handler);
        AssertNoSuppressionConflict(handler);
    }

    /// <summary>When a query-handlers sync target declares the hybrid-sqlite dialect, the companion adds the commented ApplyPostLoadFilter hook beside ApplyCustomFilter.</summary>
    [Fact]
    public void RenderHybridSqliteQueryCompanionWithPostLoadHook()
    {
        using var temp = ModelFixture.Prepare("small");
        var built = ScaffoldPlan.TryBuild(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), "use-case/lending.list-loans", out var plan, out var error);

        Assert.True(built, error);
        Assert.NotNull(plan);

        var files = ScaffoldRender.Render(
            plan,
            temp.Path,
            [HandlerTarget("query-handlers", persistenceDialect: "hybrid-sqlite")]);
        var handler = files.Single(file => file.RelativePath.EndsWith("ListLoansQueryHandler.cs", StringComparison.Ordinal)).Content;

        Assert.Contains("// partial void ApplyCustomFilter(ListLoansQuery query, ref IQueryable<TSource> source);", handler);
        Assert.Contains("// partial void ApplyPostLoadFilter(ListLoansQuery query, ref IEnumerable<TSource> rows);", handler);
        AssertNoSuppressionConflict(handler);
    }

    /// <summary>When a query-handlers sync target declares the relational dialect, the companion uses the EF Core IQueryable source and no post-load hook.</summary>
    [Fact]
    public void RenderRelationalQueryCompanionWithoutPostLoadHook()
    {
        using var temp = ModelFixture.Prepare("small");
        var built = ScaffoldPlan.TryBuild(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), "use-case/lending.list-loans", out var plan, out var error);

        Assert.True(built, error);
        Assert.NotNull(plan);

        var files = ScaffoldRender.Render(
            plan,
            temp.Path,
            [HandlerTarget("query-handlers", persistenceDialect: "relational")]);
        var handler = files.Single(file => file.RelativePath.EndsWith("ListLoansQueryHandler.cs", StringComparison.Ordinal)).Content;

        Assert.Contains("// partial void ApplyCustomFilter(ListLoansQuery query, ref IQueryable<TSource> source);", handler);
        Assert.DoesNotContain("ApplyPostLoadFilter", handler);
        Assert.DoesNotContain("IMartenQueryable", handler);
        AssertNoSuppressionConflict(handler);
    }

    /// <summary>When no handler sync target is declared, scaffold preserves the existing full handler behavior.</summary>
    [Fact]
    public void RenderPreservesFullHandlersWhenTargetsNotActive()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var commandBuilt = ScaffoldPlan.TryBuild(model, "use-case/lending.borrow-copy", out var commandPlan, out var commandError);
        var queryBuilt = ScaffoldPlan.TryBuild(model, "use-case/lending.list-loans", out var queryPlan, out var queryError);

        Assert.True(commandBuilt, commandError);
        Assert.True(queryBuilt, queryError);
        Assert.NotNull(commandPlan);
        Assert.NotNull(queryPlan);

        var commandFiles = ScaffoldRender.Render(commandPlan, temp.Path);
        var queryFiles = ScaffoldRender.Render(queryPlan, temp.Path, []);
        var commandHandler = commandFiles.Single(file => file.RelativePath.EndsWith("BorrowCopyCommandHandler.cs", StringComparison.Ordinal)).Content;
        var queryHandler = queryFiles.Single(file => file.RelativePath.EndsWith("ListLoansQueryHandler.cs", StringComparison.Ordinal)).Content;

        Assert.Contains("internal sealed class BorrowCopyCommandHandler : ICommandHandler<BorrowCopyCommand, BorrowCopyCommandResult>", commandHandler);
        Assert.DoesNotContain("partial class BorrowCopyCommandHandler", commandHandler);
        Assert.Contains("internal sealed class ListLoansQueryHandler : IQueryHandler<ListLoansQuery, ListLoansQueryResult>", queryHandler);
        Assert.Contains("Implement query projection.", queryHandler);
        Assert.DoesNotContain("partial class ListLoansQueryHandler", queryHandler);
    }

    /// <summary>A command-handlers target alone does not turn a query scaffold into a companion, and a query-handlers target alone does not turn a command scaffold into a companion.</summary>
    [Fact]
    public void RenderCompanionOnlyForMatchingHandlerKind()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var commandBuilt = ScaffoldPlan.TryBuild(model, "use-case/lending.borrow-copy", out var commandPlan, out var commandError);
        var queryBuilt = ScaffoldPlan.TryBuild(model, "use-case/lending.list-loans", out var queryPlan, out var queryError);

        Assert.True(commandBuilt, commandError);
        Assert.True(queryBuilt, queryError);
        Assert.NotNull(commandPlan);
        Assert.NotNull(queryPlan);

        var commandHandler = ScaffoldRender.Render(commandPlan, temp.Path, [HandlerTarget("query-handlers")])
            .Single(file => file.RelativePath.EndsWith("BorrowCopyCommandHandler.cs", StringComparison.Ordinal)).Content;
        var queryHandler = ScaffoldRender.Render(queryPlan, temp.Path, [HandlerTarget("command-handlers")])
            .Single(file => file.RelativePath.EndsWith("ListLoansQueryHandler.cs", StringComparison.Ordinal)).Content;

        Assert.Contains("internal sealed class BorrowCopyCommandHandler : ICommandHandler<BorrowCopyCommand, BorrowCopyCommandResult>", commandHandler);
        Assert.DoesNotContain("partial class BorrowCopyCommandHandler", commandHandler);
        Assert.Contains("internal sealed class ListLoansQueryHandler : IQueryHandler<ListLoansQuery, ListLoansQueryResult>", queryHandler);
        Assert.DoesNotContain("partial class ListLoansQueryHandler", queryHandler);
        Assert.DoesNotContain("ApplyCustomFilter", queryHandler);
    }

    /// <summary>The command companion merges with a generated partial handler without duplicating the interface or HandleAsync, so the generated handler is not suppressed.</summary>
    [Fact]
    public void CommandCompanionMergesWithGeneratedPartialHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        var built = ScaffoldPlan.TryBuild(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), "use-case/lending.borrow-copy", out var plan, out var error);

        Assert.True(built, error);
        Assert.NotNull(plan);

        var companion = ScaffoldRender.Render(plan, temp.Path, [HandlerTarget("command-handlers")])
            .Single(file => file.RelativePath.EndsWith("BorrowCopyCommandHandler.cs", StringComparison.Ordinal)).Content;
        const string generated =
            "internal sealed partial class BorrowCopyCommandHandler : ICommandHandler<BorrowCopyCommand, BorrowCopyCommandResult>\n" +
            "{\n    public async Task<BorrowCopyCommandResult> HandleAsync(BorrowCopyCommand command, CancellationToken cancellationToken) => await Task.FromResult(new BorrowCopyCommandResult(command.LoanId));\n}\n";
        var merged = companion + generated;

        Assert.Equal(2, CountOccurrences(merged, "class BorrowCopyCommandHandler"));
        Assert.Equal(2, CountOccurrences(merged, "partial class BorrowCopyCommandHandler"));
        Assert.Single(CountOccurrencesList(merged, ": ICommandHandler<"));
        Assert.Single(CountOccurrencesList(merged, "HandleAsync"));
        Assert.DoesNotContain("partial Task", companion);
    }

    /// <summary>ScaffoldPlan.TryBuild reads model.Config.Sync automatically so declaring command-handlers or query-handlers emits thin partial companions end to end.</summary>
    [Fact]
    public void ScaffoldPlanEmitsThinCompanionsWhenProjectDeclaresHandlerTargets()
    {
        using var temp = ModelFixture.Prepare("small");
        LiteSpec.Cli.Tests.Sync.SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: command-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: query-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              persistenceDialect: marten-module-store
            """);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        Assert.True(ScaffoldPlan.TryBuild(model, "use-case/lending.borrow-copy", out var commandPlan, out var cmdErr), cmdErr);
        Assert.True(ScaffoldPlan.TryBuild(model, "use-case/lending.list-loans", out var queryPlan, out var qryErr), qryErr);

        var commandHandler = commandPlan!.Files
            .Single(file => file.RelativePath.EndsWith("BorrowCopyCommandHandler.cs", StringComparison.Ordinal)).Content;
        var queryHandler = queryPlan!.Files
            .Single(file => file.RelativePath.EndsWith("ListLoansQueryHandler.cs", StringComparison.Ordinal)).Content;

        AssertNoSuppressionConflict(commandHandler);
        AssertNoSuppressionConflict(queryHandler);
        Assert.Contains("IMartenQueryable<", queryHandler);
    }

    /// <summary>Builds one dotnet handler sync target for a render call.</summary>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="persistenceDialect">The optional persistence dialect the target declares.</param>
    /// <returns>The sync target.</returns>
    private static SyncTarget HandlerTarget(string kind, string? persistenceDialect = null) =>
        new(kind, "dotnet", "Modules/{module}/Application", "Library.{module}.Application", PersistenceDialect: persistenceDialect ?? "");

    /// <summary>Asserts the companion is a non-suppressing partial: it declares no handler interface and no HandleAsync method that a renderer would treat as a hand-written full handler.</summary>
    /// <param name="handler">The rendered handler source.</param>
    private static void AssertNoSuppressionConflict(string handler)
    {
        Assert.Contains("partial class", handler);
        Assert.DoesNotContain(": ICommandHandler<", handler);
        Assert.DoesNotContain(": IQueryHandler<", handler);
        Assert.DoesNotContain("HandleAsync", handler);
    }

    /// <summary>Counts the non-overlapping occurrences of a marker in the merged source.</summary>
    /// <param name="source">The source to scan.</param>
    /// <param name="marker">The marker text.</param>
    /// <returns>The occurrence count.</returns>
    private static int CountOccurrences(string source, string marker) => CountOccurrencesList(source, marker).Count;

    /// <summary>Lists the start indexes of a marker in the merged source.</summary>
    /// <param name="source">The source to scan.</param>
    /// <param name="marker">The marker text.</param>
    /// <returns>The occurrence indexes.</returns>
    private static List<int> CountOccurrencesList(string source, string marker)
    {
        var indexes = new List<int>();
        var index = source.IndexOf(marker, StringComparison.Ordinal);

        while (index >= 0)
        {
            indexes.Add(index);
            index = source.IndexOf(marker, index + marker.Length, StringComparison.Ordinal);
        }

        return indexes;
    }
}
