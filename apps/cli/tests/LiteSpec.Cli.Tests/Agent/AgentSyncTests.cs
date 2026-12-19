using LiteSpec.Cli.Agent;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Model;

namespace LiteSpec.Cli.Tests.Agent;

/// <summary>Proves <c>litespec sync</c> writes the thin agent context, the path-scoped rule files, and the skill copies.</summary>
[Collection("ConsoleCapture")]
public sealed class AgentSyncTests
{
    /// <summary>The console gate: command runs write to the process console, so only one runs at once.</summary>
    static readonly object ConsoleGate = new();

    /// <summary>The dotnet layer rule files sync writes under <c>.agents/rules/</c> instead of one dotnet file.</summary>
    static readonly string[] DotnetLayers = ["dotnet-domain", "dotnet-application", "dotnet-infrastructure"];

    /// <summary>Sync writes the design skills, the three dotnet layer rule files with their paths and no retired rule trees, the agent context with one generated region under 60 lines, and the hooks.</summary>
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
        Assert.True(File.Exists(Path.Combine(temp.Path, ".agents", "skills", "litespec", "SKILL.md")), "main skill");

        foreach (var layer in DotnetLayers)
        {
            Assert.True(File.Exists(LayerFile(temp.Path, layer)), layer);
        }

        Assert.False(File.Exists(Path.Combine(temp.Path, ".claude", "rules", "dotnet.md")), "no retired claude dotnet wall");
        Assert.False(File.Exists(Path.Combine(temp.Path, ".cursor", "rules", "dotnet.mdc")), "no retired cursor dotnet wall");
        Assert.False(File.Exists(Path.Combine(temp.Path, ".github", "instructions", "dotnet.instructions.md")), "no retired github dotnet wall");
        Assert.True(File.Exists(Path.Combine(temp.Path, ".agents", "rules", "spec-writing.md")), "spec writing rules");
        Assert.True(File.Exists(Path.Combine(temp.Path, ".agents", "rules", "ui-routes.md")), "route rules");
        Assert.True(File.Exists(Path.Combine(temp.Path, ".claude", "settings.json")), "claude settings");

        var agents = File.ReadAllText(Path.Combine(temp.Path, "AGENTS.md"));
        Assert.True(RegionLines(agents) < 60, "the generated region stays under 60 lines");
        Assert.Equal(1, CountOccurrences(agents, "<!-- generated:litespec -->"));
        Assert.Equal(1, CountOccurrences(agents, "<!-- /generated:litespec -->"));
        Assert.Contains("`litespec sync`", agents, StringComparison.Ordinal);
        Assert.Contains("`litespec check`", agents, StringComparison.Ordinal);
        Assert.Contains("`litespec verify`", agents, StringComparison.Ordinal);
        Assert.Contains("`litespec_task_packet`", agents, StringComparison.Ordinal);
        Assert.Contains("`litespec_check`", agents, StringComparison.Ordinal);
        Assert.Contains("`litespec_impact`", agents, StringComparison.Ordinal);
        Assert.Contains("`litespec_verify_slice`", agents, StringComparison.Ordinal);
        Assert.Contains("8-Slot Hand-Written Taxonomy", agents, StringComparison.Ordinal);
        Assert.Contains("Persistence and extensions: postgresql with marten; extensions none.", agents, StringComparison.Ordinal);

        Assert.False(File.Exists(Path.Combine(temp.Path, ".agents", "rules", "svelte.md")), "no svelte rules");

