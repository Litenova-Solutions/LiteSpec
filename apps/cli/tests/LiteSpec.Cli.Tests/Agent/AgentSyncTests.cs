using LiteSpec.Cli.Agent;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Model;

namespace LiteSpec.Cli.Tests.Agent;

/// <summary>Proves <c>litespec agent sync</c> writes the thin agent context and the path-scoped rule files.</summary>
[Collection("ConsoleCapture")]
public sealed class AgentSyncTests
{
    /// <summary>The console gate: command runs write to the process console, so only one runs at once.</summary>
    static readonly object ConsoleGate = new();

    /// <summary>The dotnet layer rule files agent sync writes instead of the single dotnet wall.</summary>
    static readonly string[] DotnetLayers = ["dotnet-domain", "dotnet-application", "dotnet-infrastructure"];

    /// <summary>Sync writes the design skills, the three dotnet layer rule files with their paths and no dotnet wall, the agent context under 100 lines and the hooks.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncWritesLayerRulesSkillsAgentsFileAndHooks()
    {
        using var temp = ModelFixture.Prepare("small");

        var (status, _, _) = RunSync("sync", "--root", temp.Path);
        Assert.Equal(0, status);

        Assert.True(File.Exists(Path.Combine(temp.Path, "AGENTS.md")), "AGENTS.md");
        Assert.True(File.Exists(Path.Combine(temp.Path, ".agents", "skills", "litespec-domain-design", "SKILL.md")), "domain design skill");
        Assert.True(File.Exists(Path.Combine(temp.Path, ".agents", "skills", "litespec-application-design", "SKILL.md")), "application design skill");

        foreach (var layer in DotnetLayers)
        {
            foreach (var file in LayerTwins(temp.Path, layer))
            {
                Assert.True(File.Exists(file), layer);
            }
        }

        Assert.False(File.Exists(Path.Combine(temp.Path, ".claude", "rules", "dotnet.md")), "no dotnet wall");
        Assert.False(File.Exists(Path.Combine(temp.Path, ".cursor", "rules", "dotnet.mdc")), "no cursor dotnet wall");
        Assert.False(File.Exists(Path.Combine(temp.Path, ".github", "instructions", "dotnet.instructions.md")), "no github dotnet wall");
        Assert.True(File.Exists(Path.Combine(temp.Path, ".claude", "rules", "spec-writing.md")), "spec writing rules");
        Assert.True(File.Exists(Path.Combine(temp.Path, ".claude", "rules", "ui-routes.md")), "route rules");
        Assert.True(File.Exists(Path.Combine(temp.Path, ".claude", "settings.json")), "claude settings");

        var agents = File.ReadAllText(Path.Combine(temp.Path, "AGENTS.md"));
        Assert.True(agents.Split('\n').Length < 100, "AGENTS.md stays under 100 lines");
        Assert.Contains("<!-- generated:agent-sync -->", agents, StringComparison.Ordinal);
        Assert.Contains(".claude/rules/", agents, StringComparison.Ordinal);
        Assert.Contains("Before adding, designing, or restructuring a Domain aggregate, value object hierarchy, domain service, or rulebook, read `.agents/skills/litespec-domain-design/SKILL.md`.", agents, StringComparison.Ordinal);
        Assert.Contains("Before adding, designing, or restructuring an Application use case, handler, reaction, job, read model, endpoint, MCP tool, port, or persistence slice, read `.agents/skills/litespec-application-design/SKILL.md`.", agents, StringComparison.Ordinal);

        Assert.False(File.Exists(Path.Combine(temp.Path, ".claude", "rules", "svelte.md")), "no svelte rules");

        foreach (var file in RuleFiles(temp.Path))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("litespec/packs/svelte#", text, StringComparison.Ordinal);
        }

        var domain = File.ReadAllText(Path.Combine(temp.Path, ".claude", "rules", "dotnet-domain.md"));
        Assert.Contains("**/Domain/**", domain, StringComparison.Ordinal);
        Assert.Contains("**/Rulebooks/**", domain, StringComparison.Ordinal);

        var application = File.ReadAllText(Path.Combine(temp.Path, ".claude", "rules", "dotnet-application.md"));
        Assert.Contains("**/Application/**", application, StringComparison.Ordinal);
        Assert.Contains("**/ReadModels/**", application, StringComparison.Ordinal);

        var infrastructure = File.ReadAllText(Path.Combine(temp.Path, ".claude", "rules", "dotnet-infrastructure.md"));
        Assert.Contains("**/Infrastructure/**", infrastructure, StringComparison.Ordinal);
        Assert.Contains("**/Ports/**", infrastructure, StringComparison.Ordinal);
        Assert.Contains("**/WebApi/**", infrastructure, StringComparison.Ordinal);
        Assert.Contains("**/Mcp/**", infrastructure, StringComparison.Ordinal);
        Assert.Contains("**/Contracts/**", infrastructure, StringComparison.Ordinal);

