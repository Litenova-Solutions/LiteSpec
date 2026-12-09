using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Ui;

/// <summary>
/// A throwaway UI consumer built from the tracked templates. Each test creates its own instance
/// in its own temporary folder because tests run in parallel.
/// </summary>
sealed class UiFixture : IDisposable
{
    /// <summary>The default application route case file.</summary>
    public const string DefaultAppCase = "<h1>Orders</h1>\n";

    /// <summary>The route suite stub that visits every discovered route.</summary>
    public const string RouteSuiteSource = "import { test } from \"@playwright/test\";\n\ntest(\"every route passes the route suite checks\", async () => {});\n";

    static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    readonly TempFolder temp;

    UiFixture(TempFolder temp)
    {
        this.temp = temp;
    }

    /// <summary>Gets the consumer root.</summary>
    public string Root => temp.Path;

    /// <summary>Gets the shared package root.</summary>
    public string PackageRoot => Join("packages/ui");

    /// <summary>Gets the application route case file.</summary>
    public string AppCase => Join("apps/web/src/routes/+page.svelte");

    /// <summary>Gets the route suite specification.</summary>
    public string SuiteFile => Join("apps/web/tests/routes/every-route.spec.ts");

    /// <summary>Gets the consumer project file.</summary>
    public string ProjectFile => Join(".litespec/project.yaml");

    /// <summary>Builds a fresh fixture from the tracked templates.</summary>
    /// <returns>The fresh fixture.</returns>
    public static UiFixture Create()
    {
        var fixture = new UiFixture(TestCli.Temp("ui"));
        fixture.Build();
        return fixture;
    }

    /// <summary>Reads a JSON file.</summary>
    /// <param name="file">The JSON file path.</param>
    /// <returns>The parsed JSON value, or null when the file holds null.</returns>
    public static JsonNode? ReadJson(string file) => RecordText.Read(file);

