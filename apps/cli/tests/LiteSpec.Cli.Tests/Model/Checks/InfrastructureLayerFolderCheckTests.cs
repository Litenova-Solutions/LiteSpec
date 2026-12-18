using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the Infrastructure closed set: Persistence keeps its aggregates with Settings and ReadModelMappings, no read model mapping sits outside ReadModelMappings, no Parts folder sits under an adapter, and each Pipeline protocol keeps its Models.</summary>
public sealed class InfrastructureLayerFolderCheckTests
{
    /// <summary>A Persistence folder with an aggregate, Settings and ReadModelMappings, and a Pipeline protocol with Models, reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void PersistenceAndPipelineHomesReportNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var persistence = ModuleFolder(temp.Path, "Spending", "Infrastructure", "Persistence");
        Directory.CreateDirectory(persistence);
        File.WriteAllText(Path.Combine(persistence, "SpendingStoreConfiguration.cs"), "namespace Library.Spending.Infrastructure.Persistence;\n\npublic sealed class SpendingStoreConfiguration\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(persistence, "Expenses"));
        var settings = Path.Combine(persistence, "Settings");
        Directory.CreateDirectory(settings);
        File.WriteAllText(Path.Combine(settings, "ReceiptThresholdSettings.cs"), "namespace Library.Spending.Infrastructure.Persistence.Settings;\n\npublic sealed record ReceiptThresholdSettings(decimal Limit);\n");
        File.WriteAllText(Path.Combine(persistence, "SpendingModelConfiguration.cs"), "namespace Library.Spending.Infrastructure.Persistence;\n\npublic sealed class SpendingModelConfiguration\n{\n}\n");
        File.WriteAllText(Path.Combine(persistence, "SpendingPersistenceRegistry.generated.cs"), "namespace Library.Spending.Infrastructure.Persistence;\n\ninternal static class SpendingPersistenceRegistry\n{\n}\n");
        var readModels = Path.Combine(persistence, "ReadModelMappings", "ReimbursedExpenses");
        Directory.CreateDirectory(readModels);
        File.WriteAllText(Path.Combine(readModels, "ReimbursedExpenseReadModelConfiguration.cs"), "namespace Library.Spending.Infrastructure.Persistence.ReadModelMappings.ReimbursedExpenses;\n\npublic sealed class ReimbursedExpenseReadModelConfiguration\n{\n}\n");
        File.WriteAllText(Path.Combine(readModels, "ReimbursedExpenseConfiguration.generated.cs"), "namespace Library.Spending.Infrastructure.Persistence.ReadModelMappings.ReimbursedExpenses;\n\ninternal sealed partial class ReimbursedExpenseConfiguration\n{\n}\n");
        var pipeline = ModuleFolder(temp.Path, "Spending", "Infrastructure", "Pipeline", "Http");
        Directory.CreateDirectory(pipeline);
        File.WriteAllText(Path.Combine(pipeline, "ReceiptHttpPiece.cs"), "namespace Library.Spending.Infrastructure.Pipeline.Http;\n\npublic sealed class ReceiptHttpPiece\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(pipeline, "Models"));

        Assert.Empty(Run(model));
    }

    /// <summary>A read model mapping outside Persistence ReadModelMappings reports its ReadModelMappings home.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void ReadModelMappingOutsideReadModelMappingsReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var persistence = ModuleFolder(temp.Path, "Spending", "Infrastructure", "Persistence");
        Directory.CreateDirectory(persistence);
        File.WriteAllText(Path.Combine(persistence, "SpendingStoreConfiguration.cs"), "namespace Library.Spending.Infrastructure.Persistence;\n\npublic sealed class SpendingStoreConfiguration\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(persistence, "Expenses"));
        Directory.CreateDirectory(Path.Combine(persistence, "ReadModelMappings", "ReimbursedExpenses"));
        File.WriteAllText(Path.Combine(persistence, "Expenses", "ReimbursedExpenseConfiguration.cs"), "using Microsoft.EntityFrameworkCore;\nusing Microsoft.EntityFrameworkCore.Metadata.Builders;\n\nnamespace Library.Spending.Infrastructure.Persistence.Expenses;\n\npublic sealed class ReimbursedExpenseConfiguration : IEntityTypeConfiguration<ReimbursedExpense>\n{\n    public void Configure(EntityTypeBuilder<ReimbursedExpense> builder)\n    {\n    }\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("configures the read model 'ReimbursedExpenses' outside 'Persistence/ReadModelMappings/ReimbursedExpenses/'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A Parts folder under an adapter reports the ban on Parts folders.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void PersistenceMappingInAdapterPartsReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var receiptPort = ModuleFolder(temp.Path, "Spending", "Ports", "ReceiptPdfRenderer");
        Directory.CreateDirectory(receiptPort);
        File.WriteAllText(Path.Combine(receiptPort, "IReceiptPdfRenderer.generated.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer;\n\npublic interface IReceiptPdfRenderer\n{\n}\n");
        var receiptAdapter = ModuleFolder(temp.Path, "Spending", "Infrastructure", "ReceiptPdfRenderer");
        Directory.CreateDirectory(receiptAdapter);
        File.WriteAllText(Path.Combine(receiptAdapter, "ReceiptPdfAdapter.cs"), "namespace Library.Spending.Infrastructure.ReceiptPdfRenderer;\n\npublic sealed class ReceiptPdfAdapter\n{\n    private readonly Parts.ReceiptStore store;\n}\n");
        var parts = Path.Combine(receiptAdapter, "Parts");
        Directory.CreateDirectory(parts);
        File.WriteAllText(Path.Combine(parts, "ReceiptStore.cs"), "using Microsoft.EntityFrameworkCore;\n\nnamespace Library.Spending.Infrastructure.ReceiptPdfRenderer.Parts;\n\npublic sealed class ReceiptStore : DbContext\n{\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("is a 'Parts/' folder", finding.Message, StringComparison.Ordinal);
        Assert.Contains("without 'Parts/'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A retired Contribution suffix in Persistence reports the Configuration home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void RetiredContributionSuffixInPersistenceReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var persistence = ModuleFolder(temp.Path, "Spending", "Infrastructure", "Persistence");
        Directory.CreateDirectory(persistence);
        File.WriteAllText(Path.Combine(persistence, "SpendingStoreContribution.cs"), "namespace Library.Spending.Infrastructure.Persistence;\n\npublic sealed class SpendingStoreContribution\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(persistence, "Expenses"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("retired 'Contribution' suffix", finding.Message, StringComparison.Ordinal);
        Assert.Contains("ModelConfiguration.cs", finding.Message, StringComparison.Ordinal);
        Assert.Contains("StoreConfiguration.cs", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>An event handler under Persistence ReadModelMappings reports the Projections home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void EventHandlerUnderPersistenceReadModelMappingsReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var persistence = ModuleFolder(temp.Path, "Spending", "Infrastructure", "Persistence");
        Directory.CreateDirectory(persistence);
        File.WriteAllText(Path.Combine(persistence, "SpendingStoreConfiguration.cs"), "namespace Library.Spending.Infrastructure.Persistence;\n\npublic sealed class SpendingStoreConfiguration\n{\n}\n");
        File.WriteAllText(Path.Combine(persistence, "SpendingModelConfiguration.cs"), "namespace Library.Spending.Infrastructure.Persistence;\n\npublic sealed class SpendingModelConfiguration\n{\n}\n");
        File.WriteAllText(Path.Combine(persistence, "SpendingPersistenceRegistry.generated.cs"), "namespace Library.Spending.Infrastructure.Persistence;\n\ninternal static class SpendingPersistenceRegistry\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(persistence, "Expenses"));
        var readModel = Path.Combine(persistence, "ReadModelMappings", "ReimbursedExpenses");
        Directory.CreateDirectory(readModel);
        File.WriteAllText(Path.Combine(readModel, "UpdateBalancesOnEntryPostedHandler.cs"), "namespace Library.Spending.Infrastructure.Persistence.ReadModelMappings.ReimbursedExpenses;\n\npublic sealed class UpdateBalancesOnEntryPostedHandler\n{\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("is an event handler under 'Persistence/ReadModelMappings/'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Projections/", finding.Message, StringComparison.Ordinal);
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

    /// <summary>A model with the single modules project and the declared spending module, expense aggregate and reimbursed expense read model.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel SpendingModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));
        model.Records.Add(Rec("aggregate", "aggregate/spending.expense", "spending", "aggregates/expenses", """{"summary": "An employee expense."}""", root));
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
