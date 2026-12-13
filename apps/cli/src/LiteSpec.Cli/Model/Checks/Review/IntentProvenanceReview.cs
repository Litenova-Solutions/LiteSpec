using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

#pragma warning disable SA1402
namespace LiteSpec.Cli.Model.Checks.Review
{
    /// <summary>
    ///     The intent provenance review: an advisory pass (check level A, never blocking) over the
    ///     Intent records, so a reader can tell grounded intent from agent-drafted placeholder prose.
    ///     It flags research with neither a date nor a source citation, problem, goal and feature
    ///     records that reach no behavior record, directly or through feature and requirement
    ///     records, and decisions with no rationale or alternatives that no code follows mark
    ///     and no record cites. It reads only what records,
    ///     code marks and the computed follows links already state; it requires no new field.
    /// </summary>
    /// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
    internal static class IntentProvenanceReview
    {
        /// <summary>The record types that count as behavior for an intent link.</summary>
        private static readonly HashSet<string> BehaviorTypes = new(StringComparer.Ordinal)
        {
            RecordTypes.UseCase, RecordTypes.Screen, RecordTypes.Rule, RecordTypes.Aggregate, RecordTypes.Flow,
            RecordTypes.Process,
        };

        /// <summary>The record types an intent record may reach behavior through, transitively.</summary>
        private static readonly HashSet<string> IntermediateTypes = new(StringComparer.Ordinal)
        {
            RecordTypes.Feature, RecordTypes.Requirement,
        };

        /// <summary>The intent record types that must reach a behavior record to count as grounded.</summary>
        private static readonly HashSet<string> LinkedIntentTypes = new(StringComparer.Ordinal)
        {
            RecordTypes.Problem, RecordTypes.Goal, RecordTypes.Feature,
        };

        /// <summary>Evaluates the intent provenance advisories of the model, in record identifier order.</summary>
        /// <param name="model">The built project model that holds every record and the read code.</param>
        /// <param name="root">The consumer root the advisory files are written relative to.</param>
        /// <returns>One advisory per ungrounded intent record, in identifier order; empty for a grounded graph.</returns>
        public static IReadOnlyList<IntentAdvisory> Evaluate(ProjectModel model, string root)
        {
            var written = model.Records
                .Where(record => !record.Derived && record.Id.Length > 0)
                .ToList();

            var byId = model.ById;
            var outgoing = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            var citedBy = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

            foreach (var record in written)
            {
                var targets = ReferencesOf(record, byId);
                outgoing[record.Id] = targets;

                foreach (var target in targets)
                {
                    if (!citedBy.TryGetValue(target, out var sources))
                    {
                        sources = new HashSet<string>(StringComparer.Ordinal);
                        citedBy[target] = sources;
                    }

                    sources.Add(record.Id);
                }
            }

            // A feature holds its requirements by folder or identifier home, and stands under
            // its problem by folder, as the intent reach check reads them; no field states
            // those links, so the walk takes them from placement.
            foreach (var feature in written.Where(record => record.Type == RecordTypes.Feature))
            {
                foreach (var requirementId in RequirementsOf(feature.Id, written))
                {
                    AddEdge(outgoing, citedBy, feature.Id, requirementId);
                    AddEdge(outgoing, citedBy, requirementId, feature.Id);
                }

                if (RecordPlacement.ProblemOf(feature.File) is { } problemName)
                {
                    var problemId = $"problem/{problemName}";

                    if (byId.ContainsKey(problemId))
                    {
                        AddEdge(outgoing, citedBy, feature.Id, problemId);
                        AddEdge(outgoing, citedBy, problemId, feature.Id);
                    }
                }
            }

            var followsTargets = new HashSet<string>(StringComparer.Ordinal);

            foreach (var element in model.Code.Elements)
            {
                foreach (var mark in element.Marks.Where(mark => mark.Verb == MarkVerb.Follows))
                {
                    followsTargets.Add(mark.RecordId);
                }
            }

            foreach (var link in model.Follows)
            {
                followsTargets.Add(link.To);
            }

            var behaviorIds = new HashSet<string>(
                written.Where(record => BehaviorTypes.Contains(record.Type)).Select(record => record.Id),
                StringComparer.Ordinal);

            var advisories = new List<IntentAdvisory>();

            foreach (var record in written.OrderBy(record => record.Id, StringComparer.Ordinal))
            {
                var reason = record.Type switch
                {
                    RecordTypes.Research => ResearchReason(record),
                    RecordTypes.Decision => DecisionReason(record, citedBy, followsTargets),
                    _ when LinkedIntentTypes.Contains(record.Type) => OrphanReason(record, outgoing, citedBy, behaviorIds, byId),
                    _ => null,
                };

                if (reason is not null)
                {
                    advisories.Add(new IntentAdvisory(record.Id, RelativeFile(root, record.File), reason));
                }
            }

            return advisories;
        }

