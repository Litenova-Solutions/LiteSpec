using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Maintain.Validate;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Maintain.Rules;

/// <summary>
///     Generates the Rule-as-Code artifacts directly from C# analyzer descriptors, generator diagnostics,
///     CodeFix providers, <see cref="FindingCodes" />, and the documentation page index so rule metadata,
///     <c>.globalconfig</c>, <c>docs/reference/rules.json</c>, <c>docs/reference/rules.md</c>, and
///     <c>docs/reference/pages.json</c> stay synchronized with zero hand-maintained drift.
/// </summary>
internal static class RulesCommand
{
    /// <summary>Relative path to the analyzer descriptors source file.</summary>
    private const string DescriptorsRelative = "apps/analyzers/src/LiteSpec.Analyzers/Rules/Descriptors.cs";

    /// <summary>Relative path to the source generator diagnostics file.</summary>
    private const string GeneratorDiagnosticsRelative = "apps/analyzers/src/LiteSpec.Analyzers/Generation/GeneratorDiagnostics.cs";

    /// <summary>Relative path to the analyzers source tree.</summary>
    private const string AnalyzersSrcRelative = "apps/analyzers/src/LiteSpec.Analyzers";

    /// <summary>Relative path to the CodeFixes source tree.</summary>
    private const string CodeFixesSrcRelative = "apps/analyzers/src/LiteSpec.Analyzers.CodeFixes";

    /// <summary>Relative path to the generated Roslyn rule catalog in LiteSpec.Model.</summary>
    private const string GeneratedCatalogRelative = "apps/model/src/LiteSpec.Model/Rules/RoslynRuleCatalog.generated.cs";

    /// <summary>Relative path to the analyzer globalconfig file.</summary>
    private const string GlobalConfigRelative = "apps/analyzers/src/LiteSpec.Analyzers/buildTransitive/LiteSpec.Analyzers.globalconfig";

    /// <summary>Relative path to the generated machine-readable rules JSON catalog.</summary>
    private const string RulesJsonRelative = "docs/reference/rules.json";

    /// <summary>Relative path to the generated Markdown rules reference page.</summary>
    private const string RulesMarkdownRelative = "docs/reference/rules.md";

    /// <summary>Relative path to the generated documentation page index.</summary>
    private const string PagesJsonRelative = "docs/reference/pages.json";

    /// <summary>Pattern matching canonical LiteSpec diagnostic identifiers.</summary>
    private static readonly Regex DiagnosticIdPattern = new(@"LS\d{4}", RegexOptions.Compiled);

