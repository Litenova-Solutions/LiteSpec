using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Rules.Parity;

/// <summary>
///     LS5019: effective analyzer configuration lowers a LiteSpec rule below error
///     severity without a live waiver that names that rule.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SeverityLoweringMetaAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The known LiteSpec rule identifiers from the descriptor catalog, read once.</summary>
    private static readonly ImmutableArray<string> KnownRuleIds = BuildKnownRuleIds();

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS5019);

    /// <summary>Registers the analyzer with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start => start.RegisterCompilationEndAction(Analyze));
    }

    /// <summary>Reports each lowered LiteSpec rule that no live waiver covers.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private static void Analyze(CompilationAnalysisContext context)
    {
        var options = context.Options;
        if (!HasProjectFile(options.AdditionalFiles))
        {
            return;
        }

        var lowered = LoweredRules(context);
        if (lowered.Count == 0)
        {
            return;
        }

        var waivers = WaiverTexts(options.AdditionalFiles, context.CancellationToken);
        var today = DateTime.UtcNow.Date;
        var location = CompilationStartLocation(context.Compilation);

        foreach (var finding in lowered.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (HasLiveWaiver(waivers, finding.Key, finding.Value.TreePath, today))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS5019,
                location,
                finding.Key,
                finding.Value.Severity));
        }
    }

    /// <summary>Reads the lowered LiteSpec rule severities from the effective analyzer options.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <returns>The lowered rule identifiers by normalized severity and scoped tree path, or null for a global lowering.</returns>
    private static Dictionary<string, (string Severity, string? TreePath)> LoweredRules(CompilationAnalysisContext context)
    {
        var provider = context.Options.AnalyzerConfigOptionsProvider;
        var candidates = CandidateRuleIds(provider);

        var lowered = new Dictionary<string, (string Severity, string? TreePath)>(StringComparer.OrdinalIgnoreCase);
        ReadLowered(provider.GlobalOptions, candidates, null, lowered);

        foreach (var tree in context.Compilation.SyntaxTrees)
        {
            ReadLowered(provider.GetOptions(tree), candidates, tree.FilePath, lowered);
        }

        return lowered;
    }

    /// <summary>Adds every lowered severity one options view states to the lowering map.</summary>
    /// <param name="options">The analyzer configuration options under inspection.</param>
    /// <param name="candidates">The LiteSpec rule identifiers to probe.</param>
    /// <param name="treePath">The syntax tree path for a tree-scoped view, or null for the global view.</param>
    /// <param name="lowered">The lowering map collected so far; the first view stating a rule wins.</param>
    private static void ReadLowered(
        AnalyzerConfigOptions options,
        HashSet<string> candidates,
        string? treePath,
        Dictionary<string, (string Severity, string? TreePath)> lowered)
    {
        foreach (var id in candidates)
        {
            if (lowered.ContainsKey(id))
            {
                continue;
            }

            if (options.TryGetValue("dotnet_diagnostic." + id + ".severity", out var value)
                && IsLoweredSeverity(value, out var severity))
            {
                lowered[id] = (severity, treePath);
            }
        }
    }

    /// <summary>Collects the rule identifiers worth probing: the descriptor catalog plus every severity key the host enumerates.</summary>
    /// <param name="provider">The analyzer configuration options provider.</param>
    /// <returns>The candidate identifiers, normalized to uppercase.</returns>
    private static HashSet<string> CandidateRuleIds(AnalyzerConfigOptionsProvider provider)
    {
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in KnownRuleIds)
        {
            candidates.Add(id.ToUpperInvariant());
        }

        AddCandidateKeys(provider.GlobalOptions, candidates);

        return candidates;
    }

    /// <summary>Adds the LiteSpec rule identifiers named by one options view's severity keys.</summary>
    /// <param name="options">The analyzer configuration options under inspection.</param>
    /// <param name="candidates">The candidate identifiers collected so far.</param>
    private static void AddCandidateKeys(AnalyzerConfigOptions options, HashSet<string> candidates)
    {
        IEnumerable<string> keys;
        try
        {
            keys = options.Keys;
        }
        catch (NotImplementedException)
        {
            // Hosts that do not enumerate keys still answer TryGetValue probes for the catalog rules.
            return;
        }

        if (keys is ImmutableArray<string> immutable && immutable.IsDefault)
        {
            return;
        }

        foreach (var key in keys)
        {
            if (TryParseSeverityKey(key, out var id))
            {
                candidates.Add(id);
            }
        }
    }

    /// <summary>Reads one <c>dotnet_diagnostic.&lt;id&gt;.severity</c> key.</summary>
    /// <param name="key">The analyzer configuration key under inspection.</param>
    /// <param name="id">The uppercase rule identifier when the key names a LiteSpec rule severity.</param>
    /// <returns>True when the key names a <c>LS</c> rule severity; otherwise false.</returns>
    private static bool TryParseSeverityKey(string? key, out string id)
    {
        id = string.Empty;
        const string prefix = "dotnet_diagnostic.";
        const string suffix = ".severity";
        if (key is null || key.Length == 0
            || !key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            || !key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            || key.Length <= prefix.Length + suffix.Length)
        {
            return false;
        }

        var parsed = key.Substring(prefix.Length, key.Length - prefix.Length - suffix.Length).Trim();
        if (!IsLiteSpecRuleId(parsed))
        {
            return false;
        }

        id = parsed.ToUpperInvariant();
        return true;
    }

    /// <summary>Returns true when an identifier has the <c>LS</c> plus four digits shape; otherwise false.</summary>
    /// <param name="id">The identifier under inspection.</param>
    /// <returns>True for an identifier such as LS1001; otherwise false.</returns>
    private static bool IsLiteSpecRuleId(string? id) =>
        id is { Length: 6 }
        && id.StartsWith("LS", StringComparison.OrdinalIgnoreCase)
        && id.Skip(2).All(character => character >= '0' && character <= '9');

    /// <summary>Returns true when a severity value lowers a rule below error.</summary>
    /// <param name="value">The raw configured severity value.</param>
    /// <param name="severity">The normalized severity token.</param>
    /// <returns>True when the token is present and is not <c>error</c>; otherwise false.</returns>
    private static bool IsLoweredSeverity(string? value, out string severity)
    {
        severity = NormalizeSeverity(value);
        return severity.Length > 0
            && !string.Equals(severity, "error", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns the first severity token of a configured value, lowercased.</summary>
    /// <param name="value">The raw configured severity value.</param>
    /// <returns>The normalized severity token, or an empty string when none reads there.</returns>
    private static string NormalizeSeverity(string? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        var end = trimmed.Length;
        for (var index = 0; index < trimmed.Length; index++)
        {
            var character = trimmed[index];
            if (char.IsWhiteSpace(character) || character == ';' || character == '#')
            {
                end = index;
                break;
            }
        }

        return trimmed.Substring(0, end).ToLowerInvariant();
    }

    /// <summary>Reads the catalog rule identifiers once from the descriptor fields.</summary>
    /// <returns>The distinct descriptor identifiers in ordinal order.</returns>
    private static ImmutableArray<string> BuildKnownRuleIds()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in typeof(Descriptors).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.FieldType == typeof(DiagnosticDescriptor)
                && field.GetValue(null) is DiagnosticDescriptor descriptor
                && descriptor.Id.Length > 0)
            {
                ids.Add(descriptor.Id);
            }
        }

        return ids.OrderBy(id => id, StringComparer.Ordinal).ToImmutableArray();
    }

    /// <summary>Returns true when a waiver names the rule and has not expired; otherwise false.</summary>
    /// <param name="waivers">The waiver record texts in reach.</param>
    /// <param name="ruleId">The lowered rule identifier.</param>
    /// <param name="treePath">The scoped syntax tree path, or null for a global lowering.</param>
    /// <param name="today">The current date, for expiry checks.</param>
    /// <returns>True when a live waiver covers the lowering; otherwise false.</returns>
    private static bool HasLiveWaiver(List<string> waivers, string ruleId, string? treePath, DateTime today)
    {
        foreach (var waiver in waivers)
        {
            if (!IsWaiverFor(waiver, ruleId)
                || IsExpired(waiver, today))
            {
                continue;
            }

            if (treePath is not null && !WaiverAppliesToPath(waiver, treePath))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    /// <summary>Returns true when a record text is a waiver naming the rule in a waives, codes, or rule line.</summary>
    /// <param name="text">The record text under inspection.</param>
    /// <param name="ruleId">The lowered rule identifier.</param>
    /// <returns>True when the text declares a waiver for the rule; otherwise false.</returns>
    private static bool IsWaiverFor(string text, string ruleId)
    {
        var looksLikeWaiver = text.IndexOf("type: waiver", StringComparison.OrdinalIgnoreCase) >= 0
            || text.IndexOf("waives:", StringComparison.OrdinalIgnoreCase) >= 0;
        if (!looksLikeWaiver)
        {
            return false;
        }

        foreach (var line in text.Split('\n'))
        {
            if (!LineContainsRuleId(line, ruleId))
            {
                continue;
            }

            var trimmed = line.Trim();
            if (trimmed.StartsWith("-", StringComparison.Ordinal)
                || trimmed.IndexOf("waives:", StringComparison.OrdinalIgnoreCase) >= 0
                || trimmed.IndexOf("codes:", StringComparison.OrdinalIgnoreCase) >= 0
                || trimmed.IndexOf("rule:", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a text line contains the rule identifier as a whole token.</summary>
    /// <param name="line">The text line under inspection.</param>
    /// <param name="ruleId">The lowered rule identifier.</param>
    /// <returns>True when the identifier stands alone in the line; otherwise false.</returns>
    private static bool LineContainsRuleId(string line, string ruleId)
    {
        var start = 0;
        while (start < line.Length)
        {
            var found = line.IndexOf(ruleId, start, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                return false;
            }

            var beforeOk = found == 0 || !char.IsLetterOrDigit(line[found - 1]);
            var afterIndex = found + ruleId.Length;
            var afterOk = afterIndex >= line.Length || !char.IsLetterOrDigit(line[afterIndex]);
            if (beforeOk && afterOk)
            {
                return true;
            }

            start = found + 1;
        }

        return false;
    }

    /// <summary>Returns true when a waiver's <c>expiresOn</c> date is past, or present but unreadable.</summary>
    /// <param name="text">The waiver record text.</param>
    /// <param name="today">The current date.</param>
    /// <returns>True when the waiver carries no live span; otherwise false.</returns>
    private static bool IsExpired(string text, DateTime today)
    {
        foreach (var line in text.Split('\n'))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("expiresOn:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var value = trimmed.Substring("expiresOn:".Length).Trim().Trim('"', '\'');
            var token = value.Length > 10 ? value.Substring(0, 10) : value;
            return !DateTime.TryParseExact(
                    token,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var expires)
                || expires.Date < today;
        }

        return false;
    }

    /// <summary>Returns true when a waiver with path entries names the scoped tree path exactly.</summary>
    /// <param name="text">The waiver record text.</param>
    /// <param name="treePath">The scoped syntax tree path.</param>
    /// <returns>True when the waiver declares no paths, or one entry equals the tree path or its suffix.</returns>
    private static bool WaiverAppliesToPath(string text, string treePath)
    {
        var entries = WaiverPathEntries(text);
        if (entries.Count == 0)
        {
            return true;
        }

        var normalizedTree = NormalizePath(treePath);
        foreach (var entry in entries)
        {
            var normalizedEntry = NormalizePath(entry);
            if (string.Equals(normalizedEntry, normalizedTree, StringComparison.OrdinalIgnoreCase)
                || normalizedTree.EndsWith("/" + normalizedEntry, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reads the path entries a waiver declares under <c>paths:</c> or <c>appliesTo:</c>.</summary>
    /// <param name="text">The waiver record text.</param>
    /// <returns>The declared path entries in source order.</returns>
    private static List<string> WaiverPathEntries(string text)
    {
        var entries = new List<string>();
        var inPaths = false;
        foreach (var line in text.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("paths:", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("appliesTo:", StringComparison.OrdinalIgnoreCase))
            {
                inPaths = true;
                continue;
            }

            if (!inPaths)
            {
                continue;
            }

            if (trimmed.StartsWith("-", StringComparison.Ordinal))
            {
                var entry = trimmed.Substring(1).Trim().Trim('"', '\'');
                if (entry.Length > 0)
                {
                    entries.Add(entry);
                }
            }
            else if (trimmed.Length > 0 && trimmed.Contains(":"))
            {
                inPaths = false;
            }
        }

        return entries;
    }

    /// <summary>Reads the <c>.litespec</c> YAML record texts among the additional files.</summary>
    /// <param name="additionalFiles">The compilation additional files.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The record texts in additional-file order.</returns>
    private static List<string> WaiverTexts(ImmutableArray<AdditionalText> additionalFiles, CancellationToken cancellationToken)
    {
        var texts = new List<string>();
        foreach (var file in additionalFiles)
        {
            if (!IsLiteSpecYaml(file.Path))
            {
                continue;
            }

            var text = file.GetText(cancellationToken)?.ToString();
            if (!string.IsNullOrEmpty(text))
            {
                texts.Add(text!);
            }
        }

        return texts;
    }

    /// <summary>Returns true when a path names the <c>.litespec/project.yaml</c> file; otherwise false.</summary>
    /// <param name="additionalFiles">The compilation additional files.</param>
    /// <returns>True when a project file is present among the additional files; otherwise false.</returns>
    private static bool HasProjectFile(ImmutableArray<AdditionalText> additionalFiles)
    {
        foreach (var file in additionalFiles)
        {
            if (IsProjectFile(file.Path))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a path ends with the <c>.litespec/project.yaml</c> segments or the <c>generated/litespec-model.json</c> segments; otherwise false.</summary>
    /// <param name="path">The additional file path.</param>
    /// <returns>True when the path names the project file or the generated model file; otherwise false.</returns>
    private static bool IsProjectFile(string? path) =>
        HasConsecutiveSegments(path, ".litespec", "project.yaml")
        || HasConsecutiveSegments(path, "generated", "litespec-model.json");

    /// <summary>Returns true when a path is a YAML file below a <c>.litespec</c> segment.</summary>
    /// <param name="path">The additional file path.</param>
    /// <returns>True when the path names a <c>.litespec</c> YAML record; otherwise false.</returns>
    private static bool IsLiteSpecYaml(string? path)
    {
        if (path is null || path.Length == 0
            || !path.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return PathSegments(path).Any(segment => segment.Equals(".litespec", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Returns true when two segments appear consecutively in a path.</summary>
    /// <param name="path">The path under inspection.</param>
    /// <param name="first">The first segment sought.</param>
    /// <param name="second">The second segment sought.</param>
    /// <returns>True when the pair appears in order; otherwise false.</returns>
    private static bool HasConsecutiveSegments(string? path, string first, string second)
    {
        var segments = PathSegments(path);
        for (var index = 0; index + 1 < segments.Count; index++)
        {
            if (segments[index].Equals(first, StringComparison.OrdinalIgnoreCase)
                && segments[index + 1].Equals(second, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the non-empty forward-slash segments of a path.</summary>
    /// <param name="path">The path under inspection.</param>
    /// <returns>The path segments.</returns>
    private static List<string> PathSegments(string? path) =>
        string.IsNullOrEmpty(path)
            ? new List<string>()
            : path!.Replace('\\', '/').Split('/').Where(segment => segment.Length > 0).ToList();

    /// <summary>Returns a path with forward slashes and no leading slash.</summary>
    /// <param name="path">The path under inspection.</param>
    /// <returns>The normalized path.</returns>
    private static string NormalizePath(string? path) =>
        (path ?? string.Empty).Replace('\\', '/').TrimStart('/');

    /// <summary>Returns the location at the very start of the first syntax tree, or none when the compilation has none.</summary>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <returns>The start-of-tree location.</returns>
    private static Location CompilationStartLocation(Compilation compilation)
    {
        var tree = compilation.SyntaxTrees.FirstOrDefault();
        return tree is null ? Location.None : Location.Create(tree, new TextSpan(0, 0));
    }
}

