using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks.Placement;

/// <summary>Proves the code placement check matches the top-level read models layer: the module ReadModels folder beside Ports, its Persistence mappings, the strict module root files, and the Contracts project graph.</summary>
public sealed class ReadModelsPlacementTests
{
    /// <summary>One module folder under the single modules project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the single modules project.</param>
    /// <returns>The full path to the folder.</returns>
    static string ModuleFolder(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", "Modules", "Library.Modules" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>A top-level ReadModels folder holding the plural folder of a declared read model reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void TopLevelReadModelsFolderForDeclaredReadModelPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = ReadModelsModel(temp.Path);
        var plural = ModuleFolder(temp.Path, "Reporting", "ReadModels", "ReimbursedExpenses");
        Directory.CreateDirectory(plural);
        File.WriteAllText(Path.Combine(plural, "ReimbursedExpense.cs"), "namespace Library.Reporting.ReadModels.ReimbursedExpenses;\n\npublic sealed record ReimbursedExpense(Guid ExpenseId);\n");
        Directory.CreateDirectory(Path.Combine(plural, "Models"));
        Directory.CreateDirectory(Path.Combine(plural, "Projections"));

        Assert.Empty(FolderDrift(model));
    }

    /// <summary>A ReadModels folder under Application reports: read models sit at the module root beside Ports.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ReadModelsFolderUnderApplicationReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = ReadModelsModel(temp.Path);
        var folder = ModuleFolder(temp.Path, "Lending", "Application", "ReadModels", "ReimbursedExpenses");
        Directory.CreateDirectory(folder);

        var finding = FolderDrift(model).FirstOrDefault(found => found.Message.Contains("ReadModels", StringComparison.Ordinal));

