using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Proof;

/// <summary>
///     The withheld-proof check: every calculation or refusal rule that carries the money risk has a
///     held-back proof case citing it under .litespec/proof/withheld/, so an independent author proves
///     the money rules instead of the agent that implemented them. A covered withheld suite that no
///     configured verify command executes also reports.
/// </summary>
/// <follows>litespec/core/agent#protect-proofs-from-implementation-edits</follows>
internal static class WithheldProofChecks
{
    /// <summary>The risk value that marks a permission, and every operation it grants, as money-risk.</summary>
    private const string MoneyRisk = "money";

    /// <summary>The rule kind whose examples a held-back proof must cover.</summary>
    private const string CalculationKind = "calculation";

    /// <summary>One rule identifier a held-back proof case cites.</summary>
    private static readonly Regex RuleCitation = new(
        @"rule/[a-z0-9][a-z0-9-]*\.[a-z0-9][a-z0-9-]*",
        RegexOptions.Compiled);

    /// <summary>One permission identifier inside a use-case access grant.</summary>
    private static readonly Regex PermissionCitation = new(
        @"permission/[a-z0-9][a-z0-9-]*",
        RegexOptions.Compiled);

    /// <summary>The cases key a structured withheld data file declares.</summary>
    private static readonly Regex CasesKey = new(
        @"(?:^|[\s{,])""?cases""?\s*:",
        RegexOptions.Compiled);

    /// <summary>One test attribute or call a withheld code file declares.</summary>
    private static readonly Regex TestCall = new(
        @"(\[Fact\b|\[Theory\b|\btest\s*\(|\bit\s*\()",
        RegexOptions.Compiled);