        foreach (var layer in DotnetLayers)
        {
            foreach (var file in LayerTwins(temp.Path, layer))
            {
                var lines = File.ReadAllLines(file);
                Assert.True(lines.Length < 40, $"{layer} stays under 40 lines");

                foreach (var line in lines.Where(line => line.StartsWith("- ", StringComparison.Ordinal)))
                {
                    Assert.Contains("litespec", line, StringComparison.Ordinal);
                }
            }
        }

        var skill = File.ReadAllText(Path.Combine(temp.Path, ".agents", "skills", "litespec-domain-design", "SKILL.md"));
        Assert.Contains("litespec-release:", skill, StringComparison.Ordinal);

        var settings = File.ReadAllText(Path.Combine(temp.Path, ".claude", "settings.json"));
        Assert.Contains("litespec hook post-edit", settings, StringComparison.Ordinal);
        Assert.Contains("litespec hook pre-stop", settings, StringComparison.Ordinal);

        var (check, _, _) = RunSync("sync", "--root", temp.Path, "--check");
        Assert.Equal(0, check);
    }

    /// <summary>Sync --check exits 1 after a skill copy is edited, and a resync clears it.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncCheckFailsAfterSkillCopyEdited()
    {
        using var temp = ModelFixture.Prepare("small");
        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);

        var skill = Path.Combine(temp.Path, ".agents", "skills", "litespec-domain-design", "SKILL.md");
        File.AppendAllText(skill, "\nExtra line.\n");

        var (drifted, driftedOut, _) = RunSync("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, drifted);
        Assert.Contains("litespec-domain-design", driftedOut, StringComparison.Ordinal);
        Assert.Contains("files would change.", driftedOut, StringComparison.Ordinal);

        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);
        Assert.Equal(0, RunSync("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync writes the Svelte design skill and the Tier A pointers without the dotnet layer rule files for a project with the svelte stack, and the svelte rule file carries only Svelte and user interface provisions under 40 lines.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncWithSvelteWritesSvelteSkillAndNoDotnetFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        var project = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.WriteAllText(project, File.ReadAllText(project).Replace("- dotnet", "- svelte", StringComparison.Ordinal));

        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);

        Assert.False(File.Exists(Path.Combine(temp.Path, ".agents", "skills", "litespec-domain-design", "SKILL.md")), "no domain design skill");
        Assert.False(File.Exists(Path.Combine(temp.Path, ".agents", "skills", "litespec-application-design", "SKILL.md")), "no application design skill");

        foreach (var layer in DotnetLayers)
        {
            foreach (var file in LayerTwins(temp.Path, layer))
            {
                Assert.False(File.Exists(file), $"no {layer} file");
            }
        }

        Assert.True(File.Exists(Path.Combine(temp.Path, ".claude", "rules", "svelte.md")), "svelte rules");

        var skill = Path.Combine(temp.Path, ".agents", "skills", "litespec-svelte-design", "SKILL.md");
        Assert.True(File.Exists(skill), "svelte design skill");
        Assert.Contains("litespec-release:", File.ReadAllText(skill), StringComparison.Ordinal);

        var agents = File.ReadAllText(Path.Combine(temp.Path, "AGENTS.md"));
        Assert.True(agents.Split('\n').Length < 100, "AGENTS.md stays under 100 lines");
        Assert.DoesNotContain("litespec-domain-design", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec-application-design", agents, StringComparison.Ordinal);
        Assert.Contains(".agents/skills/litespec-svelte-design/SKILL.md", agents, StringComparison.Ordinal);
        Assert.Contains("svelte-code-writer", agents, StringComparison.Ordinal);
        Assert.Contains("shadcn-svelte", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("strictly a last resort", agents, StringComparison.Ordinal);
        Assert.Contains("multi-viewport browser stress checks", agents, StringComparison.Ordinal);

        var svelteRulesPath = Path.Combine(temp.Path, ".claude", "rules", "svelte.md");
        var svelteRules = File.ReadAllText(svelteRulesPath);
        Assert.Contains("litespec/packs/svelte/", svelteRules, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec/core/backend-", svelteRules, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec/core/authoring#", svelteRules, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec/core/domain-model#", svelteRules, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec/packs/dotnet/", svelteRules, StringComparison.Ordinal);
        Assert.True(File.ReadAllLines(svelteRulesPath).Length < 40, "svelte rules stay under 40 lines");

        var routes = File.ReadAllText(Path.Combine(temp.Path, ".claude", "rules", "ui-routes.md"));
        Assert.Contains("Bind every route to its screen contract", routes, StringComparison.Ordinal);
        Assert.DoesNotContain("locked page type", routes, StringComparison.Ordinal);
        Assert.DoesNotContain("@litespec/ui-svelte", routes, StringComparison.Ordinal);

        Assert.Equal(0, RunSync("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync deletes the Svelte design skill copy when the project drops the svelte stack.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncDeletesSvelteSkillWhenSvelteStackDropped()
    {
        using var temp = ModelFixture.Prepare("small");
        var project = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.WriteAllText(project, File.ReadAllText(project).Replace("- dotnet", "- svelte", StringComparison.Ordinal));
        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);

        var skill = Path.Combine(temp.Path, ".agents", "skills", "litespec-svelte-design", "SKILL.md");
        Assert.True(File.Exists(skill), "svelte design skill");

        File.WriteAllText(project, File.ReadAllText(project).Replace("- svelte", "- dotnet", StringComparison.Ordinal));
        var (status, stdout, _) = RunSync("sync", "--root", temp.Path);
        Assert.Equal(0, status);
        Assert.Contains("litespec-svelte-design", stdout, StringComparison.Ordinal);
        Assert.False(File.Exists(skill), "stale svelte design skill deleted");

        Assert.Equal(0, RunSync("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync --check exits 1 listing the drifted files, and a resync clears it.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncCheckReportsDriftAndResyncClearsIt()
    {
        using var temp = ModelFixture.Prepare("small");

        var (drifted, driftedOut, _) = RunSync("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, drifted);
        Assert.Contains("AGENTS.md", driftedOut, StringComparison.Ordinal);
        Assert.Contains("files would change.", driftedOut, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(temp.Path, "AGENTS.md")));

        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);
        Assert.True(File.Exists(Path.Combine(temp.Path, "AGENTS.md")));

        Assert.Equal(0, RunSync("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync keeps the text outside the marked region and inserts the region after the heading.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncKeepsTextOutsideTheMarkedRegion()
    {
        using var temp = ModelFixture.Prepare("small");
        File.WriteAllText(Path.Combine(temp.Path, "AGENTS.md"), "# Notes\n\nOur notes.\n");

        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(Path.Combine(temp.Path, "AGENTS.md"));
        Assert.Contains("# Notes\n", text, StringComparison.Ordinal);
        Assert.Contains("Our notes.\n", text, StringComparison.Ordinal);
        Assert.Contains("<!-- generated:agent-sync -->", text, StringComparison.Ordinal);
    }

    /// <summary>Sync merges the hooks into existing settings without dropping their entries.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncMergesHooksIntoExistingSettings()
    {
        using var temp = ModelFixture.Prepare("small");
        var folder = Path.Combine(temp.Path, ".claude");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "settings.json"),
            """{"hooks": {"PostToolUse": [{"matcher": "Edit|Write", "hooks": [{"type": "command", "command": "echo kept"}]}]}}""");

        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);

        var settings = File.ReadAllText(Path.Combine(folder, "settings.json"));
        Assert.Contains("echo kept", settings, StringComparison.Ordinal);
        Assert.Contains("litespec hook post-edit", settings, StringComparison.Ordinal);
        Assert.Contains("litespec hook pre-stop", settings, StringComparison.Ordinal);

        Assert.Equal(0, RunSync("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync --help prints the usage text, and an unknown subcommand or option is a usage error.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncHelpAndUsageErrors()
    {
        using var temp = ModelFixture.Prepare("small");

        var help = RunSync("sync", "--help");
        Assert.Equal(0, help.Status);
        Assert.Contains("litespec agent sync", help.Stdout, StringComparison.Ordinal);

        Assert.Equal(2, RunSync("bogus", "--root", temp.Path).Status);
        Assert.Equal(2, RunSync("sync", "--root", temp.Path, "--bogus").Status);
    }

    /// <summary>Bare <c>litespec agent</c> with no subcommand, or with only options, is a usage error that writes nothing.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void BareAgentIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");

        var bare = RunSync();
        Assert.Equal(2, bare.Status);
        Assert.Contains("Use sync.", bare.Stdout + bare.Stderr, StringComparison.Ordinal);

        Assert.Equal(2, RunSync("--root", temp.Path).Status);
        Assert.Equal(2, RunSync("--check").Status);
        Assert.False(File.Exists(Path.Combine(temp.Path, "AGENTS.md")), "bare agent writes nothing");
    }

    /// <summary>A malformed <c>.claude/settings.json</c> stops the sync with exit 1 and keeps the file byte for byte, writing nothing else.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void MalformedSettingsArePreservedAndSyncFails()
    {
        using var temp = ModelFixture.Prepare("small");
        var folder = Path.Combine(temp.Path, ".claude");
        Directory.CreateDirectory(folder);
        var settings = Path.Combine(folder, "settings.json");
        var malformed = "{ \"hooks\": [ broken";
        File.WriteAllText(settings, malformed);

        var (status, stdout, stderr) = RunSync("sync", "--root", temp.Path);

        Assert.Equal(1, status);
        Assert.Contains("settings.json", stdout + stderr, StringComparison.Ordinal);
        Assert.Contains("left unchanged", stdout + stderr, StringComparison.Ordinal);
        Assert.Equal(
            System.Text.Encoding.UTF8.GetBytes(malformed),
            File.ReadAllBytes(settings));
        Assert.False(File.Exists(Path.Combine(temp.Path, "AGENTS.md")), "a refused sync writes nothing");

        var (check, checkOut, checkErr) = RunSync("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, check);
        Assert.Contains("left unchanged", checkOut + checkErr, StringComparison.Ordinal);
        Assert.Equal(malformed, File.ReadAllText(settings));
    }

    /// <summary>Settings whose hooks already match are left byte for byte, formatting included, and <c>--check</c> finds them current.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SettingsWithMatchingHooksAreLeftUnchanged()
    {
        using var temp = ModelFixture.Prepare("small");
        var folder = Path.Combine(temp.Path, ".claude");
        Directory.CreateDirectory(folder);
        var settings = Path.Combine(folder, "settings.json");
        var text = "{\"theme\":\"dark\",\"hooks\":{\"PostToolUse\":[{\"matcher\":\"Edit|Write\",\"hooks\":[{\"type\":\"command\",\"command\":\"litespec hook post-edit\"}]}],\"Stop\":[{\"hooks\":[{\"type\":\"command\",\"command\":\"litespec hook pre-stop\"}]}]}}";
        File.WriteAllText(settings, text);

        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);
        Assert.Equal(text, File.ReadAllText(settings));
        Assert.Equal(0, RunSync("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>A frontend area with no declared frontend of its platform falls back to its conventional glob, never to frontends of other platforms.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void GlobsForFallsBackWithoutOtherPlatformFrontends()
    {
        using var temp = ModelFixture.Prepare("small");
        var project = Path.Combine(temp.Path, ".litespec", "project.yaml");
        var text = File.ReadAllText(project).Replace(
            "frontends: []",
            "frontends:\n- name: reader\n  path: apps/reader-web\n  platform: react\n- name: writer\n  path: apps/writer-web\n  platform: blazor",
            StringComparison.Ordinal);
        File.WriteAllText(project, text);
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "reader-web"));
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "writer-web"));

        var config = ConsumerRoot.Open(temp.Path, json: false, out _);
        Assert.NotNull(config);

        var svelte = new AgentSyncCommand.Area("svelte", "docs/packs/svelte", "frontend");
        Assert.Equal(["apps/web/src/**/*"], AgentSyncCommand.GlobsFor(svelte, config));

        var react = new AgentSyncCommand.Area("react", "docs/packs/react", "frontend");
        Assert.Equal(["apps/reader-web/**/*"], AgentSyncCommand.GlobsFor(react, config));
    }

    /// <summary>Every rule file the sync wrote: the area, cursor, instruction and shared rule files.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The rule file paths.</returns>
    static IReadOnlyList<string> RuleFiles(string root) =>
        Directory.GetFiles(Path.Combine(root, ".claude"), "*.md", SearchOption.AllDirectories)
            .Concat(Directory.Exists(Path.Combine(root, ".cursor")) ? Directory.GetFiles(Path.Combine(root, ".cursor"), "*.mdc", SearchOption.AllDirectories) : [])
            .Concat(Directory.Exists(Path.Combine(root, ".github")) ? Directory.GetFiles(Path.Combine(root, ".github"), "*.md", SearchOption.AllDirectories) : [])
            .ToList();

    /// <summary>The three host twins of one dotnet layer rule file.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="layer">The layer rule file name without its extension.</param>
    /// <returns>The claude, cursor and github paths of the layer.</returns>
    static IReadOnlyList<string> LayerTwins(string root, string layer) =>
    [
        Path.Combine(root, ".claude", "rules", layer + ".md"),
        Path.Combine(root, ".cursor", "rules", layer + ".mdc"),
        Path.Combine(root, ".github", "instructions", layer + ".instructions.md"),
    ];

    /// <summary>Runs agent sync with the process console redirected, so the case reads the exit code and the output together.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code and the two output streams of the run.</returns>
    static (int Status, string Stdout, string Stderr) RunSync(params string[] args)
    {
        lock (ConsoleGate)
        {
            var stdout = new StringWriter();
            var stderr = new StringWriter();
            var previousOut = Console.Out;
            var previousError = Console.Error;
            Console.SetOut(stdout);
            Console.SetError(stderr);

            try
            {
                var status = AgentSyncCommand.Run(args);
                stdout.Flush();
                stderr.Flush();
                return (status, stdout.ToString(), stderr.ToString());
            }
            finally
            {
                Console.SetOut(previousOut);
                Console.SetError(previousError);
            }
        }
    }
}
