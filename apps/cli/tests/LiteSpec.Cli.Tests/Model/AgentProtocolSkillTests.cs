using System.Text.Json.Nodes;
using LiteSpec.Cli.Skill;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves <c>litespec sync</c> writes the skill copy under <c>.agents/skills/litespec</c>, <c>litespec check</c> reports drift there and nowhere else, and the carried skill frontmatter parses as YAML.</summary>
public sealed class AgentProtocolSkillTests
{
    /// <summary>Check blocks on skill-drift after a hand edit, and sync rewrites the copy.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "check reports skill-drift and sync rewrites the copy")]
    public void CheckReportsSkillDriftAndSyncRewritesIt()
    {
        using var fixture = PrepareSynced();
        SyncAgents(fixture.Path);
        var entry = Join(fixture.Path, ".agents/skills/litespec/SKILL.md");
        Assert.True(File.Exists(entry), "sync writes the main skill copy");
        File.WriteAllText(entry, File.ReadAllText(entry) + "drift\n");

        var drifted = TestCli.Run("check", "--root", fixture.Path);

        Assert.Equal(1, drifted.Status);
        Assert.Contains("[skill-drift]", drifted.Output, StringComparison.Ordinal);
        Assert.Contains("skill-drift (level G)", drifted.Output, StringComparison.Ordinal);

        var rewritten = TestCli.Run("sync", "--root", fixture.Path);

        Assert.True(rewritten.Status == 0, rewritten.Output);
        Assert.Contains(".agents/skills/litespec/SKILL.md", rewritten.Stdout.Replace(Path.DirectorySeparatorChar, '/'), StringComparison.Ordinal);
        Assert.DoesNotContain("drift\n", File.ReadAllText(entry), StringComparison.Ordinal);

        var checkedResult = TestCli.Run("check", "--root", fixture.Path);
        Assert.True(checkedResult.Status == 0, checkedResult.Output);
        Assert.DoesNotContain("[skill-drift]", checkedResult.Output, StringComparison.Ordinal);
    }

    /// <summary>Check stays clean when the project holds no skill copy.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "check stays clean without a skill copy")]
    public void CheckStaysCleanWithoutASkillCopy()
    {
        using var fixture = PrepareSynced();

        var result = TestCli.Run("check", "--root", fixture.Path);

        Assert.True(result.Status == 0, result.Output);
        Assert.DoesNotContain("skill-drift", result.Output, StringComparison.Ordinal);
    }

