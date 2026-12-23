using System.Text.RegularExpressions;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Readers.Suppressions;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.ProseText;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The analyzer suppression check, kept in one class so the partial checker holds only the entry point.
///     A waiver covers a lowering, a budget raise, or an MSBuild override only when it names the
///     exact lowered rule or property and the exact file path, inside the waiver span its kind allows.
/// </summary>
/// <follows>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</follows>
internal static class AnalyzerSuppressionChecks
{
    /// <summary>The LiteBus rules this check watches: a lowering of any other rule is outside this finding code.</summary>
    private static readonly HashSet<string> RequiredLiteBusRules = new(StringComparer.Ordinal)
    {
        "LB1017", "LB1023", "LB1024", "LB1029", "LB1032",
    };

    /// <summary>One budget entry for a watched budget rule in an editorconfig or globalconfig file.</summary>
    private static readonly Regex BudgetEntry = new(
        @"^\s*litespec\.(?<rule>LS2043|LS2074|LS1028|LS2078)\.(?<key>[A-Za-z0-9_]+)\s*=\s*(?<value>[0-9]+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>One MSBuild layer-claim or analyzer-switch property element in a build file.</summary>
    private static readonly Regex MsBuildOverride = new(
        @"<(?<property>LiteSpecImplementation|LiteSpecProof|LiteSpecLayer|RunAnalyzersDuringBuild|RunAnalyzers)\b[^>]*>(?<value>[^<]*)</(?<property2>LiteSpecImplementation|LiteSpecProof|LiteSpecLayer|RunAnalyzersDuringBuild|RunAnalyzers)\s*>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>One <c>&lt;Compile Remove&gt;</c> item entry in a build file, with the removed source path it names.</summary>
    private static readonly Regex CompileRemove = new(
        "<Compile\\s+Remove\\s*=\\s*(?:\"(?<detail>[^\"]*)\"|'(?<detail2>[^']*)')",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The finding code every lowering, budget raise, MSBuild override, and compile removal in this check reports.</summary>
    private const string FindingCode = "analyzer-lowering-unrecorded";

    /// <summary>
    ///     Runs analyzer-lowering-unrecorded: every LiteSpec analyzer rule and the
    ///     required LiteBus rules lowered or suppressed in an .editorconfig, a
    ///     .globalconfig, a NoWarn element, a #pragma warning disable or a
    ///     SuppressMessage, every raise of an LS2043, LS2074, LS1028, or LS2078
    ///     budget in an .editorconfig or .globalconfig, every MSBuild
    ///     LiteSpecImplementation, LiteSpecProof, or LiteSpecLayer override,
    ///     every RunAnalyzers or RunAnalyzersDuringBuild set to false, and every
    ///     <c>&lt;Compile Remove&gt;</c> entry that takes compiled sources out of
    ///     a build, in a Directory.Build.props, Directory.Build.targets,
    ///     Directory.Packages.props or project file, while no live waiver names
    ///     the exact lowered rule or property on the exact file the lowering
    ///     states. A waiver names the
    ///     rule in its single <c>waives</c> item and the file in its <c>paths</c>;
    ///     a waiver naming only the finding code covers the same exact path and
    ///     no other. A lasting waiver never covers an analyzer lowering.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    public static void Run(ProjectModel model, List<Finding> findings)
    {
        var root = model.Config.Root;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var waivers = AnalyzerWaivers(model, today);
        var provisions = AnalyzerRuleProvisions.Read();
        var files = SourceTree.Files(root);

        foreach (var suppression in SuppressionReader.Read(root))
        {
            if (!IsWatched(suppression.Rule))
            {
                continue;
            }

            var relative = Relative(root, suppression.File);

            if (Covered(waivers, suppression.Rule, relative))
            {
                continue;
            }

            var known = provisions.TryGetValue(suppression.Rule, out var provision);

            findings.Add(new Finding(
                FindingCode,
                Message(suppression, known ? provision : null),
                suppression.File,
                suppression.Line,
                null)
            {
                Reader = Finding.RoslynReader,
                ReaderIsQualified = true,
            });
        }

        foreach (var raise in BudgetRaises(files))
        {
            var relative = Relative(root, raise.File);

            if (Covered(waivers, raise.Rule, relative))
            {
                continue;
            }

            findings.Add(new Finding(
                FindingCode,
                $"Analyzer rule '{raise.Rule}' budget '{raise.Key}' is raised to '{raise.Value}' in '{Path.GetFileName(raise.File)}' with no live waiver covering rule '{raise.Rule}' on path '{relative}'.",
                raise.File,
                raise.Line,
                null)
            {
                Reader = Finding.RoslynReader,
                ReaderIsQualified = true,
            });
        }

        foreach (var over in MsBuildOverrides(files))
        {
            var relative = Relative(root, over.File);

            if (Covered(waivers, over.Property, relative))
            {
                continue;
            }

            findings.Add(new Finding(
                FindingCode,
                $"MSBuild property '{over.Property}' is set to '{over.Value}' in '{Path.GetFileName(over.File)}' with no live waiver covering '{over.Property}' on path '{relative}'.",
                over.File,
                over.Line,
                null)
            {
                Reader = Finding.RoslynReader,
                ReaderIsQualified = true,
            });
        }

        foreach (var removal in CompileRemoves(files))
        {
            var relative = Relative(root, removal.File);

            if (Covered(waivers, "CompileRemove", relative))
            {
                continue;
            }

            findings.Add(new Finding(
                FindingCode,
                $"Project file '{Path.GetFileName(removal.File)}' removes source file '{removal.Detail}' with <Compile Remove> in '{relative}' with no live waiver covering '{FindingCode}' on path '{relative}'.",
                removal.File,
                removal.Line,
                null)
            {
                Reader = Finding.RoslynReader,
                ReaderIsQualified = true,
            });
        }
    }

    /// <summary>Whether this finding code watches the rule: every LiteSpec rule, and the required LiteBus rules.</summary>
    /// <param name="rule">The analyzer rule identifier the suppression names.</param>
    /// <returns>True when a lowering of the rule reports analyzer-lowering-unrecorded; otherwise false.</returns>
    private static bool IsWatched(string rule) =>
        rule.StartsWith("LS", StringComparison.Ordinal) || RequiredLiteBusRules.Contains(rule);

    /// <summary>Whether a live analyzer waiver names this exact rule or property on this exact path, or names this finding code on this exact path.</summary>
    /// <param name="waivers">The live analyzer waivers.</param>
    /// <param name="target">The lowered rule identifier, or the MSBuild property name.</param>
    /// <param name="relative">The forward-slash path from the project root of the file that states the lowering.</param>
    /// <returns>True when a waiver covers the target on the path; otherwise false.</returns>
    private static bool Covered(IReadOnlyList<AnalyzerWaiver> waivers, string target, string relative)
    {
        var wanted = target.ToUpperInvariant();

        return waivers.Any(waiver =>
            (string.Equals(waiver.Item, wanted, StringComparison.Ordinal)
             || waiver.Item.Equals("ANALYZER-LOWERING-UNRECORDED", StringComparison.Ordinal))
            && waiver.Paths.Contains(relative));
    }

    /// <summary>
    ///     Every waiver that can cover an analyzer lowering: its single <c>waives</c> item, its
    ///     exact paths, and a live span for its kind. A gap waiver lives inside its thirty-day
    ///     span and until its expiry date, at the tighter banned-family caps when it names this
    ///     finding code. A lasting waiver never lives here, because no perpetual
    ///     waiver covers an analyzer rule. A waiver with no stated kind lives by its expiry date
    ///     alone, and never with no expiry date.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="today">Today's date.</param>
    /// <returns>The live analyzer waivers, in record order.</returns>
    private static List<AnalyzerWaiver> AnalyzerWaivers(ProjectModel model, DateOnly today)
    {
        var waivers = new List<AnalyzerWaiver>();

        foreach (var record in model.Records.Where(candidate => candidate.Type == RecordTypes.Waiver))
        {
            var covers = record.Ids(RecordFields.Waives);

            if (covers.Count != 1)
            {
                continue;
            }

            var paths = new HashSet<string>(
                record.Ids(RecordFields.Paths).Select(ExactPath).Where(path => path is not null).Select(path => path!),
                StringComparer.Ordinal);

            var bannedFamily = Suppression.IsLastingBanned(covers[0].Trim());
            var targets = record.Ids(RecordFields.AppliesTo).Count + paths.Count;

            if (paths.Count == 0 || !Live(record, today, bannedFamily, targets))
            {
                continue;
            }

            waivers.Add(new AnalyzerWaiver(covers[0].Trim().ToUpperInvariant(), paths));
        }

        return waivers;
    }

    /// <summary>
    ///     Whether a waiver is live for an analyzer lowering today, under the span its kind
    ///     allows. A waiver naming this finding code itself belongs to a lasting-banned
    ///     family, so its span and its combined appliesTo and paths target count follow the
    ///     banned-family caps in <see cref="Suppression" />; a waiver naming one exact rule
    ///     or property follows the general gap span.
    /// </summary>
    /// <param name="record">The waiver record.</param>
    /// <param name="today">Today's date.</param>
    /// <param name="bannedFamily">Whether the waiver names a lasting-banned finding code.</param>
    /// <param name="targets">The waiver's combined appliesTo and paths target count.</param>
    /// <returns>True when the waiver holds an analyzer lowering today.</returns>
    private static bool Live(Record record, DateOnly today, bool bannedFamily, int targets)
    {
        var expiresOn = record.Field(RecordFields.ExpiresOn);
        var expires = default(DateOnly);
        var hasExpiry = expiresOn is not null && IsoDate(expiresOn, out expires);

        switch (record.Field(RecordFields.Kind)?.Trim())
        {
            case "gap":
            {
                if (!hasExpiry || today > expires)
                {
                    return false;
                }

                if (bannedFamily && targets > Suppression.MaximumBannedFamilyTargets)
                {
                    return false;
                }

                var created = record.Field(RecordFields.Created);
                var anchor = created is not null && IsoDate(created, out var stated) ? stated : today;

                if (created is not null && IsoDate(created, out var start) && today < start)
                {
                    return false;
                }

                var span = expires.DayNumber - anchor.DayNumber;
                var maximumSpan = bannedFamily ? Suppression.MaximumBannedFamilyGapDays : Suppression.MaximumGapDays;

                return span >= 0 && span <= maximumSpan;
            }

            case "lasting":
                return false;

            default:
            {
                if (expiresOn is null || !hasExpiry || today > expires)
                {
                    return false;
                }

                if (!bannedFamily)
                {
                    return true;
                }

                var span = expires.DayNumber - today.DayNumber;

                return targets <= Suppression.MaximumBannedFamilyTargets
                    && span >= 0
                    && span <= Suppression.MaximumBannedFamilyGapDays;
            }
        }
    }

    /// <summary>Whether the path names one exact file: it holds no glob character and does not end in a folder slash.</summary>
    /// <param name="path">The path text the waiver states.</param>
    /// <returns>The path with forward slashes and no leading slash, or null when the path is not one exact file.</returns>
    private static string? ExactPath(string path)
    {
        var exact = path.Trim().Replace('\\', '/').TrimStart('/');

        if (exact.Length == 0
            || exact.EndsWith('/')
            || exact.Contains('*')
            || exact.Contains('?'))
        {
            return null;
        }

        return exact;
    }

    /// <summary>The default budget a budget entry raises when its value stands above it, for the rule and key the entry names.</summary>
    /// <param name="rule">The budget rule identifier, such as LS2043.</param>
    /// <param name="key">The budget key suffix, in lower case.</param>
    /// <returns>The default maximum the rule enforces for that key.</returns>
    private static int DefaultBudget(string rule, string key) => rule switch
    {
        "LS2043" => 6,
        "LS2074" => key.Contains("statement", StringComparison.Ordinal) ? 35
            : key.Contains("complex", StringComparison.Ordinal) ? 10
            : key.Contains("helper", StringComparison.Ordinal) ? 1
            : key.Contains("line", StringComparison.Ordinal) ? 100
            : 1,
        "LS1028" => key.Contains("member", StringComparison.Ordinal) ? 25 : 500,
        "LS2078" => key.Contains("method", StringComparison.Ordinal) ? 12 : 250,
        _ => int.MaxValue,
    };

    /// <summary>Every raise of a watched budget in an editorconfig or globalconfig file, in file and line order.</summary>
    /// <param name="files">Every file under the project root, outside the skipped folders, in ordinal path order.</param>
    /// <returns>Every budget raise the config files state; empty when they state none.</returns>
    private static List<BudgetRaise> BudgetRaises(IReadOnlyList<string> files)
    {
        var raises = new List<BudgetRaise>();

        foreach (var file in ConfigFiles(files))
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var lines = text.Split('\n');

            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index].Trim();

                if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#') || line.StartsWith('['))
                {
                    continue;
                }

                var match = BudgetEntry.Match(line);

                if (!match.Success
                    || !int.TryParse(match.Groups["value"].Value, out var value))
                {
                    continue;
                }

                var rule = match.Groups["rule"].Value.ToUpperInvariant();
                var key = $"litespec.{rule}.{match.Groups["key"].Value}";

                if (value > DefaultBudget(rule, match.Groups["key"].Value.ToLowerInvariant()))
                {
                    raises.Add(new BudgetRaise(rule, key, value, file, index + 1));
                }
            }
        }

        return raises;
    }

