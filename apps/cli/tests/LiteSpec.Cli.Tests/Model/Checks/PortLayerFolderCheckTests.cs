using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the Ports closed set: each port keeps its interface with the transitively named types in Models, a port exception beside its interface reports drift, no nested record in Models, and no Entity Framework reference under Ports.</summary>
public sealed class PortLayerFolderCheckTests
{
    /// <summary>A port with its interface, the named result and the part the result names reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void PortWithTransitiveModelsReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var port = ModuleFolder(temp.Path, "Spending", "Ports", "ReceiptPdfRenderer");
        Directory.CreateDirectory(port);
        File.WriteAllText(Path.Combine(port, "IReceiptPdfRenderer.generated.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer;\n\npublic interface IReceiptPdfRenderer\n{\n    RenderedReceipt Render(RenderOrder order);\n}\n");
        var models = Path.Combine(port, "Models");
        Directory.CreateDirectory(models);
        File.WriteAllText(Path.Combine(models, "RenderOrder.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed record RenderOrder(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(models, "RenderedReceipt.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed record RenderedReceipt(RenderedPage Page);\n");
        File.WriteAllText(Path.Combine(models, "RenderedPage.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed record RenderedPage(RenderedSheet Sheet);\n");
        File.WriteAllText(Path.Combine(models, "RenderedSheet.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed record RenderedSheet(byte[] Bytes);\n");
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Infrastructure", "ReceiptPdfRenderer"));

        Assert.Empty(Run(model));
    }

    /// <summary>A record nested in a port Models type reports the Models home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void NestedRecordInPortModelsReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var port = ModuleFolder(temp.Path, "Spending", "Ports", "ReceiptPdfRenderer");
        Directory.CreateDirectory(port);
        File.WriteAllText(Path.Combine(port, "IReceiptPdfRenderer.generated.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer;\n\npublic interface IReceiptPdfRenderer\n{\n    RenderedReceipt Render(RenderOrder order);\n}\n");
        var models = Path.Combine(port, "Models");
        Directory.CreateDirectory(models);
        File.WriteAllText(Path.Combine(models, "RenderOrder.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed record RenderOrder(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(models, "RenderedReceipt.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed record RenderedReceipt\n{\n    public sealed record NestedPage(byte[] Bytes);\n}\n");
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Infrastructure", "ReceiptPdfRenderer"));

        var finding = Assert.Single(Run(model), found => found.Message.Contains("is nested; its record moves into 'Models/' under its port name.", StringComparison.Ordinal));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Null(finding.Subject);
    }

    /// <summary>A port exception beside its port interface reports that the port root holds only its generated interface file.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void PortExceptionBesideInterfaceReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var port = ModuleFolder(temp.Path, "Spending", "Ports", "ReceiptPdfRenderer");
        Directory.CreateDirectory(port);
        File.WriteAllText(Path.Combine(port, "IReceiptPdfRenderer.generated.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer;\n\npublic interface IReceiptPdfRenderer\n{\n    RenderedReceipt Render(RenderOrder order);\n}\n");
        File.WriteAllText(Path.Combine(port, "ReceiptPdfRendererPortException.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer;\n\npublic sealed class ReceiptPdfRendererPortException : Exception\n{\n}\n");
        var models = Path.Combine(port, "Models");
        Directory.CreateDirectory(models);
        File.WriteAllText(Path.Combine(models, "RenderOrder.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed record RenderOrder(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(models, "RenderedReceipt.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed record RenderedReceipt(byte[] Bytes);\n");
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Infrastructure", "ReceiptPdfRenderer"));

        var finding = Assert.Single(Run(model));

        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("no '*PortException.cs' file sits at the port root", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An Entity Framework reference under a port reports the adapter it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void FrameworkReferenceUnderPortReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var port = ModuleFolder(temp.Path, "Spending", "Ports", "ReceiptPdfRenderer");
        Directory.CreateDirectory(port);
        File.WriteAllText(Path.Combine(port, "IReceiptPdfRenderer.generated.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer;\n\npublic interface IReceiptPdfRenderer\n{\n    RenderedReceipt Render(RenderOrder order);\n}\n");
        var models = Path.Combine(port, "Models");
        Directory.CreateDirectory(models);
        File.WriteAllText(Path.Combine(models, "RenderOrder.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed record RenderOrder(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(models, "RenderedReceipt.cs"), "namespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed record RenderedReceipt(byte[] Bytes);\n");
        File.WriteAllText(Path.Combine(models, "ReceiptPdfRendererReader.cs"), "using Microsoft.EntityFrameworkCore;\n\nnamespace Library.Spending.Ports.ReceiptPdfRenderer.Models;\n\npublic sealed class ReceiptPdfRendererReader\n{\n    public DbSet<RenderedReceipt> Receipts { get; set; }\n}\n");
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Infrastructure", "ReceiptPdfRenderer"));

        var finding = Assert.Single(Run(model), found => found.Message.Contains("references Entity Framework under a port", StringComparison.Ordinal));
        Assert.Equal("code-placement-drift", finding.Code);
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

    /// <summary>A model with the single modules project and the declared spending module.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel SpendingModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));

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
