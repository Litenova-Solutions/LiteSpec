using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>Zero-escape-hatch checks: flags suppressed LS* diagnostics or removed module sources without a recorded departure.</summary>
/// <follows>litespec/core/agent#apply-guidance-precedence</follows>
#pragma warning disable SA1600, SA1611, SA1615
internal static class EscapeHatchChecks
{
    private static readonly Regex PragmaRegex = new(
        @"#pragma\s+warning\s+disable\s+[^\r\n]*\b(?<code>LS\d{4})\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex CompileRemoveRegex = new(
        @"<Compile\s+Remove\s*=",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex EditorConfigSuppressRegex = new(
        @"^\s*dotnet_diagnostic\.(?<code>LS\d{4})\.severity\s*=\s*(none|silent|suggestion)\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline);

    /// <summary>Scans module source files, .csproj files, and .editorconfig for unbacked LiteSpec suppressions.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var departures = model.Records
            .Where(r => string.Equals(r.Type, RecordTypes.Waiver, StringComparison.Ordinal) && !r.Derived)
            .Select(r => r.Id + " " + (r.Field(RecordFields.Summary) ?? "") + " " + r.Raw.GetRawText())
            .ToList();

        bool HasDeparture(string code) =>
            departures.Any(text => text.Contains(code, StringComparison.OrdinalIgnoreCase));

        var editorConfig = Path.Combine(model.Config.Root, ".editorconfig");
        if (File.Exists(editorConfig))
        {
            var text = File.ReadAllText(editorConfig);
            foreach (Match match in EditorConfigSuppressRegex.Matches(text))
            {
                var code = match.Groups["code"].Value;
                if (!HasDeparture(code))
                {
                    findings.Add(new Finding(
                        "escape-hatch-editorconfig",
                        $".editorconfig suppresses '{code}' without a matching waiver record.",
                        editorConfig,
                        1,
                        code));
                }
            }
        }

        foreach (var moduleRoot in model.Config.ModulesRoots.Where(Directory.Exists))
        {
            foreach (var csproj in Directory.EnumerateFiles(moduleRoot, "*.csproj", SearchOption.AllDirectories))
            {
                var text = File.ReadAllText(csproj);
                if (CompileRemoveRegex.IsMatch(text) && !HasDeparture("compile-remove"))
                {
                    findings.Add(new Finding(
                        "escape-hatch-compile-remove",
                        $"Project '{Path.GetRelativePath(model.Config.Root, csproj)}' uses <Compile Remove> without a waiver record.",
                        csproj,
                        1,
                        Path.GetFileNameWithoutExtension(csproj)));
                }
            }

            foreach (var cs in Directory.EnumerateFiles(moduleRoot, "*.cs", SearchOption.AllDirectories))
            {
                var norm = cs.Replace('\\', '/');
                if (norm.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                    || norm.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                    || norm.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var text = File.ReadAllText(cs);
                if (!text.Contains("#pragma warning disable", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (Match match in PragmaRegex.Matches(text))
                {
                    var code = match.Groups["code"].Value;
                    if (!HasDeparture(code))
                    {
                        findings.Add(new Finding(
                            "escape-hatch-pragma",
                            $"Source file '{Path.GetRelativePath(model.Config.Root, cs)}' suppresses '{code}' with #pragma warning disable without a matching waiver record.",
                            cs,
                            1,
                            code));
                    }
                }
            }
        }
    }
}
#pragma warning restore SA1600, SA1611, SA1615
