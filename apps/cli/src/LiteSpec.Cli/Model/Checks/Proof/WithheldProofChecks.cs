using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Proof;

/// <summary>
///     The withheld-proof check: every calculation or refusal rule that carries the money risk has a
///     held-back proof case citing it under .litespec/proof/withheld/, so an independent author proves
///     the money rules instead of the agent that implemented them.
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

    /// <summary>The file extensions a held-back proof case may hold.</summary>
    private static readonly HashSet<string> WithheldExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".ts", ".js", ".yaml", ".yml", ".json", ".md",
    };

    /// <summary>Reports a money-risk calculation or refusal rule that no held-back proof case cites.</summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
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

        var cited = CitedRuleIds(model);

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
    }

    /// <summary>The identifiers of the use cases whose access grant names a money-risk permission.</summary>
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

        if (moneyPermissions.Count == 0)
        {
            return moneyUseCases;
        }

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase))
        {
            if (useCase.Derived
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

    /// <summary>Every rule identifier a held-back proof case cites under .litespec/proof/withheld/.</summary>
    /// <param name="model">The loaded project model that holds the project configuration.</param>
    /// <returns>The cited rule identifiers, or an empty set when the withheld folder holds none.</returns>
    private static HashSet<string> CitedRuleIds(ProjectModel model)
    {
        var cited = new HashSet<string>(StringComparer.Ordinal);
        var docsRoot = model.Config.RecordRoots.Count > 0
            ? model.Config.RecordRoots[0]
            : Path.Combine(model.Config.Root, ".litespec");
        var withheld = Path.Combine(docsRoot, "proof", "withheld");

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

            foreach (Match match in RuleCitation.Matches(text))
            {
                cited.Add(match.Value);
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
