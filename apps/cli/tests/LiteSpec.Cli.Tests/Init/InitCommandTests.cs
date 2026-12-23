using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Init;

/// <summary>Tests for <c>litespec init</c>.</summary>
public sealed class InitCommandTests
{
    const string FixtureVersion = "9.9.9";

    /// <summary>A minimal agent context template with the region and every placeholder, for exact fill assertions.</summary>
    const string RegionTemplate = """
        # <Project> Agent Context

        <!-- generated:litespec -->
        When __LITESPEC_COMMAND__ disagrees, the tool wins.
        Release __LITESPEC_VERSION__ size __SIZE__ shape __SHAPE__ stacks __STACKS__ extensions __EXTENSIONS__ layers __LAYERS__ docs __LITESPEC_DOCS__ command __LITESPEC_COMMAND__.
        <!-- /generated:litespec -->

        ## Project Commands

        Run things.
        """ + "\n";

    /// <summary>
    ///     The project schema, loaded once for every preset case. The JSON schema
    ///     registry is process-wide and the evaluator caches its compilation per
    ///     schema node, so reusing this one node registers the schema once.
    /// </summary>
    static readonly Lazy<JsonNode?> ProjectSchema = new(LoadProjectSchema);

    /// <summary>Init writes the frontend UI block only for a controlled web frontend.</summary>
    /// <param name="preset">The preset name that selects the stack combination.</param>
    /// <param name="expected">Whether the preset writes a controlled frontend UI block.</param>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Theory(DisplayName = "init writes the frontend UI block only for a controlled web frontend")]
    [InlineData("dotnet-svelte", true)]
    [InlineData("records", false)]
    public void InitKeepsTheUiPackageOnlyForControlledFrontends(string preset, bool expected)
    {
        using var consumer = TestCli.Temp("init-ui");

        var result = TestCli.Run("init", "--preset", preset, "--size", "small", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        var project = RecordText.Read(Path.Combine(consumer.Path, ".litespec/project.yaml"))!.AsObject();
        var hasFrontendUi = project["frontends"] is JsonArray frontends
            && frontends.Any(node => node is JsonObject frontend && frontend.ContainsKey("ui"));
        Assert.Equal(expected, hasFrontendUi);
        Assert.False(project.ContainsKey("ui"));
    }

    /// <summary>Init writes a project file that validates against the project schema for each preset.</summary>
    /// <param name="preset">The preset name that selects the stack combination.</param>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Theory(DisplayName = "init writes a project file that validates against the project schema for each preset")]
    [InlineData("dotnet-svelte")]
    [InlineData("records")]
    public void InitOutputValidatesAgainstTheProjectSchema(string preset)
    {
        using var consumer = TestCli.Temp("init-schema");

        var result = TestCli.Run("init", "--preset", preset, "--size", "small", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        var project = RecordText.Read(Path.Combine(consumer.Path, ".litespec/project.yaml"));
        var schemaFile = Path.Combine(TestCli.Repository, "schemas", "litespec-project.schema.yaml");
        var problems = JsonSchema.Problems(schemaFile, project, ".litespec/project.yaml", _ => ProjectSchema.Value);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    /// <summary>Init with the records preset writes a records project with no stacks and no frontends.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact(DisplayName = "init with the records preset writes a records project with no stacks and no frontends")]
    public void InitWithTheRecordsPresetWritesNoStacksOrFrontends()
    {
        using var consumer = TestCli.Temp("init-records");

        var result = TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        var project = RecordText.Read(Path.Combine(consumer.Path, ".litespec/project.yaml"))!.AsObject();
        Assert.Equal(2, project["layers"]!.AsObject().Count);
        Assert.Equal("litespec", project["layers"]!["behavior"]!.GetValue<string>());
        Assert.Equal("records-only", project["shape"]!.GetValue<string>());
        Assert.False(project.ContainsKey("stacks"));
        var paths = project["paths"]!.AsObject();
        Assert.False(project.ContainsKey("frontends"));
        Assert.False(project.ContainsKey("ui"));
        Assert.False(paths.ContainsKey("uiPatterns"));
        var agents = File.ReadAllText(Path.Combine(consumer.Path, "AGENTS.md"));
        Assert.Contains("<!-- generated:litespec -->", agents, StringComparison.Ordinal);
        Assert.Contains("<!-- /generated:litespec -->", agents, StringComparison.Ordinal);
        Assert.Contains("`dotnet litespec sync`", agents, StringComparison.Ordinal);
        Assert.Contains("`dotnet litespec check`", agents, StringComparison.Ordinal);
        Assert.Contains("Persistence and extensions: extensions none.", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__STACKS__", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__PERSISTENCE_EXTENSIONS__", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__LITESPEC_DOCS__", agents, StringComparison.Ordinal);
    }

    /// <summary>Init fills the project name and leaves no placeholder to fill.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init fills the project name and leaves no placeholder to fill")]
    public void InitFillsTheProjectNameAndLeavesNoPlaceholders()
    {
        using var consumer = TestCli.Temp("init-placeholders");

        var result = TestCli.Run("init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path, "--name", "shop");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Fill these placeholders before validating", result.Stdout, StringComparison.Ordinal);
        var text = File.ReadAllText(Path.Combine(consumer.Path, ".litespec/project.yaml"));
        Assert.Contains("apps/api/src/shop.Kernel", text, StringComparison.Ordinal);
        Assert.DoesNotContain("__PROJECT__", text, StringComparison.Ordinal);
        Assert.DoesNotContain("fixture", text, StringComparison.Ordinal);
    }

    /// <summary>Init lists a template placeholder it cannot fill.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init lists a template placeholder it cannot fill")]
    public void InitListsAnUnfilledPlaceholder()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);
        var templatePath = Path.Combine(home.Path, "templates", "consumer", "project.yaml");
        File.WriteAllText(
            templatePath,
            File.ReadAllText(templatePath).Replace(
                "\"selectedExtensions\": []",
                "\"selectedExtensions\": [],\n              \"note\": \"__EXAMPLE__\"",
                StringComparison.Ordinal));

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        Assert.Contains("Fill these placeholders before validating: __EXAMPLE__.", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Init writes a capitalized project name as a lowercase package scope.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init writes a capitalized project name as a lowercase package scope")]
    public void InitLowercasesThePackageScope()
    {
        using var consumer = TestCli.Temp("init-scope");

        var result = TestCli.Run("init", "--preset", "dotnet-svelte", "--bootstrap", "--size", "small", "--root", consumer.Path, "--name", "Team Expenses");

        Assert.Equal(0, result.Status);
        var text = File.ReadAllText(Path.Combine(consumer.Path, ".litespec/project.yaml"));
        Assert.Contains("entry-point/team-expenses-app", text, StringComparison.Ordinal);
        Assert.Contains("apps/api/src/TeamExpenses.Kernel", text, StringComparison.Ordinal);
    }

    /// <summary>Init copies the agent context, glossary, and cast beside the project file.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init copies the agent context, glossary, and cast beside the project file")]
    public void CopiesScaffoldFilesBesideTheProjectFile()
    {
        using var consumer = TestCli.Temp("init-scaffold");

        var result = TestCli.Run("init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        var agents = Path.Combine(consumer.Path, "AGENTS.md");
        var glossary = Path.Combine(consumer.Path, ".litespec", "glossary.yaml");
        var cast = Path.Combine(consumer.Path, ".litespec", "cast.yaml");
        Assert.Contains("This project follows LiteSpec", File.ReadAllText(agents), StringComparison.Ordinal);
        Assert.Contains("glossary.schema.yaml", File.ReadAllText(glossary), StringComparison.Ordinal);
        Assert.Contains("type: cast", File.ReadAllText(cast), StringComparison.Ordinal);
        Assert.Contains($"Wrote {agents}.", result.Stdout, StringComparison.Ordinal);
        Assert.Contains($"Wrote {glossary}.", result.Stdout, StringComparison.Ordinal);
        Assert.Contains($"Wrote {cast}.", result.Stdout, StringComparison.Ordinal);
        Assert.Equal("model/\nbook/\nverify/\naudit/\nexplore/\n", File.ReadAllText(Path.Combine(consumer.Path, ".litespec", ".gitignore")));
        Assert.Contains("Fill every <placeholder> in the copied files before validating.", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Init writes the tool manifest pinning the tool at the release.</summary>
    /// <proves>litespec/core/authoring#record-the-reviewed-litespec-release</proves>
    [Fact(DisplayName = "init writes the tool manifest pinning the tool at the release")]
    public void WritesToolManifestAtTheRelease()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var tools = Path.Combine(consumer.Path, ".config", "dotnet-tools.json");
        Assert.Contains($"Wrote {tools}.", result.Stdout, StringComparison.Ordinal);
        var manifest = RecordText.Read(tools)!;
        Assert.Equal(ReleaseVersion.PackageOf(FixtureVersion), manifest["tools"]!["LiteSpec.Cli"]!["version"]!.GetValue<string>());
        Assert.Equal("litespec", manifest["tools"]!["LiteSpec.Cli"]!["commands"]![0]!.GetValue<string>());
    }

    /// <summary>Init for a tool install names the local tool command in the agent context.</summary>
    /// <proves>litespec/core/authoring#record-the-reviewed-litespec-release</proves>
    [Fact(DisplayName = "init for a tool install names the local tool command in the agent context")]
    public void NamesTheToolCommandForAToolInstall()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--install", "tool", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var agents = File.ReadAllText(Path.Combine(consumer.Path, "AGENTS.md"));
        Assert.Contains("`dotnet litespec sync`", agents, StringComparison.Ordinal);
        Assert.Contains("`dotnet litespec check`", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__LITESPEC_COMMAND__", agents, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(consumer.Path, ".config", "dotnet-tools.json")));
        Assert.Contains("Next step: dotnet litespec check", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Init for a standalone install writes no tool manifest and names the binary in the agent context.</summary>
    /// <proves>litespec/core/authoring#record-the-reviewed-litespec-release</proves>
    [Fact(DisplayName = "init for a standalone install writes no tool manifest and names the binary in the agent context")]
    public void NamesTheBinaryForAStandaloneInstall()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--install", "standalone", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var agents = File.ReadAllText(Path.Combine(consumer.Path, "AGENTS.md"));
        Assert.Contains("`litespec sync`", agents, StringComparison.Ordinal);
        Assert.Contains("`litespec check`", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet litespec", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__LITESPEC_COMMAND__", agents, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".config", "dotnet-tools.json")));
        Assert.Contains("Next step: litespec check", result.Stdout, StringComparison.Ordinal);

        var project = RecordText.Read(Path.Combine(consumer.Path, ".litespec", "project.yaml"))!;
        Assert.Equal(ReleaseVersion.PackageOf(FixtureVersion), project["reviewedLiteSpecVersion"]!.GetValue<string>());
    }

    /// <summary>Init refuses an unknown install with exit code two.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init refuses an unknown install with exit code two")]
    public void RefusesAnUnknownInstall()
    {
        using var consumer = TestCli.Temp("init-consumer");

        var result = TestCli.Run("init", "--preset", "dotnet-svelte", "--size", "small", "--install", "global", "--root", consumer.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown install 'global'; use tool or standalone.", result.Stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec", "project.yaml")));
    }

    /// <summary>Init leaves an existing tool manifest alone and still exits zero.</summary>
    /// <proves>litespec/core/authoring#record-the-reviewed-litespec-release</proves>
    [Fact(DisplayName = "init leaves an existing tool manifest alone and still exits zero")]
    public void LeavesExistingToolManifestAlone()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var tools = Path.Combine(consumer.Path, ".config", "dotnet-tools.json");
        Directory.CreateDirectory(Path.GetDirectoryName(tools)!);
        File.WriteAllText(tools, "{\"sentinel\": true}\n");

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        Assert.Equal("{\"sentinel\": true}\n", File.ReadAllText(tools));
        Assert.Contains($"'{tools}' already exists; left alone.", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Init fills the generated region of a fresh agent context.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    /// <proves>litespec/core/authoring#record-the-reviewed-litespec-release</proves>
    [Fact(DisplayName = "init fills the generated region of a fresh agent context")]
    public void FillsTheGeneratedRegion()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var agents = File.ReadAllText(Path.Combine(consumer.Path, "AGENTS.md"));
        Assert.Contains("<!-- generated:litespec -->", agents, StringComparison.Ordinal);
        Assert.Contains("<!-- /generated:litespec -->", agents, StringComparison.Ordinal);
        Assert.Contains("`dotnet litespec sync`", agents, StringComparison.Ordinal);
        Assert.Contains("Persistence and extensions: postgresql with marten; extensions none.", agents, StringComparison.Ordinal);
        Assert.Contains(FixtureVersion, agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__LITESPEC_VERSION__", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__SIZE__", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__SHAPE__", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__STACKS__", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__EXTENSIONS__", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__PERSISTENCE_EXTENSIONS__", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__LAYERS__", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__LITESPEC_DOCS__", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("__LITESPEC_COMMAND__", agents, StringComparison.Ordinal);
    }

    /// <summary>Init inserts the region into an existing agent context and leaves the other scaffold files alone.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init inserts the region into an existing agent context and leaves the other scaffold files alone")]
    public void InsertsTheRegionIntoAnExistingAgentContext()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var agents = Path.Combine(consumer.Path, "AGENTS.md");
        File.WriteAllText(agents, "# Ours\n\nOur notes.\n");

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var text = File.ReadAllText(agents);
        Assert.Contains("# Ours\n", text, StringComparison.Ordinal);
        Assert.Contains("Our notes.\n", text, StringComparison.Ordinal);
        Assert.Contains("<!-- generated:litespec -->", text, StringComparison.Ordinal);
        Assert.Contains("<!-- /generated:litespec -->", text, StringComparison.Ordinal);
        Assert.Contains($"Updated {agents}.", result.Stdout, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(consumer.Path, ".litespec", "glossary.yaml")));
    }

    /// <summary>Init leaves an existing agent context that already holds the region alone.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init leaves an existing agent context that already holds the region alone")]
    public void LeavesAnExistingRegionAlone()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var agents = Path.Combine(consumer.Path, "AGENTS.md");
        var existing = "# Ours\n\n<!-- generated:litespec -->\nstale\n<!-- /generated:litespec -->\n";
        File.WriteAllText(agents, existing);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        Assert.Equal(existing, File.ReadAllText(agents));
        Assert.Contains($"'{agents}' already exists; left alone.", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Init fills every region placeholder with the new project's selection.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init fills every region placeholder with the new project's selection")]
    public void FillsEveryRegionPlaceholder()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);
        File.WriteAllText(Path.Combine(home.Path, "templates", "consumer", "project-agents.md"), RegionTemplate);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var agents = File.ReadAllText(Path.Combine(consumer.Path, "AGENTS.md"));
        Assert.Contains("When dotnet litespec disagrees, the tool wins.", agents, StringComparison.Ordinal);
        Assert.Contains(
            $"Release 9.9.9 size small shape server stacks dotnet, svelte extensions none layers intent and behavior: litespec, implementation and proof: litespec docs {AgentProtocol.DocsFor(Path.Combine(home.Path, "docs"), consumer.Path)} command dotnet litespec.",
            agents,
            StringComparison.Ordinal);
    }

    /// <summary>Init fills the records selection with no stacks and the intent and behavior layers.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact(DisplayName = "init fills the records selection with no stacks and the intent and behavior layers")]
    public void FillsTheRecordsSelection()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);
        File.WriteAllText(Path.Combine(home.Path, "templates", "consumer", "project-agents.md"), RegionTemplate);

