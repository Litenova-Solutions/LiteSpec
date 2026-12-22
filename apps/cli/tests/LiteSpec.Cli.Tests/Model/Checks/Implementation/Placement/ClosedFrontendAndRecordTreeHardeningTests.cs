using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Checks.Proof;
using LiteSpec.Cli.Model.Checks.RecordShape;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks.Implementation.Placement;

/// <summary>Proves the closed frontend screen, route and lib folder checks and the record tree stray-file checks.</summary>
public sealed class ClosedFrontendAndRecordTreeHardeningTests
{
    /// <summary>A lib/screens folder naming no declared screen reports placement drift.</summary>
    [Fact]
    public void UnmatchedLibScreensFolderReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path, Screen(temp.Path, "screen/web.loan-list", "/loans"));
        WriteSource(FrontendFile(temp.Path, "src", "lib", "screens", "loan-list", "queries.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "src", "lib", "screens", "unknown-screen", "queries.ts"), "export {};\n");

        var drift = ClosedFindings(model, "code-placement-drift");

        Assert.Contains(drift, finding => finding.Message.Contains("names no declared screen", StringComparison.Ordinal)
            && finding.Path.EndsWith("unknown-screen", StringComparison.Ordinal));
        Assert.DoesNotContain(drift, finding => finding.Message.Contains("names no declared screen", StringComparison.Ordinal)
            && finding.Path.EndsWith("loan-list", StringComparison.Ordinal));
    }

    /// <summary>A lib/screens folder backing a dev gallery route reports nothing even when no screen declares it.</summary>
    [Fact]
    public void DevGalleryLibScreensFolderPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path, Screen(temp.Path, "screen/web.loan-list", "/loans"));
        WriteSource(FrontendFile(temp.Path, "src", "lib", "screens", "button-gallery", "queries.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "src", "routes", "dev", "button-gallery", "+page.svelte"), "<div></div>\n");

        var drift = ClosedFindings(model, "code-placement-drift");

        Assert.DoesNotContain(drift, finding => finding.Message.Contains("names no declared screen", StringComparison.Ordinal));
    }

    /// <summary>A route folder holding a page whose route no declared screen carries reports route-undeclared.</summary>
    [Fact]
    public void UnmatchedRouteFolderReportsRouteUndeclared()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path, Screen(temp.Path, "screen/web.loan-list", "/loans/{loanId}"));
        WriteSource(FrontendFile(temp.Path, "src", "routes", "loans", "[loanId]", "+page.svelte"), "<div></div>\n");
        WriteSource(FrontendFile(temp.Path, "src", "routes", "scratch", "+page.svelte"), "<div></div>\n");

        var findings = ClosedFindings(model, "route-undeclared");

        var finding = Assert.Single(findings);
        Assert.Contains("scratch", finding.Path, StringComparison.Ordinal);
        Assert.Contains("'/scratch'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A declared route folder, a parameter route folder and a dev gallery route folder report nothing.</summary>
    [Fact]
    public void MatchedAndDevRouteFoldersPass()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(
            temp.Path,
            Screen(temp.Path, "screen/web.home", "/"),
            Screen(temp.Path, "screen/web.loan-list", "/loans"),
            Screen(temp.Path, "screen/web.loan-detail", "/loans/{loanId}"));
        WriteSource(FrontendFile(temp.Path, "src", "routes", "+page.svelte"), "<div></div>\n");
        WriteSource(FrontendFile(temp.Path, "src", "routes", "loans", "+page.svelte"), "<div></div>\n");
        WriteSource(FrontendFile(temp.Path, "src", "routes", "loans", "[loanId]", "+page.svelte"), "<div></div>\n");
        WriteSource(FrontendFile(temp.Path, "src", "routes", "dev", "button-gallery", "+page.svelte"), "<div></div>\n");

        Assert.Empty(ClosedFindings(model, "route-undeclared"));
    }

    /// <summary>A stray folder directly in src/lib reports placement drift.</summary>
    [Fact]
    public void StrayLibFolderReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "scratch", "notes.ts"), "export {};\n");

        var drift = ClosedFindings(model, "code-placement-drift");

        Assert.Contains(drift, finding => finding.Message.Contains("sits directly in 'src/lib/'", StringComparison.Ordinal)
            && finding.Path.EndsWith("scratch", StringComparison.Ordinal));
    }

    /// <summary>The configured generated client folder directly in src/lib reports nothing.</summary>
    [Fact]
    public void GeneratedClientLibFolderPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path, clientGenerated: "apps/web/src/lib/api/generated");
        WriteSource(FrontendFile(temp.Path, "src", "lib", "api", "generated", "client.ts"), "export {};\n");

        var drift = ClosedFindings(model, "code-placement-drift");

        Assert.DoesNotContain(drift, finding => finding.Message.Contains("sits directly in 'src/lib/'", StringComparison.Ordinal));
    }

    /// <summary>A loose file directly in src/lib reports placement drift while the class-name helper reports nothing.</summary>
    [Fact]
    public void LooseLibFileReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "utils.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "src", "lib", "notes.ts"), "export {};\n");

        var drift = ClosedFindings(model, "code-placement-drift");

        Assert.Contains(drift, finding => finding.Message.Contains("sits directly in 'src/lib/'", StringComparison.Ordinal)
            && finding.Path.EndsWith("notes.ts", StringComparison.Ordinal));
        Assert.DoesNotContain(drift, finding => finding.Path.EndsWith("utils.ts", StringComparison.Ordinal));
    }

    /// <summary>A loose file directly in the frontend modules root reports placement drift.</summary>
    [Fact]
    public void LooseFileInModulesRootReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "modules", "notes.ts"), "export {};\n");

        var drift = ClosedFindings(model, "code-placement-drift");

        Assert.Contains(drift, finding => finding.Message.Contains("sits directly in 'src/lib/modules/'", StringComparison.Ordinal));
    }

    /// <summary>A loose file directly in a frontend module folder reports placement drift while the entry point and its re-exports report nothing.</summary>
    [Fact]
    public void LooseFileInModuleFolderReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(
            FrontendFile(temp.Path, "src", "lib", "modules", "spending", "index.ts"),
            "export { SignInRequiredError } from \"./sign-in-required.ts\";\n");
        WriteSource(FrontendFile(temp.Path, "src", "lib", "modules", "spending", "sign-in-required.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "src", "lib", "modules", "spending", "notes.ts"), "export {};\n");

        var drift = ClosedFindings(model, "code-placement-drift");

        Assert.Contains(drift, finding => finding.Message.Contains("sits directly in module 'spending'", StringComparison.Ordinal)
            && finding.Path.EndsWith("notes.ts", StringComparison.Ordinal));
        Assert.DoesNotContain(drift, finding => finding.Path.EndsWith("sign-in-required.ts", StringComparison.Ordinal));
        Assert.DoesNotContain(drift, finding => finding.Path.EndsWith("index.ts", StringComparison.Ordinal)
            && finding.Message.Contains("sits directly in module", StringComparison.Ordinal));
    }

    /// <summary>A loose file directly in a frontend aggregate folder reports placement drift.</summary>
    [Fact]
    public void LooseFileInAggregateFolderReports()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "modules", "spending", "loans", "notes.ts"), "export {};\n");

        var drift = ClosedFindings(model, "code-placement-drift");

        Assert.Contains(drift, finding => finding.Message.Contains("sits directly in aggregate 'loans'", StringComparison.Ordinal));
    }

    /// <summary>Stray text, image and yml files in the behavior layer report placement findings while records, explanations and generated files report nothing.</summary>
    [Fact]
    public void StrayFilesInBehaviorReport()
    {
        using var temp = TestCli.Temp("checks");
        WriteSource(Path.Combine(temp.Path, ".litespec", "behavior", "notes.txt"), "notes\n");
        WriteSource(Path.Combine(temp.Path, ".litespec", "behavior", "screen.png"), "png\n");
        WriteSource(Path.Combine(temp.Path, ".litespec", "behavior", "draft.yml"), "title: Draft\n");
        WriteSource(Path.Combine(temp.Path, ".litespec", "behavior", "readme.md"), "# Readme\n");
        WriteSource(Path.Combine(temp.Path, ".litespec", "model", "cache.json"), "{}\n");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var findings = FolderFindings(model);

        Assert.Contains(findings, finding => finding.Path.EndsWith("notes.txt", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Path.EndsWith("screen.png", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Path.EndsWith("draft.yml", StringComparison.Ordinal)
            && finding.Message.Contains("rename '.yml' to '.yaml'", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Path.EndsWith("readme.md", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Path.EndsWith("cache.json", StringComparison.Ordinal));
    }

    /// <summary>Stray files in the conventions and implementation document folders report placement findings.</summary>
    [Fact]
    public void StrayFilesInDocumentFoldersReport()
    {
        using var temp = TestCli.Temp("checks");
        WriteSource(Path.Combine(temp.Path, ".litespec", "governance", "conventions", "draft.txt"), "notes\n");
        WriteSource(Path.Combine(temp.Path, ".litespec", "implementation", "guides", "screen.png"), "png\n");
        WriteSource(Path.Combine(temp.Path, ".litespec", "implementation", "guides", "setup.md"), "# Setup\n");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var findings = FolderFindings(model);

        Assert.Contains(findings, finding => finding.Path.EndsWith("draft.txt", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Path.EndsWith("screen.png", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Path.EndsWith("setup.md", StringComparison.Ordinal));
    }

    /// <summary>An empty record folder reports a placement finding while a populated sibling record folder reports nothing.</summary>
    [Fact]
    public void EmptyRecordFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        WriteSource(Path.Combine(temp.Path, ".litespec", "intent", "goals", "focus", "focus.yaml"), "type: goal\n");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "intent", "goals", "stale-goal"));
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var findings = FolderFindings(model);

        Assert.Contains(findings, finding => finding.Path.EndsWith("stale-goal", StringComparison.Ordinal)
            && finding.Message.Contains("holds no files", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Path.EndsWith("focus", StringComparison.Ordinal)
            && finding.Message.Contains("holds no files", StringComparison.Ordinal));
    }

    /// <summary>A stray file directly in the withheld folder reports a placement finding while files in its project folder report nothing.</summary>
    [Fact]
    public void StrayWithheldFileReports()
    {
        using var temp = TestCli.Temp("checks");
        WriteSource(Path.Combine(temp.Path, ".litespec", "proof", "withheld", "notes.txt"), "notes\n");
        WriteSource(Path.Combine(temp.Path, ".litespec", "proof", "withheld", "proof.cs"), "class Proof;\n");
        WriteSource(Path.Combine(temp.Path, ".litespec", "proof", "withheld", "Demo.Tests", "notes.txt"), "notes\n");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        var findings = new List<Finding>();
        WithheldProofChecks.Run(model, findings);

        Assert.Contains(findings, finding => finding.Code == "record-placement-invalid"
            && finding.Path.EndsWith("withheld" + Path.DirectorySeparatorChar + "notes.txt", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Code == "record-placement-invalid"
            && finding.Path.Contains("Demo.Tests", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Code == "record-placement-invalid"
            && finding.Path.EndsWith("proof.cs", StringComparison.Ordinal));
    }

    /// <summary>Runs the closed folder check and keeps the findings of one code.</summary>
    /// <param name="model">The project model to check.</param>
    /// <param name="code">The finding code to keep.</param>
    /// <returns>The findings of the code.</returns>
    static List<Finding> ClosedFindings(ProjectModel model, string code)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == code).ToList();
    }

    /// <summary>Runs the folder checks and keeps the record placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The record placement findings.</returns>
    static List<Finding> FolderFindings(ProjectModel model)
    {
        var findings = new List<Finding>();
        FolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "record-placement-invalid").ToList();
    }

    /// <summary>A model with the web frontend, the spending module and the given records.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="records">The records the model holds beside the module.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel FrontendModel(string root, params Record[] records) =>
        FrontendModelCore(root, null, records);

    /// <summary>A model with the web frontend declaring a generated client folder, the spending module and the given records.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="clientGenerated">The generated client folder the frontend declares.</param>
    /// <param name="records">The records the model holds beside the module.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel FrontendModel(string root, string clientGenerated, params Record[] records) =>
        FrontendModelCore(root, clientGenerated, records);

    /// <summary>A model with the web frontend, the spending module and the given records.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="clientGenerated">The generated client folder the frontend declares, or null when it declares none.</param>
    /// <param name="records">The records the model holds beside the module.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel FrontendModelCore(string root, string? clientGenerated, Record[] records)
    {
        var client = clientGenerated is null
            ? ""
            : ", \"client\": {\"contract\": \"apps/web/openapi.json\", \"generated\": \"" + clientGenerated + "\"}";

        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"demo-team\"], \"marks\": \"xml\", \"frontends\": [{\"name\": \"web\", \"path\": \"apps/web\", \"platform\": \"svelte\"" + client + "}], \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\"}}}");
        var model = TestModel.Model(
            ConsumerConfig.Load(root),
            [Module(root), .. records]);

        return model;
    }

    /// <summary>The spending module record.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The module record.</returns>
    static Record Module(string root) =>
        TestModel.Record(
            "module",
            "module/spending",
            Path.Combine(root, ".litespec", "behavior", "modules", "spending", "module.yaml"),
            """{"summary": "Spending tracks employee expenses."}""");

    /// <summary>One screen record with its route.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="id">The screen identifier.</param>
    /// <param name="route">The route the screen carries.</param>
    /// <returns>The screen record.</returns>
    static Record Screen(string root, string id, string route) =>
        TestModel.Record(
            "screen",
            id,
            Path.Combine(root, ".litespec", "behavior", "entry-points", "web", "screens", id, "screen.yaml"),
            "{\"route\": \"" + route + "\"}");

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

    /// <summary>Writes one file with the text as given, creating its folder.</summary>
    /// <param name="file">The full path of the file to write.</param>
    /// <param name="text">The file contents.</param>
    static void WriteSource(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
