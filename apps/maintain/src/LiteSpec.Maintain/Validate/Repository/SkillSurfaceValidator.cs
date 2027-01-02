using System.Globalization;
using System.Text.RegularExpressions;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     Verifies CLI command surface parity and MCP serve tool surface parity across
///     <c>CliEntry.cs</c>, <c>ServeTools.cs</c>, <c>docs/cli/</c>, <c>README.md</c>,
///     <c>AGENTS.md</c>, and <c>templates/skill/litespec/</c>, and checks that every
///     <c>LSxxxx</c> rule cited in docs prose exists in <see cref="RuleCatalog" />.
/// </summary>
internal sealed class SkillSurfaceValidator
{
    /// <summary>The CLI entry source, relative to the repository root.</summary>
    private const string CliEntryRelative = "apps/cli/src/LiteSpec.Cli/CliEntry.cs";

    /// <summary>The serve tools source, relative to the repository root.</summary>
    private const string ServeRelative = "apps/mcp/src/LiteSpec.Mcp/Serve/ServeTools.cs";

    /// <summary>The skill guide, relative to the repository root.</summary>
    private const string SkillRelative = "templates/skill/litespec/SKILL.md";

    /// <summary>The skill command reference, relative to the repository root.</summary>
    private const string CommandsRelative = "templates/skill/litespec/references/commands.md";

    /// <summary>The serve command documentation page.</summary>
    private const string ServeDocRelative = "docs/cli/serve.md";

    /// <summary>The CLI command index page.</summary>
    private const string CliIndexRelative = "docs/cli/README.md";

    /// <summary>The pattern that captures a CLI top-level command dispatch branch in CliEntry.cs.</summary>
    private static readonly Regex CliCommandPattern = new(@"""([a-z][a-z0-9-]*)""\s*=>", RegexOptions.Compiled);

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

    /// <summary>The pattern matching Roslyn rule identifiers cited in prose.</summary>
    private static readonly Regex RoslynRulePattern = new(@"\bLS\d{4}\b", RegexOptions.Compiled);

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

    /// <summary>Checks CLI command parity, MCP tool surface parity, and Roslyn rule citations.</summary>
    /// <param name="readersByRelative">Parsed Markdown pages keyed by repository-relative path.</param>
    internal void CheckSurfaceParity(IReadOnlyDictionary<string, PageReader> readersByRelative)
    {
        CheckCliCommands();
        CheckMcpSurface();
        CheckCitedRoslynRules(readersByRelative);
    }

    /// <summary>Checks that every command dispatched in <c>CliEntry.cs</c> has a page in <c>docs/cli/</c> and appears in core references.</summary>
    private void CheckCliCommands()
    {
        var cliFile = JoinRoot(Context.Root, CliEntryRelative);
        if (!File.Exists(cliFile))
        {
            return;
        }

        var text = FileText.ReadText(cliFile);
        var runStart = text.IndexOf("public static int Run(", StringComparison.Ordinal);
        var recordStart = text.IndexOf("static int Record(", StringComparison.Ordinal);
        if (runStart < 0 || recordStart <= runStart)
        {
            return;
        }

        var dispatchBlock = text[runStart..recordStart];
        var commands = CliCommandPattern.Matches(dispatchBlock)
            .Select(match => match.Groups[1].Value)
            .Where(name => name is not ("help" or "--help" or "-h" or "--version"))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (commands.Count == 0)
        {
            return;
        }

        foreach (var command in commands)
        {
            var docRelative = $"docs/cli/{command}.md";
            if (!File.Exists(JoinRoot(Context.Root, docRelative)))
            {
                Context.Add(docRelative, 1, MaintainerDiagnostics.Codes.CommandSurfaceDrift, $"CLI command '{command}' has no documentation page at '{docRelative}'");
            }
        }

        foreach (var target in new[] { CliIndexRelative, "README.md", "AGENTS.md", CommandsRelative })
        {
            var file = JoinRoot(Context.Root, target);
            if (!File.Exists(file))
            {
                continue;
            }

            var content = FileText.ReadText(file);
            foreach (var command in commands)
            {
                if (!content.Contains($"`{command}`", StringComparison.Ordinal)
                    && !content.Contains($"litespec {command}", StringComparison.Ordinal)
                    && !content.Contains($"({command}.md)", StringComparison.Ordinal))
                {
                    Context.Add(target, 1, MaintainerDiagnostics.Codes.CommandSurfaceDrift, $"CLI command '{command}' is not listed in '{target}'");
                }
            }
        }
    }

    /// <summary>Checks MCP serve tool parity across skill files, docs/cli/serve.md, README.md, and AGENTS.md.</summary>
    private void CheckMcpSurface()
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

        CheckSurfaceFile(SkillRelative, tools, caps, packetCap, requireCapMention: true);
        CheckSurfaceFile(CommandsRelative, tools, caps, packetCap, requireCapMention: true);
        CheckSurfaceFile(ServeDocRelative, tools, caps, packetCap, requireCapMention: false);
        CheckSurfaceFile("README.md", tools, caps, packetCap, requireCapMention: false);
        CheckSurfaceFile("AGENTS.md", tools, caps, packetCap, requireCapMention: false);
    }

    /// <summary>Checks one document against the declared MCP tools and caps.</summary>
    /// <param name="relative">The file path, relative to the repository root.</param>
    /// <param name="tools">The declared serve tool names.</param>
    /// <param name="caps">The declared output cap values.</param>
    /// <param name="packetCap">The declared packet cap, or zero when none is declared.</param>
    /// <param name="requireCapMention">Whether the file must explicitly state the character cap.</param>
    private void CheckSurfaceFile(string relative, List<string> tools, HashSet<int> caps, int packetCap, bool requireCapMention)
    {
        var file = JoinRoot(Context.Root, relative);
        if (!File.Exists(file))
        {
            Context.Add(relative, 1, MaintainerDiagnostics.Codes.SkillSurfaceDrift, "the surface file is missing");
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

        if (requireCapMention)
        {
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

    /// <summary>Verifies that every <c>LSxxxx</c> rule ID cited in docs prose exists in <see cref="RuleCatalog.Roslyn"/>.</summary>
    /// <param name="readersByRelative">Parsed Markdown pages keyed by repository-relative path.</param>
    private void CheckCitedRoslynRules(IReadOnlyDictionary<string, PageReader> readersByRelative)
    {
        var active = RuleCatalog.Roslyn.Select(rule => rule.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var (relative, reader) in readersByRelative)
        {
            if (!relative.StartsWith("docs/", StringComparison.Ordinal))
            {
                continue;
            }

            for (var index = 0; index < reader.Lines.Length; index++)
            {
                if (reader.FencedLines.Contains(index + 1) || reader.GeneratedLines.Contains(index + 1))
                {
                    continue;
                }

                foreach (Match match in RoslynRulePattern.Matches(reader.Lines[index]))
                {
                    if (!active.Contains(match.Value))
                    {
                        Context.Add(relative, index + 1, MaintainerDiagnostics.Codes.ManifestAnalyzerRule, $"'{match.Value}' is cited but does not exist in the active RuleCatalog");
                    }
                }
            }
        }
    }
}