        /// <summary>Why a research record lacks grounding, or null when it carries a date or a source citation.</summary>
        /// <param name="research">The research record under review.</param>
        /// <returns>The advisory reason, or null when the record is dated or sourced.</returns>
        private static string? ResearchReason(Record research)
        {
            if (HasDate(research) || HasSource(research))
            {
                return null;
            }

            return $"Research '{research.Id}' carries no date (dated or date) and no source citation (sources, source, or URL); add a dated, sourced observation or remove the record.";
        }

        /// <summary>Why a decision record lacks grounding, or null when it states a rationale or alternatives or is cited.</summary>
        /// <param name="decision">The decision record under review.</param>
        /// <param name="citedBy">Every record identifier by target identifier.</param>
        /// <param name="followsTargets">The record identifiers code follows marks name.</param>
        /// <returns>The advisory reason, or null when the decision is grounded.</returns>
        private static string? DecisionReason(
            Record decision,
            Dictionary<string, HashSet<string>> citedBy,
            HashSet<string> followsTargets)
        {
            if (HasRationaleOrAlternatives(decision) || followsTargets.Contains(decision.Id))
            {
                return null;
            }

            if (citedBy.TryGetValue(decision.Id, out var sources)
                && sources.Any(source => !source.Equals(decision.Id, StringComparison.Ordinal)))
            {
                return null;
            }

            return $"Decision '{decision.Id}' carries no rationale or alternatives and is cited by no code follows mark and no record; add the options weighed or cite it where it applies.";
        }

        /// <summary>Why an intent record reaches no behavior record, or null when it reaches one.</summary>
        /// <param name="record">The problem, goal or feature record under review.</param>
        /// <param name="outgoing">Every record identifier by the identifiers it names.</param>
        /// <param name="citedBy">Every record identifier by target identifier.</param>
        /// <param name="behaviorIds">The identifiers of every behavior record.</param>
        /// <param name="byId">The model records by identifier.</param>
        /// <returns>The advisory reason, or null when the record reaches a behavior record.</returns>
        private static string? OrphanReason(
            Record record,
            Dictionary<string, HashSet<string>> outgoing,
            Dictionary<string, HashSet<string>> citedBy,
            HashSet<string> behaviorIds,
            IReadOnlyDictionary<string, Record> byId)
        {
            if (ReachesBehavior(record.Id, outgoing, citedBy, behaviorIds, byId))
            {
                return null;
            }

            return $"Intent record '{record.Id}' has no link to or from any behavior record (use-case, screen, rule, aggregate, flow, process); link it to the behavior it grounds or remove it.";
        }

        /// <summary>Whether an intent record reaches a behavior record, directly or through feature and requirement records.</summary>
        /// <param name="startId">The intent record identifier the walk starts from.</param>
        /// <param name="outgoing">Every record identifier by the identifiers it names.</param>
        /// <param name="citedBy">Every record identifier by target identifier.</param>
        /// <param name="behaviorIds">The identifiers of every behavior record.</param>
        /// <param name="byId">The model records by identifier.</param>
        /// <returns>True when a behavior record is a neighbor, or sits beyond feature and requirement records alone.</returns>
        private static bool ReachesBehavior(
            string startId,
            Dictionary<string, HashSet<string>> outgoing,
            Dictionary<string, HashSet<string>> citedBy,
            HashSet<string> behaviorIds,
            IReadOnlyDictionary<string, Record> byId)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal) { startId };
            var pending = new Queue<string>();
            pending.Enqueue(startId);

