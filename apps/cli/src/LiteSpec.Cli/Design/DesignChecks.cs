using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Design;

/// <summary>
///     The pre-code design gate: sixteen records-only specification-smell checks over the built
///     model, concrete split-candidate recommendations for the records that breach a breadth limit,
///     and a dry-run projection of how much of the specification the configured sync targets can
///     render. The checks read records only, so the gate runs before any application code exists.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
internal static class DesignChecks
{
    /// <summary>The most data fields one aggregate may hold before it is a split candidate.</summary>
    internal const int MaxDataFields = 18;

    /// <summary>The most identity parts one aggregate may hold at its root.</summary>
    internal const int MaxRootIdentities = 1;

    /// <summary>The most parts one aggregate may hold.</summary>
    internal const int MaxParts = 30;

    /// <summary>The most creation transitions one aggregate may hold.</summary>
    internal const int MaxCreationTransitions = 10;

    /// <summary>The most flat top-level inputs one command may take before it needs object groups.</summary>
    internal const int MaxFlatInputs = 12;

    /// <summary>The most computedBy rules one command may cite.</summary>
    internal const int MaxComputedByRules = 20;

    /// <summary>The most inline effects queries one use case may declare in the design gate.</summary>
    internal const int MaxInlineQueries = 4;

    /// <summary>The longest rule statement, in characters, the design gate accepts.</summary>
    internal const int MaxRuleStatementLength = 600;

    /// <summary>The most use cases one non-workbench, non-home screen may offer.</summary>
    internal const int MaxOfferedUseCases = 5;

    /// <summary>The source state a creation transition leaves.</summary>
    const string CreationSource = "-";

    /// <summary>The display states every non-exempt screen declares.</summary>
    static readonly string[] RequiredStates = ["error", "empty", "loading"];

    /// <summary>Options controlling one design review.</summary>
    /// <param name="Strict">Whether review-level smells block as level G findings.</param>
    /// <param name="IncludeSyncReadiness">Whether the dry-run sync readiness projection runs.</param>
    internal sealed record Options(bool Strict = false, bool IncludeSyncReadiness = true);

    /// <summary>One concrete recommendation to split a record that breaches a breadth limit.</summary>
    /// <param name="Kind">The recommendation kind: aggregate-split, command-input-grouping or process-extraction.</param>
    /// <param name="RecordId">The record the recommendation applies to.</param>
    /// <param name="Recommendation">What to split, in one sentence.</param>
    /// <param name="Members">The fields, inputs or modules the recommendation groups.</param>
    internal sealed record SplitCandidate(
        string Kind,
        string RecordId,
        string Recommendation,
        IReadOnlyList<string> Members);

    /// <summary>The projected renderable share of one sync target kind.</summary>
    /// <param name="Kind">The sync target kind.</param>
    /// <param name="Generated">How many artifacts the kind renders in the dry run.</param>
    /// <param name="Total">How many artifacts the kind was asked to render.</param>
    /// <param name="Percent">The renderable share of the kind, from 0 to 100.</param>
    /// <param name="Blockers">Why each unrenderable artifact cannot render.</param>
    internal sealed record KindReadiness(
        string Kind,
        int Generated,
        int Total,
        int Percent,
        IReadOnlyList<string> Blockers);

    /// <summary>The dry-run sync readiness projection over every configured target.</summary>
    /// <param name="OverallPercent">The renderable share over all kinds, from 0 to 100; 100 when no target is configured.</param>
    /// <param name="Generated">How many artifacts render in the dry run.</param>
    /// <param name="Total">How many artifacts the configured targets were asked to render.</param>
    /// <param name="Kinds">The per-kind readiness rows, in kind order.</param>
    internal sealed record SyncReadiness(
        int OverallPercent,
        int Generated,
        int Total,
        IReadOnlyList<KindReadiness> Kinds);

    /// <summary>The outcome of one design review.</summary>
    /// <param name="Findings">The standing findings, in path, line, code and message order.</param>
    /// <param name="Covered">The findings a live waiver covers.</param>
    /// <param name="Candidates">The split-candidate recommendations, in kind and record order.</param>
    /// <param name="Readiness">The dry-run sync readiness projection.</param>
    /// <param name="Strict">Whether the review ran strict, promoting review-level smells to blocking.</param>
    /// <param name="Config">The consumer configuration the review ran against.</param>
    internal sealed record Result(
        IReadOnlyList<Finding> Findings,
        IReadOnlyList<Finding> Covered,
        IReadOnlyList<SplitCandidate> Candidates,
        SyncReadiness Readiness,
        bool Strict,
        ConsumerConfig Config)
    {
        /// <summary>Gets the standing findings that block at their effective level.</summary>
        public int BlockingCount => Findings.Count(finding => EffectiveLevel(finding.Code, Config, Strict) == "G");
    }

    /// <summary>
    ///     The level a design finding carries: the table level, except the aggregate data typing
    ///     smell, which blocks only when the project claims the LiteSpec implementation practice,
    ///     the promoted review smells, which block only under strict, and the two promoted budget
    ///     smells, which block in the design gate at their waivable level G.
    /// </summary>
    /// <param name="code">The finding code.</param>
    /// <param name="config">The consumer configuration of the project.</param>
    /// <param name="strict">Whether the review ran strict.</param>
    /// <returns>G when the finding blocks in the design gate, otherwise R.</returns>
    internal static string EffectiveLevel(string code, ConsumerConfig config, bool strict) => code switch
    {
        "aggregate-data-type-missing" => config.Layers.Implementation == LayerPractice.LiteSpec ? "G" : "R",
        "transition-guard-missing" or "use-case-payload-foreign" or "sync-target-unproduced" => strict ? "G" : "R",
        "effects-queries-limit" or "rule-statement-wide" => "G",
        _ => FindingCodes.IsKnown(code) ? FindingCodes.Of(code).Level : "G",
    };

