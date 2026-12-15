using System.Globalization;
using System.Text.RegularExpressions;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     The skill surface checks: every serve tool name, the serve tool count, and
///     the packet cap declared in <c>ServeTools.cs</c> are accurately listed in
///     the skill guide and its command reference, and the skill files name no
///     serve tool the source does not declare.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal sealed class SkillSurfaceValidator
{
    /// <summary>The serve tools source, relative to the repository root.</summary>
    private const string ServeRelative = "apps/cli/src/LiteSpec.Cli/Serve/ServeTools.cs";

    /// <summary>The skill guide, relative to the repository root.</summary>
    private const string SkillRelative = "templates/skill/litespec/SKILL.md";

    /// <summary>The skill command reference, relative to the repository root.</summary>
    private const string CommandsRelative = "templates/skill/litespec/references/commands.md";

    /// <summary>The pattern that captures a declared serve tool name.</summary>
    private static readonly Regex ToolNamePattern = new(@"const string \w+Name = ""(litespec_[a-z_]+)""", RegexOptions.Compiled);

    /// <summary>The pattern that captures a declared output cap.</summary>
    private static readonly Regex CapPattern = new(@"\b(PacketCap|OutputCap)\s*=\s*([\d_]+)", RegexOptions.Compiled);

    /// <summary>The pattern that finds a serve tool token in prose.</summary>
    private static readonly Regex ToolTokenPattern = new(@"\blitespec_[a-z_]+\b", RegexOptions.Compiled);

    /// <summary>The pattern that captures a stated character cap.</summary>
    private static readonly Regex CharacterCapPattern = new(@"([\d,]+)\s*(?:-|)\s*(?:char|character)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The pattern that captures a stated tool count.</summary>
    private static readonly Regex ToolCountPattern = new(@"\b(one|two|three|four|five|six|seven|eight|nine|ten)\s+tools\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The number word for each stated tool count.</summary>
    private static readonly Dictionary<string, int> CountWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["one"] = 1,
        ["two"] = 2,
        ["three"] = 3,
        ["four"] = 4,
        ["five"] = 5,
        ["six"] = 6,
        ["seven"] = 7,
        ["eight"] = 8,
        ["nine"] = 9,
        ["ten"] = 10,
    };

    /// <summary>Initializes a new instance of the <see cref="SkillSurfaceValidator"/> class.</summary>
    /// <param name="context">The shared validation context.</param>
    public SkillSurfaceValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    /// <summary>Checks the skill surface against the serve tools the source declares.</summary>
    internal void CheckSkillSurface()
    {
        var serveFile = JoinRoot(Context.Root, ServeRelative);
        if (!File.Exists(serveFile))
        {
            return;
        }

        var serveText = FileText.ReadText(serveFile);
        var tools = ToolNamePattern.Matches(serveText).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal).ToList();
        var caps = new HashSet<int>();
        var packetCap = 0;
        foreach (Match match in CapPattern.Matches(serveText))
        {
            var value = int.Parse(match.Groups[2].Value.Replace("_", "", StringComparison.Ordinal), CultureInfo.InvariantCulture);
            caps.Add(value);
            if (match.Groups[1].Value == "PacketCap")
            {
                packetCap = value;
            }
        }

        CheckSkillFile(SkillRelative, tools, caps, packetCap);
        CheckSkillFile(CommandsRelative, tools, caps, packetCap);
    }

    /// <summary>Checks one skill file against the declared tools and caps.</summary>
    /// <param name="relative">The skill file path, relative to the repository root.</param>
    /// <param name="tools">The declared serve tool names.</param>
    /// <param name="caps">The declared output cap values.</param>
    /// <param name="packetCap">The declared packet cap, or zero when none is declared.</param>
    private void CheckSkillFile(string relative, List<string> tools, HashSet<int> caps, int packetCap)
    {
        var file = JoinRoot(Context.Root, relative);
        if (!File.Exists(file))
        {
            Context.Add(relative, 1, MaintainerDiagnostics.Codes.SkillSurfaceDrift, "the skill file is missing");
            return;
        }

        var text = FileText.ReadText(file);
        var declared = new HashSet<string>(tools, StringComparer.Ordinal);
        foreach (var tool in tools)
        {
            if (!text.Contains(tool, StringComparison.Ordinal))
            {
                Context.Add(relative, 1, MaintainerDiagnostics.Codes.SkillSurfaceDrift, $"serve tool '{tool}' is not listed");
            }
        }

        var lines = PageText.SplitLines(text);
        var reported = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < lines.Length; index++)
        {
            foreach (Match token in ToolTokenPattern.Matches(lines[index]))
            {
                if (!declared.Contains(token.Value) && reported.Add(token.Value))
                {
                    Context.Add(relative, index + 1, MaintainerDiagnostics.Codes.SkillSurfaceDrift, $"'{token.Value}' names no serve tool the source declares");
                }
            }

            foreach (Match count in ToolCountPattern.Matches(lines[index]))
            {
                if (CountWords.TryGetValue(count.Groups[1].Value, out var stated) && stated != tools.Count)
                {
                    Context.Add(relative, index + 1, MaintainerDiagnostics.Codes.SkillSurfaceDrift, $"the file states {stated} serve tools but the source declares {tools.Count}");
                }
            }

            if (packetCap > 0)
            {
                foreach (Match cap in CharacterCapPattern.Matches(lines[index]))
                {
                    if (int.TryParse(cap.Groups[1].Value.Replace(",", "", StringComparison.Ordinal), CultureInfo.InvariantCulture, out var stated)
                        && stated != packetCap)
                    {
                        Context.Add(relative, index + 1, MaintainerDiagnostics.Codes.SkillSurfaceDrift, $"the file states a cap of {stated} characters but the source declares {packetCap}");
                    }
                }
            }
        }

        foreach (var cap in caps)
        {
            var formatted = cap.ToString("N0", CultureInfo.InvariantCulture);
            if (!text.Contains(formatted, StringComparison.Ordinal) && !text.Contains(cap.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
            {
                Context.Add(relative, 1, MaintainerDiagnostics.Codes.SkillSurfaceDrift, $"the declared cap of {formatted} characters is not stated");
            }
        }
    }
}