        var result = TestCli.Run(
            ["init", "--preset", "records", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var agents = File.ReadAllText(Path.Combine(consumer.Path, "AGENTS.md"));
        Assert.Contains(
            $"Release 9.9.9 size small shape records-only stacks none extensions none layers intent and behavior: litespec docs {AgentProtocol.DocsFor(Path.Combine(home.Path, "docs"), consumer.Path)} command dotnet litespec.",
            agents,
            StringComparison.Ordinal);
    }

    /// <summary>Init inserts the region after the first heading, leaving the text around it untouched.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "init inserts the region after the first heading, leaving the text around it untouched")]
    public void InsertsTheRegionAfterTheFirstHeading()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);
        File.WriteAllText(Path.Combine(home.Path, "templates", "consumer", "project-agents.md"), RegionTemplate);

        var agents = Path.Combine(consumer.Path, "AGENTS.md");
        File.WriteAllText(agents, "# Ours\n\nOur notes.\n");

        var result = TestCli.Run(
            ["init", "--preset", "records", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        Assert.Equal(
            "# Ours\n\n"
            + "<!-- generated:litespec -->\n"
            + "When dotnet litespec disagrees, the tool wins.\n"
            + $"Release 9.9.9 size small shape records-only stacks none extensions none layers intent and behavior: litespec docs {AgentProtocol.DocsFor(Path.Combine(home.Path, "docs"), consumer.Path)} command dotnet litespec.\n"
            + "<!-- /generated:litespec -->\n"
            + "\nOur notes.\n",
            File.ReadAllText(agents));
    }

    /// <summary>Init inserts the region at the end when the agent context holds no heading.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "init inserts the region at the end when the agent context holds no heading")]
    public void InsertsTheRegionAtTheEndWhenNoHeadingExists()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);
        File.WriteAllText(Path.Combine(home.Path, "templates", "consumer", "project-agents.md"), RegionTemplate);

