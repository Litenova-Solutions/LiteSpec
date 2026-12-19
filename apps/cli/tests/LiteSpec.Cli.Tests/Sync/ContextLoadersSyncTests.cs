using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves context-loaders sync skips reads of aggregates owned by another module, emitting no Domain or repository reference and no error for them.</summary>
public sealed class ContextLoadersSyncTests
{
    /// <summary>A lending use case whose only read is a catalog aggregate generates no context or loader file and records no error, whether or not an input identifies the catalog aggregate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlanSkipsContextLoaderWhenOnlyReadIsInAnotherModule()
    {
        using var temp = ModelFixture.Prepare("small");
        DeleteHandWrittenBorrowCopyHandler(temp.Path);
        var identified = BorrowCopyRecord(
            temp.Path,
            """{"title": "Borrow copy", "kind": "command", "writes": ["aggregate/lending.loan"], "reads": ["aggregate/catalog.book"], "inputs": [{"name": "bookId", "meaning": "The book.", "type": "id", "identifies": "aggregate/catalog.book", "required": true, "origin": "caller"}], "outputs": "none"}""");

        var identifiedPlan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), identified), new SyncPlan.SyncBuildOptions(FilterKind: "context-loaders"));

        Assert.Empty(identifiedPlan.Errors);
        Assert.DoesNotContain(identifiedPlan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContext.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(identifiedPlan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContextLoader.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(identifiedPlan.Files, file => file.Content.Contains("Catalog", StringComparison.Ordinal));
        Assert.DoesNotContain(identifiedPlan.Files, file => file.Content.Contains("IBookRepository", StringComparison.Ordinal));

        var unidentified = BorrowCopyRecord(
            temp.Path,
            """{"title": "Borrow copy", "kind": "command", "writes": ["aggregate/lending.loan"], "reads": ["aggregate/catalog.book"], "inputs": [{"name": "note", "meaning": "A note.", "type": "text", "required": true, "origin": "caller"}], "outputs": "none"}""");

        var unidentifiedPlan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), unidentified), new SyncPlan.SyncBuildOptions(FilterKind: "context-loaders"));

        Assert.Empty(unidentifiedPlan.Errors);
        Assert.DoesNotContain(unidentifiedPlan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContext.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(unidentifiedPlan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContextLoader.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A lending use case reading both a lending aggregate and a catalog aggregate generates its context and loader for the lending aggregate only, with no catalog Domain or repository reference and no error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlanGeneratesContextLoaderOnlyForSameModuleReadWhenReadsSpanModules()
    {
        using var temp = ModelFixture.Prepare("small");
        DeleteHandWrittenBorrowCopyHandler(temp.Path);
        var record = BorrowCopyRecord(
            temp.Path,
            """{"title": "Borrow copy", "kind": "command", "writes": ["aggregate/lending.loan"], "reads": ["aggregate/lending.copy", "aggregate/catalog.book"], "inputs": [{"name": "copyId", "meaning": "The copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}, {"name": "bookId", "meaning": "The book.", "type": "id", "identifies": "aggregate/catalog.book", "required": true, "origin": "caller"}], "outputs": "none"}""");

        var plan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), record), new SyncPlan.SyncBuildOptions(FilterKind: "context-loaders"));

        Assert.Empty(plan.Errors);
        var context = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContext.generated.cs", StringComparison.Ordinal));
        var loader = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContextLoader.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed record BorrowCopyContext(Copy Copy);", context.Content);
        Assert.Contains("using Library.Lending.Domain.Copies;", context.Content);
        Assert.Contains("ICopyRepository", loader.Content);
        Assert.Contains("message.CopyId", loader.Content);
        Assert.DoesNotContain("Catalog", context.Content);
        Assert.DoesNotContain("Catalog", loader.Content);
        Assert.DoesNotContain("Domain.Books", context.Content);
        Assert.DoesNotContain("Domain.Books", loader.Content);
        Assert.DoesNotContain("IBookRepository", context.Content);
        Assert.DoesNotContain("IBookRepository", loader.Content);
        Assert.DoesNotContain("BookId", context.Content);
        Assert.DoesNotContain("message.BookId", loader.Content);
    }

    /// <summary>A use case whose message already has a hand-written context loader under <c>Application/Contexts</c> generates no duplicate context or loader file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlanSkipsContextLoaderWhenSharedContextsFolderDeclaresLoaderForMessage()
    {
        using var temp = ModelFixture.Prepare("small");
        DeleteHandWrittenBorrowCopyHandler(temp.Path);
        var contextsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Contexts");
        Directory.CreateDirectory(contextsDir);
        File.WriteAllText(
            Path.Combine(contextsDir, "LoanSharedContextLoader.cs"),
            """
            using LiteBus.Commands.Abstractions;
            using Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;

            namespace Library.Lending.Application.Contexts;

            internal sealed class LoanSharedContextLoader : ICommandContextLoader<BorrowCopyCommand, LoanSharedContext>
            {
            }
            """);
        var record = BorrowCopyRecord(
            temp.Path,
            """{"title": "Borrow copy", "kind": "command", "writes": ["aggregate/lending.loan"], "reads": ["aggregate/lending.copy"], "inputs": [{"name": "copyId", "meaning": "The copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}], "outputs": "none"}""");

        var plan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), record), new SyncPlan.SyncBuildOptions(FilterKind: "context-loaders"));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContext.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContextLoader.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>Deletes the hand-written BorrowCopy command handler the small fixture holds in the use-case folder, so context-loader tests render the generated context instead of skipping for a handler that loads its own data.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void DeleteHandWrittenBorrowCopyHandler(string root)
    {
        var path = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyCommandHandler.cs");

        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>The loans aggregate record of the model, at its fixture file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The aggregate record.</returns>
    private static Record LoanAggregateRecord(string root) =>
        TestModel.Record("aggregate", "aggregate/lending.loan", LoanAggregateFile(root), """{"title": "Loan"}""");

    /// <summary>The file the loans aggregate record sits in.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The aggregate record file path.</returns>
    private static string LoanAggregateFile(string root) =>
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");

    /// <summary>One borrow-copy use case record under the loans aggregate, holding the JSON fields as written.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The use case record.</returns>
    private static Record BorrowCopyRecord(string root, string json) =>
        TestModel.Record(
            "use-case",
            "use-case/lending.borrow-copy",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"),
            json);
}
