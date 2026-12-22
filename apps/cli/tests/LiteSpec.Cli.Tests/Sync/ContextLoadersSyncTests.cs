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
        Assert.Contains("internal sealed class BorrowCopyContext", context.Content);
        Assert.Contains("public BorrowCopyContext(Copy copy)", context.Content);
        Assert.Contains("public Copy Copy { get; init; }", context.Content);
        Assert.DoesNotContain("sealed record", context.Content);
        Assert.Contains("LiteBus discovers this loader when its scanner registers every", loader.Content);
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

    /// <summary>The context renders as a sealed class with an explicit constructor and one documented init-only property per read, under the unified header with only the usings its body needs.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ContextRendersAsSealedClassWithExplicitConstructorAndDocumentedProperties()
    {
        var spec = BorrowCopySpec(new ContextLoadersRenderer.ContextReadSpec("aggregate/lending.copy", "Copy", "Copy", "Library.Lending.Domain.Copies", "CopyId", true));

        var text = ContextLoadersRenderer.RenderContextDotnet(spec);
        var second = ContextLoadersRenderer.RenderContextDotnet(spec);
        var lines = text.Split('\n');

        Assert.Equal("// Written by litespec sync from the records. Edit the records, then run litespec sync.", lines[0]);
        Assert.Equal("// <auto-generated/>", lines[1]);
        Assert.Equal("#nullable enable", lines[2]);
        Assert.DoesNotContain("// <auto-generated />", text);
        Assert.Contains("using Library.Lending.Domain.Copies;", text);
        Assert.DoesNotContain("using System;", text);
        Assert.Contains("namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;", text);
        Assert.Contains("/// <summary>The read-only context Borrow copy loads before its handler runs.</summary>", text);
        Assert.Contains("/// <remarks>Loaded by the LiteBus IMessageContextLoader the scanner registers for the use case message.</remarks>", text);
        Assert.Contains("/// <implements>use-case/lending.borrow-copy#context</implements>", text);
        Assert.Contains("internal sealed class BorrowCopyContext\n{", text);
        Assert.DoesNotContain("sealed record", text, StringComparison.Ordinal);
        Assert.DoesNotContain("partial", text, StringComparison.Ordinal);
        Assert.Contains("/// <summary>Creates a new <see cref=\"BorrowCopyContext\"/>.</summary>", text);
        Assert.Contains("/// <param name=\"copy\">The Copy the BorrowCopyCommand identifies.</param>", text);
        Assert.Contains(
            "    public BorrowCopyContext(Copy copy)\n"
            + "    {\n"
            + "        Copy = copy;\n"
            + "    }",
            text);
        Assert.Contains("/// <summary>The Copy the BorrowCopyCommand identifies.</summary>\n    public Copy Copy { get; init; }", text);
        Assert.Equal(text, second);
        Assert.DoesNotContain("\r", text);
        Assert.False(text.EndsWith("}\n\n", StringComparison.Ordinal), "exactly one trailing newline");
    }

    /// <summary>A context with no reads renders as a sealed class with a parameterless constructor and no usings, and its loader constructs it with no arguments.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ContextWithNoReadsRendersParameterlessSealedClass()
    {
        var spec = BorrowCopySpec();

        var text = ContextLoadersRenderer.RenderContextDotnet(spec);
        var loader = ContextLoadersRenderer.RenderContextLoaderDotnet(spec);

        Assert.Contains(
            "internal sealed class BorrowCopyContext\n"
            + "{\n"
            + "    /// <summary>Creates a new <see cref=\"BorrowCopyContext\"/>.</summary>\n"
            + "    public BorrowCopyContext()\n"
            + "    {\n"
            + "    }\n"
            + "}",
            text);
        Assert.DoesNotContain("using Library.", text);
        Assert.DoesNotContain("sealed record", text, StringComparison.Ordinal);
        Assert.Contains("return new BorrowCopyContext();", loader);
    }

    /// <summary>A context with two reads renders a wrapped constructor in declaration order, with the optional read as a nullable property and both domain usings in sorted order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ContextWithTwoReadsRendersWrappedConstructorAndNullableOptionalProperty()
    {
        var spec = BorrowCopySpec(
            new("aggregate/lending.copy", "Copy", "Copy", "Library.Lending.Domain.Copies", "CopyId", true),
            new("aggregate/lending.member", "Member", "Member", "Library.Lending.Domain.Members", "MemberId", false));

        var text = ContextLoadersRenderer.RenderContextDotnet(spec);

        Assert.Contains(
            "    public BorrowCopyContext(\n"
            + "        Copy copy,\n"
            + "        Member? member)\n"
            + "    {\n"
            + "        Copy = copy;\n"
            + "        Member = member;\n"
            + "    }",
            text);
        Assert.Contains("/// <param name=\"member\">The Member the BorrowCopyCommand identifies, when present.</param>", text);
        Assert.Contains("public Copy Copy { get; init; }", text);
        Assert.Contains("public Member? Member { get; init; }", text);
        Assert.True(
            text.IndexOf("using Library.Lending.Domain.Copies;", StringComparison.Ordinal)
            < text.IndexOf("using Library.Lending.Domain.Members;", StringComparison.Ordinal),
            "domain usings in sorted order");
    }

    /// <summary>The loader renders scanner discovery remarks between its summary and its implements mark, under the unified header, with each needed using written once.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void LoaderRendersScannerDiscoveryRemarksWithUnifiedHeaderAndTrimmedUsings()
    {
        var spec = new ContextLoadersRenderer.ContextLoaderSpec(
            "use-case/lending.borrow-copy",
            "Borrow copy",
            "command",
            "BorrowCopyCommand",
            "BorrowCopyContext",
            "BorrowCopyContextLoader",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy",
            "Library.Lending.Domain.Copies",
            [new("aggregate/lending.copy", "Copy", "Copy", "Library.Lending.Domain.Copies", "CopyId", true)]);

        var loader = ContextLoadersRenderer.RenderContextLoaderDotnet(spec);
        var lines = loader.Split('\n');

        Assert.Equal("// Written by litespec sync from the records. Edit the records, then run litespec sync.", lines[0]);
        Assert.Equal("// <auto-generated/>", lines[1]);
        Assert.Equal("#nullable enable", lines[2]);
        Assert.DoesNotContain("// <auto-generated />", loader);
        Assert.Contains("using LiteBus.Messaging.Abstractions;", loader);
        Assert.Contains("using System;", loader);
        Assert.Equal(1, loader.Split("using Library.Lending.Domain.Copies;").Length - 1);
        Assert.Contains("/// <remarks>", loader);
        Assert.Contains("/// LiteBus discovers this loader when its scanner registers every", loader);
        Assert.Contains("/// IMessageContextLoader implementation in the application assemblies, so no", loader);
        Assert.Contains("/// </remarks>", loader);
        Assert.Contains("/// <implements>use-case/lending.borrow-copy#context</implements>", loader);
        Assert.Contains("internal sealed class BorrowCopyContextLoader : IMessageContextLoader<BorrowCopyCommand, BorrowCopyContext>", loader);
        Assert.DoesNotContain("sealed record", loader, StringComparison.Ordinal);
        Assert.DoesNotContain("partial", loader, StringComparison.Ordinal);
        var summaryIndex = loader.IndexOf("Loads the read-only BorrowCopyContext of Borrow copy", StringComparison.Ordinal);
        var remarksIndex = loader.IndexOf("/// <remarks>", StringComparison.Ordinal);
        var implementsIndex = loader.IndexOf("/// <implements>use-case/lending.borrow-copy#context</implements>", StringComparison.Ordinal);
        Assert.True(summaryIndex >= 0 && summaryIndex < remarksIndex && remarksIndex < implementsIndex, "summary, remarks, then implements mark");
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

    /// <summary>One borrow-copy context loader specification holding the reads as written.</summary>
    /// <param name="reads">The read specifications of the context.</param>
    /// <returns>The context loader specification.</returns>
    private static ContextLoadersRenderer.ContextLoaderSpec BorrowCopySpec(params ContextLoadersRenderer.ContextReadSpec[] reads) =>
        new(
            "use-case/lending.borrow-copy",
            "Borrow copy",
            "command",
            "BorrowCopyCommand",
            "BorrowCopyContext",
            "BorrowCopyContextLoader",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs",
            reads);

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