        foreach (var file in RuleFiles(temp.Path))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("litespec/packs/svelte#", text, StringComparison.Ordinal);
        }

        var domain = File.ReadAllText(LayerFile(temp.Path, "dotnet-domain"));
        Assert.Contains("**/Domain/**", domain, StringComparison.Ordinal);
        Assert.Contains("**/Rulebooks/**", domain, StringComparison.Ordinal);

        var application = File.ReadAllText(LayerFile(temp.Path, "dotnet-application"));
        Assert.Contains("**/Application/**", application, StringComparison.Ordinal);
        Assert.Contains("**/ReadModels/**", application, StringComparison.Ordinal);

        var infrastructure = File.ReadAllText(LayerFile(temp.Path, "dotnet-infrastructure"));
        Assert.Contains("**/Infrastructure/**", infrastructure, StringComparison.Ordinal);
        Assert.Contains("**/Ports/**", infrastructure, StringComparison.Ordinal);
        Assert.Contains("**/WebApi/**", infrastructure, StringComparison.Ordinal);
        Assert.Contains("**/Mcp/**", infrastructure, StringComparison.Ordinal);
        Assert.Contains("**/Contracts/**", infrastructure, StringComparison.Ordinal);

        foreach (var layer in DotnetLayers)
        {
            var lines = File.ReadAllLines(LayerFile(temp.Path, layer));
            Assert.True(lines.Length < 40, $"{layer} stays under 40 lines");

            foreach (var line in lines.Where(line => line.StartsWith("- ", StringComparison.Ordinal)))
            {
                Assert.Contains("litespec", line, StringComparison.Ordinal);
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

    /// <summary>Sync writes the Svelte design skill and no dotnet layer rule files for a project with the svelte stack, and the svelte rule file carries only Svelte and user interface provisions under 40 lines.</summary>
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
            Assert.False(File.Exists(LayerFile(temp.Path, layer)), $"no {layer} file");
        }

        Assert.True(File.Exists(Path.Combine(temp.Path, ".agents", "rules", "svelte.md")), "svelte rules");

        var skill = Path.Combine(temp.Path, ".agents", "skills", "litespec-svelte-design", "SKILL.md");
        Assert.True(File.Exists(skill), "svelte design skill");
        Assert.Contains("litespec-release:", File.ReadAllText(skill), StringComparison.Ordinal);

        var agents = File.ReadAllText(Path.Combine(temp.Path, "AGENTS.md"));
        Assert.True(RegionLines(agents) < 60, "the generated region stays under 60 lines");
        Assert.DoesNotContain("litespec-domain-design", agents, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec-application-design", agents, StringComparison.Ordinal);
        Assert.Contains("Persistence and extensions: extensions none.", agents, StringComparison.Ordinal);

        var svelteRulesPath = Path.Combine(temp.Path, ".agents", "rules", "svelte.md");
        var svelteRules = File.ReadAllText(svelteRulesPath);
        Assert.Contains("litespec/packs/svelte/", svelteRules, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec/core/backend-", svelteRules, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec/core/authoring#", svelteRules, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec/core/domain-model#", svelteRules, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec/packs/dotnet/", svelteRules, StringComparison.Ordinal);
        Assert.True(File.ReadAllLines(svelteRulesPath).Length < 40, "svelte rules stay under 40 lines");

        var routes = File.ReadAllText(Path.Combine(temp.Path, ".agents", "rules", "ui-routes.md"));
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
        Assert.Contains("<!-- generated:litespec -->", text, StringComparison.Ordinal);
    }

    /// <summary>Sync collapses a retired agent-sync region and a retired agent-protocol region in one file into a single generated region.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncCollapsesLegacyRegionsIntoOne()
    {
        using var temp = ModelFixture.Prepare("small");
        File.WriteAllText(
            Path.Combine(temp.Path, "AGENTS.md"),
            "# Notes\n\n<!-- generated:agent-sync -->\nold sync region\n<!-- /generated:agent-sync -->\n\nBetween the regions.\n\n<!-- generated:agent-protocol -->\nold protocol region\n<!-- /generated:agent-protocol -->\n\nAfter the regions.\n");

        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);

        var text = File.ReadAllText(Path.Combine(temp.Path, "AGENTS.md"));
        Assert.Equal(1, CountOccurrences(text, "<!-- generated:litespec -->"));
        Assert.Equal(1, CountOccurrences(text, "<!-- /generated:litespec -->"));
        Assert.DoesNotContain("generated:agent-sync", text, StringComparison.Ordinal);
        Assert.DoesNotContain("generated:agent-protocol", text, StringComparison.Ordinal);
        Assert.DoesNotContain("old sync region", text, StringComparison.Ordinal);
        Assert.DoesNotContain("old protocol region", text, StringComparison.Ordinal);
        Assert.Contains("Between the regions.\n", text, StringComparison.Ordinal);
        Assert.Contains("After the regions.\n", text, StringComparison.Ordinal);

        Assert.Equal(0, RunSync("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync names the dotnet tool command form in the generated region when the project holds a tool manifest.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncUsesTheToolCommandFormWhenAManifestExists()
    {
        using var temp = ModelFixture.Prepare("small");
        var manifest = Path.Combine(temp.Path, ".config", "dotnet-tools.json");
        Directory.CreateDirectory(Path.GetDirectoryName(manifest)!);
        File.WriteAllText(manifest, "{}\n");

        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);

        var agents = File.ReadAllText(Path.Combine(temp.Path, "AGENTS.md"));
        Assert.Contains("`dotnet litespec sync`", agents, StringComparison.Ordinal);
        Assert.Contains("`dotnet litespec check`", agents, StringComparison.Ordinal);
        Assert.Contains("`dotnet litespec verify`", agents, StringComparison.Ordinal);
        Assert.Contains("`dotnet litespec serve`", agents, StringComparison.Ordinal);
    }

    /// <summary>Sync deletes marked copies under the retired skill folders and marked files in the retired rule trees, and leaves a foreign skill folder alone.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void SyncDeletesRetiredSkillCopiesAndRuleTrees()
    {
        using var temp = ModelFixture.Prepare("small");
        var marked = "---\nname: litespec\ndescription: Old copy.\nmetadata:\n  generated-by: litespec\n---\n\n# Old\n";
        var claudeSkill = Path.Combine(temp.Path, ".claude", "skills", "litespec");
        Directory.CreateDirectory(Path.Combine(claudeSkill, "references"));
        File.WriteAllText(Path.Combine(claudeSkill, "SKILL.md"), marked);
        File.WriteAllText(Path.Combine(claudeSkill, "references", "commands.md"), "# Old Commands\n");
        var opencodeSkill = Path.Combine(temp.Path, ".opencode", "skills", "litespec");
        Directory.CreateDirectory(opencodeSkill);
        File.WriteAllText(Path.Combine(opencodeSkill, "SKILL.md"), marked);
        var foreign = Path.Combine(temp.Path, ".claude", "skills", "other-tool");
        Directory.CreateDirectory(foreign);
        File.WriteAllText(Path.Combine(foreign, "SKILL.md"), "# Mine\n");

        var marker = "<!-- Generated by litespec sync. Do not edit by hand; run litespec sync. -->\n";
        PlantMarked(temp.Path, Path.Combine(".claude", "rules", "dotnet.md"), marker);
        PlantMarked(temp.Path, Path.Combine(".cursor", "rules", "dotnet.mdc"), marker);
        PlantMarked(temp.Path, Path.Combine(".github", "instructions", "dotnet.instructions.md"), marker);

        var (status, stdout, _) = RunSync("sync", "--root", temp.Path);
        Assert.Equal(0, status);
        Assert.Contains(".claude/skills/litespec", stdout.Replace(Path.DirectorySeparatorChar, '/'), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(claudeSkill, "SKILL.md")), "retired claude skill entry deleted");
        Assert.False(File.Exists(Path.Combine(claudeSkill, "references", "commands.md")), "retired claude skill reference deleted");
        Assert.False(File.Exists(Path.Combine(opencodeSkill, "SKILL.md")), "retired opencode skill entry deleted");
        Assert.False(File.Exists(Path.Combine(temp.Path, ".claude", "rules", "dotnet.md")), "retired claude rule deleted");
        Assert.False(File.Exists(Path.Combine(temp.Path, ".cursor", "rules", "dotnet.mdc")), "retired cursor rule deleted");
        Assert.False(File.Exists(Path.Combine(temp.Path, ".github", "instructions", "dotnet.instructions.md")), "retired github rule deleted");
        Assert.True(File.Exists(Path.Combine(foreign, "SKILL.md")), "foreign skill folder left alone");

        Assert.Equal(0, RunSync("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Sync stops with exit 1 and writes nothing when a stale generated file cannot be read.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void UnreadableStaleFileFailsTheSync()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
        {
            return;
        }

        using var temp = ModelFixture.Prepare("small");
        var stale = Path.Combine(temp.Path, ".claude", "rules", "dotnet.md");
        PlantMarked(temp.Path, Path.Combine(".claude", "rules", "dotnet.md"), "<!-- Generated by litespec sync. -->\n");
        File.SetUnixFileMode(stale, (UnixFileMode)0);

        try
        {
            var (status, stdout, stderr) = RunSync("sync", "--root", temp.Path);

            Assert.Equal(1, status);
            Assert.Contains("dotnet.md", stdout + stderr, StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(temp.Path, "AGENTS.md")), "a refused sync writes nothing");
        }
        finally
        {
            File.SetUnixFileMode(stale, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        Assert.Equal(0, RunSync("sync", "--root", temp.Path).Status);
        Assert.False(File.Exists(stale), "the stale file is deleted once it can be read");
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
        Assert.Contains("Usage: litespec sync", help.Stdout, StringComparison.Ordinal);

        Assert.Equal(2, RunSync("bogus", "--root", temp.Path).Status);
        Assert.Equal(2, RunSync("sync", "--root", temp.Path, "--bogus").Status);
    }

    /// <summary>Sync with no subcommand, or with only options, is a usage error that writes nothing.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void BareSyncIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");

        var bare = RunSync();
        Assert.Equal(2, bare.Status);
        Assert.Contains("Use sync.", bare.Stdout + bare.Stderr, StringComparison.Ordinal);

        Assert.Equal(2, RunSync("--root", temp.Path).Status);
        Assert.Equal(2, RunSync("--check").Status);
        Assert.False(File.Exists(Path.Combine(temp.Path, "AGENTS.md")), "a bare sync writes nothing");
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

    /// <summary>Every rule file the sync wrote under <c>.agents/rules/</c>.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The rule file paths.</returns>
    static IReadOnlyList<string> RuleFiles(string root) =>
        Directory.GetFiles(Path.Combine(root, ".agents", "rules"), "*.md", SearchOption.AllDirectories).ToList();

    /// <summary>The path of one dotnet layer rule file.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="layer">The layer rule file name without its extension.</param>
    /// <returns>The rule file path under <c>.agents/rules/</c>.</returns>
    static string LayerFile(string root, string layer) =>
        Path.Combine(root, ".agents", "rules", layer + ".md");

    /// <summary>The number of lines from the opening fence of the generated region to its closing fence, inclusive.</summary>
    /// <param name="text">The agent context text.</param>
    /// <returns>The region line count, or the total line count when no region stands.</returns>
    static int RegionLines(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var open = Array.FindIndex(lines, line => line.Contains("generated:litespec", StringComparison.Ordinal));
        var close = Array.FindIndex(lines, line => line.Contains("/generated:litespec", StringComparison.Ordinal));

        return open >= 0 && close >= open ? close - open + 1 : lines.Length;
    }

    /// <summary>How many times one marker occurs in a text.</summary>
    /// <param name="text">The text to count in.</param>
    /// <param name="marker">The marker to count.</param>
    /// <returns>The occurrence count.</returns>
    static int CountOccurrences(string text, string marker)
    {
        var count = 0;
        var at = 0;

        int found;

        while ((found = text.IndexOf(marker, at, StringComparison.Ordinal)) >= 0)
        {
            count += 1;
            at = found + marker.Length;
        }

        return count;
    }

    /// <summary>Writes one marked stale file under the fixture root.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="relative">The file path under the root.</param>
    /// <param name="text">The file text.</param>
    static void PlantMarked(string root, string relative, string text)
    {
        var target = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, text);
    }

    /// <summary>Runs the agent sync with the process console redirected, so the case reads the exit code and the output together.</summary>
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