    /// <summary>Runs <c>litespec-maintain rules [--check] [--root &lt;path&gt;]</c>.</summary>
    /// <param name="args">Command arguments.</param>
    /// <returns>Zero when generated or current; one when drift is found under <c>--check</c>; two on usage error.</returns>
    public static int Run(string[] args)
    {
        var check = false;
        string? root = null;

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--help" or "-h" or "help":
                    Console.WriteLine("Usage: litespec-maintain rules [--check] [--root <path>]");
                    Console.WriteLine("Generates RoslynRuleCatalog.generated.cs, LiteSpec.Analyzers.globalconfig, docs/reference/rules.json, docs/reference/rules.md, and docs/reference/pages.json.");
                    return 0;
                case "--check":
                    check = true;
                    break;
                case "--root" when index + 1 < args.Length:
                    root = args[++index];
                    break;
                default:
                    Console.Error.WriteLine($"Unknown option '{args[index]}'.");
                    return 2;
            }
        }

        var repoRoot = root ?? LiteSpecHome.Root;
        if (string.IsNullOrWhiteSpace(repoRoot) || !Directory.Exists(repoRoot))
        {
            Console.Error.WriteLine("Could not locate the LiteSpec repository root.");
            return 2;
        }

        var (roslynRules, cliRules, outputs) = BuildOutputs(repoRoot, includePages: check);

        var stale = new List<string>();
        foreach (var (relative, expected) in outputs)
        {
            var fullPath = Path.Combine(repoRoot, relative.Replace('/', Path.DirectorySeparatorChar));
            var existing = File.Exists(fullPath)
                ? File.ReadAllText(fullPath).Replace("\r\n", "\n", StringComparison.Ordinal)
                : null;

            if (string.Equals(existing, expected, StringComparison.Ordinal))
            {
                if (check)
                {
                    Console.WriteLine($"{relative} is current.");
                }

                continue;
            }

            if (check)
            {
                stale.Add(relative);
                Console.Error.WriteLine($"{relative} is out of date; run 'litespec-maintain rules'.");
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                File.WriteAllText(fullPath, expected, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
        }

        var wroteCount = outputs.Count;
        if (!check && Directory.Exists(Path.Combine(repoRoot, "docs")))
        {
            var pagesPath = Path.Combine(repoRoot, PagesJsonRelative.Replace('/', Path.DirectorySeparatorChar));
            var pagesExpected = Provisions.BuildPages(repoRoot) + "\n";
            Directory.CreateDirectory(Path.GetDirectoryName(pagesPath)!);
            File.WriteAllText(pagesPath, pagesExpected, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            wroteCount++;
        }

        if (check)
        {
            return stale.Count == 0 ? 0 : 1;
        }

        Console.WriteLine(
            $"Wrote {wroteCount} rule artifacts ({roslynRules.Count} Roslyn rules, {cliRules.Count} CLI rules, {roslynRules.Count(r => r.HasCodeFix)} with CodeFixes).");
        return 0;
    }

    /// <summary>Checks every generated rule and page artifact for drift against the source tree.</summary>
    /// <param name="repoRoot">The resolved repository root.</param>
    /// <param name="add">The diagnostic sink for reporting stale or missing generated files.</param>
    internal static void CheckDrift(string repoRoot, Action<string, int, string, string> add)
    {
        if (!File.Exists(Path.Combine(repoRoot, DescriptorsRelative.Replace('/', Path.DirectorySeparatorChar))))
        {
            return;
        }

        var (_, _, outputs) = BuildOutputs(repoRoot);
        foreach (var (relative, expected) in outputs)
        {
            var fullPath = Path.Combine(repoRoot, relative.Replace('/', Path.DirectorySeparatorChar));
            var existing = File.Exists(fullPath)
                ? File.ReadAllText(fullPath).Replace("\r\n", "\n", StringComparison.Ordinal)
                : null;
            if (!string.Equals(existing, expected, StringComparison.Ordinal))
            {
                add(relative, 1, MaintainerDiagnostics.Codes.GeneratedStale, $"generated artifact '{relative}' is out of date; run 'litespec-maintain rules'");
            }
        }
    }

    /// <summary>Extracts every executable rule and renders all deterministic output files.</summary>
    /// <param name="repoRoot">The LiteSpec repository root.</param>
    /// <param name="includePages">Whether to include <c>docs/reference/pages.json</c> in the returned list.</param>
    /// <returns>The extracted Roslyn rules, CLI rules, and rendered artifacts.</returns>
    internal static (List<ExecutableRule> RoslynRules, List<ExecutableRule> CliRules, IReadOnlyList<(string Relative, string Content)> Outputs) BuildOutputs(string repoRoot, bool includePages = true)
    {
        var roslynRules = ExtractRoslynRules(repoRoot);
        var cliRules = ExtractCliRules();
        var allRules = new List<ExecutableRule>(roslynRules.Count + cliRules.Count);
        allRules.AddRange(roslynRules);
        allRules.AddRange(cliRules);

        var outputs = new List<(string Relative, string Content)>
        {
            (GeneratedCatalogRelative, RenderRoslynCatalogCSharp(roslynRules)),
            (GlobalConfigRelative, RenderGlobalConfig(roslynRules)),
            (RulesJsonRelative, RenderRulesJson(allRules)),
            (RulesMarkdownRelative, RenderRulesMarkdown(roslynRules, cliRules)),
        };

        if (includePages && Directory.Exists(Path.Combine(repoRoot, "docs")))
        {
            outputs.Add((PagesJsonRelative, Provisions.BuildPages(repoRoot) + "\n"));
        }

        return (roslynRules, cliRules, outputs);
    }

    /// <summary>Extracts every active Roslyn analyzer and generator rule from source files.</summary>
    /// <param name="repoRoot">The LiteSpec repository root.</param>
    /// <returns>The sorted list of Roslyn rules.</returns>
    private static List<ExecutableRule> ExtractRoslynRules(string repoRoot)
    {
        var analyzerById = MapAnalyzerClasses(Path.Combine(repoRoot, AnalyzersSrcRelative.Replace('/', Path.DirectorySeparatorChar)));
        var fixableIds = CollectFixableDiagnosticIds(Path.Combine(repoRoot, CodeFixesSrcRelative.Replace('/', Path.DirectorySeparatorChar)));

        var rules = new Dictionary<string, ExecutableRule>(StringComparer.Ordinal);
        ParseDescriptorsFile(Path.Combine(repoRoot, DescriptorsRelative.Replace('/', Path.DirectorySeparatorChar)), analyzerById, fixableIds, rules);
        ParseGeneratorDiagnosticsFile(Path.Combine(repoRoot, GeneratorDiagnosticsRelative.Replace('/', Path.DirectorySeparatorChar)), fixableIds, rules);

        return rules.Values.OrderBy(rule => rule.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>Projects every finding code in <see cref="FindingCodes.All" /> into a CLI rule entry.</summary>
    /// <returns>The list of CLI rules.</returns>
    private static List<ExecutableRule> ExtractCliRules()
    {
        var rules = new List<ExecutableRule>(FindingCodes.All.Count);
        foreach (var code in FindingCodes.All)
        {
            rules.Add(new ExecutableRule(
                code.Code,
                RuleEngine.Cli,
                $"LiteSpec.Cli.{code.Layer}",
                code.Level,
                TitleFromKebab(code.Code),
                code.Meaning,
                code.Fix,
                hasCodeFix: false,
                analyzerClass: null,
                docPage: RuleCatalog.DocPageForCliLayer(code.Layer)));
        }

        return rules;
    }

    /// <summary>Parses diagnostic descriptors declared in <c>Descriptors.cs</c>.</summary>
    /// <param name="filePath">Absolute path to <c>Descriptors.cs</c>.</param>
    /// <param name="analyzerById">Map from diagnostic ID to analyzer class name.</param>
    /// <param name="fixableIds">Diagnostic IDs backed by a <c>CodeFixProvider</c>.</param>
    /// <param name="rules">Output dictionary keyed by rule ID.</param>
    private static void ParseDescriptorsFile(
        string filePath,
        Dictionary<string, string> analyzerById,
        HashSet<string> fixableIds,
        Dictionary<string, ExecutableRule> rules)
    {
        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(filePath));
        var root = tree.GetCompilationUnitRoot();

        var stringConstants = new Dictionary<string, string>(StringComparer.Ordinal);
        var guideConstants = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
        {
            foreach (var variable in field.Declaration.Variables)
            {
                if (variable.Initializer?.Value is null)
                {
                    continue;
                }

                var name = variable.Identifier.ValueText;
                if (TryEvalString(variable.Initializer.Value, stringConstants) is { } literal)
                {
                    stringConstants[name] = literal;
                }
                else if (variable.Initializer.Value is InvocationExpressionSyntax inv
                    && inv.Expression.ToString().EndsWith("RuleGuide.Of", StringComparison.Ordinal)
                    && inv.ArgumentList.Arguments.Count >= 1
                    && TryEvalString(inv.ArgumentList.Arguments[0].Expression, stringConstants) is { } docPage)
                {
                    guideConstants[name] = docPage;
                }
            }
        }

        foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
        {
            foreach (var variable in field.Declaration.Variables)
            {
                if (variable.Initializer?.Value is not InvocationExpressionSyntax inv
                    || !inv.Expression.ToString().Equals("Create", StringComparison.Ordinal))
                {
                    continue;
                }

                var args = inv.ArgumentList.Arguments;
                if (args.Count < 6)
                {
                    continue;
                }

                var id = TryEvalString(args[0].Expression, stringConstants);
                var category = TryEvalString(args[1].Expression, stringConstants);
                var docPage = args[2].Expression is IdentifierNameSyntax guideId && guideConstants.TryGetValue(guideId.Identifier.ValueText, out var guideVal)
                    ? guideVal
                    : null;
                var title = TryEvalString(args[3].Expression, stringConstants) ?? string.Empty;
                var message = TryEvalString(args[4].Expression, stringConstants) ?? string.Empty;
                var description = TryEvalString(args[5].Expression, stringConstants) ?? message;

                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(category))
                {
                    continue;
                }

                var severity = "Error";
                foreach (var arg in args.Skip(6))
                {
                    if (arg.NameColon?.Name.Identifier.ValueText == "severity"
                        && arg.Expression is MemberAccessExpressionSyntax member)
                    {
                        severity = member.Name.Identifier.ValueText;
                    }
                }

                analyzerById.TryGetValue(id, out var analyzerClass);
                var example = RuleExamples.Find(id);
                rules[id] = new ExecutableRule(
                    id,
                    RuleEngine.Roslyn,
                    category,
                    severity,
                    title,
                    description,
                    message,
                    fixableIds.Contains(id),
                    analyzerClass,
                    docPage,
                    example?.Invalid,
                    example?.Valid);
            }
        }
    }

    /// <summary>Parses generator diagnostic descriptors declared in <c>GeneratorDiagnostics.cs</c>.</summary>
    /// <param name="filePath">Absolute path to <c>GeneratorDiagnostics.cs</c>.</param>
    /// <param name="fixableIds">Diagnostic IDs backed by a <c>CodeFixProvider</c>.</param>
    /// <param name="rules">Output dictionary keyed by rule ID.</param>
    private static void ParseGeneratorDiagnosticsFile(
        string filePath,
        HashSet<string> fixableIds,
        Dictionary<string, ExecutableRule> rules)
    {
        if (!File.Exists(filePath))
        {
            return;
        }

        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(filePath));
        var root = tree.GetCompilationUnitRoot();
        var stringConstants = new Dictionary<string, string>(StringComparer.Ordinal);
        var guideConstants = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
        {
            foreach (var variable in field.Declaration.Variables)
            {
                if (variable.Initializer?.Value is InvocationExpressionSyntax inv
                    && inv.Expression.ToString().EndsWith("RuleGuide.Of", StringComparison.Ordinal)
                    && inv.ArgumentList.Arguments.Count >= 1
                    && TryEvalString(inv.ArgumentList.Arguments[0].Expression, stringConstants) is { } docPage)
                {
                    guideConstants[variable.Identifier.ValueText] = docPage;
                }
            }
        }

        foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
        {
            foreach (var variable in field.Declaration.Variables)
            {
                if (variable.Initializer?.Value is not BaseObjectCreationExpressionSyntax creation
                    || creation.ArgumentList is null
                    || creation.ArgumentList.Arguments.Count < 5)
                {
                    continue;
                }

                var args = creation.ArgumentList.Arguments;
                var id = TryEvalString(args[0].Expression, stringConstants);
                var title = TryEvalString(args[1].Expression, stringConstants) ?? string.Empty;
                var message = TryEvalString(args[2].Expression, stringConstants) ?? string.Empty;
                var category = TryEvalString(args[3].Expression, stringConstants) ?? "LiteSpec.Traceability";
                var severity = args[4].Expression is MemberAccessExpressionSyntax sevMember
                    ? sevMember.Name.Identifier.ValueText
                    : "Error";

                if (string.IsNullOrWhiteSpace(id) || rules.ContainsKey(id))
                {
                    continue;
                }

                string? description = null;
                string? docPage = null;
                foreach (var arg in args)
                {
                    if (arg.NameColon?.Name.Identifier.ValueText == "description")
                    {
                        description = TryEvalString(arg.Expression, stringConstants);
                    }
                    else if (arg.NameColon?.Name.Identifier.ValueText == "customTags")
                    {
                        foreach (var access in arg.Expression.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
                        {
                            if (access.Expression is IdentifierNameSyntax guideId
                                && guideConstants.TryGetValue(guideId.Identifier.ValueText, out var guideVal))
                            {
                                docPage = guideVal;
                                break;
                            }
                        }
                    }
                }

                var example = RuleExamples.Find(id);
                rules[id] = new ExecutableRule(
                    id,
                    RuleEngine.Roslyn,
                    category,
                    severity,
                    title,
                    (description ?? message).Trim(),
                    message,
                    fixableIds.Contains(id),
                    "LiteSpecGenerator",
                    docPage ?? "architecture/analyzers",
                    example?.Invalid,
                    example?.Valid);
            }
        }
    }

    /// <summary>Maps each diagnostic ID referenced in <c>[DiagnosticAnalyzer]</c> classes to its implementing class name.</summary>
    /// <param name="analyzersRoot">Root directory of the analyzers source project.</param>
    /// <returns>Map from diagnostic ID to analyzer class name.</returns>
    private static Dictionary<string, string> MapAnalyzerClasses(string analyzersRoot)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!Directory.Exists(analyzersRoot))
        {
            return map;
        }

        foreach (var file in Directory.EnumerateFiles(analyzersRoot, "*.cs", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            if (!text.Contains("DiagnosticAnalyzer", StringComparison.Ordinal))
            {
                continue;
            }

            var tree = CSharpSyntaxTree.ParseText(text);
            foreach (var cls in tree.GetCompilationUnitRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                var isAnalyzer = cls.AttributeLists
                    .SelectMany(list => list.Attributes)
                    .Any(attr => attr.Name.ToString().Contains("DiagnosticAnalyzer", StringComparison.Ordinal));
                if (!isAnalyzer)
                {
                    continue;
                }

                var className = cls.Identifier.ValueText;
                foreach (var access in cls.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
                {
                    if (access.Expression.ToString().EndsWith("Descriptors", StringComparison.Ordinal))
                    {
                        var id = access.Name.Identifier.ValueText;
                        if (DiagnosticIdPattern.IsMatch(id) && !map.ContainsKey(id))
                        {
                            map[id] = className;
                        }
                    }
                }
            }
        }

        return map;
    }

    /// <summary>Collects every diagnostic ID declared in <c>FixableDiagnosticIds</c> across CodeFix providers.</summary>
    /// <param name="codeFixesRoot">Root directory of the CodeFixes source project.</param>
    /// <returns>The set of fixable diagnostic IDs.</returns>
    private static HashSet<string> CollectFixableDiagnosticIds(string codeFixesRoot)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (!Directory.Exists(codeFixesRoot))
        {
            return ids;
        }

        foreach (var file in Directory.EnumerateFiles(codeFixesRoot, "*.cs", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            if (!text.Contains("ExportCodeFixProvider", StringComparison.Ordinal))
            {
                continue;
            }

            var tree = CSharpSyntaxTree.ParseText(text);
            foreach (var prop in tree.GetCompilationUnitRoot().DescendantNodes().OfType<PropertyDeclarationSyntax>())
            {
                if (prop.Identifier.ValueText != "FixableDiagnosticIds")
                {
                    continue;
                }

                foreach (var literal in prop.DescendantNodes().OfType<LiteralExpressionSyntax>())
                {
                    if (literal.Token.Value is string id && DiagnosticIdPattern.IsMatch(id))
                    {
                        ids.Add(id);
                    }
                }
            }
        }

        return ids;
    }

    /// <summary>Evaluates a constant string literal, identifier constant, or concatenation expression.</summary>
    /// <param name="expression">The syntax expression to evaluate.</param>
    /// <param name="constants">Known string constants in scope.</param>
    /// <returns>The evaluated string value, or null when unsupported.</returns>
    private static string? TryEvalString(ExpressionSyntax expression, Dictionary<string, string> constants)
    {
        switch (expression)
        {
            case LiteralExpressionSyntax literal when literal.Token.Value is string value:
                return value;
            case IdentifierNameSyntax identifier when constants.TryGetValue(identifier.Identifier.ValueText, out var value):
                return value;
            case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression } add:
                var left = TryEvalString(add.Left, constants);
                var right = TryEvalString(add.Right, constants);
                return left is not null && right is not null ? left + right : left ?? right;
            default:
                return null;
        }
    }

    /// <summary>Renders <c>RoslynRuleCatalog.generated.cs</c> from the extracted Roslyn rules.</summary>
    /// <param name="roslynRules">The ordered list of Roslyn rules.</param>
    /// <returns>The generated C# source text.</returns>
    private static string RenderRoslynCatalogCSharp(List<ExecutableRule> roslynRules)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine();
        sb.AppendLine("namespace LiteSpec.Model;");
        sb.AppendLine();
        sb.AppendLine("/// <summary>Generated Roslyn analyzer rule metadata extracted from <c>Descriptors.cs</c>, <c>GeneratorDiagnostics.cs</c>, and <c>LiteSpec.Analyzers.CodeFixes</c>.</summary>");
        sb.AppendLine("internal static class RoslynRuleCatalog");
        sb.AppendLine("{");
        sb.AppendLine("    /// <summary>Gets every active Roslyn rule in ID order.</summary>");
        sb.AppendLine("    internal static IReadOnlyList<ExecutableRule> All { get; } = new ExecutableRule[]");
        sb.AppendLine("    {");

        foreach (var rule in roslynRules)
        {
            sb.Append("        new ExecutableRule(");
            sb.Append(Quote(rule.Id)).Append(", ");
            sb.Append("RuleEngine.Roslyn, ");
            sb.Append(Quote(rule.Category)).Append(", ");
            sb.Append(Quote(rule.Severity)).Append(", ");
            sb.Append(Quote(rule.Title)).Append(", ");
            sb.Append(Quote(rule.Summary)).Append(", ");
            sb.Append(Quote(rule.Guidance)).Append(", ");
            sb.Append(rule.HasCodeFix ? "true" : "false").Append(", ");
            sb.Append(rule.AnalyzerClass is null ? "null" : Quote(rule.AnalyzerClass)).Append(", ");
            sb.Append(rule.DocPage is null ? "null" : Quote(rule.DocPage)).Append(", ");
            sb.Append(rule.InvalidExample is null ? "null" : Quote(rule.InvalidExample)).Append(", ");
            sb.Append(rule.ValidExample is null ? "null" : Quote(rule.ValidExample)).AppendLine("),");
        }

        sb.AppendLine("    };");
        sb.AppendLine("}");
        return sb.ToString();
    }

    /// <summary>Renders <c>LiteSpec.Analyzers.globalconfig</c> from the extracted Roslyn rules.</summary>
    /// <param name="roslynRules">The ordered list of Roslyn rules.</param>
    /// <returns>The generated globalconfig file text.</returns>
    private static string RenderGlobalConfig(List<ExecutableRule> roslynRules)
    {
        var sb = new StringBuilder();
        sb.AppendLine("is_global = true");
        sb.AppendLine("global_level = -100");
        sb.AppendLine();

        foreach (var rule in roslynRules)
        {
            var sev = rule.Severity.ToLowerInvariant();
            sb.Append("dotnet_diagnostic.").Append(rule.Id).Append(".severity = ").AppendLine(sev);
        }

        return sb.ToString();
    }

    /// <summary>Renders <c>docs/reference/rules.json</c> covering both Roslyn and CLI executable rules.</summary>
    /// <param name="allRules">The combined list of executable rules.</param>
    /// <returns>The formatted JSON document.</returns>
    private static string RenderRulesJson(List<ExecutableRule> allRules)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("count", allRules.Count);
            writer.WriteNumber("roslynCount", allRules.Count(r => r.Engine == RuleEngine.Roslyn));
            writer.WriteNumber("cliCount", allRules.Count(r => r.Engine == RuleEngine.Cli));
            writer.WriteNumber("codeFixCount", allRules.Count(r => r.HasCodeFix));
            writer.WriteStartArray("rules");

            foreach (var rule in allRules)
            {
                writer.WriteStartObject();
                writer.WriteString("id", rule.Id);
                writer.WriteString("engine", rule.Engine == RuleEngine.Roslyn ? "roslyn" : "cli");
                writer.WriteString("category", rule.Category);
                writer.WriteString("severity", rule.Severity);
                writer.WriteString("title", rule.Title);
                writer.WriteString("summary", rule.Summary);
                writer.WriteString("guidance", rule.Guidance);
                writer.WriteBoolean("hasCodeFix", rule.HasCodeFix);
                if (rule.AnalyzerClass is not null)
                {
                    writer.WriteString("analyzerClass", rule.AnalyzerClass);
                }

                if (rule.DocPage is not null)
                {
                    writer.WriteString("docPage", rule.DocPage);
                }

                if (rule.InvalidExample is not null && rule.ValidExample is not null)
                {
                    writer.WriteStartObject("examples");
                    writer.WriteString("invalid", rule.InvalidExample);
                    writer.WriteString("valid", rule.ValidExample);
                    writer.WriteEndObject();
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>Renders <c>docs/reference/rules.md</c> covering both Roslyn and CLI executable rules.</summary>
    /// <param name="roslynRules">The ordered Roslyn rules.</param>
    /// <param name="cliRules">The ordered CLI rules.</param>
    /// <returns>The Markdown reference document.</returns>
    private static string RenderRulesMarkdown(
        List<ExecutableRule> roslynRules,
        List<ExecutableRule> cliRules)
    {
        var codeFixCount = roslynRules.Count(r => r.HasCodeFix);
        var sb = new StringBuilder();
        sb.AppendLine("# Executable Rules");
        sb.AppendLine();
        sb.AppendLine(CultureInfo.InvariantCulture, $"LiteSpec compiles every enforceable rule into one catalog via `litespec-maintain rules`: {roslynRules.Count} compile-time Roslyn analyzer rules ({codeFixCount} with CodeFixes) and {cliRules.Count} cross-repository CLI checks. Inspect any rule offline with `litespec explain <rule-id>`.");
        sb.AppendLine();
        sb.AppendLine("## Roslyn Analyzer Rules");
        sb.AppendLine();
        sb.AppendLine("| ID | Category | Severity | CodeFix | Guide | Title |");
        sb.AppendLine("|:---|:---|:---|:---|:---|:---|");

        foreach (var rule in roslynRules)
        {
            var guideCell = rule.DocPage is { Length: > 0 } page ? $"[{page}](../{page}.md)" : "-";
            sb.Append("| `").Append(rule.Id).Append("` | `").Append(rule.Category)
                .Append("` | ").Append(rule.Severity)
                .Append(" | ").Append(rule.HasCodeFix ? "yes" : "no")
                .Append(" | ").Append(guideCell)
                .Append(" | ").Append(EscapeMarkdown(rule.Title)).AppendLine(" |");
        }

        sb.AppendLine();
        sb.AppendLine("## Cross-Repository CLI Checks");
        sb.AppendLine();
        sb.AppendLine("| Code | Level | Category | Guide | Meaning |");
        sb.AppendLine("|:---|:---|:---|:---|:---|");

        foreach (var rule in cliRules)
        {
            var guideCell = rule.DocPage is { Length: > 0 } page ? $"[{page}](../{page}.md)" : "-";
            sb.Append("| `").Append(rule.Id).Append("` | `").Append(rule.Severity)
                .Append("` | `").Append(rule.Category)
                .Append("` | ").Append(guideCell)
                .Append(" | ").Append(EscapeMarkdown(rule.Summary)).AppendLine(" |");
        }

        return sb.ToString();
    }

    /// <summary>Escapes a string literal for C# code generation.</summary>
    /// <param name="value">The raw string value.</param>
    /// <returns>The quoted C# literal.</returns>
    private static string Quote(string value) =>
        "\"" + value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal) + "\"";

    /// <summary>Escapes Markdown table cell pipes and newlines.</summary>
    /// <param name="value">The cell text.</param>
    /// <returns>The escaped single-line table cell text.</returns>
    private static string EscapeMarkdown(string value) =>
        value.Replace("|", "\\|", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal).Trim();

    /// <summary>Converts a kebab-case finding code into a Title Case title.</summary>
    /// <param name="kebab">The kebab-case finding code.</param>
    /// <returns>The Title Case title.</returns>
    private static string TitleFromKebab(string kebab)
    {
        var parts = kebab.Split('-');
        for (var index = 0; index < parts.Length; index++)
        {
            if (parts[index].Length > 0)
            {
                parts[index] = char.ToUpperInvariant(parts[index][0]) + parts[index][1..];
            }
        }

        return string.Join(" ", parts);
    }
}