    /// <summary>The file extensions a held-back proof case may hold.</summary>
    private static readonly HashSet<string> WithheldExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".ts", ".js", ".yaml", ".yml", ".json",
    };

    /// <summary>Reports a money-risk calculation or refusal rule that no held-back proof case cites.</summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        CheckStrayWithheldFiles(model, findings);

        var citations = CitedRules(model);
        var cited = new HashSet<string>(citations.Select(citation => citation.RuleId), StringComparer.Ordinal);

        foreach (var citation in citations.Distinct())
        {
            if (!model.ById.TryGetValue(citation.RuleId, out var target) || target.Type != RecordTypes.Rule)
            {
                findings.Add(new Finding(
                    "reference-unknown",
                    $"Withheld proof cites '{citation.RuleId}', which is not a rule record.",
                    citation.File,
                    citation.Line,
                    citation.RuleId));
            }
        }

        var moneyUseCases = MoneyUseCases(model);

        var aggregateByUseCase = model.RecordsOfType(RecordTypes.UseCase)
            .Where(record => !record.Derived)
            .Select(record => (UseCase: record, Aggregate: ModelBuilder.AggregateOf(model, record)))
            .Where(entry => entry.Aggregate is not null)
            .ToLookup(entry => entry.UseCase.Id, entry => entry.Aggregate!.Id, StringComparer.Ordinal);
        var moneyAggregates = new HashSet<string>(
            moneyUseCases.SelectMany(id => aggregateByUseCase[id]),
            StringComparer.Ordinal);

        var rules = model.RecordsOfType(RecordTypes.Rule)
            .Where(rule => !rule.Derived
                && IsCalculationOrRefusal(rule)
                && CarriesMoneyRisk(rule, moneyUseCases, moneyAggregates))
            .ToList();

        if (rules.Count == 0)
        {
            return;
        }

        foreach (var rule in rules)
        {
            if (!cited.Contains(rule.Id))
            {
                findings.Add(new Finding(
                    "withheld-proof-missing",
                    $"Rule '{rule.Id}' carries money risk and has no held-back proof citing it under .litespec/proof/withheld/.",
                    rule.File,
                    rule.Line,
                    SubjectOf(rule)));
            }
        }

        if (model.Config.Layers.Proof == LayerPractice.LiteSpec
            && string.IsNullOrWhiteSpace(model.Config.Verify.Withheld)
            && rules.Any(rule => cited.Contains(rule.Id)))
        {
            findings.Add(new Finding(
                "withheld-execution-missing",
                "Money-risk rules are covered under .litespec/proof/withheld/, but verify.withheld is not configured in .litespec/project.yaml, so the withheld proofs never execute.",
                ConsumerRoot.ProjectFile(model.Config.Root),
                1,
                null));
        }
    }

    /// <summary>The identifiers of the use cases that carry the money risk: a money-risk permission grant, a money risk on the use case, or a money-typed input or output field.</summary>
    /// <param name="model">The loaded project model that holds every permission and use-case record.</param>
    /// <returns>The money-risk use-case identifiers.</returns>
    private static HashSet<string> MoneyUseCases(ProjectModel model)
    {
        var moneyPermissions = new HashSet<string>(StringComparer.Ordinal);

        foreach (var permission in model.RecordsOfType(RecordTypes.Permission))
        {
            if (!permission.Derived
                && permission.Strings(RecordFields.Risk).Contains(MoneyRisk, StringComparer.Ordinal))
            {
                moneyPermissions.Add(permission.Id);
            }
        }

        var moneyUseCases = new HashSet<string>(StringComparer.Ordinal);

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase))
        {
            if (useCase.Derived)
            {
                continue;
            }

            if (useCase.Strings(RecordFields.Risk).Contains(MoneyRisk, StringComparer.Ordinal)
                || ReferencesMoneyField(useCase))
            {
                moneyUseCases.Add(useCase.Id);
                continue;
            }

            if (moneyPermissions.Count == 0
                || useCase.Raw.ValueKind != JsonValueKind.Object
                || !useCase.Raw.TryGetProperty(RecordFields.Access, out var access)
                || access.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var grant in LinkStrings(access, RecordFields.Grant))
            {
                foreach (Match match in PermissionCitation.Matches(grant))
                {
                    if (moneyPermissions.Contains(match.Value))
                    {
                        moneyUseCases.Add(useCase.Id);
                    }
                }
            }
        }

        return moneyUseCases;
    }

    /// <summary>Whether a use-case input or output field carries the money type, nested fields included.</summary>
    /// <param name="useCase">The use-case record whose inputs and outputs are read.</param>
    /// <returns>True when an input or output field types a value as money.</returns>
    private static bool ReferencesMoneyField(Record useCase) =>
        useCase.Raw.ValueKind == JsonValueKind.Object
        && ((useCase.Raw.TryGetProperty(RecordFields.Inputs, out var inputs) && HasMoneyTypedField(inputs))
            || (useCase.Raw.TryGetProperty(RecordFields.Outputs, out var outputs) && HasMoneyTypedField(outputs)));

    /// <summary>Whether a field entry, or a field nested under it, carries the money type.</summary>
    /// <param name="element">The field entry to read.</param>
    /// <returns>True when the entry or a nested entry types a value as money.</returns>
    private static bool HasMoneyTypedField(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty(RecordFields.Type, out var type)
                && type.ValueKind == JsonValueKind.String
                && type.GetString() == MoneyRisk)
            {
                return true;
            }

            return element.EnumerateObject().Any(property => HasMoneyTypedField(property.Value));
        }

        return element.ValueKind == JsonValueKind.Array
            && element.EnumerateArray().Any(HasMoneyTypedField);
    }

    /// <summary>Whether the rule is a calculation or a refusal rule.</summary>
    /// <param name="rule">The rule record under inspection.</param>
    /// <returns>True when the rule kind is calculation, or the rule names a refusal.</returns>
    private static bool IsCalculationOrRefusal(Record rule) =>
        rule.Field(RecordFields.Kind) == CalculationKind
        || rule.Field(RecordFields.Refusal) is { Length: > 0 }
        || rule.Ids(RecordFields.Refusals).Count > 0;

    /// <summary>Whether the rule carries the money risk: declared on the rule, or through a governed money-risk use case or aggregate.</summary>
    /// <param name="rule">The rule record under inspection.</param>
    /// <param name="moneyUseCases">The identifiers of the money-risk use cases.</param>
    /// <param name="moneyAggregates">The identifiers of the aggregates that hold a money-risk use case.</param>
    /// <returns>True when the rule carries the money risk.</returns>
    private static bool CarriesMoneyRisk(Record rule, HashSet<string> moneyUseCases, HashSet<string> moneyAggregates) =>
        rule.Strings(RecordFields.Risk).Contains(MoneyRisk, StringComparer.Ordinal)
        || rule.Ids(RecordFields.Governs).Any(target => moneyUseCases.Contains(target) || moneyAggregates.Contains(target));

    /// <summary>Whether a withheld file holds structured proof evidence rather than a bare rule citation.</summary>
    /// <param name="extension">The lower-case extension of the withheld file.</param>
    /// <param name="text">The withheld file text.</param>
    /// <returns>True when a data file declares cases, or a code file declares a test.</returns>
    private static bool HasStructuredEvidence(string extension, string text) => extension switch
    {
        ".yaml" or ".yml" or ".json" => CasesKey.IsMatch(text),
        ".cs" or ".ts" or ".js" => TestCall.IsMatch(text),
        _ => false,
    };

    /// <summary>The withheld folder holding the held-back proof cases: <c>proof/withheld/</c> under the first record root.</summary>
    /// <param name="model">The loaded project model that holds the project configuration.</param>
    /// <returns>The absolute withheld folder path.</returns>
    private static string WithheldFolderOf(ProjectModel model)
    {
        var docsRoot = model.Config.RecordRoots.Count > 0
            ? model.Config.RecordRoots[0]
            : Path.Combine(model.Config.Root, ".litespec");

        return Path.Combine(docsRoot, "proof", "withheld");
    }

    /// <summary>Reports each stray file sitting directly in the withheld folder outside a held-back proof case: the folder holds proof cases and its project folder, nothing else.</summary>
    /// <param name="model">The loaded project model that holds the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStrayWithheldFiles(ProjectModel model, List<Finding> findings)
    {
        var withheld = WithheldFolderOf(model);

        if (!Directory.Exists(withheld))
        {
            return;
        }

        List<string> files;

        try
        {
            files = Directory.EnumerateFiles(withheld).OrderBy(path => path, StringComparer.Ordinal).ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var file in files)
        {
            if (WithheldExtensions.Contains(Path.GetExtension(file)))
            {
                continue;
            }

            findings.Add(new Finding(
                "record-placement-invalid",
                $"File '{PathText.Relative(model.Config.Root, file)}' sits directly in '.litespec/proof/withheld/', which holds only held-back proof cases and their project folder; move it into the withheld project folder or out of the record tree.",
                file,
                1,
                null));
        }
    }

    /// <summary>Every rule identifier a structured held-back proof case cites under .litespec/proof/withheld/, with the file and line of each citation.</summary>
    /// <param name="model">The loaded project model that holds the project configuration.</param>
    /// <returns>The cited rule identifiers with their sites, or an empty list when the withheld folder holds none.</returns>
    private static List<(string RuleId, string File, int Line)> CitedRules(ProjectModel model)
    {
        var cited = new List<(string RuleId, string File, int Line)>();
        var withheld = WithheldFolderOf(model);

        if (!Directory.Exists(withheld))
        {
            return cited;
        }

        foreach (var file in WithheldFiles(withheld))
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                continue;
            }

            if (!HasStructuredEvidence(Path.GetExtension(file).ToLowerInvariant(), text))
            {
                continue;
            }

            foreach (Match match in RuleCitation.Matches(text))
            {
                var line = text[..match.Index].Count(character => character == '\n') + 1;
                cited.Add((match.Value, file, line));
            }
        }

        return cited;
    }

    /// <summary>The proof files under the withheld folder, skipping build output and dependency folders.</summary>
    /// <param name="withheld">The withheld folder holding the held-back proof cases.</param>
    /// <returns>Each proof file path whose extension holds a proof case.</returns>
    private static IEnumerable<string> WithheldFiles(string withheld)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
        };

        foreach (var file in Directory.EnumerateFiles(withheld, "*", options))
        {
            var relative = Path.GetRelativePath(withheld, file);
            var segments = relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);

            if (segments.Any(segment => segment is "bin" or "obj" or "node_modules"))
            {
                continue;
            }

            if (WithheldExtensions.Contains(Path.GetExtension(file)))
            {
                yield return file;
            }
        }
    }
}
