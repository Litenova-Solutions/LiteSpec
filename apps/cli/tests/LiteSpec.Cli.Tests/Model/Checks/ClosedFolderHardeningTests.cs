using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the hardened closed folder checks: unexpected files and subfolders in a Persistence aggregate folder, a hand-written mappings companion without <c>customHandler: true</c>, non-generated WebApi companion files, loose files at a Domain root, a non-identifier file in an Identifiers folder, loose files at Contracts aggregate and use case roots, a non-generated notification companion, loose files at WebApi and Mcp roots, and structure extension files in concept subfolders and extensions declaring no files.</summary>
public sealed class ClosedFolderHardeningTests
{
    /// <summary>An unexpected C# file in a Persistence aggregate folder reports drift while the admitted persistence files of the aggregate report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void UnexpectedFileInPersistenceAggregateFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var aggregate = ModuleFolder(temp.Path, "Spending", "Infrastructure", "Persistence", "Expenses");
        Directory.CreateDirectory(aggregate);
        File.WriteAllText(Path.Combine(aggregate, "ExpenseConfiguration.cs"), "namespace Library.Spending.Infrastructure.Persistence.Expenses;\n\npublic sealed class ExpenseConfiguration\n{\n}\n");
        File.WriteAllText(Path.Combine(aggregate, "MartenExpenseRepository.generated.cs"), "namespace Library.Spending.Infrastructure.Persistence.Expenses;\n\npublic sealed class MartenExpenseRepository\n{\n}\n");
        File.WriteAllText(Path.Combine(aggregate, "InMemoryExpenseRepository.cs"), "namespace Library.Spending.Infrastructure.Persistence.Expenses;\n\npublic sealed class InMemoryExpenseRepository\n{\n}\n");
        var stray = Path.Combine(aggregate, "Scratch.cs");
        File.WriteAllText(stray, "namespace Library.Spending.Infrastructure.Persistence.Expenses;\n\npublic sealed class Scratch\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == stray);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in 'Persistence/Expenses/', which holds only 'ExpenseConfiguration(.generated).cs'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A subfolder in a Persistence aggregate folder reports that the folder holds files only.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void SubfolderInPersistenceAggregateFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var subfolder = ModuleFolder(temp.Path, "Spending", "Infrastructure", "Persistence", "Expenses", "Archive");
        Directory.CreateDirectory(subfolder);

        var finding = Assert.Single(Run(model), found => found.Path == subfolder);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in 'Persistence/Expenses/', which holds files only.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A hand-written mappings companion in an Application use case folder whose record sets no <c>customHandler: true</c> reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void MappingsWithoutCustomHandlerReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var folder = ModuleFolder(temp.Path, "Spending", "Application", "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(folder);
        var mappings = Path.Combine(folder, "SubmitExpenseMappings.cs");
        File.WriteAllText(mappings, "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed partial class SubmitExpenseMappings\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == mappings);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("is a hand-written mappings companion; it exists only when the use case record sets 'customHandler: true'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A hand-written mappings companion in an Application use case folder whose record sets <c>customHandler: true</c> reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void MappingsWithCustomHandlerReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, """{"kind": "command", "customHandler": true}""");
        var folder = ModuleFolder(temp.Path, "Spending", "Application", "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(folder);
        var mappings = Path.Combine(folder, "SubmitExpenseMappings.cs");
        File.WriteAllText(mappings, "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed partial class SubmitExpenseMappings\n{\n}\n");

        Assert.DoesNotContain(Run(model), found => found.Path == mappings);
    }

    /// <summary>A hand-written non-generated endpoint contract, permissions or refusal codes file in a WebApi use case folder reports drift: those three files are sealed generated files only.</summary>
    /// <param name="fileName">The hand-written companion file name under test.</param>
    /// <proves>litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders</proves>
    [Theory]
    [InlineData("SubmitExpenseEndpointContract.cs")]
    [InlineData("SubmitExpensePermissions.cs")]
    [InlineData("SubmitExpenseRefusalCodes.cs")]
    public void HandWrittenWebApiCompanionFileReportsDrift(string fileName)
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var folder = ModuleFolder(temp.Path, "Spending", "WebApi", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, fileName);
        File.WriteAllText(file, "namespace Library.Spending.WebApi.Expenses.SubmitExpense;\n\npublic sealed class Companion\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == file);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in use case 'SubmitExpense', which holds only 'SubmitExpenseEndpoint.cs', 'SubmitExpenseEndpointContract.generated.cs', 'Requests/' and 'Responses/'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A loose C# file directly in a module Domain folder reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void LooseCodeFileInDomainRootReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var domain = ModuleFolder(temp.Path, "Spending", "Domain");
        var expenses = Path.Combine(domain, "Expenses");
        Directory.CreateDirectory(expenses);
        File.WriteAllText(Path.Combine(expenses, "Expense.cs"), "namespace Library.Spending.Domain.Expenses;\n\npublic sealed class Expense\n{\n}\n");
        var loose = Path.Combine(domain, "Scratch.cs");
        File.WriteAllText(loose, "namespace Library.Spending.Domain;\n\npublic sealed class Scratch\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == loose);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits directly in Domain/, which holds only one folder per aggregate, 'Services/', 'Values/' and 'Rulebooks/'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A non-identifier file in a Domain aggregate Identifiers folder reports drift while the typed identifier file reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void NonIdentifierFileInIdentifiersFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var identifiers = ModuleFolder(temp.Path, "Spending", "Domain", "Expenses", "Identifiers");
        Directory.CreateDirectory(identifiers);
        var identifier = Path.Combine(identifiers, "ExpenseId.cs");
        File.WriteAllText(identifier, "namespace Library.Spending.Domain.Expenses.Identifiers;\n\npublic readonly record struct ExpenseId(Guid Value);\n");
        var notes = Path.Combine(identifiers, "ExpenseNotes.cs");
        File.WriteAllText(notes, "namespace Library.Spending.Domain.Expenses.Identifiers;\n\npublic sealed class ExpenseNotes\n{\n}\n");

        var findings = Run(model);
        var finding = Assert.Single(findings, found => found.Path == notes);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in 'Expense/Identifiers/', which holds only typed identifier files ('*Id.cs' and '*Id.generated.cs') starting with 'Expense'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
        Assert.DoesNotContain(findings, found => found.Path == identifier);
    }

    /// <summary>An unexpected loose C# file at a Contracts aggregate root reports drift beside the admitted typed identifier file.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void LooseCodeFileAtContractsAggregateRootReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var aggregate = ModuleFolder(temp.Path, "Spending", "Contracts", "Expenses");
        Directory.CreateDirectory(aggregate);
        File.WriteAllText(Path.Combine(aggregate, "ExpenseId.cs"), "namespace Library.Spending.Contracts.Expenses;\n\npublic readonly record struct ExpenseId(Guid Value);\n");
        var loose = Path.Combine(aggregate, "Scratch.cs");
        File.WriteAllText(loose, "namespace Library.Spending.Contracts.Expenses;\n\npublic sealed class Scratch\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == loose);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits directly in 'Expenses/', which holds only 'ExpenseId.cs' typed identifier files", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>An unexpected loose C# file at a Contracts use case root reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void LooseCodeFileAtContractsUseCaseRootReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, """{"kind": "command", "via": ["module/finance"]}""");
        var folder = ModuleFolder(temp.Path, "Spending", "Contracts", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(folder);
        var loose = Path.Combine(folder, "Scratch.cs");
        File.WriteAllText(loose, "namespace Library.Spending.Contracts.Expenses.SubmitExpense;\n\npublic sealed class Scratch\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == loose);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in use case 'SubmitExpense', which holds only 'Inputs/' and 'Outputs/'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A hand-written non-generated notification companion file in a notification folder reports drift: notification files are sealed generated files only.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void HandWrittenNotificationCompanionFileReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        model.Records.Add(Rec("notification", "notification/spending.expense-submitted", "spending", "notifications/expense-submitted", """{"summary": "The approver hears of a submitted expense."}""", temp.Path));
        var folder = ModuleFolder(temp.Path, "Spending", "Application", "Notifications", "ExpenseSubmitted");
        Directory.CreateDirectory(folder);
        var companion = Path.Combine(folder, "ExpenseSubmittedNotification.cs");
        File.WriteAllText(companion, "namespace Library.Spending.Application.Notifications.ExpenseSubmitted;\n\npublic sealed partial class ExpenseSubmittedNotification\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == companion);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in notification 'ExpenseSubmitted', which holds only 'ExpenseSubmittedNotification.generated.cs'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A loose file directly in a module WebApi folder reports drift even when the module declares no use cases.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void LooseFileInWebApiRootWithoutUseCasesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, useCaseJson: null);
        var webApi = ModuleFolder(temp.Path, "Spending", "WebApi");
        Directory.CreateDirectory(webApi);
        var loose = Path.Combine(webApi, "Scratch.cs");
        File.WriteAllText(loose, "namespace Library.Spending.WebApi;\n\npublic sealed class Scratch\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == loose);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits directly in WebApi/, which holds only one folder per aggregate and use case, plus a 'Refusals/' folder.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A loose file directly in a module Mcp folder reports drift even when the module declares no use cases.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void LooseFileInMcpRootWithoutUseCasesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, useCaseJson: null);
        var mcp = ModuleFolder(temp.Path, "Spending", "Mcp");
        Directory.CreateDirectory(mcp);
        var loose = Path.Combine(mcp, "Scratch.cs");
        File.WriteAllText(loose, "namespace Library.Spending.Mcp;\n\npublic sealed class Scratch\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == loose);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits directly in Mcp/, which holds only one folder per aggregate and use case.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A stray file in a concept subfolder of a structure extension folder reports drift while a matching file in the same subfolder reports nothing.</summary>
    /// <proves>litespec/core/agent#extend-closed-sets-only-by-justified-declaration</proves>
    [Fact]
    public void ExtensionConceptSubfolderStrayFileReportsDrift()
    {
        using var temp = TestCli.Temp("closed-folder-extension-files");
        WriteExtensionProject(temp.Path, filesYaml: "    - \"*Rulebook.cs\"");
        var concept = Path.Combine(temp.Path, "apps", "api", "src", "Library.Modules", "Rulebooks", "Lending");
        Directory.CreateDirectory(concept);
        File.WriteAllText(Path.Combine(concept, "LendingRulebook.cs"), "namespace Library.Modules.Rulebooks.Lending;\n\npublic sealed class LendingRulebook\n{\n}\n");
        var stray = Path.Combine(concept, "Stray.cs");
        File.WriteAllText(stray, "namespace Library.Modules.Rulebooks.Lending;\n\npublic sealed class Stray\n{\n}\n");

        var model = TestModel.Model(TestModel.Config(temp.Path), Rec("module", "module/lending", "lending", "", """{"title": "Lending"}""", temp.Path));
        var findings = Run(model);

        var finding = Assert.Single(findings, found => found.Path == stray);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in extension folder 'apps/api/src/Library.Modules/Rulebooks/Lending/', which holds only files matching '*Rulebook.cs'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>An extension folder whose declared entry holds no files reports drift instead of silently admitting the folder.</summary>
    /// <proves>litespec/core/agent#extend-closed-sets-only-by-justified-declaration</proves>
    [Fact]
    public void ExtensionWithNoFilesReportsDrift()
    {
        using var temp = TestCli.Temp("closed-folder-extension-files");
        WriteExtensionProject(temp.Path, filesYaml: "");
        var rulebooks = Path.Combine(temp.Path, "apps", "api", "src", "Library.Modules", "Rulebooks");
        Directory.CreateDirectory(rulebooks);

        var model = TestModel.Model(TestModel.Config(temp.Path), Rec("module", "module/lending", "lending", "", """{"title": "Lending"}""", temp.Path));
        var findings = Run(model);

        Assert.Contains(findings, found => found.Path == rulebooks && found.Code == "code-placement-drift");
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
    /// <param name="useCaseJson">The submit expense record fields, or null to declare no use case.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel SpendingModel(string root, string? useCaseJson = """{"kind": "command"}""")
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));
        model.Records.Add(Rec("aggregate", "aggregate/spending.expense", "spending", "aggregates/expenses", """{"summary": "An employee expense."}""", root));

        if (useCaseJson is not null)
        {
            model.Records.Add(Rec("use-case", "use-case/spending.submit-expense", "spending", "aggregates/expenses/use-cases/submit-expense", useCaseJson, root));
        }

        model.Records.Add(Rec("read-model", "read-model/spending.reimbursed-expense", "spending", "", """{"summary": "A reimbursed expense."}""", root));

        return model;
    }

    /// <summary>Writes the minimal project configuration with one declared structure extension under the single modules project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="filesYaml">The files declaration block of the extension entry.</param>
    static void WriteExtensionProject(string root, string filesYaml)
    {
        var folder = Path.Combine(root, ".litespec");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "project.yaml"),
            $"""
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
            {filesYaml}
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