    /// <summary>Every LiteSpec layer-claim property set, and every analyzer switch set to false, in a build file, in file and line order.</summary>
    /// <param name="files">Every file under the project root, outside the skipped folders, in ordinal path order.</param>
    /// <returns>Every MSBuild override the build files state; empty when they state none.</returns>
    private static List<MsBuildOverrideEntry> MsBuildOverrides(IReadOnlyList<string> files)
    {
        var overrides = new List<MsBuildOverrideEntry>();

        foreach (var file in ProjectFiles(files))
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (Match match in MsBuildOverride.Matches(text))
            {
                var property = CanonicalProperty(match.Groups["property"].Value);
                var value = match.Groups["value"].Value.Trim();

                // The opening and closing names must agree: a mismatched pair states no property.
                if (!match.Groups["property"].Value.Equals(match.Groups["property2"].Value, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // An analyzer switch states an override only when it turns analysis off; true is the default.
                if ((property is "RunAnalyzers" or "RunAnalyzersDuringBuild")
                    && !value.Equals("false", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                overrides.Add(new MsBuildOverrideEntry(property, value, file, LineOf(text, match.Index)));
            }
        }

        return overrides;
    }

    /// <summary>Every <c>&lt;Compile Remove&gt;</c> entry in a build file, in file and line order: the detection folded here from the deleted escape-hatch check, so a project file that takes compiled sources out of the build reports like every other unrecorded lowering.</summary>
    /// <param name="files">Every file under the project root, outside the skipped folders, in ordinal path order.</param>
    /// <returns>Every compile removal the build files state; empty when they state none.</returns>
    private static List<CompileRemoveEntry> CompileRemoves(IReadOnlyList<string> files)
    {
        var removals = new List<CompileRemoveEntry>();

        foreach (var file in ProjectFiles(files))
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (Match match in CompileRemove.Matches(text))
            {
                var detail = match.Groups["detail"].Success
                    ? match.Groups["detail"].Value
                    : match.Groups["detail2"].Value;
                removals.Add(new CompileRemoveEntry(detail, file, LineOf(text, match.Index)));
            }
        }

        return removals;
    }

    /// <summary>The canonical casing of an MSBuild override property name.</summary>
    /// <param name="property">The property name as the build file states it.</param>
    /// <returns>The property name in its standard casing.</returns>
    private static string CanonicalProperty(string property) =>
        property.ToUpperInvariant() switch
        {
            "LITESPECIMPLEMENTATION" => "LiteSpecImplementation",
            "LITESPECPROOF" => "LiteSpecProof",
            "RUNANALYZERS" => "RunAnalyzers",
            "RUNANALYZERSDURINGBUILD" => "RunAnalyzersDuringBuild",
            _ => "LiteSpecLayer",
        };

    /// <summary>Every editorconfig and globalconfig file in the walked files, in ordinal path order.</summary>
    /// <param name="files">Every file under the project root, outside the skipped folders, in ordinal path order.</param>
    /// <returns>Every config file among them.</returns>
    private static List<string> ConfigFiles(IReadOnlyList<string> files) =>
        files
            .Where(file =>
            {
                var name = Path.GetFileName(file);
                return name.EndsWith(".editorconfig", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(".globalconfig", StringComparison.OrdinalIgnoreCase);
            })
            .ToList();

    /// <summary>Every build file that can state an MSBuild override in the walked files, in ordinal path order: a Directory.Build.props, Directory.Build.targets, Directory.Packages.props or project file.</summary>
    /// <param name="files">Every file under the project root, outside the skipped folders, in ordinal path order.</param>
    /// <returns>Every build file among them.</returns>
    private static List<string> ProjectFiles(IReadOnlyList<string> files) =>
        files
            .Where(file =>
            {
                var name = Path.GetFileName(file);

                return name.Equals("Directory.Build.props", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Directory.Build.targets", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Directory.Packages.props", StringComparison.OrdinalIgnoreCase)
                    || file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
            })
            .ToList();

    /// <summary>The forward-slash path of a file from the project root.</summary>
    /// <param name="root">The project root.</param>
    /// <param name="file">The file path.</param>
    /// <returns>The forward-slash path from the root, or the file itself when it shares no root with it.</returns>
    private static string Relative(string root, string file)
    {
        if (!Path.IsPathRooted(file) || root.Length == 0)
        {
            return file.Replace('\\', '/');
        }

        try
        {
            return Path.GetRelativePath(root, file).Replace('\\', '/');
        }
        catch (ArgumentException)
        {
            return file.Replace('\\', '/');
        }
    }

    /// <summary>The 1-based line holding the offset in the text.</summary>
    /// <param name="text">The text whose lines are counted.</param>
    /// <param name="offset">The character offset whose line is wanted.</param>
    /// <returns>The one-based line number that holds the offset.</returns>
    private static int LineOf(string text, int offset)
    {
        var line = 1;

        for (var index = 0; index < offset && index < text.Length; index++)
        {
            if (text[index] == '\n')
            {
                line++;
            }
        }

        return line;
    }

    /// <summary>The message one unrecorded lowering or suppression reports: the rule, how it is lowered or suppressed, and the provision no live waiver covers.</summary>
    /// <param name="suppression">The lowering or suppression the finding reports.</param>
    /// <param name="provision">The provision the rule enforces, or null when no release map names one.</param>
    /// <returns>The finding message for the suppression.</returns>
    private static string Message(AnalyzerSuppression suppression, string? provision)
    {
        var lowered = suppression.Kind switch
        {
            ".editorconfig" or ".globalconfig" => $"lowered to '{suppression.Detail}' in '{suppression.Kind}'",
            "NoWarn" => $"suppressed by 'NoWarn' in '{Path.GetFileName(suppression.File)}'",
            "#pragma warning disable" => "suppressed by '#pragma warning disable'",
            "SuppressMessage" => "suppressed by 'SuppressMessage'",
            _ => $"lowered or suppressed in '{suppression.Kind}'",
        };

        return provision is not null
            ? $"Analyzer rule '{suppression.Rule}' is {lowered} with no live waiver covering '{provision}'."
            : $"Analyzer rule '{suppression.Rule}' is {lowered} with no live waiver covering the provision it enforces.";
    }

    /// <summary>One live analyzer waiver: the single item it names, in upper case, and the exact paths it covers.</summary>
    /// <param name="Item">The single waives item, in upper case: a rule identifier, an MSBuild property name, or this finding code.</param>
    /// <param name="Paths">The exact forward-slash paths the waiver covers.</param>
    private sealed record AnalyzerWaiver(string Item, HashSet<string> Paths);

    /// <summary>One raised analyzer budget in a config file.</summary>
    /// <param name="Rule">The budget rule identifier, such as LS2043.</param>
    /// <param name="Key">The full budget key the config file states.</param>
    /// <param name="Value">The raised maximum the config file states.</param>
    /// <param name="File">The absolute path of the config file.</param>
    /// <param name="Line">The 1-based line that states the raise.</param>
    private sealed record BudgetRaise(string Rule, string Key, int Value, string File, int Line);

    /// <summary>One <c>&lt;Compile Remove&gt;</c> entry in a build file.</summary>
    /// <param name="Detail">The removed source path the entry names.</param>
    /// <param name="File">The absolute path of the build file.</param>
    /// <param name="Line">The 1-based line that states the removal.</param>
    private sealed record CompileRemoveEntry(string Detail, string File, int Line);

    /// <summary>One MSBuild override property set in a build file.</summary>
    /// <param name="Property">The property name, in its standard casing.</param>
    /// <param name="Value">The value the build file sets.</param>
    /// <param name="File">The absolute path of the build file.</param>
    /// <param name="Line">The 1-based line that states the property.</param>
    private sealed record MsBuildOverrideEntry(string Property, string Value, string File, int Line);
}