    /// <summary>Runs every design check over the built model and partitions waived findings.</summary>
    /// <param name="model">The built project model the checks read records from.</param>
    /// <param name="options">The review options: strict promotion and the sync readiness projection.</param>
    /// <returns>The standing and covered findings, the split candidates and the readiness projection.</returns>
    internal static Result Run(ProjectModel model, Options options)
    {
        var config = model.Config;
        var findings = new List<Finding>();
        var candidates = new List<SplitCandidate>();

        CheckAggregateDataTyping(model, findings);
        CheckAggregateBreadth(model, findings, candidates);
        CheckAggregateParts(model, findings);
        CheckAggregateTransitions(model, findings);
        CheckCommandOutputs(model, findings);
        CheckCommandBreadth(model, findings, candidates);
        CheckCommandTargets(model, findings);
        CheckHoldKeys(model, findings);
        CheckInlineQueries(model, findings);
        CheckRuleStatements(model, findings);
        CheckCrossModuleCommands(model, findings, candidates);
        CheckFeatureExclusions(model, findings);
        CheckScreens(model, findings);

        var readiness = options.IncludeSyncReadiness
            ? SyncReadinessOf(model, findings)
            : new SyncReadiness(100, 0, 0, []);

        findings.RemoveAll(finding => !config.Layers.Covers(finding.Code, config.Extensions));

        findings.Sort(static (left, right) =>
        {
            var path = string.Compare(left.Path, right.Path, StringComparison.Ordinal);
            if (path != 0)
            {
                return path;
            }

            var line = left.Line.CompareTo(right.Line);
            if (line != 0)
            {
                return line;
            }

            var code = string.Compare(left.Code, right.Code, StringComparison.Ordinal);
            return code != 0 ? code : string.Compare(left.Message, right.Message, StringComparison.Ordinal);
        });

        var (standing, covered) = Suppression.Partition(
            findings,
            model.Records,
            config.Root,
            DateTime.UtcNow.Date,
            home => ModelBuilder.UseCaseOf(model, home)?.Id);

        var orderedCandidates = candidates
            .GroupBy(candidate => (candidate.Kind, candidate.RecordId))
            .Select(group => group.First())
            .OrderBy(candidate => candidate.Kind, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.RecordId, StringComparer.Ordinal)
            .ToList();

        return new Result(standing, covered, orderedCandidates, readiness, options.Strict, config);
    }

    /// <summary>Reports each aggregate data field that omits its type, or its identifies for an id field.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckAggregateDataTyping(ProjectModel model, List<Finding> findings)
    {
        foreach (var aggregate in model.RecordsOfType(RecordTypes.Aggregate))
        {
            foreach (var entry in aggregate.Objects(RecordFields.Data))
            {
                var type = Str(entry, RecordFields.Type);
                var omitted = new List<string>();

                if (string.IsNullOrEmpty(type))
                {
                    omitted.Add("type");
                }

                if (type == "id" && string.IsNullOrEmpty(Str(entry, RecordFields.Identifies)))
                {
                    omitted.Add("identifies");
                }

                if (omitted.Count > 0)
                {
                    var name = Str(entry, RecordFields.Name) ?? "(unnamed)";
                    findings.Add(new Finding(
                        "aggregate-data-type-missing",
                        $"Aggregate '{aggregate.Id}' data field '{name}' omits {string.Join(", ", omitted)}.",
                        aggregate.File,
                        aggregate.Line,
                        SubjectOf(aggregate)));
                }
            }
        }
    }

    /// <summary>Reports each aggregate past a breadth limit and recommends its split by field cluster.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="candidates">The list that receives each split recommendation this check raises.</param>
    static void CheckAggregateBreadth(ProjectModel model, List<Finding> findings, List<SplitCandidate> candidates)
    {
        foreach (var aggregate in model.RecordsOfType(RecordTypes.Aggregate))
        {
            var data = aggregate.Objects(RecordFields.Data);
            var parts = aggregate.Objects(RecordFields.Parts);
            var identityParts = parts.Count(part => part.ValueKind == JsonValueKind.Object
                && part.TryGetProperty(RecordFields.Identity, out var identity)
                && identity.ValueKind == JsonValueKind.True);
            var creations = LiteSpec.Cli.Model.Checks.RecordEntries.TransitionsOf(aggregate).Count(transition => transition.From == CreationSource);
            var breaches = new List<string>();

            if (data.Count > MaxDataFields)
            {
                breaches.Add($"{data.Count} data fields (limit {MaxDataFields})");
            }

            if (identityParts > MaxRootIdentities)
            {
                breaches.Add($"{identityParts} root identity parts (limit {MaxRootIdentities})");
            }

            if (parts.Count > MaxParts)
            {
                breaches.Add($"{parts.Count} parts (limit {MaxParts})");
            }

            if (creations > MaxCreationTransitions)
            {
                breaches.Add($"{creations} creation transitions (limit {MaxCreationTransitions})");
            }

            if (breaches.Count == 0)
            {
                continue;
            }

            findings.Add(new Finding(
                "aggregate-oversized",
                $"Aggregate '{aggregate.Id}' exceeds single-responsibility breadth: {string.Join("; ", breaches)}.",
                aggregate.File,
                aggregate.Line,
                SubjectOf(aggregate)));

            var clusters = FieldClusters(data);
            candidates.Add(new SplitCandidate(
                "aggregate-split",
                aggregate.Id,
                $"Split aggregate '{aggregate.Id}' by field cluster into separate aggregates or processes, keeping each lifecycle in one aggregate.",
                clusters.Count > 0 ? clusters : [.. data.Select(entry => Str(entry, RecordFields.Name) ?? "").Where(name => name.Length > 0)]));
        }
    }