    /// <summary>Writes a JSON file two-space indented with a trailing newline.</summary>
    /// <param name="file">The JSON file path.</param>
    /// <param name="value">The JSON value to write.</param>
    public static void WriteJson(string file, JsonNode? value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, value!.ToJsonString(Indented) + "\n");
    }

    /// <summary>One <c>model check</c> finding line: its path, line, level, code and message.</summary>
    static readonly Regex FindingLine = new(
        @"^(?<path>.+?):(?<line>\d+) \[(?<level>G|S|A)( unchanged)?\] \[(?<code>[a-z0-9-]+)\] (?<message>.*)$",
        RegexOptions.Compiled);

    /// <summary>The finding codes the controlled UI pass reports.</summary>
    static readonly HashSet<string> UiCodes = new(StringComparer.Ordinal)
    {
        "waiver-expired", "ui-package-invalid", "ui-frontend-invalid",
        "ui-import-invalid", "ui-dependency-invalid", "ui-route-suite-missing",
    };

    /// <summary>Runs <c>litespec model check</c> against the fixture.</summary>
    /// <returns>The exit code and the two output streams of the run.</returns>
    public CliResult Run() => TestCli.Run("model", "check", "--root", Root);

    /// <summary>Every controlled UI finding line the run printed.</summary>
    /// <param name="result">The completed model check run.</param>
    /// <returns>The finding lines whose code the controlled UI pass reports.</returns>
    public static List<string> Problems(CliResult result) => result.Output
        .Split('\n')
        .Select(line => line.TrimEnd('\r'))
        .Select(line => FindingLine.Match(line))
        .Where(match => match.Success && UiCodes.Contains(match.Groups["code"].Value))
        .Select(match => match.Value)
        .ToList();

    /// <summary>Asserts the run printed no controlled UI problem, showing the full output when it did.</summary>
    /// <param name="result">The completed model check run.</param>
    public static void AssertClean(CliResult result)
    {
        var problems = Problems(result);
        Assert.True(problems.Count == 0,
            $"Expected no problems but the validator reported:\n  - {string.Join("\n  - ", problems)}\nFull output:\n{result.Output}");
    }

    /// <summary>Asserts one controlled UI problem contains the expectation, showing the full output when none does.</summary>
    /// <param name="result">The completed model check run.</param>
    /// <param name="expectation">The text one problem line must contain.</param>
    public static void AssertProblem(CliResult result, string expectation)
    {
        var problems = Problems(result);
        Assert.True(problems.Any(problem => problem.Contains(expectation, StringComparison.Ordinal)),
            $"Expected a problem containing:\n{expectation}\nActual problems:\n  - {string.Join("\n  - ", problems)}\nFull output:\n{result.Output}");
    }

    /// <summary>Writes one application route file and runs the validator.</summary>
    /// <param name="code">The route file source code.</param>
    /// <returns>The exit code and the two output streams of the run.</returns>
    public CliResult AppCaseWith(string code)
    {
        File.WriteAllText(AppCase, code + "\n");
        return Run();
    }

    /// <summary>Writes one consumer-relative file and runs the validator.</summary>
    /// <param name="relative">The file path under the fixture root.</param>
    /// <param name="contents">The file contents to write.</param>
    /// <returns>The exit code and the two output streams of the run.</returns>
    public CliResult PathCase(string relative, string contents)
    {
        var file = Join(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, contents);
        return Run();
    }

    /// <summary>Writes one waiver record under the default waivers folder.</summary>
    /// <param name="name">The waiver file and record name.</param>
    /// <param name="provision">The provision id the waiver covers.</param>
    /// <param name="expiresOn">The date the waiver expires, in ISO form.</param>
    /// <returns>The full path to the waiver file.</returns>
    public string WriteWaiver(string name, string provision, string expiresOn) =>
        WriteWaiverFile($".litespec/governance/waivers/{name}.yaml",
            WaiverMeta($"waiver/{name}", $"Fixture waiver {name}", provision, expiresOn));

    /// <summary>Writes one waiver record at a consumer-relative path.</summary>
    /// <param name="relative">The file path under the fixture root.</param>
    /// <param name="meta">The waiver record fields.</param>
    /// <returns>The full path to the waiver file.</returns>
    public string WriteWaiverFile(string relative, JsonObject meta) =>
        TestRecords.Write(Root, relative, meta.ToJsonString());

    /// <summary>The fields of a fixture waiver record.</summary>
    /// <param name="id">The waiver record id.</param>
    /// <param name="title">The waiver title.</param>
    /// <param name="provision">The provision id the waiver covers.</param>
    /// <param name="expiresOn">The date the waiver expires, in ISO form.</param>
    /// <returns>The waiver record fields.</returns>
    public static JsonObject WaiverMeta(string id, string title, string provision, string expiresOn) => new()
    {
        ["type"] = "waiver",
        ["id"] = id,
        ["title"] = title,
        ["kind"] = "gap",
        ["waives"] = new JsonArray(provision),
        ["paths"] = new JsonArray("packages/ui/**"),
        ["reason"] = "The fixture needs this waiver.",
        ["consequences"] = "The fixture ships with this waiver until it expires.",
        ["closedBy"] = new JsonArray(id),
        ["expiresOn"] = expiresOn,
        ["exit"] = "The fixture closes this gap when the waiver expires.",
    };

    /// <summary>Mutates the consumer project file in place.</summary>
    /// <param name="mutate">The change to apply to the project object.</param>
    public void MutateProject(Action<JsonObject> mutate)
    {
        var project = (JsonObject)ReadJson(ProjectFile)!;
        mutate(project);
        WriteJson(ProjectFile, project);
    }

    /// <summary>Writes a workspace <c>package.json</c> carrying one extra top-level section.</summary>
    /// <param name="key">The extra top-level section name.</param>
    /// <param name="value">The extra section value.</param>
    public void WriteManifest(string key, JsonNode value)
    {
        var manifest = new JsonObject { ["name"] = "fixture", [key] = value };
        WriteJson(Join("package.json"), manifest);
    }

    /// <summary>Ensures the fixture frontend uses the Svelte platform. The fixture already defaults to Svelte, so this reapplies the same values.</summary>
    public void AsSvelte()
    {
        MutateProject(project =>
        {
            project["frontends"] = new JsonArray(new JsonObject
            {
                ["name"] = "web",
                ["path"] = "apps/web",
                ["platform"] = "svelte",
                ["ui"] = new JsonObject { ["profile"] = "application-balanced", ["globalCss"] = "apps/web/src/styles.css" },
            });
        });
    }

    public void Dispose()
    {
        temp.Dispose();
    }

    string Join(string relative) => Path.Join(Root, relative.Replace('/', Path.DirectorySeparatorChar));

    void Build()
    {
        foreach (var directory in new[]
        {
            "packages/ui",
            "apps/web/src/routes",
            "apps/web/src/modules",
            "apps/web/tests/routes",
            ".litespec/governance/waivers",
        })
        {
            Directory.CreateDirectory(Join(directory));
        }

        var project = (JsonObject)ReadJson(Path.Join(TestCli.Repository, "templates/consumer/project.yaml"))!;
        ResolvePlaceholders(project);
        var ui = project["ui"] as JsonObject;
        if (ui is null)
        {
            ui = new JsonObject();
            project["ui"] = ui;
        }
        ui["package"] = new JsonObject
        {
            ["name"] = "@fixture/ui",
            ["path"] = "packages/ui",
            ["publicExports"] = new JsonArray("@fixture/ui/tokens.css"),
        };
        WriteJson(ProjectFile, project);

        // The Svelte frontend declares a global stylesheet, so the fixture carries the file it names.
        File.WriteAllText(Join("apps/web/src/styles.css"), "/* Fixture global stylesheet. */\n");
        File.WriteAllText(AppCase, DefaultAppCase);
        File.WriteAllText(SuiteFile, RouteSuiteSource);
    }

    static void ResolvePlaceholders(JsonNode? node)
    {
        if (node is JsonObject jsonObject)
        {
            foreach (var key in jsonObject.Select(entry => entry.Key).ToList())
            {
                var child = jsonObject[key];
                if (child is JsonValue value && value.TryGetValue<string>(out var text) && text.Contains("__", StringComparison.Ordinal))
                {
                    jsonObject[key] = System.Text.RegularExpressions.Regex.Replace(text, "__[A-Z][0-9_]*?__", "fixture");
                }
                else
                {
                    ResolvePlaceholders(child);
                }
            }
        }
        else if (node is JsonArray jsonArray)
        {
            for (var index = 0; index < jsonArray.Count; index++)
            {
                var child = jsonArray[index];
                if (child is JsonValue value && value.TryGetValue<string>(out var text) && text.Contains("__", StringComparison.Ordinal))
                {
                    jsonArray[index] = System.Text.RegularExpressions.Regex.Replace(text, "__[A-Z][0-9_]*?__", "fixture");
                }
                else
                {
                    ResolvePlaceholders(child);
                }
            }
        }
    }
}
