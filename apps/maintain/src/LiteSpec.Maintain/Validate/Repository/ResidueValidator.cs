using System.Text.RegularExpressions;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     Zero-residue guard: fails validation if banned legacy dialects, retired command names,
///     proprietary consumer names, or prose-provision boilerplate appear in active docs, skills,
///     or top-level repository files.
/// </summary>
internal sealed class ResidueValidator
{
    /// <summary>Banned legacy dialect and proprietary consumer terms (split so this file never triggers itself).</summary>
    private static readonly (string Label, Regex Pattern)[] BannedTerms =
    [
        ("Mar" + "ten", WholeWord("Mar" + "ten")),
        ("Entity " + "Framework", WholeWord("Entity\\s+" + "Framework")),
        ("Ef" + "Core", WholeWord("Ef" + "Core")),
        ("xunit." + "v3", new Regex(@"\bxunit\.v3\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled)),
        ("Awesome" + "Assertions", WholeWord("Awesome" + "Assertions")),
        ("litespec " + "book", new Regex(@"\blitespec\s+book\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled)),
        ("custom" + "Handler", WholeWord("custom" + "Handler")),
        ("eight hand-written " + "slots", new Regex(@"\beight\s+hand-written\s+slots\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled)),
        ("Night" + "Hall", WholeWord("Night" + "Hall")),
    ];

    /// <summary>Provision boilerplate markers banned in the reset docs areas.</summary>
    private static readonly Regex ProvisionBoilerplatePattern = new(
        @"^\*\*(?:ID|Strength|Checked by|Reviewed for):\*\*",
        RegexOptions.Compiled);

    /// <summary>Reset docs folders that must hold zero prose-provision boilerplate.</summary>
    private static readonly string[] ResetDocsPrefixes =
    [
        "docs/start/",
        "docs/architecture/",
        "docs/cli/",
        "docs/reference/",
        "docs/maintain/",
    ];

    /// <summary>Initializes a new instance of the <see cref="ResidueValidator"/> class.</summary>
    /// <param name="context">The shared validation context.</param>
    public ResidueValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    /// <summary>Scans active documentation, skills, templates, and root files for banned residue.</summary>
    internal void CheckResidue()
    {
        var root = Context.Root;
        var targets = new List<string>();

        foreach (var file in new[] { "README.md", "AGENTS.md", "WRITING.md", "CONTRIBUTING.md", "CHANGELOG.md" })
        {
            var full = JoinRoot(root, file);
            if (File.Exists(full))
            {
                targets.Add(full);
            }
        }

        foreach (var folder in new[] { "docs", "templates/consumer", "templates/presets", "templates/skill", "templates/bootstrap" })
        {
            var full = JoinRoot(root, folder);
            if (Directory.Exists(full))
            {
                targets.AddRange(Walk(full, path =>
                    path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".yml", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".props", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".csproj.template", StringComparison.OrdinalIgnoreCase)));
            }
        }

        foreach (var file in targets.OrderBy(path => path, StringComparer.Ordinal))
        {
            var relative = FileText.Slash(PathText.Relative(root, file));
            var text = FileText.ReadText(file);
            var lines = PageText.SplitLines(text);
            var checkProvisionBoilerplate = ResetDocsPrefixes.Any(prefix => relative.StartsWith(prefix, StringComparison.Ordinal));

            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index];
                foreach (var (label, pattern) in BannedTerms)
                {
                    if (pattern.IsMatch(line))
                    {
                        Context.Add(relative, index + 1, MaintainerDiagnostics.Codes.ResidueDetected, $"banned legacy or proprietary term '{label}' found");
                    }
                }

                if (checkProvisionBoilerplate && ProvisionBoilerplatePattern.IsMatch(line.TrimStart()))
                {
                    Context.Add(relative, index + 1, MaintainerDiagnostics.Codes.ResidueDetected, "prose-provision boilerplate line found in reset docs area");
                }
            }
        }
    }

    /// <summary>Builds a compiled case-insensitive whole-word regex.</summary>
    /// <param name="pattern">The word pattern.</param>
    /// <returns>The compiled regular expression.</returns>
    private static Regex WholeWord(string pattern) =>
        new($@"\b{pattern}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
}
