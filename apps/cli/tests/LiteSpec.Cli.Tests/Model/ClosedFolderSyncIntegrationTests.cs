using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Model;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves the closed folder check accepts every file the scaffold renders and the sync plan renders for aggregate-scoped and module-level use cases, with no code-placement-drift finding, and still reports a generated file outside its home.</summary>
public sealed class ClosedFolderSyncIntegrationTests
{
    /// <summary>An aggregate-scoped command with every scaffold file and every synced generated file the actual renderers return reports nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AggregateScopedScaffoldAndSyncedFilesReportNoDrift()
    {
        using var temp = TestCli.Temp("placement");
        WriteProject(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            EntryPointRecord(temp.Path),
            BorrowCopyRecord(temp.Path));

        var (scaffold, sync) = RenderAndWrite(temp.Path, model, "use-case/lending.borrow-copy");

        Assert.NotEmpty(scaffold);
        Assert.Contains(sync.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
        Assert.Contains(sync.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains(sync.Files, file => file.AbsolutePath.EndsWith("BorrowCopyRequest.generated.cs", StringComparison.Ordinal));
        Assert.Contains(sync.Files, file => file.AbsolutePath.EndsWith("BorrowCopyEndpointContract.generated.cs", StringComparison.Ordinal));
        Assert.Contains(sync.Files, file => file.AbsolutePath.EndsWith("BorrowCopyEndpoint.generated.cs", StringComparison.Ordinal));
        Assert.True(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Generated", "LendingRefusalFields.generated.cs")));
        Assert.Empty(Run(model));
    }

    /// <summary>A module-level query with every scaffold file and every synced generated file the actual renderers return under the Module folders reports nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleLevelScaffoldAndSyncedFilesReportNoDrift()
    {
        using var temp = TestCli.Temp("placement");
        WriteProject(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            EntryPointRecord(temp.Path),
            SearchCatalogRecord(temp.Path));

        var (scaffold, sync) = RenderAndWrite(temp.Path, model, "use-case/lending.search-catalog");

        Assert.NotEmpty(scaffold);
        Assert.Contains(sync.Files, file => file.AbsolutePath.EndsWith("SearchCatalogQuery.generated.cs", StringComparison.Ordinal));
        Assert.Contains(sync.Files, file => file.AbsolutePath.EndsWith("SearchCatalogQueryAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains(sync.Files, file => file.AbsolutePath.EndsWith("SearchCatalogQueryString.generated.cs", StringComparison.Ordinal));
        Assert.Contains(sync.Files, file => file.AbsolutePath.EndsWith("SearchCatalogEndpointContract.generated.cs", StringComparison.Ordinal));
        Assert.Contains(sync.Files, file => file.AbsolutePath.EndsWith("SearchCatalogEndpoint.generated.cs", StringComparison.Ordinal));
        Assert.Empty(Run(model));
    }

    /// <summary>The synced generated definitions file at the use case root, beside its handler, still reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void GeneratedDefinitionsFileAtUseCaseRootReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        WriteProject(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            EntryPointRecord(temp.Path),
            BorrowCopyRecord(temp.Path));
        var (scaffold, sync) = RenderAndWrite(temp.Path, model, "use-case/lending.borrow-copy");
        var definitions = Assert.Single(
            sync.Files,
            file => file.AbsolutePath.EndsWith("BorrowCopyCommandAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        var handler = Assert.Single(scaffold, file => file.RelativePath.EndsWith("Handler.cs", StringComparison.Ordinal));
        var file = Path.Combine(temp.Path, Path.GetDirectoryName(handler.RelativePath)!, Path.GetFileName(definitions.AbsolutePath));
        WriteFile(file, definitions.Content);

        var finding = Assert.Single(Run(model), found => found.Path == file);
        Assert.Equal("code-placement-drift", finding.Code);
    }

    /// <summary>A hand-written definition file with a custom PascalCase concern beside the standard pipeline definitions reports no drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void CustomPascalCaseDefinitionConcernReportsNoDrift()
    {
        using var temp = TestCli.Temp("placement");
        WriteProject(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            EntryPointRecord(temp.Path),
            BorrowCopyRecord(temp.Path));
        var (_, sync) = RenderAndWrite(temp.Path, model, "use-case/lending.borrow-copy");
        var definitions = Assert.Single(
            sync.Files,
            file => file.AbsolutePath.EndsWith("BorrowCopyCommandAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        var hold = Path.Combine(Path.GetDirectoryName(definitions.AbsolutePath)!, "BorrowCopyCommandHoldDefinition.cs");
        WriteFile(hold, "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;\n\npublic sealed class BorrowCopyCommandHoldDefinition\n{\n}\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A definition file with no concern and a helper file in Definitions still report drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void EmptyConcernAndHelperDefinitionFilesReportDrift()
    {
        using var temp = TestCli.Temp("placement");
        WriteProject(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            EntryPointRecord(temp.Path),
            BorrowCopyRecord(temp.Path));
        var (_, sync) = RenderAndWrite(temp.Path, model, "use-case/lending.borrow-copy");
        var definitions = Assert.Single(
            sync.Files,
            file => file.AbsolutePath.EndsWith("BorrowCopyCommandAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        var folder = Path.GetDirectoryName(definitions.AbsolutePath)!;
        var emptyConcern = Path.Combine(folder, "BorrowCopyCommandDefinition.cs");
        var helper = Path.Combine(folder, "BorrowCopyHelper.cs");
        WriteFile(emptyConcern, "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;\n\npublic sealed class BorrowCopyCommandDefinition\n{\n}\n");
        WriteFile(helper, "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;\n\npublic sealed class BorrowCopyHelper\n{\n}\n");

        var findings = Run(model);
        var emptyFinding = Assert.Single(findings, found => found.Path == emptyConcern);
        Assert.Equal("code-placement-drift", emptyFinding.Code);
        Assert.Contains("BorrowCopy(Command|Query)<Concern>Definition.cs", emptyFinding.Message, StringComparison.Ordinal);
        var helperFinding = Assert.Single(findings, found => found.Path == helper);
        Assert.Equal("code-placement-drift", helperFinding.Code);
    }

    /// <summary>Renders the scaffold and sync files of one use case in memory and writes every returned file under the temp root. The sync plan builds before any file is written, so no hand-written scaffold file suppresses its generated counterpart.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="model">The project model holding the records.</param>
    /// <param name="useCaseId">The use case identifier to scaffold.</param>
    /// <returns>The scaffold files and the sync plan.</returns>
    static (IReadOnlyList<ScaffoldPlan.ScaffoldFile> Scaffold, SyncPlan.Plan Sync) RenderAndWrite(string root, ProjectModel model, string useCaseId)
    {
        Assert.True(ScaffoldPlan.TryBuild(model, useCaseId, out var plan, out var error), error);
        var scaffold = ScaffoldRender.Render(plan!, root);
        var sync = SyncPlan.Build(model);
        Assert.Empty(sync.Errors);

        foreach (var file in scaffold)
        {
            WriteFile(Path.Combine(root, file.RelativePath), file.Content);
        }

        foreach (var file in sync.Files)
        {
            WriteFile(SyncWritePath(root, file.AbsolutePath), file.Content);
        }

        return (scaffold, sync);
    }

    /// <summary>The path one synced file is written to: a generated file the plan renders directly in a module root is written under that module's Generated folder, where module-root generated files live.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="absolutePath">The absolute path the sync plan renders.</param>
    /// <returns>The path the file is written to.</returns>
    static string SyncWritePath(string root, string absolutePath)
    {
        var segments = Path.GetRelativePath(root, absolutePath).Replace('\\', '/').Split('/');

        if (segments.Length == 6
            && string.Equals(segments[3], "Modules", StringComparison.Ordinal)
            && absolutePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return Path.Combine(Path.GetDirectoryName(absolutePath)!, "Generated", Path.GetFileName(absolutePath));
        }

        return absolutePath;
    }

    /// <summary>Runs the closed folder check and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>Writes the project file of the single lending module project with the pipeline definitions, use case messages and WebApi transport sync targets.</summary>
    /// <param name="root">The fixture root folder.</param>
    static void WriteProject(string root)
    {
        var folder = Path.Combine(root, ".litespec");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "project.yaml"),
            """
            schemaVersion: 1
            project:
              name: Fixture Library
            size: small
            shape: server
            stacks:
            - dotnet
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            reviewedLiteSpecVersion: 7.0.0
            paths:
              docs: .litespec
              behaviorDocs: .litespec/behavior
              glossary: .litespec/glossary.yaml
              testRoots:
              - apps/api/tests
            stackConfig:
              dotnet:
                modules: apps/api/src/Modules/Library.Lending
            frontends: []
            selectedExtensions: []
            sync:
            - kind: pipeline-definitions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: webapi-transport
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}

            """);
    }

    /// <summary>The loans aggregate record of the model, at its fixture file.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The aggregate record.</returns>
    static Record LoanAggregateRecord(string root) =>
        Placed(root, TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan"}"""));

    /// <summary>The library app entry point record of the model, an api entry point reached through the via links.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The entry point record.</returns>
    static Record EntryPointRecord(string root) =>
        Placed(root, TestModel.Record(
            "entry-point",
            "entry-point/library-app",
            Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "library-app.yaml"),
            """{"title": "Library App", "kind": "api"}"""));

    /// <summary>The borrow copy command record of the model, under the loans aggregate and reached through the library app entry point.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The use case record.</returns>
    static Record BorrowCopyRecord(string root) =>
        Placed(root, TestModel.Records(
            "use-case",
            "use-case/lending.borrow-copy",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "via": ["entry-point/library-app"], "http": {"method": "POST", "route": "/api/lending/loans"}, "access": {"grant": "permission/borrow-copy", "tenant": "own"}, "inputs": [{"name": "copyId", "meaning": "The copy the reader borrows.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}, {"name": "note", "meaning": "A note on the borrowing.", "type": "text", "required": false, "origin": "caller"}], "idempotency": {"mode": "none", "reason": "Each call lends its own copy."}, "audit": {"exemptBecause": "Internal state transition covered by its aggregate lifecycle."}, "outputs": [{"name": "loanId", "meaning": "The loan that was made.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}], "results": [{"id": "result/borrow-copy.borrowed", "title": "Borrowed", "outcome": "success", "meaning": "The copy is lent."}, {"id": "result/borrow-copy.copy-unavailable", "title": "Copy unavailable", "outcome": "refusal", "refusal": "refusal/lending.copy-not-available"}]}""")[0]);

    /// <summary>The search catalog module-level query record of the model, reached through the library app entry point.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The use case record.</returns>
    static Record SearchCatalogRecord(string root) =>
        Placed(root, TestModel.Records(
            "use-case",
            "use-case/lending.search-catalog",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "use-cases", "search-catalog", "search-catalog.yaml"),
            """{"title": "Search Catalog", "kind": "query", "via": ["entry-point/library-app"], "http": {"method": "GET", "route": "/api/lending/catalog"}, "access": {"grant": "permission/read-catalog", "tenant": "own"}, "inputs": [{"name": "title", "meaning": "The title filter.", "type": "text", "required": false, "origin": "caller"}], "audit": {"level": "required", "category": "read", "target": "title"}, "outputs": {"include": {"rows": {"fields": [{"name": "copyId", "meaning": "The found copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}, {"name": "title", "meaning": "The copy title.", "type": "text", "required": true}]}}}, "results": [{"id": "result/search-catalog.found", "title": "Found", "outcome": "success", "meaning": "The matching copies."}]}""")[0]);

    /// <summary>The record as the file reader builds it from disk: its folder relative to the root and its module folder, which the hand-built test records leave unset.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="record">The hand-built record.</param>
    /// <returns>The record with its folder and module placement.</returns>
    static Record Placed(string root, Record record) =>
        new()
        {
            Type = record.Type,
            Id = record.Id,
            Folder = Path.GetRelativePath(root, Path.GetDirectoryName(record.File)!).Replace('\\', '/'),
            Module = record.File.Replace('\\', '/').Contains("/modules/lending/", StringComparison.Ordinal) ? "lending" : record.Module,
            Title = record.Title,
            Derived = record.Derived,
            File = record.File,
            Line = record.Line,
            ExplanationFile = record.ExplanationFile,
            Explanation = record.Explanation,
            IsEntry = record.IsEntry,
            PageId = record.PageId,
            Raw = record.Raw,
        };

    /// <summary>Writes one C# file, creating its folder first.</summary>
    /// <param name="file">The full path of the file to write.</param>
    /// <param name="text">The file text.</param>
    static void WriteFile(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
