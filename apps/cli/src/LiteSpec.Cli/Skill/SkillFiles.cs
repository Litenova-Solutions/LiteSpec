using System.Text.Json.Nodes;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Skill;

/// <summary>
///     The LiteSpec skill files: the generator that renders the skill copy from the
///     carried release, the folder under <c>.agents/skills/</c> the sync writes it to,
///     and the marker that tells a copy this tool wrote from a folder it must leave alone.
/// </summary>
/// <follows>litespec/core/agent#keep-the-agent-protocol-current</follows>
static class SkillFiles
{
    /// <summary>The skill name: the folder name and the frontmatter name of every copy.</summary>
    internal const string SkillName = "litespec";

    /// <summary>The entry file of a copy, holding the frontmatter with the marker.</summary>
    internal const string FileName = "SKILL.md";

    /// <summary>The placeholder on its own line inside the template metadata, replaced with the release stamp.</summary>
    internal const string Placeholder = "__LITESPEC_RELEASE_METADATA__";

    /// <summary>The marker value: every generated copy carries it as metadata.generated-by.</summary>
    internal const string GeneratedBy = "litespec";

    /// <summary>The template files of one copy, as forward-slash paths under templates/skill/litespec/.</summary>
    static readonly string[] Sources = ["SKILL.md", "references/commands.md", "references/report.md"];

    /// <summary>
    ///     Renders every file of one skill copy from the release templates, stamping the
    ///     entry file with the release when one is named.
    /// </summary>
    /// <param name="templatesRoot">The release templates folder that holds skill/litespec/.</param>
    /// <param name="release">The carried release for the stamp, or null for no stamp.</param>
    /// <returns>Every file of the copy: its forward-slash path under the skill folder and its text.</returns>
    /// <exception cref="IOException">A template file is missing, or the entry file carries no placeholder line.</exception>
    /// <exception cref="UnauthorizedAccessException">A template file cannot be read.</exception>
    public static IReadOnlyList<(string RelativePath, string Text)> Render(string templatesRoot, string? release)
    {
        var files = new List<(string RelativePath, string Text)>(Sources.Length);

        foreach (var relative in Sources)
        {
            var source = Path.Combine(templatesRoot, "skill", SkillName, relative.Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(source))
            {
                throw new IOException($"The LiteSpec release holds no readable templates/skill/{SkillName}/{relative}.");
            }

            var text = File.ReadAllText(source);

            if (relative == FileName)
            {
                text = Stamp(text, release);
            }

            files.Add((relative, text));
        }

        return files;
    }

    /// <summary>The skill folder at project scope: the one folder the sync writes the copy to.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>The absolute skill folder under the consumer root.</returns>
    public static string ProjectFolder(string root) =>
        Path.Combine(root, ".agents", "skills", SkillName);

    /// <summary>Whether the folder holds a skill copy this tool wrote, identified by its frontmatter marker.</summary>
    /// <param name="skillFolder">The candidate skill folder.</param>
    /// <returns>True when the folder's entry file carries the marker in its frontmatter metadata; otherwise false.</returns>
    public static bool CarriesMarker(string skillFolder)
    {
        string text;

        try
        {
            text = File.ReadAllText(Path.Combine(skillFolder, FileName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        if (Frontmatter(text) is not { } front)
        {
            return false;
        }

        JsonNode? node;

        try
        {
            node = RecordText.Parse(front, yaml: true);
        }
        catch (JsonTextException)
        {
            return false;
        }

        return node is JsonObject root
            && root["metadata"] is JsonObject metadata
            && metadata["generated-by"] is JsonValue marker
            && marker.TryGetValue<string>(out var value)
            && value == GeneratedBy;
    }

    /// <summary>Stamps the entry text with the release, or removes the placeholder line when no release is named.</summary>
    /// <param name="text">The template entry text.</param>
    /// <param name="release">The carried release for the stamp, or null for no stamp.</param>
    /// <returns>The entry text with the placeholder line stamped or removed.</returns>
    /// <exception cref="IOException">The entry text carries no placeholder line.</exception>
    static string Stamp(string text, string? release)
    {
        if (!text.Contains(Placeholder, StringComparison.Ordinal))
        {
            throw new IOException($"The LiteSpec release holds no {Placeholder} line in templates/skill/{SkillName}/{FileName}.");
        }

        // The placeholder stands alone on its line, so no stamp removes the
        // line with its break; a stamp takes the stamp with its indent.
        return release is null
            ? text.Replace(Placeholder + "\r\n", "", StringComparison.Ordinal)
                .Replace(Placeholder + "\n", "", StringComparison.Ordinal)
                .Replace(Placeholder, "", StringComparison.Ordinal)
            : text.Replace(Placeholder, $"  litespec-release: {release}", StringComparison.Ordinal);
    }

    /// <summary>The YAML frontmatter between the leading fences of the entry text, or null when it holds none.</summary>
    /// <param name="text">The entry file text.</param>
    /// <returns>The frontmatter without its fences, or null.</returns>
    static string? Frontmatter(string text)
    {
        var lines = text.Split('\n');

        if (lines.Length < 2 || lines[0].Trim() != "---")
        {
            return null;
        }

        for (var index = 1; index < lines.Length; index++)
        {
            if (lines[index].Trim() == "---")
            {
                return string.Join('\n', lines[1..index]);
            }
        }

        return null;
    }
}