            while (pending.Count > 0)
            {
                var current = pending.Dequeue();
                var neighbors = new HashSet<string>(StringComparer.Ordinal);

                if (outgoing.TryGetValue(current, out var targets))
                {
                    neighbors.UnionWith(targets);
                }

                if (citedBy.TryGetValue(current, out var sources))
                {
                    neighbors.UnionWith(sources);
                }

                foreach (var neighbor in neighbors)
                {
                    if (!visited.Add(neighbor))
                    {
                        continue;
                    }

                    if (behaviorIds.Contains(neighbor))
                    {
                        return true;
                    }

                    if (byId.TryGetValue(neighbor, out var next) && IntermediateTypes.Contains(next.Type))
                    {
                        pending.Enqueue(neighbor);
                    }
                }
            }

            return false;
        }

        /// <summary>Adds one directed edge between two records to the outgoing and cited-by maps.</summary>
        /// <param name="outgoing">Every record identifier by the identifiers it names.</param>
        /// <param name="citedBy">Every record identifier by target identifier.</param>
        /// <param name="from">The record identifier the edge starts from.</param>
        /// <param name="to">The record identifier the edge ends at.</param>
        private static void AddEdge(
            Dictionary<string, HashSet<string>> outgoing,
            Dictionary<string, HashSet<string>> citedBy,
            string from,
            string to)
        {
            if (!outgoing.TryGetValue(from, out var targets))
            {
                targets = new HashSet<string>(StringComparer.Ordinal);
                outgoing[from] = targets;
            }

            targets.Add(to);

            if (!citedBy.TryGetValue(to, out var sources))
            {
                sources = new HashSet<string>(StringComparer.Ordinal);
                citedBy[to] = sources;
            }

            sources.Add(from);
        }

        /// <summary>The requirements a feature holds, by the feature folder that holds them or by identifier home.</summary>
        /// <param name="featureId">The feature identifier.</param>
        /// <param name="records">The written records of the model.</param>
        /// <returns>The identifiers of the requirements the feature holds.</returns>
        private static List<string> RequirementsOf(string featureId, IReadOnlyList<Record> records)
        {
            if (!Identifiers.TrySplit(featureId, out _, out _, out var featureName))
            {
                return [];
            }

            var found = new List<string>();

            foreach (var requirement in records.Where(record => record.Type == RecordTypes.Requirement))
            {
                // The feature whose folder holds the requirement's folder, or the identifier home when no folder names it.
                var folder = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(requirement.File)) ?? "");

                if (string.Equals(folder, featureName, StringComparison.Ordinal)
                    || (Identifiers.TrySplit(requirement.Id, out _, out var home, out _)
                        && string.Equals(home, featureName, StringComparison.Ordinal)))
                {
                    found.Add(requirement.Id);
                }
            }

            return found;
        }

        /// <summary>Whether the record states a date: a true <c>dated</c> flag, a <c>dated</c> text, or a <c>date</c> value.</summary>
        /// <param name="record">The record under review.</param>
        /// <returns>True when the record carries a date.</returns>
        private static bool HasDate(Record record) =>
            record.Flag(RecordFields.Dated)
            || !string.IsNullOrWhiteSpace(record.Field(RecordFields.Dated))
            || !string.IsNullOrWhiteSpace(record.Field(RecordFields.Date));

        /// <summary>Whether the record cites an external source or observation.</summary>
        /// <param name="record">The record under review.</param>
        /// <returns>True when a source, sources entry or URL names the observation behind the record.</returns>
        private static bool HasSource(Record record)
        {
            if (!string.IsNullOrWhiteSpace(record.Field(RecordFields.Source))
                || !string.IsNullOrWhiteSpace(record.Field(RecordFields.SourceUrl))
                || !string.IsNullOrWhiteSpace(record.Field(RecordFields.Url))
                || record.Strings(RecordFields.Sources).Any(source => !string.IsNullOrWhiteSpace(source)))
            {
                return true;
            }

            var entries = record.Objects(RecordFields.Sources);
            var citedNames = new HashSet<string>(
                entries.Where(entry => HasSourceEntry(entry))
                       .Select(entry => TextOf(entry, RecordFields.Name))
                       .Where(name => !string.IsNullOrWhiteSpace(name)),
                StringComparer.Ordinal);

            return entries.Any(entry => HasSourceEntry(entry))
                || record.Objects(RecordFields.Findings).Any(entry => FindingCitesSource(entry, citedNames));
        }

        /// <summary>Whether one finding cites a source: a name the record holds with a URL or path target, or a target of its own. A bare name the record does not hold with a target cites nothing.</summary>
        /// <param name="finding">The finding object.</param>
        /// <param name="citedNames">The names of the sources the record holds with a URL or path target.</param>
        /// <returns>True when the finding names a held source or carries a URL or path target.</returns>
        private static bool FindingCitesSource(JsonElement finding, HashSet<string> citedNames)
        {
            if (finding.ValueKind != JsonValueKind.Object
                || !finding.TryGetProperty(RecordFields.Sources, out var sources))
            {
                return false;
            }

            if (sources.ValueKind == JsonValueKind.String)
            {
                return CitedName(sources.GetString(), citedNames);
            }

            if (sources.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            return sources.EnumerateArray().Any(item =>
                (item.ValueKind == JsonValueKind.String && CitedName(item.GetString(), citedNames))
                || (item.ValueKind == JsonValueKind.Object && HasSourceEntry(item)));
        }

        /// <summary>Whether a finding source name is one the record holds with a URL or path target.</summary>
        /// <param name="name">The source name the finding states.</param>
        /// <param name="citedNames">The names of the sources the record holds with a URL or path target.</param>
        /// <returns>True when the name is held with a target.</returns>
        private static bool CitedName(string? name, HashSet<string> citedNames) =>
            !string.IsNullOrWhiteSpace(name) && citedNames.Contains(name);

        /// <summary>Whether one sources entry carries a source target: a URL or a path. A name alone labels the source; it does not cite it.</summary>
        /// <param name="entry">The sources entry object.</param>
        /// <returns>True when the entry carries a non-empty url or path text.</returns>
        private static bool HasSourceEntry(JsonElement entry) =>
            !string.IsNullOrWhiteSpace(TextOf(entry, RecordFields.Url))
            || !string.IsNullOrWhiteSpace(TextOf(entry, RecordFields.Path));

        /// <summary>Whether the decision states a rationale or the alternatives it weighed.</summary>
        /// <param name="decision">The decision record under review.</param>
        /// <returns>True when rationale text, options or alternatives are present.</returns>
        private static bool HasRationaleOrAlternatives(Record decision) =>
            !string.IsNullOrWhiteSpace(decision.Field(RecordFields.Rationale))
            || HasNonEmptyArray(decision, RecordFields.Options)
            || HasNonEmptyArray(decision, "alternatives");

        /// <summary>Whether an array field of the record holds at least one non-empty entry.</summary>
        /// <param name="record">The record under review.</param>
        /// <param name="name">The array field name.</param>
        /// <returns>True when the field is an array with a non-empty entry.</returns>
        private static bool HasNonEmptyArray(Record record, string name) =>
            record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Array
            && value.EnumerateArray().Any(entry => HasMeaningfulValue(entry));

        /// <summary>Whether a JSON value states anything: non-empty text, or an object or array holding such a value. An empty entry states nothing.</summary>
        /// <param name="value">The value to read.</param>
        /// <returns>True when the value carries non-empty text somewhere inside it.</returns>
        private static bool HasMeaningfulValue(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
            JsonValueKind.Array => value.EnumerateArray().Any(entry => HasMeaningfulValue(entry)),
            JsonValueKind.Object => value.EnumerateObject().Any(property => HasMeaningfulValue(property.Value)),
            _ => false,
        };

        /// <summary>Every record identifier the record names in any field, excluding its own identifier.</summary>
        /// <param name="record">The record whose fields are read.</param>
        /// <param name="byId">The model records by identifier.</param>
        /// <returns>The distinct identifiers the record names, without its own.</returns>
        private static HashSet<string> ReferencesOf(Record record, IReadOnlyDictionary<string, Record> byId)
        {
            var targets = new HashSet<string>(StringComparer.Ordinal);

            if (record.Raw.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in record.Raw.EnumerateObject())
                {
                    CollectReferences(property.Value, byId, targets);
                }
            }

            targets.Remove(record.Id);

            return targets;
        }

        /// <summary>Adds every string value that names a known record, reading nested objects and arrays.</summary>
        /// <param name="value">The field value to read.</param>
        /// <param name="byId">The model records by identifier.</param>
        /// <param name="targets">The identifiers collected so far, appended in place.</param>
        private static void CollectReferences(JsonElement value, IReadOnlyDictionary<string, Record> byId, HashSet<string> targets)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.String:
                    if (value.GetString() is { } text && text.Length > 0)
                    {
                        if (byId.ContainsKey(text))
                        {
                            targets.Add(text);
                        }
                        else if (byId.ContainsKey(Identifiers.BaseId(text)))
                        {
                            targets.Add(Identifiers.BaseId(text));
                        }
                    }

                    break;

                case JsonValueKind.Array:
                    foreach (var entry in value.EnumerateArray())
                    {
                        CollectReferences(entry, byId, targets);
                    }

                    break;

                case JsonValueKind.Object:
                    foreach (var property in value.EnumerateObject())
                    {
                        CollectReferences(property.Value, byId, targets);
                    }

                    break;
            }
        }

        /// <summary>The record file relative to the consumer root when it sits inside it, else the path as read.</summary>
        /// <param name="root">The consumer root.</param>
        /// <param name="file">The absolute record file path.</param>
        /// <returns>The relative path with forward slashes, or the file path when the root does not hold it.</returns>
        private static string RelativeFile(string root, string file)
        {
            if (string.IsNullOrEmpty(root) || file.Length == 0)
            {
                return file;
            }

            var relative = PathText.Relative(root, file);

            return relative.StartsWith("..", StringComparison.Ordinal) ? file : relative;
        }

        /// <summary>Reads one string member of a JSON object, or an empty string when it is missing or not a string.</summary>
        /// <param name="entry">The object to read.</param>
        /// <param name="name">The member name.</param>
        /// <returns>The string value, or an empty string.</returns>
        private static string TextOf(JsonElement entry, string name) =>
            entry.ValueKind == JsonValueKind.Object
            && entry.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? ""
                : "";
    }

    /// <summary>One advisory from the intent provenance review: the record it names, its file, and why.</summary>
    internal sealed record IntentAdvisory(string Id, string File, string Reason);
}

namespace LiteSpec.Cli.Model
{
    /// <summary>The intent provenance part of the model command: the advisories the review collects.</summary>
    static partial class ModelCommand
    {
        /// <summary>Collects advisory intent provenance findings when linked.</summary>
        /// <param name="model">The built project model.</param>
        /// <param name="root">The consumer root path.</param>
        /// <param name="advisories">The output list to append (Id, File, Reason) advisories to.</param>
        static partial void CollectIntentProvenance(ProjectModel model, string root, List<(string Id, string File, string Reason)> advisories)
        {
            foreach (var advisory in LiteSpec.Cli.Model.Checks.Review.IntentProvenanceReview.Evaluate(model, root))
            {
                advisories.Add((advisory.Id, advisory.File, advisory.Reason));
            }
        }
    }
}
#pragma warning restore SA1402