        Assert.NotNull(finding);
        Assert.Equal("code-placement-drift", finding.Code);
    }

    /// <summary>A module ReadModels folder with no declared read model reports the folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ReadModelsFolderWithNoDeclaredReadModelReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = ModuleModel(temp.Path, withReadModel: false);
        var folder = ModuleFolder(temp.Path, "Reporting", "ReadModels");
        Directory.CreateDirectory(folder);

        var finding = Assert.Single(
            FolderDrift(model),
            found => found.Message.Contains("only a module declaring a read model keeps a ReadModels/ folder.", StringComparison.Ordinal));
        Assert.Equal("code-placement-drift", finding.Code);
    }

    /// <summary>A plural folder under ReadModels that names no declared read model reports the folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ReadModelsPluralFolderNamingNoReadModelReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = ReadModelsModel(temp.Path);
        var folder = ModuleFolder(temp.Path, "Reporting", "ReadModels", "SomethingElse");
        Directory.CreateDirectory(folder);

        var finding = Assert.Single(FolderDrift(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("names no read model of the module.", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A stray helper file directly at the module root reports the file.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void StrayHelperFileAtModuleRootReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = ReadModelsModel(temp.Path);
        var file = ModuleFolder(temp.Path, "Lending", "IssuedInvoicePosting.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "public sealed class IssuedInvoicePosting\n{\n}\n");

        var finding = Assert.Single(FolderDrift(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("holds only layer folders, 'LendingModule.cs' and generated sync files.", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>The module entry class, the project file and the generated sync files at the module root report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ModuleEntryAndGeneratedSyncFilesAtRootPass()
    {
        using var temp = TestCli.Temp("placement");
        var model = ReadModelsModel(temp.Path);
        var root = ModuleFolder(temp.Path, "Lending");
        Directory.CreateDirectory(root);

        foreach (var file in new[] { "LendingModule.cs", "Library.Lending.csproj", "LendingRefusalCodes.cs", "LendingPermissions.cs", "LendingEventDecisions.cs", "LendingModuleWiring.cs", "LendingClosedSets.cs", "LendingRefusalCodes.generated.cs" })
        {
            File.WriteAllText(Path.Combine(root, file), "<!-- root -->\n");
        }

        Assert.Empty(FolderDrift(model));
    }

    /// <summary>A Contracts project that references the Platform project reports the reference.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void ContractsProjectReferencingPlatformReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = ContractsModel(temp.Path);
        var contracts = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Billing.Contracts");
        Directory.CreateDirectory(contracts);
        File.WriteAllText(
            Path.Combine(contracts, "Library.Billing.Contracts.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n    <ProjectReference Include=\"..\\..\\Library.Platform\\Library.Platform.csproj\" />\n  </ItemGroup>\n</Project>\n");

        var finding = Assert.Single(FolderDrift(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("references the Platform project", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A Contracts project that references the Kernel project reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void ContractsProjectReferencingKernelPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = ContractsModel(temp.Path);
        var contracts = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Billing.Contracts");
        Directory.CreateDirectory(contracts);
        File.WriteAllText(
            Path.Combine(contracts, "Library.Billing.Contracts.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n    <ProjectReference Include=\"..\\..\\Library.Kernel\\Library.Kernel.csproj\" />\n  </ItemGroup>\n</Project>\n");

        Assert.Empty(FolderDrift(model));
    }

    /// <summary>A Persistence ReadModels folder holding the table mapping of a declared read model reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void PersistenceReadModelsFolderForDeclaredReadModelPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = ReadModelsModel(temp.Path);
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Reporting", "Infrastructure", "Persistence", "ReadModels", "ReimbursedExpenses"));

        Assert.Empty(FolderDrift(model));
    }

    /// <summary>A Persistence ReadModels folder holding a folder that names no declared read model reports the folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void PersistenceReadModelsFolderNamingNoReadModelReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = ReadModelsModel(temp.Path);
        var folder = ModuleFolder(temp.Path, "Reporting", "Infrastructure", "Persistence", "ReadModels", "SomethingElse");
        Directory.CreateDirectory(folder);

        var finding = Assert.Single(FolderDrift(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("names no read model of module 'Reporting'.", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A projection in the top-level ReadModels folder of its read model reports nothing.</summary>
    /// <proves>litespec/core/model#match-each-backend-mark-to-its-folder</proves>
    [Fact]
    public void ProjectionInTopLevelReadModelsFolderPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = ReadModelsModel(temp.Path);
        var file = ModuleFolder(temp.Path, "Reporting", "ReadModels", "ReimbursedExpenses", "Projections", "ReimbursedExpenseOnExpenseReimbursedProjection.cs");
        model.Code.Elements.Add(Projection(file));

        Assert.Empty(Placed(model));
    }

    /// <summary>A projection in the old Application ReadModels folder reports the top-level folder it belongs in.</summary>
    /// <proves>litespec/core/model#match-each-backend-mark-to-its-folder</proves>
    [Fact]
    public void ProjectionInApplicationReadModelsFolderReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = ReadModelsModel(temp.Path);
        var file = ModuleFolder(temp.Path, "Reporting", "Application", "ReadModels", "ReimbursedExpenses", "ReimbursedExpenseOnExpenseReimbursedProjection.cs");
        model.Code.Elements.Add(Projection(file));

        var finding = Assert.Single(Placed(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("so it belongs in 'Reporting/ReadModels/ReimbursedExpenses/' or 'Reporting/Infrastructure/Persistence/ReadModels/ReimbursedExpenses/'.", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Runs the placement checks and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> Placed(ProjectModel model)
    {
        var findings = new List<Finding>();
        BackendPlacementChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>Runs the closed folder check and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> FolderDrift(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>A projection event handler carrying the read-model mark.</summary>
    /// <param name="file">The file the projection sits in.</param>
    /// <returns>The marked event handler element.</returns>
    static MarkedElement Projection(string file) =>
        new(CodeKind.EventHandler, "ReimbursedExpenseOnExpenseReimbursedProjection", null, file, 9, [new CodeMark("read-model/reporting.reimbursed-expense", MarkStyle.Xml, MarkVerb.Implements, file, 8)], InTests: false);

    /// <summary>A model with the single modules project and the lending and reporting modules, with a declared read model when asked.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="withReadModel">Whether the model declares the reporting read model.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel ModuleModel(string root, bool withReadModel)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"lending-team\"], \"marks\": \"xml\", \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Modules/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Rec(RecordTypes.Module, "module/lending", "lending", root));
        model.Records.Add(Rec(RecordTypes.Module, "module/reporting", "reporting", root));

        if (withReadModel)
        {
            model.Records.Add(Rec("read-model", "read-model/reporting.reimbursed-expense", "reporting/reimbursed-expense", root));
        }

        return model;
    }

    /// <summary>A model with the single modules project, the lending and reporting modules, and the declared reporting read model.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel ReadModelsModel(string root) => ModuleModel(root, withReadModel: true);

    /// <summary>A model with one module project and its sibling Contracts project, declaring the billing module.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel ContractsModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"lending-team\"], \"marks\": \"xml\", \"stackConfig\": {\"dotnet\": {\"modules\": [\"apps/api/src/Modules/Library.Billing\", \"apps/api/src/Modules/Library.Billing.Contracts\"], \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Rec(RecordTypes.Module, "module/billing", "billing", root));

        return model;
    }

    /// <summary>One record with its placement path.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record id.</param>
    /// <param name="qualified">The placement path: module and name joined by dots.</param>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <returns>The record.</returns>
    static LiteSpec.Cli.Model.Records.Record Rec(string type, string id, string qualified, string root)
    {
        using var document = JsonDocument.Parse("""{"status": "reviewed"}""");

        return new LiteSpec.Cli.Model.Records.Record
        {
            Type = type,
            Id = id,
            Folder = FolderOf(type, qualified),
            Module = ModuleOf(type, qualified),
            Title = id,
            File = Path.Combine(root, ".litespec", "record.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }

    /// <summary>The module a record with the placement path sits under: its first segment, when the path names one.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="qualified">The placement path: module and name joined by dots.</param>
    /// <returns>The module name, or null when the identifier names no module.</returns>
    static string? ModuleOf(string type, string qualified)
    {
        var segments = qualified.Split('/');

        return segments.Length >= 2 && segments[0] != type ? segments[0] : null;
    }

    /// <summary>The folder a record with the placement path sits in, under the behavior modules folder.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="qualified">The placement path: module and name joined by dots.</param>
    /// <returns>The folder path, or an empty string when the identifier names no module.</returns>
    static string FolderOf(string type, string qualified)
    {
        var module = ModuleOf(type, qualified);

        if (module is null)
        {
            return "";
        }

        var segments = qualified.Split('/');

        return segments.Length >= 2 && segments[1] != type && segments[1] != RecordTypes.UseCase
            ? $".litespec/behavior/modules/{module}/{segments[1]}"
            : $".litespec/behavior/modules/{module}";
    }
}