        var agents = Path.Combine(consumer.Path, "AGENTS.md");
        File.WriteAllText(agents, "Our notes without a heading.\n");

        var result = TestCli.Run(
            ["init", "--preset", "records", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var text = File.ReadAllText(agents);
        Assert.StartsWith("Our notes without a heading.\n\n<!-- generated:litespec -->\n", text, StringComparison.Ordinal);
        Assert.Contains("stacks none extensions none layers intent and behavior: litespec", text, StringComparison.Ordinal);
    }

    /// <summary>Init with a missing scaffold template names the checkout file and writes nothing.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with a missing scaffold template names the checkout file and writes nothing")]
    public void MissingScaffoldTemplateNamesTheCheckoutFile()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path, scaffold: false);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(1, result.Status);
        Assert.Contains("holds no readable templates/consumer/project-agents.md", result.Stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec/project.yaml")));
    }

    /// <summary>Init writes a project file from each preset.</summary>
    /// <param name="preset">The preset name that selects the stack combination.</param>
    /// <param name="size">The project size the preset writes.</param>
    /// <param name="shape">The project shape the preset writes.</param>
    /// <param name="stacks">The comma-separated stack names the preset writes.</param>
    /// <param name="frontend">The frontend name the preset writes.</param>
    /// <param name="path">The frontend path the preset writes.</param>
    /// <param name="platform">The frontend platform the preset writes.</param>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    /// <proves>litespec/core/authoring#record-the-reviewed-litespec-release</proves>
    [Theory(DisplayName = "init writes a project file from each preset")]
    [InlineData("dotnet-svelte", "small", "server", "dotnet,svelte", "web", "apps/web", "svelte")]
    [InlineData("dotnet-svelte", "large", "server", "dotnet,svelte", "web", "apps/web", "svelte")]
    public void WritesProjectFileFromPreset(
        string preset, string size, string shape, string stacks, string frontend, string path, string platform)
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", preset, "--size", size, "--root", consumer.Path, "--name", "testshop"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var target = Path.Combine(consumer.Path, ".litespec", "project.yaml");
        Assert.Contains(target, result.Stdout);
        Assert.Contains("dotnet litespec check", result.Stdout);