    /// <summary>Check ignores a skill copy without the marker, and sync replaces the reserved copy path.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "check ignores a skill copy without the marker")]
    public void CheckIgnoresAForeignSkillCopy()
    {
        using var fixture = PrepareSynced();
        SyncAgents(fixture.Path);
        var folder = Join(fixture.Path, ".agents/skills/litespec");
        Directory.Delete(folder, recursive: true);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "SKILL.md"), "---\nname: litespec\ndescription: Mine.\n---\n\n# Mine\n");

        var result = TestCli.Run("check", "--root", fixture.Path);

        Assert.True(result.Status == 0, result.Output);
        Assert.DoesNotContain("skill-drift", result.Output, StringComparison.Ordinal);

        var synced = TestCli.Run("sync", "--root", fixture.Path);

        Assert.True(synced.Status == 0, synced.Output);
        Assert.Contains("generated-by: litespec", File.ReadAllText(Path.Combine(folder, "SKILL.md")), StringComparison.Ordinal);
    }

    /// <summary>Check ignores a drifted marked copy under a retired skill folder.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "check ignores drift under a retired skill folder")]
    public void CheckIgnoresRetiredSkillFolders()
    {
        using var fixture = PrepareSynced();
        SyncAgents(fixture.Path);
        var folder = Join(fixture.Path, ".claude/skills/litespec");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "SKILL.md"),
            "---\nname: litespec\ndescription: Old copy.\nmetadata:\n  generated-by: litespec\n---\n\n# Old\ndrift\n");

        var result = TestCli.Run("check", "--root", fixture.Path);

        Assert.True(result.Status == 0, result.Output);
        Assert.DoesNotContain("skill-drift", result.Output, StringComparison.Ordinal);
    }

    /// <summary>Sync leaves a current skill copy alone on the next run.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "sync leaves a current skill copy alone")]
    public void SyncLeavesACurrentSkillCopyAlone()
    {
        using var fixture = PrepareSynced();
        SyncAgents(fixture.Path);
        var entry = Join(fixture.Path, ".agents/skills/litespec/SKILL.md");
        var afterFirst = File.ReadAllText(entry);

        var second = TestCli.Run("sync", "--root", fixture.Path);

        Assert.True(second.Status == 0, second.Output);
        Assert.Equal(afterFirst, File.ReadAllText(entry));
        Assert.DoesNotContain("skills/litespec", second.Stdout.Replace(Path.DirectorySeparatorChar, '/'), StringComparison.Ordinal);
    }

    /// <summary>Check blocks on an extra file in a marked copy as skill-drift, and sync removes it.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "check reports an extra file as skill-drift")]
    public void CheckReportsAnExtraFileAsDrift()
    {
        using var fixture = PrepareSynced();
        SyncAgents(fixture.Path);
        var folder = Join(fixture.Path, ".agents/skills/litespec");
        File.WriteAllText(Path.Combine(folder, "stale.md"), "stale\n");

        var drifted = TestCli.Run("check", "--root", fixture.Path);

        Assert.Equal(1, drifted.Status);
        Assert.Contains("[skill-drift]", drifted.Output, StringComparison.Ordinal);
        Assert.Contains("skill-drift (level G)", drifted.Output, StringComparison.Ordinal);

        Assert.True(TestCli.Run("sync", "--root", fixture.Path).Status == 0);
        Assert.False(File.Exists(Path.Combine(folder, "stale.md")));

        var checkedResult = TestCli.Run("check", "--root", fixture.Path);
        Assert.True(checkedResult.Status == 0, checkedResult.Output);
    }

    /// <summary>Check stays clean when CLAUDE.md does not import AGENTS.md, because the bridge is retired.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "check stays clean when CLAUDE.md does not import AGENTS.md")]
    public void CheckStaysCleanWhenClaudeDoesNotImport()
    {
        using var fixture = PrepareSynced();
        SyncAgents(fixture.Path);
        File.WriteAllText(Path.Combine(fixture.Path, "CLAUDE.md"), "# Claude\n\nOur notes.\n");

        var result = TestCli.Run("check", "--root", fixture.Path);

        Assert.True(result.Status == 0, result.Output);
        Assert.DoesNotContain("agent-protocol-unreached", result.Output, StringComparison.Ordinal);
    }

    /// <summary>The carried skill renders with the release stamp and its entry frontmatter parses as YAML.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "the carried skill renders stamped and its frontmatter parses as YAML")]
    public void CarriedSkillFrontmatterParsesAsYaml()
    {
        var templates = Path.Combine(TestCli.Repository, "templates");
        var project = SkillFiles.Render(templates, "9.9.9");

        Assert.Equal(new[] { "SKILL.md", "references/commands.md", "references/report.md" }, project.Select(file => file.RelativePath).ToArray());

        var entry = project[0].Text;
        Assert.DoesNotContain("__LITESPEC_RELEASE_METADATA__", entry, StringComparison.Ordinal);

        var front = Assert.IsType<JsonObject>(RecordText.Parse(Frontmatter(entry), yaml: true));
        Assert.Equal("litespec", Assert.IsAssignableFrom<JsonValue>(front["name"]).GetValue<string>());
        var description = Assert.IsAssignableFrom<JsonValue>(front["description"]).GetValue<string>();
        Assert.True(description.Length is > 0 and < 1024, $"The description runs {description.Length} characters.");
        Assert.Contains(".litespec/project.yaml", description, StringComparison.Ordinal);
        Assert.Contains("code", description, StringComparison.Ordinal);
        Assert.Contains("records", description, StringComparison.Ordinal);
        Assert.Contains("provision", description, StringComparison.Ordinal);
        Assert.Contains("completion report", description, StringComparison.Ordinal);
        var metadata = Assert.IsType<JsonObject>(front["metadata"]);
        Assert.Equal("litespec", Assert.IsAssignableFrom<JsonValue>(metadata["generated-by"]).GetValue<string>());
        Assert.Equal("9.9.9", Assert.IsAssignableFrom<JsonValue>(metadata["litespec-release"]).GetValue<string>());
        Assert.True(BodyLines(entry) < 200, "The skill body stays under 200 lines.");
    }

    /// <summary>Writes a heading-only agent context and runs sync, so the sync writes the region and the skill copy.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void SyncAgents(string root)
    {
        File.WriteAllText(Path.Combine(root, "AGENTS.md"), "# Notes\n\nOur notes.\n");
        var synced = TestCli.Run("sync", "--root", root);
        Assert.True(synced.Status == 0, synced.Output);
    }

    /// <summary>A consumer path from forward-slash segments.</summary>
    /// <param name="root">The consumer root or home folder.</param>
    /// <param name="relative">The forward-slash path under the root.</param>
    /// <returns>The full path.</returns>
    static string Join(string root, string relative) =>
        Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>The YAML frontmatter between the leading fences of the entry text.</summary>
    /// <param name="text">The entry file text.</param>
    /// <returns>The frontmatter without its fences.</returns>
    static string Frontmatter(string text)
    {
        var lines = text.Split('\n');
        Assert.True(lines.Length >= 2 && lines[0].Trim() == "---", "The entry opens with a frontmatter fence.");

        for (var index = 1; index < lines.Length; index++)
        {
            if (lines[index].Trim() == "---")
            {
                return string.Join('\n', lines[1..index]);
            }
        }

        throw new InvalidOperationException("The entry holds no closing frontmatter fence.");
    }

    /// <summary>The Markdown body line count after the closing frontmatter fence.</summary>
    /// <param name="text">The entry file text.</param>
    /// <returns>The body line count.</returns>
    static int BodyLines(string text)
    {
        var lines = text.Split('\n');
        var fences = 0;

        for (var index = 0; index < lines.Length; index++)
        {
            if (lines[index].Trim() == "---")
            {
                fences += 1;

                if (fences == 2)
                {
                    return lines.Length - index - 1;
                }
            }
        }

        throw new InvalidOperationException("The entry holds no closing frontmatter fence.");
    }

    /// <summary>Prepares the small fixture, removes the hand-written files that v7 sync renders as sealed generated files under Definitions and Inputs folders, and syncs so every generated file stands.</summary>
    /// <returns>The prepared fixture folder.</returns>
    static TempFolder PrepareSynced()
    {
        var fixture = ModelFixture.Prepare("small");
        var modules = Path.Combine(fixture.Path, "apps", "api", "src", "Modules");
        foreach (var file in Directory.GetFiles(modules, "*.cs", SearchOption.AllDirectories))
        {
            var segments = file.Split(Path.DirectorySeparatorChar);
            if (!file.EndsWith(".generated.cs", StringComparison.Ordinal)
                && (segments.Contains("Definitions") || segments.Contains("Inputs")))
            {
                File.Delete(file);
            }
        }

        var synced = TestCli.Run("sync", "--root", fixture.Path);
        Assert.True(synced.Status == 0, synced.Output);
        return fixture;
    }
}
