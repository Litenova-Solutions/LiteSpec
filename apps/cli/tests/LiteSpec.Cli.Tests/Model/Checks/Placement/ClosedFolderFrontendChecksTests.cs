using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks.Placement;

/// <summary>Proves that a frontend TypeScript or Svelte file outside <c>src/</c> reports drift only when no ESLint flat-config <c>files</c> glob covers it, and that the tests folder and root tool config files report nothing.</summary>
public sealed class ClosedFolderFrontendChecksTests
{
    /// <summary>Files covered by declared lint globs for the tests folder, root config files and the packages folder report nothing.</summary>
    [Fact]
    public void FilesCoveredByEslintConfigGlobsPass()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(
            FrontendFile(temp.Path, "eslint.config.js"),
            "export default [{ files: [\"src/**/*.ts\", \"src/**/*.svelte\", \"tests/**\", \"*.config.*\", \"packages/api/**\"] }];\n");
        WriteSource(FrontendFile(temp.Path, "tests", "e2e", "check-in.spec.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "packages", "api", "src", "client.gen.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "packages", "api", "src", "widget.svelte"), "<div></div>\n");
        WriteSource(FrontendFile(temp.Path, "svelte.config.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "vite.config.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "playwright.config.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "vitest.config.ts"), "export {};\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>A packages file covered by a brace-alternate lint glob reports nothing.</summary>
    [Fact]
    public void FileCoveredByBraceAlternateGlobPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(
            FrontendFile(temp.Path, "eslint.config.js"),
            "export default [{ files: [\"packages/**/*.{ts,svelte}\"] }];\n");
        WriteSource(FrontendFile(temp.Path, "packages", "api", "src", "client.gen.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "packages", "api", "src", "widget.svelte"), "<div></div>\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>Root tool config files and a tests folder file report nothing with no ESLint config at all.</summary>
    [Fact]
    public void RootConfigAndTestsFilesPassWithoutEslintConfig()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "svelte.config.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "vite.config.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "playwright.config.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "vitest.config.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "tests", "unit", "example.test.ts"), "export {};\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>A file outside every declared lint glob reports drift, and a packages file reports drift when the config declares no packages glob.</summary>
    [Fact]
    public void FileOutsideEveryLintGlobReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(
            FrontendFile(temp.Path, "eslint.config.js"),
            "export default [{ files: [\"src/**/*.ts\", \"tests/**\"] }];\n");
        WriteSource(FrontendFile(temp.Path, "misc", "notes.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "packages", "api", "src", "client.gen.ts"), "export {};\n");

        var drift = ClosedDrift(model);
        Assert.Contains(drift, finding => finding.Message.Contains("File 'apps/web/misc/notes.ts' sits outside 'src/' and outside every ESLint flat-config 'files' glob", StringComparison.Ordinal));
        Assert.Contains(drift, finding => finding.Message.Contains("File 'apps/web/packages/api/src/client.gen.ts' sits outside 'src/' and outside every ESLint flat-config 'files' glob", StringComparison.Ordinal));
    }

    /// <summary>Runs the closed folder check and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> ClosedDrift(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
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

    /// <summary>One file under the web frontend.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the frontend root.</param>
    /// <returns>The full path to the file.</returns>
    static string FrontendFile(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "web" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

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