        var project = RecordText.Read(target)!.AsObject();
        Assert.Equal(shape, project["shape"]!.GetValue<string>());
        Assert.Equal(stacks.Split(','), project["stacks"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Equal(size, project["size"]!.GetValue<string>());
        Assert.Equal("testshop", project["project"]!["name"]!.GetValue<string>());
        Assert.Equal(ReleaseVersion.PackageOf(FixtureVersion), project["reviewedLiteSpecVersion"]!.GetValue<string>());

        var frontends = project["frontends"]!.AsArray();
        var only = Assert.Single(frontends);
        Assert.Equal(frontend, only!["name"]!.GetValue<string>());
        Assert.Equal(path, only["path"]!.GetValue<string>());
        Assert.Equal(platform, only["platform"]!.GetValue<string>());

        // Fields the template owns and the preset does not name survive the overlay.
        Assert.Equal(".litespec", project["paths"]!["docs"]!.GetValue<string>());
    }

    /// <summary>Init defaults the project name to the root folder's name.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init defaults the project name to the root folder's name")]
    public void DefaultsNameToRootFolder()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(0, result.Status);
        var project = RecordText.Read(Path.Combine(consumer.Path, ".litespec/project.yaml"))!.AsObject();
        Assert.Equal(new DirectoryInfo(consumer.Path).Name, project["project"]!["name"]!.GetValue<string>());
    }

