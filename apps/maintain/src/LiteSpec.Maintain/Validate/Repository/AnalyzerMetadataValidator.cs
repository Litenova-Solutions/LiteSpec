using System.Globalization;
using System.Text.RegularExpressions;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     The analyzer metadata checks: every diagnostic ID declared in
///     <c>Descriptors.cs</c> and <c>GeneratorDiagnostics.cs</c> matches
///     <c>AnalyzerReleases.Shipped.md</c> in ID, category, and exact severity, matches
///     the analyzer README table in ID, class name, and stated severity, and holds one
///     page under <c>docs/analyzers/rules/</c> stating the same category and severity.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal sealed class AnalyzerMetadataValidator
{
    /// <summary>The descriptor source, relative to the repository root.</summary>
    private const string DescriptorsRelative = "apps/analyzers/src/LiteSpec.Analyzers/Rules/Descriptors.cs";

    /// <summary>The generator diagnostic source, relative to the repository root.</summary>
    private const string GeneratorRelative = "apps/analyzers/src/LiteSpec.Analyzers/Generation/GeneratorDiagnostics.cs";

    /// <summary>The shipped analyzer release list, relative to the repository root.</summary>
    private const string ShippedRelative = "apps/analyzers/src/LiteSpec.Analyzers/AnalyzerReleases.Shipped.md";

    /// <summary>The analyzer maintainer README, relative to the repository root.</summary>
    private const string ReadmeRelative = "apps/analyzers/README.md";

    /// <summary>The analyzer user overview, relative to the repository root.</summary>
    private const string DocsReadmeRelative = "docs/analyzers/README.md";

    /// <summary>The analyzer source root, relative to the repository root.</summary>
    private const string AnalyzersRootRelative = "apps/analyzers/src/LiteSpec.Analyzers";

    /// <summary>The folder holding one page per diagnostic ID, relative to the repository root.</summary>
    private const string RulePagesRelative = "docs/analyzers/rules";

    /// <summary>The pattern that captures a category constant declaration.</summary>
    private static readonly Regex CategoryConstantPattern = new(@"private const string (\w+) = ""([^""]+)"";", RegexOptions.Compiled);

    /// <summary>The pattern that captures a descriptor declaration and its category argument.</summary>
    private static readonly Regex DescriptorPattern = new(@"DiagnosticDescriptor (LS\d{4}) = Create\(""(LS\d{4})"",\s*(?:""([^""]+)""|(\w+))", RegexOptions.Compiled);

    /// <summary>The pattern that captures a non-default severity argument.</summary>
    private static readonly Regex SeverityPattern = new(@"severity:\s*DiagnosticSeverity\.(\w+)", RegexOptions.Compiled);

    /// <summary>The pattern that captures a generator descriptor field, ID, category, and severity.</summary>
    private static readonly Regex GeneratorDescriptorPattern = new(@"public static readonly DiagnosticDescriptor (\w+) = new\(\s*""(LS\d{4})"",\s*""[^""]*"",\s*""[^""]*"",\s*""([^""]+)"",\s*DiagnosticSeverity\.(\w+)", RegexOptions.Compiled | RegexOptions.Singleline);

    /// <summary>The pattern that captures one shipped rule row.</summary>
    private static readonly Regex ShippedRowPattern = new(@"^(LS\d{4})\s*\|\s*([^|]+?)\s*\|\s*(\w+)\s*\|", RegexOptions.Compiled);

    /// <summary>The pattern that captures one analyzer README table row.</summary>
    private static readonly Regex ReadmeRowPattern = new(@"^\|\s*((?:`LS\d{4}`[\s,]*){1,4})\s*\|\s*`([^`]+)`\s*\|", RegexOptions.Compiled);

    /// <summary>The pattern that finds a diagnostic ID token.</summary>
    private static readonly Regex RuleIdPattern = new(@"LS\d{4}", RegexOptions.Compiled);

    /// <summary>The pattern that captures a severity phrase in prose.</summary>
    private static readonly Regex SeverityPhrasePattern = new(@"(?:\bat|\bpass(?:es)?)\s+`?(Warning|Info)`?\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The pattern that captures the analyzer class a diagnostic analyzer attribute introduces.</summary>
    private static readonly Regex AnalyzerClassPattern = new(@"\[DiagnosticAnalyzer\([^\]]*\)\][\s\S]{0,600}?class\s+(\w+)", RegexOptions.Compiled);

    /// <summary>The pattern that captures a descriptor reference in analyzer source.</summary>
    private static readonly Regex DescriptorReferencePattern = new(@"Descriptors\.(LS\d{4})\b", RegexOptions.Compiled);

    /// <summary>The pattern that captures the category a rule page states for its diagnostic.</summary>
    private static readonly Regex PageCategoryPattern = new(@"Its category is `([^`]+)`", RegexOptions.Compiled);

    /// <summary>The pattern that captures the severity a rule page states for its diagnostic.</summary>
    private static readonly Regex PageSeverityPattern = new(@"reports at (\w+) severity", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The pattern that matches one rule page file name.</summary>
    private static readonly Regex RulePageFilePattern = new(@"^ls\d{4}\.md$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The pattern that matches a markdown link target in the rule pages index.</summary>
    private static readonly Regex RuleIndexLinkPattern = new(@"\]\(([^)\s]+)\)", RegexOptions.Compiled);

    /// <summary>The pattern that matches one whole diagnostic ID cell or link stem.</summary>
    private static readonly Regex RuleIdCellPattern = new(@"^LS\d{4}$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Initializes a new instance of the <see cref="AnalyzerMetadataValidator"/> class.</summary>
    /// <param name="context">The shared validation context.</param>
    public AnalyzerMetadataValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    /// <summary>Checks analyzer metadata across the descriptor sources, the shipped list, and the READMEs.</summary>
    internal void CheckAnalyzerMetadata()
    {
        var descriptorsFile = JoinRoot(Context.Root, DescriptorsRelative);
        if (!File.Exists(descriptorsFile))
        {
            // A repository that holds the analyzers tree and loses its descriptor
            // source fails loud; a repository with no analyzers tree stands aside.
            if (Directory.Exists(JoinRoot(Context.Root, AnalyzersRootRelative)))
            {
                Context.Add(DescriptorsRelative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, "the analyzer descriptor source is missing");
            }

            return;
        }

        var declared = new Dictionary<string, DescriptorFact>(StringComparer.Ordinal);
        ReadDescriptors(descriptorsFile, declared);
        ReadGeneratorDiagnostics(declared);
        CheckShippedList(declared);
        CheckReadmes(declared);
        CheckRulePages(declared);
    }

    /// <summary>One declared diagnostic: its ID, category, severity, and defining file and line.</summary>
    /// <param name="Id">The diagnostic ID.</param>
    /// <param name="Category">The diagnostic category.</param>
    /// <param name="Severity">The diagnostic severity.</param>
    /// <param name="Relative">The defining file, relative to the repository root.</param>
    /// <param name="Line">The defining line.</param>
    private sealed record DescriptorFact(string Id, string Category, string Severity, string Relative, int Line);

    /// <summary>Reads every descriptor the shared factory declares.</summary>
    /// <param name="file">The descriptor source file.</param>
    /// <param name="declared">The declared diagnostics, keyed by ID.</param>
    private static void ReadDescriptors(string file, Dictionary<string, DescriptorFact> declared)
    {
        var text = FileText.ReadText(file);
        var categories = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in CategoryConstantPattern.Matches(text))
        {
            categories[match.Groups[1].Value] = match.Groups[2].Value;
        }

        foreach (Match match in DescriptorPattern.Matches(text))
        {
            var id = match.Groups[1].Value;
            var category = match.Groups[3].Success
                ? match.Groups[3].Value
                : categories.GetValueOrDefault(match.Groups[4].Value, match.Groups[4].Value);
            var window = text[match.Index..Math.Min(text.Length, match.Index + 800)];
            var boundary = window.IndexOf("/// <summary>The LS", StringComparison.Ordinal);
            if (boundary > 0)
            {
                window = window[..boundary];
            }

            var severity = SeverityPattern.Match(window);
            declared.TryAdd(id, new DescriptorFact(
                id,
                category,
                severity.Success ? severity.Groups[1].Value : "Error",
                DescriptorsRelative,
                PageText.LineNumber(text, match.Index)));
        }
    }

    /// <summary>Reads every diagnostic the generator declares beside the shared descriptors.</summary>
    /// <param name="declared">The declared diagnostics, keyed by ID.</param>
    private void ReadGeneratorDiagnostics(Dictionary<string, DescriptorFact> declared)
    {
        var file = JoinRoot(Context.Root, GeneratorRelative);
        if (!File.Exists(file))
        {
            return;
        }

        var text = FileText.ReadText(file);
        foreach (Match match in GeneratorDescriptorPattern.Matches(text))
        {
            var id = match.Groups[2].Value;
            var fact = new DescriptorFact(
                id,
                match.Groups[3].Value,
                match.Groups[4].Value,
                GeneratorRelative,
                PageText.LineNumber(text, match.Index));
            if (declared.TryGetValue(id, out var existing))
            {
                if (existing.Category != fact.Category || existing.Severity != fact.Severity)
                {
                    Context.Add(fact.Relative, fact.Line, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' is declared twice with different category or severity");
                }
            }
            else
            {
                declared[id] = fact;
            }
        }
    }

    /// <summary>Checks every declared diagnostic against the shipped release list.</summary>
    /// <param name="declared">The declared diagnostics, keyed by ID.</param>
    private void CheckShippedList(Dictionary<string, DescriptorFact> declared)
    {
        var file = JoinRoot(Context.Root, ShippedRelative);
        if (!File.Exists(file))
        {
            Context.Add(ShippedRelative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, "the shipped analyzer release list is missing");
            return;
        }

        var active = new Dictionary<string, (string Category, string Severity, int Line)>(StringComparer.Ordinal);
        var removed = new HashSet<string>(StringComparer.Ordinal);
        var mode = "";
        var lines = PageText.SplitLines(FileText.ReadText(file));
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            if (line.StartsWith("## Release", StringComparison.Ordinal))
            {
                mode = "";
                continue;
            }

            if (line.StartsWith("### New Rules", StringComparison.Ordinal))
            {
                mode = "new";
                continue;
            }

            if (line.StartsWith("### Removed Rules", StringComparison.Ordinal))
            {
                mode = "removed";
                continue;
            }

            var row = ShippedRowPattern.Match(line.Trim());
            if (!row.Success)
            {
                continue;
            }

            if (mode == "new")
            {
                active[row.Groups[1].Value] = (row.Groups[2].Value.Trim(), row.Groups[3].Value, index + 1);
            }
            else if (mode == "removed")
            {
                removed.Add(row.Groups[1].Value);
            }
        }

        foreach (var id in removed)
        {
            active.Remove(id);
        }

        foreach (var (id, fact) in declared)
        {
            if (!active.TryGetValue(id, out var shipped))
            {
                Context.Add(fact.Relative, fact.Line, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' has no row in the shipped analyzer release list");
            }
            else if (shipped.Category != fact.Category || shipped.Severity != fact.Severity)
            {
                Context.Add(fact.Relative, fact.Line, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' states category '{fact.Category}' and severity '{fact.Severity}' but the shipped list states '{shipped.Category}' and '{shipped.Severity}'");
            }
        }

        foreach (var (id, shipped) in active)
        {
            if (!declared.ContainsKey(id))
            {
                Context.Add(ShippedRelative, shipped.Line, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' is shipped but no descriptor declares it");
            }
        }
    }

    /// <summary>Checks the analyzer README table against the declared diagnostics and the analyzer classes.</summary>
    /// <param name="declared">The declared diagnostics, keyed by ID.</param>
    private void CheckReadmes(Dictionary<string, DescriptorFact> declared)
    {
        var expectedClasses = AnalyzerClassesOf(declared);
        var readmeFile = JoinRoot(Context.Root, ReadmeRelative);
        if (!File.Exists(readmeFile))
        {
            Context.Add(ReadmeRelative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, "the analyzer README is missing");
        }
        else
        {
            var listed = new Dictionary<string, (string ClassName, int Line)>(StringComparer.Ordinal);
            var lines = PageText.SplitLines(FileText.ReadText(readmeFile));
            for (var index = 0; index < lines.Length; index++)
            {
                var row = ReadmeRowPattern.Match(lines[index]);
                if (!row.Success)
                {
                    continue;
                }

                foreach (Match id in RuleIdPattern.Matches(row.Groups[1].Value))
                {
                    if (!listed.TryAdd(id.Value, (row.Groups[2].Value, index + 1)))
                    {
                        Context.Add(ReadmeRelative, index + 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id.Value}' has more than one row in the analyzer README table");
                    }
                }
            }

            foreach (var (id, fact) in declared)
            {
                if (!listed.TryGetValue(id, out var entry))
                {
                    Context.Add(ReadmeRelative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' has no row in the analyzer README table");
                }
                else if (expectedClasses.TryGetValue(id, out var expected) && !string.Equals(entry.ClassName, expected, StringComparison.Ordinal))
                {
                    Context.Add(ReadmeRelative, entry.Line, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' names class '{entry.ClassName}' but the analyzer source declares '{expected}'");
                }
            }

            foreach (var (id, entry) in listed)
            {
                if (!declared.ContainsKey(id))
                {
                    Context.Add(ReadmeRelative, entry.Line, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' is listed in the analyzer README table but no descriptor declares it");
                }
            }
        }

        CheckSeverityClaims(ReadmeRelative, declared);
        CheckSeverityClaims(DocsReadmeRelative, declared);
    }

    /// <summary>
    ///     Checks exact parity between the declared diagnostics and the rule pages:
    ///     every declared ID holds one page stating its category and severity, no rule
    ///     page names an undeclared ID, and the rule pages index lists each declared ID
    ///     through a link to its page or a table entry. A missing rule pages folder is
    ///     reported instead of skipped.
    /// </summary>
    /// <param name="declared">The declared diagnostics, keyed by ID.</param>
    private void CheckRulePages(Dictionary<string, DescriptorFact> declared)
    {
        var folder = JoinRoot(Context.Root, RulePagesRelative);
        if (!Directory.Exists(folder))
        {
            Context.Add(RulePagesRelative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, "the analyzer rule pages folder is missing");
            return;
        }

        var add = Context.Add;
        foreach (var (id, fact) in declared)
        {
            var relative = $"{RulePagesRelative}/{id.ToLowerInvariant()}.md";
            var file = JoinRoot(Context.Root, relative);
            if (!File.Exists(file))
            {
                add(fact.Relative, fact.Line, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' has no page under docs/analyzers/rules/");
                continue;
            }

            var text = FileText.ReadText(file);
            var lines = PageText.SplitLines(text);
            if (lines.Length == 0 || !lines[0].StartsWith($"# {id}:", StringComparison.Ordinal))
            {
                add(relative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' page title does not name '{id}'");
            }

            var category = PageCategoryPattern.Match(text);
            if (!category.Success)
            {
                add(relative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' page states no category");
            }
            else if (!string.Equals(category.Groups[1].Value, fact.Category, StringComparison.Ordinal))
            {
                add(relative, PageText.LineNumber(text, category.Index), MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' states category '{category.Groups[1].Value}' but its descriptor reports category '{fact.Category}'");
            }

            var severity = PageSeverityPattern.Match(text);
            if (!severity.Success)
            {
                if (!string.Equals(fact.Severity, "Error", StringComparison.Ordinal))
                {
                    add(relative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' page states no severity");
                }
            }
            else
            {
                var stated = NormalizeSeverity(severity.Groups[1].Value);
                if (!string.Equals(stated, fact.Severity, StringComparison.Ordinal))
                {
                    add(relative, PageText.LineNumber(text, severity.Index), MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' is stated at severity '{stated}' but its descriptor reports at '{fact.Severity}'");
                }
            }
        }

        foreach (var file in Directory.GetFiles(folder, "*", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(file);
            if (string.Equals(name, "README.md", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!RulePageFilePattern.IsMatch(name))
            {
                add($"{RulePagesRelative}/{name}", 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{name}' is not a rule page file name under docs/analyzers/rules/");
                continue;
            }

            var id = Path.GetFileNameWithoutExtension(name).ToUpperInvariant();
            if (!declared.ContainsKey(id))
            {
                add($"{RulePagesRelative}/{name}", 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' has a rule page but no descriptor declares it");
            }
        }

        var readmeRelative = $"{RulePagesRelative}/README.md";
        var readmeFile = JoinRoot(Context.Root, readmeRelative);
        if (!File.Exists(readmeFile))
        {
            add(readmeRelative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, "the rule pages index is missing");
        }
        else
        {
            var listed = RuleIndexIdsOf(FileText.ReadText(readmeFile));
            foreach (var id in declared.Keys)
            {
                if (!listed.Contains(id))
                {
                    add(readmeRelative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' is not listed in the rule pages index");
                }
            }
        }
    }

    /// <summary>Reads the diagnostic IDs the rule pages index lists through a link to its page or a table entry. A bare mention in prose lists nothing.</summary>
    /// <param name="text">The rule pages index text.</param>
    /// <returns>The listed diagnostic IDs.</returns>
    private static HashSet<string> RuleIndexIdsOf(string text)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match link in RuleIndexLinkPattern.Matches(text))
        {
            var target = link.Groups[1].Value.Split('#')[0];
            var stem = Path.GetFileNameWithoutExtension(target).ToUpperInvariant();
            if (RuleIdCellPattern.IsMatch(stem))
            {
                ids.Add(stem);
            }
        }

        foreach (var line in PageText.SplitLines(text))
        {
            if (!line.TrimStart().StartsWith('|'))
            {
                continue;
            }

            foreach (var cell in line.Split('|'))
            {
                var value = cell.Trim().Trim('`');
                if (RuleIdCellPattern.IsMatch(value))
                {
                    ids.Add(value.ToUpperInvariant());
                }
            }
        }

        return ids;
    }

    /// <summary>Checks that one README states the severity of every non-error diagnostic and no other.</summary>
    /// <param name="relative">The README path, relative to the repository root.</param>
    /// <param name="declared">The declared diagnostics, keyed by ID.</param>
    private void CheckSeverityClaims(string relative, Dictionary<string, DescriptorFact> declared)
    {
        var file = JoinRoot(Context.Root, relative);
        if (!File.Exists(file))
        {
            return;
        }

        var claims = SeverityClaimsOf(FileText.ReadText(file));
        foreach (var (id, fact) in declared)
        {
            if (fact.Severity == "Error")
            {
                if (claims.TryGetValue(id, out var claim))
                {
                    Context.Add(relative, claim.Line, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' is stated at severity '{claim.Severity}' but its descriptor reports at 'Error'");
                }
            }
            else if (!claims.TryGetValue(id, out var claim) || claim.Severity != fact.Severity)
            {
                Context.Add(relative, 1, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' reports at severity '{fact.Severity}' but the README does not state that severity");
            }
        }

        foreach (var (id, claim) in claims)
        {
            if (!declared.ContainsKey(id))
            {
                Context.Add(relative, claim.Line, MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, $"'{id}' is stated at severity '{claim.Severity}' but no descriptor declares it");
            }
        }
    }

    /// <summary>Reads the severity a README states for each diagnostic ID.</summary>
    /// <param name="text">The README text.</param>
    /// <returns>The stated severity by diagnostic ID, with its line.</returns>
    private static Dictionary<string, (string Severity, int Line)> SeverityClaimsOf(string text)
    {
        var claims = new Dictionary<string, (string Severity, int Line)>(StringComparer.Ordinal);
        var lines = PageText.SplitLines(text);
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var segmentStart = 0;
            foreach (Match phrase in SeverityPhrasePattern.Matches(line))
            {
                var segment = line[segmentStart..phrase.Index];
                var boundary = segment.LastIndexOfAny([',', '.', '(', ';', ':']);
                if (boundary >= 0)
                {
                    segment = segment[(boundary + 1)..];
                }

                foreach (var id in RuleIdsOf(segment))
                {
                    claims[id] = (NormalizeSeverity(phrase.Groups[1].Value), index + 1);
                }

                segmentStart = phrase.Index + phrase.Length;
            }
        }

        return claims;
    }

    /// <summary>Reads every diagnostic ID a prose segment names, expanding an inclusive range.</summary>
    /// <param name="segment">The prose segment to scan.</param>
    /// <returns>The diagnostic IDs the segment names.</returns>
    private static List<string> RuleIdsOf(string segment)
    {
        var ids = new List<string>();
        foreach (Match match in Regex.Matches(segment, @"(LS\d{4})`?(?:\s+to\s+`?(LS\d{4}))?"))
        {
            var first = int.Parse(match.Groups[1].Value[2..], CultureInfo.InvariantCulture);
            var last = match.Groups[2].Success ? int.Parse(match.Groups[2].Value[2..], CultureInfo.InvariantCulture) : first;
            for (var number = first; number <= last && number <= first + 40; number++)
            {
                ids.Add($"LS{number:D4}");
            }
        }

        return ids;
    }

    /// <summary>Normalizes a stated severity word to the descriptor spelling.</summary>
    /// <param name="word">The stated severity word.</param>
    /// <returns>The normalized severity.</returns>
    private static string NormalizeSeverity(string word) =>
        string.Equals(word, "info", StringComparison.OrdinalIgnoreCase) ? "Info"
        : string.Equals(word, "error", StringComparison.OrdinalIgnoreCase) ? "Error"
        : "Warning";

    /// <summary>Maps each diagnostic ID whose reporting class the source settles to that class name.</summary>
    /// <param name="declared">The declared diagnostics, keyed by ID.</param>
    /// <returns>The expected analyzer class name by diagnostic ID.</returns>
    private Dictionary<string, string> AnalyzerClassesOf(Dictionary<string, DescriptorFact> declared)
    {
        var expected = new Dictionary<string, string>(StringComparer.Ordinal);
        var root = JoinRoot(Context.Root, AnalyzersRootRelative);
        if (!Directory.Exists(root))
        {
            return expected;
        }

        string? generatorClass = null;
        var generatorIds = new HashSet<string>(StringComparer.Ordinal);
        var generatorFolder = Path.Combine(root, "Generation");
        foreach (var file in Walk(generatorFolder, entry => entry.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            var text = FileText.ReadText(file);
            if (text.Contains("IIncrementalGenerator", StringComparison.Ordinal))
            {
                var stem = Path.GetFileNameWithoutExtension(file);
                if (stem is { Length: > 0 })
                {
                    generatorClass = stem;
                }
            }

            if (!file.EndsWith("GeneratorDiagnostics.cs", StringComparison.OrdinalIgnoreCase))
            {
                foreach (Match reference in DescriptorReferencePattern.Matches(text))
                {
                    generatorIds.Add(reference.Groups[1].Value);
                }
            }
        }

        foreach (var file in Walk(root, entry => entry.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            var text = FileText.ReadText(file);
            var analyzer = AnalyzerClassPattern.Match(text);
            if (!analyzer.Success)
            {
                continue;
            }

            var className = analyzer.Groups[1].Value;
            foreach (Match reference in DescriptorReferencePattern.Matches(text))
            {
                expected.TryAdd(reference.Groups[1].Value, className);
            }

            var supported = text.IndexOf("SupportedDiagnostics", StringComparison.Ordinal);
            if (supported >= 0)
            {
                var window = text[supported..Math.Min(text.Length, supported + 400)];
                foreach (Match id in RuleIdPattern.Matches(window))
                {
                    if (declared.ContainsKey(id.Value))
                    {
                        expected.TryAdd(id.Value, className);
                    }
                }
            }
        }

        if (generatorClass is not null)
        {
            foreach (var id in generatorIds)
            {
                if (declared.ContainsKey(id))
                {
                    expected[id] = generatorClass;
                }
            }

            foreach (var (id, fact) in declared)
            {
                if (string.Equals(fact.Relative, GeneratorRelative, StringComparison.Ordinal))
                {
                    expected[id] = generatorClass;
                }
            }
        }

        return expected;
    }
}
