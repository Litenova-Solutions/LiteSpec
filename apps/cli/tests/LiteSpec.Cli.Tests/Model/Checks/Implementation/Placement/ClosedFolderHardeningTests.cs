using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks.Implementation.Placement;

/// <summary>Proves the hardened closed folder checks: stray files directly in Infrastructure, non-C# files in code-only folders, duplicate port capability folders and port interface names in one module, the retired Application/Contexts folder message, the removed bundled definitions allowance, structure extension file globs, host root folders and files, and unreadable folders.</summary>
public sealed class ClosedFolderHardeningTests
{
    /// <summary>A C# file directly in a module Infrastructure folder reports that Infrastructure holds only its layer and adapter folders.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void InfrastructureDirectStrayFileReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var infrastructure = ModuleFolder(temp.Path, "Spending", "Infrastructure");
        Directory.CreateDirectory(infrastructure);
        var stray = Path.Combine(infrastructure, "Scratch.cs");
        File.WriteAllText(stray, "namespace Library.Spending.Infrastructure;\n\npublic sealed class Scratch\n{\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(stray, finding.Path);
        Assert.Contains("sits directly in Infrastructure/, which holds only 'Persistence/', 'Messaging/', 'Pipeline/' and one adapter folder per port.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A non-C# file in a read model Projections folder reports that the folder holds only '.cs' files.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact]
    public void NonCodeFileInProjectionsReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var plural = ModuleFolder(temp.Path, "Spending", "ReadModels", "ReimbursedExpenses");
        Directory.CreateDirectory(plural);
        File.WriteAllText(Path.Combine(plural, "ReimbursedExpenseReadModel.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses;\n\npublic sealed record ReimbursedExpenseReadModel(Guid ExpenseId);\n");
        var projections = Path.Combine(plural, "Projections");
        Directory.CreateDirectory(projections);
        var notes = Path.Combine(projections, "notes.txt");
        File.WriteAllText(notes, "Projection notes.\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(notes, finding.Path);
        Assert.Contains("holds only '.cs' files.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A projection file, its generated projection file and its generated event handler file in Projections report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact]
    public void GeneratedProjectionFilesInProjectionsReportNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var plural = ModuleFolder(temp.Path, "Spending", "ReadModels", "ReimbursedExpenses");
        Directory.CreateDirectory(plural);
        File.WriteAllText(Path.Combine(plural, "ReimbursedExpenseReadModel.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses;\n\npublic sealed record ReimbursedExpenseReadModel(Guid ExpenseId);\n");
        var projections = Path.Combine(plural, "Projections");
        Directory.CreateDirectory(projections);
        File.WriteAllText(Path.Combine(projections, "ReimbursedExpenseOnExpenseReimbursedProjection.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses.Projections;\n\npublic sealed class ReimbursedExpenseOnExpenseReimbursedProjection\n{\n}\n");
        File.WriteAllText(Path.Combine(projections, "ReimbursedExpenseOnExpenseReimbursedProjection.generated.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses.Projections;\n\npublic sealed partial class ReimbursedExpenseOnExpenseReimbursedProjection\n{\n}\n");
        File.WriteAllText(Path.Combine(projections, "ProjectReimbursedExpenseOnExpenseReimbursedEventHandler.generated.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses.Projections;\n\npublic sealed class ProjectReimbursedExpenseOnExpenseReimbursedEventHandler\n{\n}\n");

        Assert.Empty(Run(model));
    }

    /// <summary>Two port folders sharing one capability stem, a bare capability folder beside its roled folder, report the duplicate capability.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void DuplicatePortCapabilityFoldersReportDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var bare = ModuleFolder(temp.Path, "Spending", "Ports", "InvoicePdf");
        Directory.CreateDirectory(bare);
        var roled = ModuleFolder(temp.Path, "Spending", "Ports", "InvoicePdfRenderer");
        Directory.CreateDirectory(roled);
        File.WriteAllText(Path.Combine(roled, "IInvoicePdfRenderer.generated.cs"), "namespace Library.Spending.Ports.InvoicePdfRenderer;\n\npublic interface IInvoicePdfRenderer\n{\n}\n");
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Infrastructure", "InvoicePdf"));
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Infrastructure", "InvoicePdfRenderer"));

        var findings = Run(model);
        Assert.Contains(findings, finding => finding.Code == "code-placement-drift"
            && finding.Message.Contains("duplicates the capability 'InvoicePdf'", StringComparison.Ordinal));
    }

    /// <summary>One interface name declared in two port folders of the same module reports the duplicate interface.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void DuplicatePortInterfaceNamesReportDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var first = ModuleFolder(temp.Path, "Spending", "Ports", "ReceiptPdfRenderer");
        Directory.CreateDirectory(first);
        File.WriteAllText(Path.Combine(first, "ISharedLookup.generated.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer;\n\npublic interface ISharedLookup\n{\n}\n");
        var second = ModuleFolder(temp.Path, "Spending", "Ports", "ReceiptScanner");
        Directory.CreateDirectory(second);
        File.WriteAllText(Path.Combine(second, "ISharedLookup.generated.cs"), "namespace Library.Spending.Ports.ReceiptScanner;\n\npublic interface ISharedLookup\n{\n}\n");
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Infrastructure", "ReceiptPdfRenderer"));
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Infrastructure", "ReceiptScanner"));

        var findings = Run(model);
        Assert.Contains(findings, finding => finding.Code == "code-placement-drift"
            && finding.Message.Contains("duplicates the interface of the same name", StringComparison.Ordinal));
    }

    /// <summary>The retired Application/Contexts folder reports the retired folder remedy instead of the generic Application drift.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void RetiredContextsFolderReportsRetiredMessage()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Application", "Contexts"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("is the retired 'Application/Contexts/' folder: inject the repository or reader directly for single-aggregate handlers", finding.Message, StringComparison.Ordinal);
        Assert.Contains("'Application/UseCases/{Segment}/{Stem}/'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("only when a snapshot is shared across pipeline stages or gathers multi-aggregate reads.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>The bundled generated definitions file in a Definitions folder reports drift: only per-concern definition files are admitted.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void BundledDefinitionsFileReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var definitions = ModuleFolder(temp.Path, "Spending", "Application", "UseCases", "Expenses", "SubmitExpense", "Definitions");
        Directory.CreateDirectory(definitions);
        var bundled = Path.Combine(definitions, "SubmitExpenseCommandDefinitions.generated.cs");
        File.WriteAllText(bundled, "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Definitions;\n\ninternal static class SubmitExpenseCommandDefinitions\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == bundled);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in 'Definitions/', which holds only 'SubmitExpense(Command|Query)<Concern>Definition.cs' and 'SubmitExpense(Command|Query)<Concern>Definition.generated.cs'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A non-C# file directly in a module Domain folder reports that the folder holds only '.cs' files.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void NonCodeFileInDomainReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var domain = ModuleFolder(temp.Path, "Spending", "Domain");
        var expenses = Path.Combine(domain, "Expenses");
        Directory.CreateDirectory(expenses);
        File.WriteAllText(Path.Combine(expenses, "Expense.cs"), "namespace Library.Spending.Domain.Expenses;\n\npublic sealed class Expense\n{\n}\n");
        var notes = Path.Combine(domain, "notes.md");
        File.WriteAllText(notes, "# Spending domain notes\n");

        var finding = Assert.Single(Run(model), found => found.Path == notes);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("holds only '.cs' files.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A non-C# file in a Kernel grouping folder reports that the folder holds only '.cs' files.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void NonCodeFileInKernelGroupingReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var values = Path.Combine(temp.Path, "apps", "api", "src", "Library.Kernel", "Values");
        Directory.CreateDirectory(values);
        var notes = Path.Combine(values, "notes.txt");
        File.WriteAllText(notes, "Kernel value notes.\n");

        var finding = Assert.Single(Run(model), found => found.Path == notes);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("holds only '.cs' files.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A stray folder and a stray file at a WebApi host root report drift while the admitted host files report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void HostRootStrayFolderAndFileReportDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var host = Path.Combine(temp.Path, "apps", "api", "src", "Library.WebApi");
        Directory.CreateDirectory(host);
        File.WriteAllText(Path.Combine(host, "Program.cs"), "namespace Library.WebApi;\n\ninternal static class Program\n{\n}\n");
        File.WriteAllText(Path.Combine(host, "appsettings.json"), "{}\n");
        File.WriteAllText(Path.Combine(host, "Library.WebApi.csproj"), "<Project></Project>\n");
        Directory.CreateDirectory(Path.Combine(host, "Properties"));
        Directory.CreateDirectory(Path.Combine(host, "Composition"));
        Directory.CreateDirectory(Path.Combine(host, "wwwroot"));
        Directory.CreateDirectory(Path.Combine(host, "Scratch"));
        File.WriteAllText(Path.Combine(host, "notes.txt"), "Host notes.\n");

        var findings = Run(model);
        Assert.Contains(findings, finding => finding.Message.Contains("sits directly in host 'Library.WebApi'", StringComparison.Ordinal)
            && finding.Message.Contains("Scratch", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Message.Contains("sits directly in host 'Library.WebApi'", StringComparison.Ordinal)
            && finding.Message.Contains("notes.txt", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Path == Path.Combine(host, "Program.cs"));
    }

    /// <summary>A file in a structure extension folder that matches no declared file glob reports drift while a matching file reports nothing.</summary>
    /// <proves>litespec/core/agent#extend-closed-sets-only-by-justified-declaration</proves>
    [Fact]
    public void ExtensionFolderStrayFileReportsDrift()
    {
        using var temp = TestCli.Temp("closed-folder-extension-files");
        WriteExtensionProject(temp.Path);
        var rulebooks = Path.Combine(temp.Path, "apps", "api", "src", "Library.Modules", "Rulebooks");
        Directory.CreateDirectory(rulebooks);
        File.WriteAllText(Path.Combine(rulebooks, "LendingRulebook.cs"), "namespace Library.Modules.Rulebooks;\n\npublic sealed class LendingRulebook\n{\n}\n");
        var stray = Path.Combine(rulebooks, "Stray.cs");
        File.WriteAllText(stray, "namespace Library.Modules.Rulebooks;\n\npublic sealed class Stray\n{\n}\n");

        var model = TestModel.Model(TestModel.Config(temp.Path), Rec("module", "module/lending", "lending", "", """{"title": "Lending"}""", temp.Path));
        var findings = Run(model);

        var finding = Assert.Single(findings, found => found.Path == stray);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in extension folder 'apps/api/src/Library.Modules/Rulebooks/', which holds only files matching '*Rulebook.cs'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A Kernel root folder that exists but cannot be read reports one folder-unreachable finding instead of silently passing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void UnreadableKernelRootReportsFolderUnreachable()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
        {
            return;
        }

        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var kernel = Path.Combine(temp.Path, "apps", "api", "src", "Library.Kernel");
        Directory.CreateDirectory(Path.Combine(kernel, "Domain"));

        List<Finding> findings;

        File.SetUnixFileMode(kernel, UnixFileMode.None);

        try
        {
            findings = new List<Finding>();
            ClosedFolderChecks.Run(model, findings);
        }
        finally
        {
            File.SetUnixFileMode(kernel, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var finding = Assert.Single(findings, found => found.Code == "folder-unreachable");
        Assert.Equal(kernel, finding.Path);
        Assert.Null(finding.Subject);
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

    /// <summary>A model with the single modules project and the declared spending module, expense aggregate, submit expense use case and reimbursed expense read model.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel SpendingModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));
        model.Records.Add(Rec("aggregate", "aggregate/spending.expense", "spending", "aggregates/expenses", """{"summary": "An employee expense."}""", root));
        model.Records.Add(Rec("use-case", "use-case/spending.submit-expense", "spending", "aggregates/expenses/use-cases/submit-expense", """{"kind": "command"}""", root));
        model.Records.Add(Rec("read-model", "read-model/spending.reimbursed-expense", "spending", "", """{"summary": "A reimbursed expense."}""", root));

        return model;
    }

    /// <summary>Writes the minimal project configuration with one declared structure extension under the single modules project.</summary>
    /// <param name="root">The fixture root folder.</param>
    static void WriteExtensionProject(string root)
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
            stackConfig:
              dotnet:
                modules: apps/api/src/Library.Modules
            frontends: []
            selectedExtensions: []
            structure:
              extensions:
              - path: apps/api/src/Library.Modules/Rulebooks
                reason: Holds rulebook calculation projects beside the module projects.
                files:
                - "*Rulebook.cs"
                subfolders: concept

            """);
    }

    /// <summary>One folder under the spending module of the single modules project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the spending module.</param>
    /// <returns>The full path to the folder.</returns>
    static string ModuleFolder(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", "Library.Modules" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>One record with its module and folder.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record id.</param>
    /// <param name="module">The module name, or empty outside a module.</param>
    /// <param name="under">The folder segments under the module folder, or empty.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <returns>The record.</returns>
    static LiteSpec.Cli.Model.Records.Record Rec(string type, string id, string module, string under, string json, string root)
    {
        using var document = JsonDocument.Parse(json);
        var folder = module.Length == 0 ? "" : $".litespec/behavior/modules/{module}" + (under.Length == 0 ? "" : "/" + under);

        return new LiteSpec.Cli.Model.Records.Record
        {
            Type = type,
            Id = id,
            Folder = folder,
            Module = module.Length == 0 ? null : module,
            Title = id,
            File = Path.Combine(root, ".litespec", "spending.yaml"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }
}

