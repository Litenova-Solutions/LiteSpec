using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the closed host and product component interiors: a subfolder inside a declared host folder reports drift while flat capability folders pass, a <c>wwwroot/</c> subfolder passes, a subfolder inside a product feature folder reports drift, a product feature folder outside kebab case reports drift, and a loose product file beside a kebab-case feature folder passes.</summary>
public sealed class ClosedFolderCheckTests
{
    /// <summary>A subfolder inside a WebApi host Composition folder reports that the host folder holds files only.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void SubfolderInsideWebApiHostFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-folder");
        var model = HostModel(temp.Path);
        var host = HostFolder(temp.Path, "Library.WebApi");
        Directory.CreateDirectory(host);
        File.WriteAllText(Path.Combine(host, "Program.cs"), "namespace Library.WebApi;\n\ninternal static class Program\n{\n}\n");
        var nested = Path.Combine(host, "Composition", "Nested");
        Directory.CreateDirectory(nested);

        var finding = Assert.Single(Run(model), found => found.Path == nested);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in host folder 'Composition', which holds files only.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A subfolder inside a Worker host Startup folder reports that the host folder holds files only.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void SubfolderInsideWorkerHostFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-folder");
        var model = HostModel(temp.Path);
        var host = HostFolder(temp.Path, "Library.Worker");
        Directory.CreateDirectory(host);
        File.WriteAllText(Path.Combine(host, "Program.cs"), "namespace Library.Worker;\n\ninternal static class Program\n{\n}\n");
        var nested = Path.Combine(host, "Startup", "Scratch");
        Directory.CreateDirectory(nested);

        var finding = Assert.Single(Run(model), found => found.Path == nested);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in host folder 'Startup', which holds files only.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>Flat declared host capability folders, each holding its files directly, report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void FlatHostCapabilityFoldersPass()
    {
        using var temp = TestCli.Temp("closed-folder");
        var model = HostModel(temp.Path);
        var host = HostFolder(temp.Path, "Library.WebApi");
        Directory.CreateDirectory(host);
        File.WriteAllText(Path.Combine(host, "Program.cs"), "namespace Library.WebApi;\n\ninternal static class Program\n{\n}\n");

        foreach (var folder in new[] { "Development", "Startup", "Middleware", "Endpoints", "Auth", "Mcp", "Http" })
        {
            var capability = Path.Combine(host, folder);
            Directory.CreateDirectory(capability);
            File.WriteAllText(Path.Combine(capability, folder + "Registration.cs"), "namespace Library.WebApi." + folder + ";\n\ninternal static class " + folder + "Registration\n{\n}\n");
        }

        Assert.DoesNotContain(Run(model), found => found.Path.StartsWith(host, StringComparison.Ordinal));
    }

    /// <summary>A subfolder inside a WebApi host <c>wwwroot/</c> static assets folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void SubfolderInsideWwwrootPasses()
    {
        using var temp = TestCli.Temp("closed-folder");
        var model = HostModel(temp.Path);
        var host = HostFolder(temp.Path, "Library.WebApi");
        Directory.CreateDirectory(host);
        File.WriteAllText(Path.Combine(host, "Program.cs"), "namespace Library.WebApi;\n\ninternal static class Program\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(host, "wwwroot", "images"));

        Assert.DoesNotContain(Run(model), found => found.Path.StartsWith(host, StringComparison.Ordinal));
    }

    /// <summary>A subfolder inside a product feature folder reports that the feature folder holds files only.</summary>
    /// <proves>litespec/packs/svelte/structure#use-the-frontend-application-tree</proves>
    [Fact]
    public void NestedSubfolderInsideProductFeatureFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-folder");
        var model = FrontendModel(temp.Path);
        var nested = FrontendFolder(temp.Path, "src", "lib", "components", "product", "expense-row", "detail");
        Directory.CreateDirectory(nested);

        var finding = Assert.Single(Run(model), found => found.Path == nested);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in feature folder 'expense-row', which holds files only.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A product feature folder outside kebab case reports the kebab-case spelling.</summary>
    /// <proves>litespec/packs/svelte/structure#use-the-frontend-application-tree</proves>
    [Fact]
    public void NonKebabProductFeatureFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-folder");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "components", "product", "ExpenseRow", "expense-row.svelte"), "<div></div>\n");

        var folder = FrontendFolder(temp.Path, "src", "lib", "components", "product", "ExpenseRow");
        var finding = Assert.Single(Run(model), found => found.Path == folder);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in 'lib/components/product/', which holds only kebab-case feature folders; spell it 'expense-row'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A loose product file beside a kebab-case feature folder holding its file directly reports nothing.</summary>
    /// <proves>litespec/packs/svelte/structure#use-the-frontend-application-tree</proves>
    [Fact]
    public void LooseProductFileAndKebabFeatureFolderPass()
    {
        using var temp = TestCli.Temp("closed-folder");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "components", "product", "check-in-state.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "src", "lib", "components", "product", "expense-row", "expense-row.svelte"), "<div></div>\n");

        Assert.Empty(Run(model));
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

    /// <summary>A model with the WebApi and Worker host roots and the declared spending module.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel HostModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\", \"webapi\": \"apps/api/src/Library.WebApi\", \"worker\": \"apps/api/src/Library.Worker\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));

        return model;
    }

    /// <summary>A model with the web frontend and the spending module.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel FrontendModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"frontends\": [{\"name\": \"web\", \"path\": \"apps/web\", \"platform\": \"svelte\"}], \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));

        return model;
    }

    /// <summary>One host folder under the hosts root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="host">The host project folder name.</param>
    /// <param name="segments">The path segments under the host folder.</param>
    /// <returns>The full path to the folder.</returns>
    static string HostFolder(string root, string host, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", host };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>One folder under the web frontend.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the frontend root.</param>
    /// <returns>The full path to the folder.</returns>
    static string FrontendFolder(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "web" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>One file under the web frontend.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the frontend root.</param>
    /// <returns>The full path to the file.</returns>
    static string FrontendFile(string root, params string[] segments) => FrontendFolder(root, segments);

    /// <summary>Writes one source file with the text as given.</summary>
    /// <param name="file">The full path of the file to write.</param>
    /// <param name="text">The file contents.</param>
    static void WriteSource(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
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
