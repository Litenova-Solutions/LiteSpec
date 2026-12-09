using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the read model folder closed set: each read model keeps its root files with Models and Projections only when they hold a part, and no flat or nested sub-type beside the read model.</summary>
public sealed class ReadModelLayerFolderCheckTests
{
    /// <summary>A read model folder with its root files and projections reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact]
    public void ReadModelFolderWithRootFilesModelsAndProjectionsReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var plural = ModuleFolder(temp.Path, "Spending", "ReadModels", "ReimbursedExpenses");
        Directory.CreateDirectory(plural);
        File.WriteAllText(Path.Combine(plural, "ReimbursedExpenseReadModel.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses;\n\npublic sealed record ReimbursedExpenseReadModel(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(plural, "ReimbursedExpenseReadModelKey.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses;\n\npublic readonly record struct ReimbursedExpenseReadModelKey(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(plural, "IReimbursedExpenseReadModelReader.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses;\n\npublic interface IReimbursedExpenseReadModelReader\n{\n}\n");
        var projections = Path.Combine(plural, "Projections");
        Directory.CreateDirectory(projections);
        File.WriteAllText(Path.Combine(projections, "ReimbursedExpenseOnExpenseReimbursedProjection.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses.Projections;\n\npublic sealed class ReimbursedExpenseOnExpenseReimbursedProjection\n{\n}\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A flat sub-type beside the read model reports the read model files it belongs with.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact]
    public void FlatSubTypeBesideReadModelReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var plural = ModuleFolder(temp.Path, "Spending", "ReadModels", "ReimbursedExpenses");
        Directory.CreateDirectory(plural);
        File.WriteAllText(Path.Combine(plural, "ReimbursedExpenseReadModel.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses;\n\npublic sealed record ReimbursedExpenseReadModel(Guid ExpenseId);\n");
        Directory.CreateDirectory(Path.Combine(plural, "Projections"));
        File.WriteAllText(Path.Combine(plural, "ReimbursedExpenseLine.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses;\n\npublic sealed record ReimbursedExpenseLine(string Description);\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in read model 'ReimbursedExpenses', which holds only 'ReimbursedExpenseReadModel.cs', 'ReimbursedExpenseReadModelKey.cs' and 'IReimbursedExpenseReadModelReader.cs'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A read model folder missing its Projections folder reports nothing: the folder exists only when it holds a projection.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact]
    public void ReadModelFolderMissingProjectionsReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var plural = ModuleFolder(temp.Path, "Spending", "ReadModels", "ReimbursedExpenses");
        Directory.CreateDirectory(plural);
        File.WriteAllText(Path.Combine(plural, "ReimbursedExpenseReadModel.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses;\n\npublic sealed record ReimbursedExpenseReadModel(Guid ExpenseId);\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A Models folder under a read model reports that the read model holds only Projections.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact]
    public void ReadModelModelsFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var plural = ModuleFolder(temp.Path, "Spending", "ReadModels", "ReimbursedExpenses");
        Directory.CreateDirectory(plural);
        File.WriteAllText(Path.Combine(plural, "ReimbursedExpenseReadModel.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses;\n\npublic sealed record ReimbursedExpenseReadModel(Guid ExpenseId);\n");
        var models = Path.Combine(plural, "Models");
        Directory.CreateDirectory(models);

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(models, finding.Path);
        Assert.Contains("holds only 'Projections/'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A projection file that names no projection suffix reports the Projections home.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact]
    public void ProjectionFileWithoutProjectionSuffixReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var plural = ModuleFolder(temp.Path, "Spending", "ReadModels", "ReimbursedExpenses");
        Directory.CreateDirectory(plural);
        File.WriteAllText(Path.Combine(plural, "ReimbursedExpenseReadModel.cs"), "namespace Library.Spending.ReadModels.ReimbursedExpenses;\n\npublic sealed record ReimbursedExpenseReadModel(Guid ExpenseId);\n");
        var projections = Path.Combine(plural, "Projections");
        Directory.CreateDirectory(projections);
        var file = Path.Combine(projections, "ReimbursedExpenseOnExpenseReimbursedHandler.cs");
        File.WriteAllText(file, "namespace Library.Spending.ReadModels.ReimbursedExpenses.Projections;\n\npublic sealed class ReimbursedExpenseOnExpenseReimbursedHandler\n{\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("holds only '*Projection.cs' files", finding.Message, StringComparison.Ordinal);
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

    /// <summary>A model with the single modules project and the declared spending module with its reimbursed expense read model.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel SpendingModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));
        model.Records.Add(Rec("read-model", "read-model/spending.reimbursed-expense", "spending", "", """{"summary": "A reimbursed expense."}""", root));

        return model;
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
