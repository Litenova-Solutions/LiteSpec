using LiteSpec.Cli.Skill;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.ProseText;

namespace LiteSpec.Cli.Model.Checks.Governance;

/// <summary>
///     The agent protocol checks: the project's <c>AGENTS.md</c> holds the single
///     <c>generated:litespec</c> region, the region matches what <c>litespec sync</c>
///     writes for the carried release, and the skill copy under <c>.agents/skills/</c>
///     matches what the carried release generates.
/// </summary>
/// <follows>litespec/core/agent#keep-the-agent-protocol-current</follows>
internal static class AgentProtocolChecks
{
    /// <summary>The finding code for an <c>AGENTS.md</c> with no region.</summary>
    internal const string MissingCode = "agent-protocol-missing";

    /// <summary>The finding code for a region that differs from the rendered one.</summary>
    internal const string DriftCode = "agent-protocol-drift";

    /// <summary>The finding code for a project skill copy that differs from the generated one.</summary>
    internal const string SkillDriftCode = "skill-drift";

    /// <summary>The finding code for an <c>AGENTS.md</c> exceeding the 120-line budget.</summary>
    internal const string OversizedCode = "agent-context-oversized";

    /// <summary>The maximum total line count allowed for a consumer <c>AGENTS.md</c>.</summary>
    internal const int MaxAgentsLines = 120;

    /// <summary>Reports agent-context-oversized when <c>AGENTS.md</c> exceeds 120 total lines.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunOversized(ProjectModel model, List<Finding> findings)
    {
        var file = Path.Combine(model.Config.Root, AgentProtocol.FileName);

        if (!File.Exists(file))
        {
            return;
        }

        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        var lineCount = text.Length == 0 ? 0 : text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n').Length;

        if (lineCount > MaxAgentsLines)
        {
            findings.Add(new Finding(
                OversizedCode,
                $"AGENTS.md holds {lineCount} lines, exceeding the {MaxAgentsLines}-line limit; trim hand-written prose and keep path-scoped rules in .agents/rules/.",
                file,
                MaxAgentsLines + 1,
                null));
        }
    }

    /// <summary>Reports agent-protocol-missing and agent-protocol-drift for the project's <c>AGENTS.md</c>.</summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunRegion(ProjectModel model, List<Finding> findings)
    {
        var file = Path.Combine(model.Config.Root, AgentProtocol.FileName);

        // A project without an agent context has no region to keep current; init writes one.
        if (!File.Exists(file))
        {
            return;
        }

        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        var match = AgentProtocol.FindRegion(text);

        if (match is null)
        {
            findings.Add(new Finding(MissingCode, "AGENTS.md holds no generated:litespec region.", file, 1, null));
            return;
        }

        if (AgentProtocol.ExpectedRegionPattern(model) is not { } expected)
        {
            return;
        }

        // Both sides are compared with LF endings, so a CRLF page never drifts on its line endings alone. The package
        // version and the docs folder depend on the install that rendered the region, so each matches any one-line value.
        var actual = match.Value.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var wanted = expected.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        if (actual.Length != wanted.Length || actual.Where((line, index) => !LineMatches(line, wanted[index])).Any())
        {
            findings.Add(new Finding(DriftCode, "The generated:litespec region in AGENTS.md differs from what litespec sync writes.", file, LineOf(LineStarts(text), match.Index), null));
        }
    }

    /// <summary>Reports skill-drift for the project-scope skill copy under <c>.agents/skills/litespec</c> when it differs from what the carried release generates. Copies under the retired agent skill folders are not scanned.</summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunSkill(ProjectModel model, List<Finding> findings)
    {
        if (AgentProtocol.ExpectedSkills() is not { } expected)
        {
            return;
        }

        var folder = SkillFiles.ProjectFolder(model.Config.Root);

        if (!Directory.Exists(folder) || !SkillFiles.CarriesMarker(folder))
        {
            return;
        }

        if (!AgentProtocol.SkillDrifted(folder, expected))
        {
            return;
        }

        var entry = Path.Combine(folder, SkillFiles.FileName);
        findings.Add(new Finding(SkillDriftCode, "The project-scope skill copy under '.agents/skills/litespec' differs from what the carried release generates.", entry, 1, null));
    }

    /// <summary>
    ///     Whether one region line matches its expected line. A line holding the package version or docs marker matches
    ///     when it starts with the text before the marker and ends with the text after it, since both values depend on the
    ///     install that rendered the region; every other line matches only itself.
    /// </summary>
    /// <param name="actual">The line in the project's region.</param>
    /// <param name="wanted">The expected line, which may hold one marker.</param>
    /// <returns>True when the line matches.</returns>
    static bool LineMatches(string actual, string wanted)
    {
        foreach (var marker in new[] { AgentProtocol.PackageMarker, AgentProtocol.DocsMarker })
        {
            var at = wanted.IndexOf(marker, StringComparison.Ordinal);
            if (at >= 0)
            {
                var prefix = wanted[..at];
                var suffix = wanted[(at + marker.Length)..];
                return actual.Length > prefix.Length + suffix.Length
                    && actual.StartsWith(prefix, StringComparison.Ordinal)
                    && actual.EndsWith(suffix, StringComparison.Ordinal);
            }
        }

        return string.Equals(actual, wanted, StringComparison.Ordinal);
    }
}