    /// <summary>Init never overwrites an existing project file.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init never overwrites an existing project file")]
    public void NeverOverwritesExistingFile()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var target = Path.Combine(consumer.Path, ".litespec/project.yaml");
        File.WriteAllText(target, "{\"sentinel\": true}\n");

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(2, result.Status);
        Assert.Contains("already exists", result.Stderr);
        Assert.Equal("{\"sentinel\": true}\n", File.ReadAllText(target));
        Assert.False(File.Exists(Path.Combine(consumer.Path, "AGENTS.md")));
    }

    /// <summary>Init with an unknown preset lists the known ones.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with an unknown preset lists the known ones")]
    public void UnknownPresetListsKnownOnes()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "nope", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown preset 'nope'", result.Stderr);
        Assert.Contains("dotnet-svelte, records", result.Stderr);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec/project.yaml")));
    }

    /// <summary>Init with a bad size names the accepted sizes.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with a bad size names the accepted sizes")]
    public void BadSizeNamesAcceptedSizes()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--size", "medium", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown size 'medium'; use small or large.", result.Stderr);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec/project.yaml")));
    }

    /// <summary>Init without a size is a usage error.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init without a size is a usage error")]
    public void MissingSizeIsUsageError()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var result = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(2, result.Status);
        Assert.Contains("Missing --size; use small or large.", result.Stderr);
    }

    /// <summary>Init without a preset is a usage error.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init without a preset is a usage error")]
    public void MissingPresetIsUsageError()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var result = TestCli.Run(
            ["init", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        Assert.Equal(2, result.Status);
        Assert.Contains("Missing --preset.", result.Stderr);
    }

    /// <summary>Init --help prints the usage.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init --help prints the usage")]
    public void HelpPrintsUsage()
    {
        var result = TestCli.Run("init", "--help");
        Assert.Equal(0, result.Status);
        Assert.Contains("Usage: litespec init", result.Stdout);
    }

    /// <summary>Init with the retired skill option is a usage error and writes nothing; init without it writes the project file, and sync owns the skill copy.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "init with the retired skill option is a usage error")]
    public void RetiredSkillOptionIsAUsageError()
    {
        using var consumer = TestCli.Temp("init-retired-skill");

        var refused = TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path, "--skill", "agents");

        Assert.Equal(2, refused.Status);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec", "project.yaml")), "a refused init writes no project file");
        Assert.False(File.Exists(Path.Combine(consumer.Path, "AGENTS.md")), "a refused init writes no scaffold file");

        var retried = TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path);

        Assert.Equal(0, retried.Status);
        Assert.True(File.Exists(Path.Combine(consumer.Path, ".litespec", "project.yaml")), "init without the retired option writes the project file");
    }

    /// <summary>Init whose scaffold target is a folder exits 1 before writing the project file.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with a folder at a scaffold target writes no project file")]
    public void FolderAtScaffoldTargetLeavesNoProjectFile()
    {
        using var consumer = TestCli.Temp("init-folder-target");
        Directory.CreateDirectory(Path.Combine(consumer.Path, ".litespec", "glossary.yaml"));

        var result = TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("is a folder", result.Stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec", "project.yaml")), "a refused init writes no project file");
    }

    /// <summary>Loads the project schema the preset outputs validate against.</summary>
    /// <returns>The parsed project schema.</returns>
    static JsonNode? LoadProjectSchema()
    {
        var schemaFile = Path.Combine(TestCli.Repository, "schemas", "litespec-project.schema.yaml");
        return RecordText.Read(schemaFile);
    }

    /// <summary>Init with --bootstrap in a git repository ships the hooks and gate workflow and activates core.hooksPath.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init with --bootstrap in a git repository activates the shipped hooks")]
    public void BootstrapInGitRepositoryActivatesHooks()
    {
        using var consumer = TestCli.Temp("init-hooks");

        var gitConfig = Path.Combine(consumer.Path, ".git", "config");
        Directory.CreateDirectory(Path.GetDirectoryName(gitConfig)!);
        Directory.CreateDirectory(Path.Combine(consumer.Path, ".git", "objects"));
        Directory.CreateDirectory(Path.Combine(consumer.Path, ".git", "refs"));
        File.WriteAllText(Path.Combine(consumer.Path, ".git", "HEAD"), "ref: refs/heads/main\n");
        File.WriteAllText(gitConfig, "[core]\n");

        var result = TestCli.Run("init", "--preset", "dotnet-svelte", "--bootstrap", "--size", "small", "--root", consumer.Path, "--name", "shop");

        Assert.Equal(0, result.Status);
        var preCommit = File.ReadAllText(Path.Combine(consumer.Path, ".githooks", "pre-commit"));
        Assert.Contains("#!/usr/bin/env bash", preCommit, StringComparison.Ordinal);
        Assert.Contains("set -euo pipefail", preCommit, StringComparison.Ordinal);
        Assert.Contains("dotnet litespec sync --changed --check", preCommit, StringComparison.Ordinal);
        Assert.Contains("dotnet litespec check --changed HEAD", preCommit, StringComparison.Ordinal);
        var prePush = File.ReadAllText(Path.Combine(consumer.Path, ".githooks", "pre-push"));
        Assert.Contains("dotnet litespec sync --check", prePush, StringComparison.Ordinal);
        Assert.Contains("dotnet litespec check", prePush, StringComparison.Ordinal);
        var workflow = File.ReadAllText(Path.Combine(consumer.Path, ".github", "workflows", "litespec-gate.yml"));
        Assert.Contains("dotnet build -warnaserror", workflow, StringComparison.Ordinal);
        Assert.Contains("dotnet litespec sync --check", workflow, StringComparison.Ordinal);
        Assert.Contains("dotnet litespec check --release", workflow, StringComparison.Ordinal);
        Assert.Contains("hooksPath = .githooks", File.ReadAllText(gitConfig), StringComparison.Ordinal);

        var waiver = File.ReadAllText(Path.Combine(consumer.Path, ".litespec", "governance", "waivers", "starter-generated-placement", "starter-generated-placement.yaml"));
        Assert.DoesNotContain("__GAP_EXPIRES_ON__", waiver, StringComparison.Ordinal);
        Assert.DoesNotContain("__GAP_CREATED__", waiver, StringComparison.Ordinal);
    }

    /// <summary>Init fills the __GAP_CREATED__ token in a starter file with today and the __GAP_EXPIRES_ON__ token with the starter gap expiry.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "init fills the gap created token with today")]
    public void BootstrapFillsTheGapCreatedToken()
    {
        using var home = TestCli.Temp("init-home");
        using var consumer = TestCli.Temp("init-consumer");
        FixtureHome(home.Path);

        var hookDir = Path.Combine(home.Path, "templates", "bootstrap", "dotnet-svelte", ".githooks");
        Directory.CreateDirectory(hookDir);
        File.WriteAllText(
            Path.Combine(hookDir, "pre-commit"),
            "#!/usr/bin/env bash\n# created __GAP_CREATED__ expires __GAP_EXPIRES_ON__\nset -euo pipefail\n");

        _ = TestCli.Run(
            ["init", "--preset", "dotnet-svelte", "--bootstrap", "--size", "small", "--root", consumer.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

        var today = DateTime.UtcNow.Date;
        var hook = File.ReadAllText(Path.Combine(consumer.Path, ".githooks", "pre-commit"));
        Assert.Contains($"created {today:yyyy-MM-dd}", hook, StringComparison.Ordinal);
        Assert.Contains($"expires {today.AddDays(14):yyyy-MM-dd}", hook, StringComparison.Ordinal);
        Assert.DoesNotContain("__GAP_CREATED__", hook, StringComparison.Ordinal);
        Assert.DoesNotContain("__GAP_EXPIRES_ON__", hook, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds a self-contained LiteSpec checkout: a manifest with a version no
    ///     release ships, a minimal consumer template, the repository's scaffold
    ///     templates, and the repository's presets.
    /// </summary>
    /// <param name="home">The folder to build the fixture checkout in.</param>
    /// <param name="scaffold">Whether to copy the scaffold templates into the fixture.</param>
    static void FixtureHome(string home, bool scaffold = true)
    {
        File.WriteAllText(Path.Combine(home, "litespec.manifest.yaml"), $$"""
            {
              "version": "{{FixtureVersion}}"
            }
            """);

        var templateDir = Path.Combine(home, "templates", "consumer");
        Directory.CreateDirectory(templateDir);
        File.WriteAllText(Path.Combine(templateDir, "project.yaml"), """
            {
              "project": {
                "name": "template-name"
              },
              "size": "small",
              "stacks": [],
              "layers": {"intent": "litespec", "behavior": "litespec", "implementation": "litespec", "proof": "litespec"},
              "reviewedLiteSpecVersion": "0.0.0-template",
              "paths": {
                "docs": ".litespec",
                "frontends": []
              },
              "selectedExtensions": []
            }
            """);

        if (scaffold)
        {
            foreach (var name in new[] { "project-agents.md", "glossary.yaml", "cast.yaml" })
            {
                File.Copy(
                    Path.Combine(TestCli.Repository, "templates", "consumer", name),
                    Path.Combine(templateDir, name));
            }
        }

        var presetDir = Path.Combine(home, "templates", "presets");
        Directory.CreateDirectory(presetDir);
        foreach (var name in new[] { "dotnet-svelte", "records" })
        {
            File.Copy(
                Path.Combine(TestCli.Repository, "templates", "presets", $"{name}.yaml"),
                Path.Combine(presetDir, $"{name}.yaml"));
        }
    }
}