    /// <summary>Groups aggregate data field names by their first kebab segment, keeping groups of two or more.</summary>
    /// <param name="data">The aggregate data entries whose names are grouped.</param>
    /// <returns>The field names of each shared-prefix cluster, in entry order.</returns>
    static IReadOnlyList<string> FieldClusters(IReadOnlyList<JsonElement> data)
    {
        var groups = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var entry in data)
        {
            var name = Str(entry, RecordFields.Name);

            if (string.IsNullOrEmpty(name))
            {
                continue;
            }

            var segment = name.Contains('-') ? name[..name.IndexOf('-')] : name;

            if (!groups.TryGetValue(segment, out var members))
            {
                members = [];
                groups[segment] = members;
            }

            members.Add(name);
        }

        return [.. groups.Values.Where(members => members.Count >= 2).SelectMany(members => members)];
    }

    /// <summary>Reports each aggregate part no data field, rule or use case references.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckAggregateParts(ProjectModel model, List<Finding> findings)
    {
        var identifiedRefs = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            foreach (var fieldName in new[] { RecordFields.Data, RecordFields.Inputs, RecordFields.Outputs })
            {
                foreach (var entry in record.Objects(fieldName))
                {
                    if (Str(entry, RecordFields.Identifies) is { Length: > 0 } identifies)
                    {
                        identifiedRefs.Add(identifies);
                    }
                }
            }
        }

        var proseTexts = new List<string>();

        foreach (var record in model.Records.Where(record => record.Type is RecordTypes.Rule or RecordTypes.UseCase))
        {
            CollectStrings(record.Raw, proseTexts);
        }

        foreach (var aggregate in model.RecordsOfType(RecordTypes.Aggregate))
        {
            var dataNames = new HashSet<string>(
                aggregate.Objects(RecordFields.Data).Select(entry => Str(entry, RecordFields.Name) ?? "").Where(name => name.Length > 0),
                StringComparer.Ordinal);

            foreach (var part in aggregate.Objects(RecordFields.Parts))
            {
                var name = Str(part, RecordFields.Name);

                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                var reference = $"{aggregate.Id}#{name}";

                if (identifiedRefs.Contains(reference)
                    || dataNames.Contains(name)
                    || proseTexts.Any(text => text.Contains(reference, StringComparison.Ordinal)))
                {
                    continue;
                }

                findings.Add(new Finding(
                    "aggregate-part-orphaned",
                    $"Aggregate '{aggregate.Id}' part '{name}' is referenced by no data field, rule or use case.",
                    aggregate.File,
                    aggregate.Line,
                    SubjectOf(aggregate)));
            }
        }
    }

    /// <summary>
    ///     Reports each transition that omits movedBy, each duplicated (from, to, movedBy) edge, each
    ///     non-creation transition with no guard, and each writing command with no transition on the
    ///     aggregate it writes.
    /// </summary>
    /// <param name="model">The loaded project model that holds every aggregate and use-case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckAggregateTransitions(ProjectModel model, List<Finding> findings)
    {
        var aggregates = model.RecordsOfType(RecordTypes.Aggregate);

        foreach (var aggregate in aggregates)
        {
            var transitions = aggregate.Objects(RecordFields.Transitions);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var duplicated = new HashSet<string>(StringComparer.Ordinal);

            foreach (var transition in transitions)
            {
                var from = Str(transition, RecordFields.From) ?? "";
                var to = Str(transition, RecordFields.To) ?? "";
                var movedBy = Str(transition, RecordFields.MovedBy);
                var key = $"{from}\0{to}\0{movedBy ?? ""}";

                if (string.IsNullOrEmpty(movedBy))
                {
                    findings.Add(new Finding(
                        "aggregate-transition-incomplete",
                        $"Aggregate '{aggregate.Id}' transition '{from}' to '{to}' omits movedBy.",
                        aggregate.File,
                        aggregate.Line,
                        SubjectOf(aggregate)));
                }

                if (!seen.Add(key) && duplicated.Add(key))
                {
                    findings.Add(new Finding(
                        "aggregate-transition-incomplete",
                        $"Aggregate '{aggregate.Id}' repeats transition '{from}' to '{to}' moved by '{movedBy ?? ""}'.",
                        aggregate.File,
                        aggregate.Line,
                        SubjectOf(aggregate)));
                }

                if (from.Length > 0 && from != CreationSource && !HasGuard(transition))
                {
                    findings.Add(new Finding(
                        "transition-guard-missing",
                        $"Aggregate '{aggregate.Id}' transition '{from}' to '{to}' omits guardedBy.",
                        aggregate.File,
                        aggregate.Line,
                        SubjectOf(aggregate)));
                }
            }

            var movedByIds = new HashSet<string>(
                transitions.Select(transition => Str(transition, RecordFields.MovedBy) ?? "").Where(id => id.Length > 0),
                StringComparer.Ordinal);

            foreach (var command in model.RecordsOfType(RecordTypes.UseCase)
                .Where(record => record.Field(RecordFields.Kind) == "command"
                    && record.Ids(RecordFields.Writes).Contains(aggregate.Id, StringComparer.Ordinal))
                .OrderBy(record => record.Id, StringComparer.Ordinal))
            {
                if (!movedByIds.Contains(command.Id))
                {
                    findings.Add(new Finding(
                        "aggregate-transition-incomplete",
                        $"Command '{command.Id}' writes aggregate '{aggregate.Id}' with no matching transition movedBy it.",
                        aggregate.File,
                        aggregate.Line,
                        SubjectOf(aggregate)));
                }
            }
        }
    }

    /// <summary>Whether one transition entry names at least one guard rule.</summary>
    /// <param name="transition">The transition entry whose guardedBy is read.</param>
    /// <returns>True when guardedBy holds a non-empty string or a non-empty string list.</returns>
    static bool HasGuard(JsonElement transition)
    {
        if (transition.ValueKind != JsonValueKind.Object || !transition.TryGetProperty("guardedBy", out var guarded))
        {
            return false;
        }

        return guarded.ValueKind switch
        {
            JsonValueKind.String => guarded.GetString() is { Length: > 0 },
            JsonValueKind.Array => guarded.EnumerateArray().Any(entry => entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 }),
            _ => false,
        };
    }

    /// <summary>Reports each command that omits outputs completely instead of declaring fields or none.</summary>
    /// <param name="model">The loaded project model that holds every use-case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckCommandOutputs(ProjectModel model, List<Finding> findings)
    {
        foreach (var useCase in CommandsOf(model))
        {
            if (!HasMeaningful(useCase.Raw, RecordFields.Outputs))
            {
                findings.Add(new Finding(
                    "command-output-missing",
                    $"Command '{useCase.Id}' omits outputs; declare the returned fields or outputs: none for a void command.",
                    useCase.File,
                    useCase.Line,
                    SubjectOf(useCase)));
            }
        }
    }

    /// <summary>Reports each command past the flat input or computedBy breadth limit and recommends object groups.</summary>
    /// <param name="model">The loaded project model that holds every use-case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="candidates">The list that receives each split recommendation this check raises.</param>
    static void CheckCommandBreadth(ProjectModel model, List<Finding> findings, List<SplitCandidate> candidates)
    {
        foreach (var useCase in CommandsOf(model))
        {
            var flat = useCase.Objects(RecordFields.Inputs)
                .Where(input => Str(input, RecordFields.Type) != "object")
                .ToList();
            var computed = useCase.Ids("computedBy").Count;
            var breaches = new List<string>();

            if (flat.Count > MaxFlatInputs)
            {
                breaches.Add($"{flat.Count} flat top-level inputs (limit {MaxFlatInputs})");
            }

            if (computed > MaxComputedByRules)
            {
                breaches.Add($"{computed} computedBy rules (limit {MaxComputedByRules})");
            }

            if (breaches.Count == 0)
            {
                continue;
            }

            findings.Add(new Finding(
                "command-inputs-wide",
                $"Command '{useCase.Id}' carries {string.Join("; ", breaches)} for one decision.",
                useCase.File,
                useCase.Line,
                SubjectOf(useCase)));

            candidates.Add(new SplitCandidate(
                "command-input-grouping",
                useCase.Id,
                $"Group the flat inputs of command '{useCase.Id}' into type: object inputs named for each decision, or split the command by decision.",
                [.. flat.Select(input => Str(input, RecordFields.Name) ?? "").Where(name => name.Length > 0)]));
        }
    }

    /// <summary>Reports each non-creation command whose target aggregate identifier is missing, multiplied or unmarked.</summary>
    /// <param name="model">The loaded project model that holds every aggregate and use-case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckCommandTargets(ProjectModel model, List<Finding> findings)
    {
        var creations = new HashSet<string>(StringComparer.Ordinal);

        foreach (var aggregate in model.RecordsOfType(RecordTypes.Aggregate))
        {
            foreach (var transition in aggregate.Objects(RecordFields.Transitions))
            {
                if (Str(transition, RecordFields.From) == CreationSource
                    && Str(transition, RecordFields.MovedBy) is { Length: > 0 } movedBy)
                {
                    creations.Add(movedBy);
                }
            }
        }

        foreach (var useCase in CommandsOf(model))
        {
            var writes = useCase.Ids(RecordFields.Writes);

            if (writes.Count == 0 || creations.Contains(useCase.Id))
            {
                continue;
            }

            var inputs = useCase.Objects(RecordFields.Inputs);
            var writeSet = new HashSet<string>(writes, StringComparer.Ordinal);
            var identifying = inputs.Count(input => Str(input, RecordFields.Identifies) is { } identifies
                && writeSet.Contains(Identifiers.BaseId(identifies)));
            var hasTargetRole = inputs.Any(input => Str(input, RecordFields.Role) == "target");

            if (!hasTargetRole && identifying != 1)
            {
                findings.Add(new Finding(
                    "command-target-unresolved",
                    $"Command '{useCase.Id}' has {identifying} identifying inputs for writes [{string.Join(", ", writes)}] and no role: target input.",
                    useCase.File,
                    useCase.Line,
                    SubjectOf(useCase)));
            }
        }
    }

    /// <summary>Reports each command whose consistency guards resolve no input-derived hold key.</summary>
    /// <param name="model">The loaded project model that holds every use-case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckHoldKeys(ProjectModel model, List<Finding> findings)
    {
        foreach (var useCase in CommandsOf(model))
        {
            var consistency = ObjectEntry(useCase.Raw, RecordFields.Consistency);

            if (consistency is null || LinkStrings(consistency.Value, RecordFields.Guards).Count == 0)
            {
                continue;
            }

            var inputNames = useCase.Objects(RecordFields.Inputs)
                .Select(input => Str(input, RecordFields.Name) ?? "")
                .Where(name => name.Length > 0)
                .ToList();

            if (!HoldKeyResolves(Str(consistency.Value, RecordFields.HoldKey), inputNames))
            {
                findings.Add(new Finding(
                    "hold-key-unscoped",
                    $"Command '{useCase.Id}' declares consistency guards with no input-derived holdKey; the hold would lock globally.",
                    useCase.File,
                    useCase.Line,
                    SubjectOf(useCase)));
            }
        }
    }

    /// <summary>Reports each use case declaring more inline effects queries than the design budget.</summary>
    /// <param name="model">The loaded project model that holds every use-case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckInlineQueries(ProjectModel model, List<Finding> findings)
    {
        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase).Where(record => !record.Derived))
        {
            var count = useCase.Objects(RecordFields.Effects).Count(entry =>
            {
                var timing = Str(entry, RecordFields.Timing);
                return (timing is null or "inline")
                    && Str(entry, RecordFields.Queries) is { Length: > 0 };
            });

            if (count > MaxInlineQueries)
            {
                findings.Add(new Finding(
                    "effects-queries-limit",
                    $"Use case '{useCase.Id}' declares {count} inline effects.queries; move the reads to a local ReadModel or compose the screens that own them.",
                    useCase.File,
                    useCase.Line,
                    SubjectOf(useCase)));
            }
        }
    }

    /// <summary>Reports each rule whose statement is wider than one condition needs.</summary>
    /// <param name="model">The loaded project model that holds every rule record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckRuleStatements(ProjectModel model, List<Finding> findings)
    {
        foreach (var rule in model.RecordsOfType(RecordTypes.Rule))
        {
            if (rule.Field(RecordFields.Statement) is { Length: > MaxRuleStatementLength } statement)
            {
                findings.Add(new Finding(
                    "rule-statement-wide",
                    $"Rule '{rule.Id}' states {statement.Length} characters, more than {MaxRuleStatementLength}; split it into one rule per condition.",
                    rule.File,
                    rule.Line,
                    SubjectOf(rule)));
            }
        }
    }

    /// <summary>Reports each internal cross-module command that carries a file or unrelated aggregate payload.</summary>
    /// <param name="model">The loaded project model that holds every use-case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="candidates">The list that receives each split recommendation this check raises.</param>
    static void CheckCrossModuleCommands(ProjectModel model, List<Finding> findings, List<SplitCandidate> candidates)
    {
        foreach (var useCase in CommandsOf(model))
        {
            var viaModules = useCase.Ids(RecordFields.Via)
                .Where(id => id.StartsWith("module/", StringComparison.Ordinal))
                .ToList();

            if (viaModules.Count == 0)
            {
                continue;
            }

            var writes = new HashSet<string>(useCase.Ids(RecordFields.Writes), StringComparer.Ordinal);
            var reads = new HashSet<string>(useCase.Ids(RecordFields.Reads).Select(Identifiers.BaseId), StringComparer.Ordinal);
            var fileInputs = new List<string>();
            var unrelated = new List<string>();

            foreach (var input in useCase.Objects(RecordFields.Inputs))
            {
                var name = Str(input, RecordFields.Name) ?? "";

                if (Str(input, RecordFields.Type) == "file" && name.Length > 0)
                {
                    fileInputs.Add(name);
                }

                if (Str(input, RecordFields.Identifies) is { Length: > 0 } identifies)
                {
                    var target = Identifiers.BaseId(identifies);

                    if (target.StartsWith("aggregate/", StringComparison.Ordinal)
                        && !writes.Contains(target)
                        && !reads.Contains(target)
                        && name.Length > 0)
                    {
                        unrelated.Add(name);
                    }
                }
            }

            if (fileInputs.Count == 0 && unrelated.Count == 0)
            {
                continue;
            }

            var smells = new List<string>();

            if (fileInputs.Count > 0)
            {
                smells.Add($"file inputs [{string.Join(", ", fileInputs)}]");
            }

            if (unrelated.Count > 0)
            {
                smells.Add($"unrelated aggregate inputs [{string.Join(", ", unrelated)}]");
            }

            findings.Add(new Finding(
                "use-case-payload-foreign",
                $"Command '{useCase.Id}' reaches module(s) [{string.Join(", ", viaModules)}] carrying {string.Join(" and ", smells)}; coordinate the handoff through a process record.",
                useCase.File,
                useCase.Line,
                SubjectOf(useCase)));

            candidates.Add(new SplitCandidate(
                "process-extraction",
                useCase.Id,
                $"Model the cross-module handoff of command '{useCase.Id}' as a process record so each participating command receives only its own inputs.",
                [.. viaModules, .. fileInputs, .. unrelated]));
        }
    }

    /// <summary>Reports each circular feature excludes cycle and each system actor modeled as a business actor.</summary>
    /// <param name="model">The loaded project model that holds every feature and actor record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckFeatureExclusions(ProjectModel model, List<Finding> findings)
    {
        var features = model.RecordsOfType(RecordTypes.Feature).OrderBy(record => record.Id, StringComparer.Ordinal).ToList();
        var edges = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var feature in features)
        {
            var targets = new List<string>();

            foreach (var other in features)
            {
                if (other.Id == feature.Id)
                {
                    continue;
                }

                if (feature.Strings(RecordFields.Excludes).Any(sentence =>
                    sentence.Contains(other.Title, StringComparison.OrdinalIgnoreCase)
                    || sentence.Contains(other.Id, StringComparison.Ordinal)))
                {
                    targets.Add(other.Id);
                }
            }

            edges[feature.Id] = targets;
        }

        foreach (var cycle in ExclusionCycles(features.Select(feature => feature.Id).ToList(), edges))
        {
            var first = model.ById[cycle[0]];
            findings.Add(new Finding(
                "feature-exclusion-invalid",
                $"Features form an excludes cycle: {string.Join(" -> ", cycle)} -> {cycle[0]}.",
                first.File,
                first.Line,
                SubjectOf(first)));
        }

        foreach (var actor in model.RecordsOfType(RecordTypes.Actor))
        {
            if (actor.Field(RecordFields.Kind) == "system")
            {
                findings.Add(new Finding(
                    "feature-exclusion-invalid",
                    $"Actor '{actor.Id}' is a system actor; move technical infrastructure to external-systems and keep business actors in intent/actors.",
                    actor.File,
                    actor.Line,
                    SubjectOf(actor)));
            }
        }
    }

    /// <summary>Finds each distinct cycle in the feature excludes graph, each as its node path in traversal order.</summary>
    /// <param name="ids">The feature identifiers in report order.</param>
    /// <param name="edges">The excludes edges by feature identifier.</param>
    /// <returns>Each cycle once, keyed by its sorted node set.</returns>
    static List<IReadOnlyList<string>> ExclusionCycles(IReadOnlyList<string> ids, IReadOnlyDictionary<string, List<string>> edges)
    {
        var state = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new List<string>();
        var cycles = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        foreach (var id in ids)
        {
            Visit(id);
        }

        return cycles.Values.ToList();

        void Visit(string current)
        {
            if (state.GetValueOrDefault(current) != 0)
            {
                return;
            }

            state[current] = 1;
            stack.Add(current);

            foreach (var next in edges.GetValueOrDefault(current) ?? [])
            {
                if (state.GetValueOrDefault(next) == 1)
                {
                    var at = stack.IndexOf(next);
                    var cycle = stack.Skip(at).ToList();
                    var key = string.Join("\0", cycle.OrderBy(node => node, StringComparer.Ordinal));

                    if (!cycles.ContainsKey(key))
                    {
                        cycles[key] = cycle;
                    }
                }
                else if (state.GetValueOrDefault(next) == 0)
                {
                    Visit(next);
                }
            }

            stack.RemoveAt(stack.Count - 1);
            state[current] = 2;
        }
    }

    /// <summary>Reports each unjustified custom screen choice and each screen past the offered-use-case or state breadth.</summary>
    /// <param name="model">The loaded project model that holds every screen record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckScreens(ProjectModel model, List<Finding> findings)
    {
        foreach (var screen in model.RecordsOfType(RecordTypes.Screen))
        {
            foreach (var (field, because) in new[] { ("shell", "shellBecause"), ("archetype", "archetypeBecause"), ("forms", "formsBecause") })
            {
                if (screen.Field(field) == "custom" && string.IsNullOrEmpty(screen.Field(because)))
                {
                    findings.Add(new Finding(
                        "screen-custom-bare",
                        $"Screen '{screen.Id}' sets {field}: custom with no {because} justification.",
                        screen.File,
                        screen.Line,
                        SubjectOf(screen)));
                }
            }

            var archetype = screen.Field("archetype");

            if (archetype is "workbench" or "home")
            {
                continue;
            }

            var offered = new HashSet<string>(screen.Strings(RecordFields.Offers), StringComparer.Ordinal);

            foreach (var mode in screen.Objects(RecordFields.Modes))
            {
                foreach (var offeredId in LinkStrings(mode, RecordFields.Offers))
                {
                    offered.Add(offeredId);
                }
            }

            var stateNames = new HashSet<string>(
                screen.Objects(RecordFields.States).Select(entry => Str(entry, RecordFields.Name) ?? ""),
                StringComparer.Ordinal);
            var missingStates = RequiredStates.Where(name => !stateNames.Contains(name)).ToList();
            var breaches = new List<string>();

            if (offered.Count > MaxOfferedUseCases)
            {
                breaches.Add($"{offered.Count} offered use cases (limit {MaxOfferedUseCases})");
            }

            if (missingStates.Count > 0)
            {
                breaches.Add($"missing display states [{string.Join(", ", missingStates)}]");
            }

            if (breaches.Count > 0)
            {
                findings.Add(new Finding(
                    "screen-offers-wide",
                    $"Screen '{screen.Id}' is wide: {string.Join("; ", breaches)}.",
                    screen.File,
                    screen.Line,
                    SubjectOf(screen)));
            }
        }
    }

    /// <summary>
    ///     Runs the dry-run sync build with suppression bypassed and an audit sink attached, reports
    ///     each unrenderable artifact as a sync-target-unproduced finding, and projects the
    ///     renderable share overall and per kind. Nothing is written.
    /// </summary>
    /// <param name="model">The built project model the dry run renders from.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <returns>The projected sync readiness.</returns>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A renderer failure on a dirty specification is readiness telemetry, not a command failure: the dry run reports it as one unrenderable finding and projects zero readiness.")]
    static SyncReadiness SyncReadinessOf(ProjectModel model, List<Finding> findings)
    {
        SyncPlan.Plan plan;
        var sink = new List<SyncPlan.SyncAuditEntry>();

        try
        {
            plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true, AuditSink: sink));
        }
        catch (Exception exception)
        {
            var projectFile = ConsumerRoot.ProjectFile(model.Config.Root);
            findings.Add(new Finding(
                "sync-target-unproduced",
                $"Sync readiness could not be computed: {exception.Message}",
                projectFile,
                1,
                null));
            return new SyncReadiness(0, 0, 0, [new KindReadiness("sync", 0, 0, 0, [exception.Message])]);
        }

        var generatedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var byKind = new Dictionary<string, (int Generated, int Total, List<string> Blockers)>(StringComparer.Ordinal);

        (int Generated, int Total, List<string> Blockers) Slot(string kind)
        {
            if (!byKind.TryGetValue(kind, out var slot))
            {
                slot = (0, 0, []);
                byKind[kind] = slot;
            }

            return slot;
        }

        var entries = sink
            .GroupBy(entry => (entry.Kind, entry.TargetPath, entry.Status))
            .Select(group => group.First())
            .ToList();

        foreach (var entry in entries.Where(entry => entry.Status == "generated"))
        {
            generatedPaths.Add(entry.TargetPath);
        }

        foreach (var entry in entries)
        {
            var kind = entry.Kind.Length > 0 ? entry.Kind : "sync";
            var slot = Slot(kind);

            if (entry.Status == "generated")
            {
                slot.Generated += 1;
                slot.Total += 1;
                byKind[kind] = slot;
            }
            else if (entry.Status is "shape-refused" or "unconfigured")
            {
                var blocker = BlockerText(entry);
                slot.Total += 1;
                slot.Blockers.Add(blocker);
                byKind[kind] = slot;
                findings.Add(BlockerFinding(model, entry, blocker));
            }
            else if (entry.Status == "suppressed" && !generatedPaths.Contains(entry.TargetPath))
            {
                var blocker = BlockerText(entry);
                slot.Total += 1;
                slot.Blockers.Add(blocker);
                byKind[kind] = slot;
                findings.Add(BlockerFinding(model, entry, blocker));
            }
        }

        foreach (var error in plan.Errors)
        {
            var kind = KindOfError(error);
            var slot = Slot(kind);
            slot.Total += 1;
            slot.Blockers.Add(error);
            byKind[kind] = slot;
            findings.Add(new Finding(
                "sync-target-unproduced",
                $"Sync target cannot render: {error}",
                ConsumerRoot.ProjectFile(model.Config.Root),
                1,
                null));
        }

        var kinds = byKind
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new KindReadiness(
                pair.Key,
                pair.Value.Generated,
                pair.Value.Total,
                PercentOf(pair.Value.Generated, pair.Value.Total),
                pair.Value.Blockers))
            .ToList();
        var generated = kinds.Sum(kind => kind.Generated);
        var total = kinds.Sum(kind => kind.Total);

        return new SyncReadiness(PercentOf(generated, total), generated, total, kinds);
    }

    /// <summary>The one-sentence blocker text for one unrenderable audit entry.</summary>
    /// <param name="entry">The audit entry that cannot render.</param>
    /// <returns>The blocker text naming the kind, record and reason.</returns>
    static string BlockerText(SyncPlan.SyncAuditEntry entry)
    {
        var subject = entry.RecordId.Length > 0 ? entry.RecordId : entry.TargetPath;
        var reason = entry.Reason is { Length: > 0 } text ? text : entry.Status;
        return $"Sync target '{entry.Kind}' cannot render '{subject}': {reason}";
    }

    /// <summary>The finding one unrenderable audit entry raises, on its record file when it names one.</summary>
    /// <param name="model">The built project model that resolves the entry record.</param>
    /// <param name="entry">The audit entry that cannot render.</param>
    /// <param name="blocker">The blocker text the finding carries.</param>
    /// <returns>The sync-target-unproduced finding.</returns>
    static Finding BlockerFinding(ProjectModel model, SyncPlan.SyncAuditEntry entry, string blocker)
    {
        if (entry.RecordId.Length > 0 && model.ById.TryGetValue(entry.RecordId, out var record))
        {
            return new Finding("sync-target-unproduced", blocker, record.File, record.Line, SubjectOf(record));
        }

        return new Finding("sync-target-unproduced", blocker, ConsumerRoot.ProjectFile(model.Config.Root), 1, null);
    }

    /// <summary>The sync target kind an error message names, or the generic sync kind.</summary>
    /// <param name="error">The target error text.</param>
    /// <returns>The kind the error names, or sync when it names none.</returns>
    static string KindOfError(string error)
    {
        foreach (var prefix in new[] { "Sync target kind '", "Sync target '" })
        {
            var at = error.IndexOf(prefix, StringComparison.Ordinal);

            if (at >= 0)
            {
                var start = at + prefix.Length;
                var end = error.IndexOf('\'', start);

                if (end > start)
                {
                    return error[start..end];
                }
            }
        }

        return "sync";
    }

    /// <summary>The renderable share of generated over total, as a whole percent.</summary>
    /// <param name="generated">How many artifacts render.</param>
    /// <param name="total">How many artifacts were asked to render.</param>
    /// <returns>100 when nothing was asked, otherwise the rounded share.</returns>
    static int PercentOf(int generated, int total) => total == 0 ? 100 : (int)Math.Round(100.0 * generated / total);

    /// <summary>The command use-case records of the model, derived records excluded.</summary>
    /// <param name="model">The loaded project model that holds every use-case record.</param>
    /// <returns>Each command record in model order.</returns>
    static IEnumerable<Record> CommandsOf(ProjectModel model) =>
        model.RecordsOfType(RecordTypes.UseCase)
            .Where(record => !record.Derived && record.Field(RecordFields.Kind) == "command");

    /// <summary>The string value of one property on a JSON object, or null when it holds no string.</summary>
    /// <param name="element">The JSON value expected to hold the property.</param>
    /// <param name="name">The property name whose string value is wanted.</param>
    /// <returns>The property string, or null.</returns>
    static string? Str(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>One object property of a JSON value, or null when the value holds no such object.</summary>
    /// <param name="element">The JSON value expected to hold the property.</param>
    /// <param name="name">The property name whose object value is wanted.</param>
    /// <returns>The property object, or null.</returns>
    static JsonElement? ObjectEntry(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Object
            ? value
            : null;

    /// <summary>Whether a record carries a field with a value other than null.</summary>
    /// <param name="element">The JSON value expected to hold the property.</param>
    /// <param name="name">The property name to test.</param>
    /// <returns>True when the property exists and is not null.</returns>
    static bool HasMeaningful(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind != JsonValueKind.Null;

    /// <summary>One link string or array of link strings held by any JSON element.</summary>
    /// <param name="element">The JSON object that holds the field.</param>
    /// <param name="name">The field name whose identifiers are read.</param>
    /// <returns>The single identifier or the array identifiers, or an empty list when the field is absent or misshaped.</returns>
    static IReadOnlyList<string> LinkStrings(JsonElement element, string name) =>
        LiteSpec.Cli.Model.Checks.RecordEntries.LinkStrings(element, name);

    /// <summary>Collects every string value in one JSON value, recursively.</summary>
    /// <param name="element">The JSON value to scan.</param>
    /// <param name="texts">The strings collected so far, appended in place.</param>
    static void CollectStrings(JsonElement element, List<string> texts)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                if (element.GetString() is { Length: > 0 } text)
                {
                    texts.Add(text);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    CollectStrings(item, texts);
                }

                break;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    CollectStrings(property.Value, texts);
                }

                break;
        }
    }

    /// <summary>Whether a hold key template resolves against the declared command inputs.</summary>
    /// <param name="holdKey">The stated hold key template, or null when the record states none.</param>
    /// <param name="inputNames">The declared input names of the command.</param>
    /// <returns>True when the template names at least one input and every placeholder names a declared input.</returns>
    static bool HoldKeyResolves(string? holdKey, IReadOnlyList<string> inputNames)
    {
        if (string.IsNullOrEmpty(holdKey))
        {
            return false;
        }

        var declared = new HashSet<string>(StringComparer.Ordinal);

        foreach (var name in inputNames)
        {
            declared.Add(name);
            declared.Add(SyncNaming.Pascal(name));
        }

        var placeholders = 0;
        var index = 0;

        while (index < holdKey.Length)
        {
            var open = holdKey.IndexOf('{', index);

            if (open < 0)
            {
                break;
            }

            var close = holdKey.IndexOf('}', open + 1);

            if (close < 0)
            {
                return false;
            }

            var placeholder = holdKey[(open + 1)..close];
            placeholders++;

            if (placeholder.Length == 0
                || placeholder.Any(ch => !char.IsLetterOrDigit(ch) && ch is not ('-' or '_'))
                || (!declared.Contains(placeholder) && !declared.Contains(SyncNaming.Pascal(placeholder))))
            {
                return false;
            }

            index = close + 1;
        }

        return placeholders > 0;
    }

    /// <summary>The design review as its JSON object: findings, covered findings, split candidates and projected sync readiness.</summary>
    /// <param name="result">The review outcome to project.</param>
    /// <returns>The JSON object every design review surface writes.</returns>
    internal static JsonObject ToJson(Result result)
    {
        var config = result.Config;
        return new JsonObject
        {
            ["findings"] = new JsonArray([.. result.Findings.Select(finding => (JsonNode?)FindingJson(finding, config, result.Strict))]),
            ["covered"] = new JsonArray([.. result.Covered.Select(finding => (JsonNode?)FindingJson(finding, config, result.Strict))]),
            ["splitCandidates"] = new JsonArray([.. result.Candidates.Select(candidate => (JsonNode?)CandidateJson(candidate))]),
            ["projectedSyncReadiness"] = ReadinessJson(result.Readiness),
            ["strict"] = result.Strict,
            ["blocking"] = result.BlockingCount,
        };
    }

    /// <summary>One finding as its JSON object, at its effective design level.</summary>
    /// <param name="finding">The finding to project.</param>
    /// <param name="config">The consumer configuration, for the relative path.</param>
    /// <param name="strict">Whether the review ran strict.</param>
    /// <returns>The JSON object for the finding.</returns>
    internal static JsonObject FindingJson(Finding finding, ConsumerConfig config, bool strict)
    {
        var level = EffectiveLevel(finding.Code, config, strict);
        return new JsonObject
        {
            ["code"] = finding.Code,
            ["level"] = level,
            ["outcome"] = level == "G" ? "blocking" : "reported",
            ["reason"] = (JsonNode?)null,
            ["message"] = finding.Message,
            ["path"] = PathText.Relative(config.Root, finding.Path),
            ["line"] = finding.Line,
            ["subject"] = finding.Subject,
        };
    }

    /// <summary>One split candidate as its JSON object.</summary>
    /// <param name="candidate">The candidate to project.</param>
    /// <returns>The JSON object for the candidate.</returns>
    internal static JsonObject CandidateJson(SplitCandidate candidate) => new()
    {
        ["kind"] = candidate.Kind,
        ["recordId"] = candidate.RecordId,
        ["recommendation"] = candidate.Recommendation,
        ["members"] = CliJson.Strings(candidate.Members),
    };

    /// <summary>The projected sync readiness as its JSON object.</summary>
    /// <param name="readiness">The readiness projection to project.</param>
    /// <returns>The JSON object for the projection.</returns>
    internal static JsonObject ReadinessJson(SyncReadiness readiness) => new()
    {
        ["overallPercent"] = readiness.OverallPercent,
        ["generated"] = readiness.Generated,
        ["total"] = readiness.Total,
        ["kinds"] = new JsonArray([.. readiness.Kinds.Select(kind => (JsonNode?)new JsonObject
        {
            ["kind"] = kind.Kind,
            ["generated"] = kind.Generated,
            ["total"] = kind.Total,
            ["percent"] = kind.Percent,
            ["blockers"] = CliJson.Strings(kind.Blockers),
        })]),
    };
}
