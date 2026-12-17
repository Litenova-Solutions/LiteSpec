using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Upgrade;

/// <summary>
///     The mechanical half of <c>litespec upgrade --apply</c>: schema field renames and
///     removals in the record files, renamed finding codes in waiver <c>waives</c> lists,
///     renamed and removed analyzer IDs in <c>.editorconfig</c> files, the mark retagging of
///     <see cref="RetagMarks" /> in the consumer C# files, and the updated
///     <c>reviewedLiteSpecVersion</c> in the project file. Every change a manifest states
///     deterministically is applied; everything else is reported as a manual checklist item
///     instead of being guessed at.
/// </summary>
/// <follows>litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate</follows>
/// <follows>litespec/core/authoring#record-the-reviewed-litespec-release</follows>
static class UpgradeApply
{
    /// <summary>The outcome of one mechanical apply: what changed, and what a person must still decide.</summary>
    /// <param name="FieldRenames">The field rename and removal operations applied.</param>
    /// <param name="FilesChanged">The number of files the apply rewrote.</param>
    /// <param name="FindingRenames">The waiver finding code entries renamed.</param>
    /// <param name="AnalyzerRenames">The analyzer ID occurrences renamed in editorconfig files.</param>
    /// <param name="AnalyzerRemovedLines">The editorconfig lines naming a removed analyzer that were deleted.</param>
    /// <param name="Manual">The non-mechanical changes left for a person, in report order.</param>
    /// <param name="ChangedFiles">The consumer-relative paths the apply rewrote, in path order.</param>
    /// <param name="ReviewedVersionUpdated">The text stating whether the project file now records the carried release.</param>
    /// <param name="RetaggedCount">The bare code marks rewritten to carry their facet.</param>
    /// <param name="PopulatedCount">The missing marks inserted on unmarked definitions and validators.</param>
    /// <param name="ModuleMarkedCount">The <c>module/&lt;id&gt;</c> marks inserted on module entry types.</param>
    /// <param name="LegacyPrefixCount">The legacy <c>event/</c> and <c>refusal/</c> prefixes rewritten in code marks.</param>
    /// <param name="AmbiguousCount">The types left untouched because their mark could not be resolved.</param>
    public sealed record Result(
        int FieldRenames,
        int FilesChanged,
        int FindingRenames,
        int AnalyzerRenames,
        int AnalyzerRemovedLines,
        IReadOnlyList<string> Manual,
        IReadOnlyList<string> ChangedFiles,
        string ReviewedVersionUpdated,
        int RetaggedCount,
        int PopulatedCount,
        int ModuleMarkedCount,
        int LegacyPrefixCount,
        int AmbiguousCount);

    /// <summary>Applies every deterministic change the applying migrations state to one consumer.</summary>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <param name="applies">The applying migrations in version order.</param>
    /// <param name="carried">The carried release version the project file is updated to.</param>
    /// <returns>The apply outcome: counts, the rewritten files, and the manual checklist.</returns>
    /// <exception cref="IOException">A changed file fails to write due to an I/O error.</exception>
    /// <exception cref="UnauthorizedAccessException">The process lacks permission to write a changed file.</exception>
    public static Result Apply(ConsumerConfig config, IReadOnlyList<UpgradeManifest.Migration> applies, string carried)
    {
        var manual = new List<string>();
        var changedFiles = new SortedSet<string>(StringComparer.Ordinal);
        var removals = new Dictionary<string, (int Count, UpgradeManifest.FieldRename Rename)>(StringComparer.Ordinal);
        var sameNameNotes = new Dictionary<string, string>(StringComparer.Ordinal);
        var fieldRenames = 0;
        var findingRenames = 0;

        foreach (var file in RecordFilesOf(config))
        {
            var (changed, count, findings, fileManual) =
                ProcessRecordFile(config, file, applies, removals, sameNameNotes);
            fieldRenames += count;
            findingRenames += findings;

            if (changed)
            {
                changedFiles.Add(PathText.Relative(config.Root, file));
            }

            manual.AddRange(fileManual);
        }

        var (analyzerRenames, removedLines, editorManual, editorChanged) = ApplyEditorConfigs(config, applies);
        manual.AddRange(editorManual);
        changedFiles.UnionWith(editorChanged);

        var retag = RetagMarks.Run(config, write: true);
        changedFiles.UnionWith(retag.ChangedFiles);
        manual.AddRange(retag.AmbiguousItems);

        foreach (var (_, (count, rename)) in removals.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var types = rename.RecordTypes.Count > 0 ? $" ({string.Join(", ", rename.RecordTypes)})" : "";
            var note = rename.Note.Length > 0 ? $" {Sentence(rename.Note)}" : "";
            manual.Add($"Field `{rename.From}`{types} was removed from {count} {(count == 1 ? "file" : "files")}.{note}");
        }

        foreach (var (from, note) in sameNameNotes.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var text = note.Length > 0 ? $" {Sentence(note)}" : "";
            manual.Add($"Field `{from}` keeps its name in the carried release, so only its values may need a new shape.{text}");
        }

        var versionNote = UpdateReviewedVersion(config, carried, out var versionChanged)
            ? "updated"
            : "already current";

        if (versionChanged)
        {
            changedFiles.Add(PathText.Relative(
                config.Root, ConsumerRoot.ProjectFile(config.Root)));
        }

        manual.AddRange(StaticManual(applies));

        return new Result(
            fieldRenames,
            changedFiles.Count,
            findingRenames,
            analyzerRenames,
            removedLines,
            manual,
            [.. changedFiles],
            versionNote,
            retag.RetaggedCount,
            retag.PopulatedCount,
            retag.ModuleMarkedCount,
            retag.LegacyPrefixCount,
            retag.AmbiguousCount);
    }

    /// <summary>The manual checklist items the manifests themselves state, in version order.</summary>
    /// <param name="applies">The applying migrations in version order.</param>
    /// <returns>One line per non-mechanical breaking change.</returns>
    static IEnumerable<string> StaticManual(IReadOnlyList<UpgradeManifest.Migration> applies)
    {
        foreach (var migration in applies)
        {
            foreach (var removed in migration.FindingRemoved)
            {
                yield return $"Release {migration.Version} removed finding code `{removed}`; retire every waiver that cites it.";
            }

            if (migration.FindingAdded.Count > 0)
            {
                yield return $"Release {migration.Version} adds finding codes {string.Join(", ", migration.FindingAdded.Select(code => $"`{code}`"))}; run `litespec model check` for the new obligations.";
            }

            foreach (var removed in migration.AnalyzerRemoved)
            {
                yield return $"Release {migration.Version} removed analyzer {removed}; its .editorconfig diagnostic lines were deleted.";
            }

            if (migration.AnalyzerAdded.Count > 0)
            {
                yield return $"Release {migration.Version} adds analyzers {string.Join(", ", migration.AnalyzerAdded)}; no .editorconfig change was made for them.";
            }

            foreach (var command in migration.CommandsRetired)
            {
                yield return command.To is null
                    ? $"Release {migration.Version} retired `{command.From}`; nothing replaces it."
                    : $"Release {migration.Version} retired `{command.From}` in favor of `{command.To}`.";
            }

            if (migration.ExtensionsFolded.Count > 0)
            {
                yield return $"Release {migration.Version} folded extensions into Core ({string.Join(", ", migration.ExtensionsFolded)}); remove them from `selectedExtensions` in {ConsumerRoot.ProjectFileDisplay}.";
            }

            if (migration.ExtensionsRetired.Count > 0)
            {
                yield return $"Release {migration.Version} removed extensions ({string.Join(", ", migration.ExtensionsRetired)}); remove them from `selectedExtensions` in {ConsumerRoot.ProjectFileDisplay}.";
            }

            if (migration.StacksRemoved.Count > 0)
            {
                yield return $"Release {migration.Version} removed stacks ({string.Join(", ", migration.StacksRemoved)}); select a supported stack in {ConsumerRoot.ProjectFileDisplay}.";
            }

            foreach (var change in migration.PackChanges)
            {
                yield return $"Release {migration.Version}: {change}";
            }
        }
    }

    /// <summary>Ends a manifest note as one sentence: the note text with a final period when it has none.</summary>
    /// <param name="note">The manifest note.</param>
    /// <returns>The note as one sentence.</returns>
    static string Sentence(string note) =>
        note.EndsWith('.') ? note : note + ".";

    /// <summary>Every record file the apply covers: each YAML file under the record roots, then the glossary file.</summary>
    /// <param name="config">The consumer configuration holding the record roots and the glossary.</param>
    /// <returns>The absolute paths in read order, without duplicates.</returns>
    static List<string> RecordFilesOf(ConsumerConfig config)
    {
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in config.RecordRoots)
        {
            foreach (var file in SourceTree.Files(root, RecordFiles.Extension))
            {
                if (seen.Add(file))
                {
                    files.Add(file);
                }
            }
        }

        if (config.GlossaryPath.EndsWith(RecordFiles.Extension, StringComparison.OrdinalIgnoreCase)
            && File.Exists(config.GlossaryPath)
            && seen.Add(config.GlossaryPath))
        {
            files.Add(config.GlossaryPath);
        }

        // The project file, UI Registry lock file and generated folders hold no schema fields to rename.
        files.RemoveAll(file => file.Equals(ConsumerRoot.ProjectFile(config.Root), StringComparison.OrdinalIgnoreCase)
            || file.Equals(ConsumerRoot.UiRegistryLockFile(config.Root), StringComparison.OrdinalIgnoreCase)
            || GeneratedFolders.Holds(config, file)
            || RecordReader.IsWithheldProofFile(config, file));

        return files;
    }

    /// <summary>Applies the field and finding renames of every applying migration to one record file.</summary>
    /// <param name="config">The consumer configuration, for relative paths in the manual items.</param>
    /// <param name="file">The absolute record file path.</param>
    /// <param name="applies">The applying migrations in version order.</param>
    /// <param name="removals">The removed fields seen, accumulated across files by field and record types.</param>
    /// <param name="sameNameNotes">The fields that keep their name, with the first note each carries.</param>
    /// <returns>Whether the file changed, the field operations applied, the waiver finding renames applied, and the manual items for this file.</returns>
    /// <exception cref="IOException">The changed file fails to write due to an I/O error.</exception>
    /// <exception cref="UnauthorizedAccessException">The process lacks permission to write the changed file.</exception>
    static (bool Changed, int Renames, int FindingRenames, List<string> Manual) ProcessRecordFile(
        ConsumerConfig config,
        string file,
        IReadOnlyList<UpgradeManifest.Migration> applies,
        Dictionary<string, (int Count, UpgradeManifest.FieldRename Rename)> removals,
        Dictionary<string, string> sameNameNotes)
    {
        var manual = new List<string>();
        var display = PathText.Relative(config.Root, file);
        string text;

        try
        {
            text = SourceTree.Read(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            manual.Add($"{display}: could not be read ({exception.Message}); skipped.");
            return (false, 0, 0, manual);
        }

        if (!RecordFile.TryParse(text, out _, out var tree, out var parseError))
        {
            manual.Add($"{display}: could not be parsed ({parseError}); skipped.");
            return (false, 0, 0, manual);
        }

        if (RecordFile.NodeOf(tree) is not JsonObject node)
        {
            return (false, 0, 0, manual);
        }

        var fileType = StringOf(node, "type");
        var renames = applies.SelectMany(migration => migration.FieldRenames).ToList();
        var findingRenames = applies.SelectMany(migration => migration.FindingRenames).ToList();
        var changed = false;
        var count = 0;

        var splitGroups = SplitGroupsOf(renames, fileType);
        var splitFroms = new HashSet<string>(splitGroups.Select(group => group[0].From), StringComparer.Ordinal);

        foreach (var group in splitGroups)
        {
            var moved = ApplySplit(node, group, display, manual);
            count += moved;

            if (moved > 0)
            {
                changed = true;
            }
        }

        var generic = new List<(int Index, UpgradeManifest.FieldRename Rename)>();

        for (var index = 0; index < renames.Count; index++)
        {
            if (!splitFroms.Contains(renames[index].From))
            {
                generic.Add((index, renames[index]));
            }
        }

        var applied = new HashSet<int>();
        var conflicts = new List<string>();
        count += Walk(node, null, fileType, generic, applied, conflicts, removals, sameNameNotes, display);
        manual.AddRange(conflicts);
        changed = changed || count > 0;

        var waiverCount = 0;

        if (string.Equals(fileType, "waiver", StringComparison.Ordinal))
        {
            waiverCount = ApplyFindingRenames(node, findingRenames);
            changed = changed || waiverCount > 0;
        }

        foreach (var (index, rename) in generic)
        {
            if (rename.To is not null && string.Equals(rename.To, rename.From, StringComparison.Ordinal))
            {
                continue;
            }

            if (!applied.Contains(index)
                && rename.RecordTypes.All(type => !RecordTypes.All.Contains(type))
                && DeepContains(node, rename.From))
            {
                manual.Add($"{display}: field `{rename.From}` ({string.Join(", ", rename.RecordTypes)}) has no mechanical home in the carried release; rename it by hand. {Sentence(rename.Note)}");
            }
        }

        if (changed)
        {
            File.WriteAllText(file, RecordFile.Write(node));
        }

        return (changed, count, waiverCount, manual);
    }

    /// <summary>The split groups a file takes: field names one old list moves into two or more new lists.</summary>
    /// <param name="renames">Every applying field rename in manifest order.</param>
    /// <param name="fileType">The record type of the file being processed.</param>
    /// <returns>The groups whose record types include the file type, each in manifest order.</returns>
    static List<List<UpgradeManifest.FieldRename>> SplitGroupsOf(
        IReadOnlyList<UpgradeManifest.FieldRename> renames, string fileType)
    {
        var groups = new List<List<UpgradeManifest.FieldRename>>();

        foreach (var group in renames.GroupBy(rename => rename.From, StringComparer.Ordinal))
        {
            var targets = group
                .Where(rename => rename.To is not null
                    && rename.RecordTypes.Contains(fileType, StringComparer.Ordinal))
                .Select(rename => rename.To!)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (targets.Count > 1)
            {
                groups.Add(
                [
                    .. group.Where(rename => rename.To is not null
                        && rename.RecordTypes.Contains(fileType, StringComparer.Ordinal)),
                ]);
            }
        }

        return groups;
    }

    /// <summary>Splits one old list at the record root into its new lists by each entry's kind.</summary>
    /// <param name="root">The record root object holding the old list.</param>
    /// <param name="group">The renames sharing the old field name, in manifest order.</param>
    /// <param name="display">The consumer-relative file path for manual items.</param>
    /// <param name="manual">The manual items this split adds.</param>
    /// <returns>The number of entries moved into their new lists.</returns>
    static int ApplySplit(
        JsonObject root,
        List<UpgradeManifest.FieldRename> group,
        string display,
        List<string> manual)
    {
        var from = group[0].From;
        var targets = group.Select(rename => rename.To!).Distinct(StringComparer.Ordinal).ToList();

        if (root[from] is not JsonArray list)
        {
            return 0;
        }

        if (targets.Any(target => root.ContainsKey(target)))
        {
            manual.Add($"{display}: both `{from}` and a target list stand; split `{from}` by hand.");
            return 0;
        }

        var perTarget = targets.ToDictionary(target => target, _ => new JsonArray(), StringComparer.Ordinal);
        var leftover = new JsonArray();
        var moved = 0;

        foreach (var entry in list)
        {
            if (entry is not JsonObject entryObject)
            {
                leftover.Add(entry?.DeepClone());
                continue;
            }

            var discriminator = DiscriminatorOf(entryObject);
            var target = targets.FirstOrDefault(candidate =>
                string.Equals(candidate, discriminator, StringComparison.Ordinal)
                || string.Equals(SingularOf(candidate), discriminator, StringComparison.Ordinal));

            if (target is null)
            {
                leftover.Add(entryObject.DeepClone());
                continue;
            }

            var clone = (JsonObject)entryObject.DeepClone();

            if (StringOf(clone, "type") == discriminator)
            {
                clone.Remove("type");
            }

            perTarget[target].Add((JsonNode)clone);
            moved++;
        }

        if (moved == 0)
        {
            if (list.Count > 0)
            {
                manual.Add($"{display}: entries of `{from}` carry no kind the split can read; split `{from}` into {string.Join(", ", targets.Select(target => $"`{target}`"))} by hand.");
            }

            return 0;
        }

        var pairs = root.Select(pair => (pair.Key, Value: pair.Value?.DeepClone())).ToList();
        root.Clear();

        foreach (var (key, value) in pairs)
        {
            if (key != from)
            {
                root[key] = value;
                continue;
            }

            foreach (var target in targets)
            {
                if (perTarget[target].Count > 0)
                {
                    root[target] = perTarget[target];
                }
            }

            if (leftover.Count > 0)
            {
                root[from] = leftover;
            }
        }

        if (leftover.Count > 0)
        {
            manual.Add($"{display}: {leftover.Count} {(leftover.Count == 1 ? "entry" : "entries")} of `{from}` could not be split by kind and stayed; move {(leftover.Count == 1 ? "it" : "them")} by hand.");
        }

        return moved;
    }

    /// <summary>The kind discriminator of one list entry: its stated type, else its identifier prefix.</summary>
    /// <param name="entry">The entry object.</param>
    /// <returns>The discriminator, or empty when the entry states none.</returns>
    static string DiscriminatorOf(JsonObject entry)
    {
        if (StringOf(entry, "type") is { Length: > 0 } type)
        {
            return type;
        }

        var id = StringOf(entry, "id");
        var slash = id.IndexOf('/', StringComparison.Ordinal);
        return slash > 0 ? id[..slash] : "";
    }

    /// <summary>The singular noun of a plural list name: scenarios to scenario, results to result.</summary>
    /// <param name="name">The list name.</param>
    /// <returns>The singular of the name.</returns>
    static string SingularOf(string name) =>
        name.EndsWith("ies", StringComparison.Ordinal) && name.Length > 3
            ? name[..^3] + "y"
            : name.EndsWith('s') && !name.EndsWith("ss", StringComparison.Ordinal) && name.Length > 1
                ? name[..^1]
                : name;

    /// <summary>Applies the generic field renames to every matching object in one record tree.</summary>
    /// <param name="node">The node to visit.</param>
    /// <param name="parentKey">The key holding this node in its parent object, or null at the root and in a root list.</param>
    /// <param name="inheritedType">The record type plain nested objects inherit from the record above them.</param>
    /// <param name="renames">The generic renames with their manifest indexes.</param>
    /// <param name="applied">The rename indexes applied anywhere in this file.</param>
    /// <param name="conflicts">The conflict items this walk adds.</param>
    /// <param name="removals">The removed fields seen, accumulated across files.</param>
    /// <param name="sameNameNotes">The fields that keep their name, with the first note each carries.</param>
    /// <param name="display">The consumer-relative file path for conflict items.</param>
    /// <returns>The number of rename operations applied in this subtree.</returns>
    static int Walk(
        JsonNode? node,
        string? parentKey,
        string inheritedType,
        IReadOnlyList<(int Index, UpgradeManifest.FieldRename Rename)> renames,
        HashSet<int> applied,
        List<string> conflicts,
        Dictionary<string, (int Count, UpgradeManifest.FieldRename Rename)> removals,
        Dictionary<string, string> sameNameNotes,
        string display)
    {
        var count = 0;

        if (node is JsonObject obj)
        {
            var ownTypes = OwnTypesOf(obj);

            foreach (var (index, rename) in renames)
            {
                if (!obj.ContainsKey(rename.From))
                {
                    continue;
                }

                if (!ContextMatches(rename, ownTypes, parentKey, inheritedType))
                {
                    continue;
                }

                if (rename.To is not null && string.Equals(rename.To, rename.From, StringComparison.Ordinal))
                {
                    sameNameNotes.TryAdd(rename.From, rename.Note);
                    continue;
                }

                if (rename.To is null)
                {
                    obj.Remove(rename.From);
                    applied.Add(index);
                    count++;
                    var key = rename.From + "|" + string.Join(",", rename.RecordTypes);
                    removals[key] = removals.TryGetValue(key, out var seen)
                        ? (seen.Count + 1, seen.Rename)
                        : (1, rename);
                    continue;
                }

                if (obj.ContainsKey(rename.To))
                {
                    conflicts.Add($"{display}: both `{rename.From}` and `{rename.To}` stand on one record; keep one value by hand.");
                    continue;
                }

                RenameKey(obj, rename.From, rename.To);
                StripEntryTypes(obj[rename.To], rename.To);
                applied.Add(index);
                count++;
            }

            var childType = DiscriminatorOf(obj) is { Length: > 0 } own ? own : inheritedType;

            foreach (var (key, child) in obj.ToList())
            {
                count += Walk(child, key, childType, renames, applied, conflicts, removals, sameNameNotes, display);
            }

            return count;
        }

        if (node is JsonArray array)
        {
            foreach (var item in array)
            {
                count += Walk(item, parentKey, inheritedType, renames, applied, conflicts, removals, sameNameNotes, display);
            }
        }

        return count;
    }

    /// <summary>Whether a rename applies to one object: its own record type, its container key, or its place in a field list names it.</summary>
    /// <param name="rename">The field rename.</param>
    /// <param name="ownTypes">The record types the object itself states: its identifier prefix and its type value.</param>
    /// <param name="parentKey">The key holding the object in its parent, or null.</param>
    /// <param name="inheritedType">The record type plain nested objects inherit from the record above them.</param>
    /// <returns>True when the rename applies to the object.</returns>
    static bool ContextMatches(
        UpgradeManifest.FieldRename rename, HashSet<string> ownTypes, string? parentKey, string inheritedType)
    {
        if (ownTypes.Overlaps(rename.RecordTypes))
        {
            return true;
        }

        if (ownTypes.Count == 0
            && inheritedType.Length > 0
            && rename.RecordTypes.Contains(inheritedType, StringComparer.Ordinal))
        {
            return true;
        }

        if (parentKey is not null && rename.RecordTypes.Contains(parentKey, StringComparer.Ordinal))
        {
            return true;
        }

        return parentKey is "inputs" or "outputs"
            && (rename.RecordTypes.Contains("field definitions", StringComparer.Ordinal)
                || rename.RecordTypes.Contains("data-class", StringComparer.Ordinal));
    }

    /// <summary>The record types one object states: its identifier prefix, or its type value when it states none.</summary>
    /// <param name="obj">The object to read.</param>
    /// <returns>The stated types, possibly empty.</returns>
    static HashSet<string> OwnTypesOf(JsonObject obj)
    {
        var types = new HashSet<string>(StringComparer.Ordinal);
        var discriminator = DiscriminatorOf(obj);

        if (discriminator.Length > 0)
        {
            types.Add(discriminator);
        }

        return types;
    }

    /// <summary>Renames one key of an object in place, keeping every other key in its place.</summary>
    /// <param name="obj">The object holding the key.</param>
    /// <param name="from">The old key.</param>
    /// <param name="to">The new key.</param>
    static void RenameKey(JsonObject obj, string from, string to)
    {
        var pairs = obj.Select(pair => (Key: pair.Key == from ? to : pair.Key, Value: pair.Value?.DeepClone())).ToList();
        obj.Clear();

        foreach (var (key, value) in pairs)
        {
            obj[key] = value;
        }
    }

    /// <summary>Strips the entry kind line from the entries of one renamed list, when the list name already states the kind.</summary>
    /// <param name="value">The renamed value.</param>
    /// <param name="to">The new list name.</param>
    static void StripEntryTypes(JsonNode? value, string to)
    {
        if (value is not JsonArray list)
        {
            return;
        }

        var singular = SingularOf(to);

        foreach (var entry in list.OfType<JsonObject>())
        {
            var type = StringOf(entry, "type");
            var id = StringOf(entry, "id");
            var slash = id.IndexOf('/', StringComparison.Ordinal);
            var prefix = slash > 0 ? id[..slash] : "";

            if (type.Length > 0 && (type == singular || type == prefix))
            {
                entry.Remove("type");
            }
        }
    }

    /// <summary>Whether any object in the tree holds the field name.</summary>
    /// <param name="node">The node to search.</param>
    /// <param name="field">The field name.</param>
    /// <returns>True when an object in the tree holds the field.</returns>
    static bool DeepContains(JsonNode? node, string field)
    {
        if (node is JsonObject obj)
        {
            return obj.ContainsKey(field)
                || obj.Any(pair => DeepContains(pair.Value, field));
        }

        return node is JsonArray array && array.Any(item => DeepContains(item, field));
    }

    /// <summary>Renames the finding codes of one waiver record's <c>waives</c> list.</summary>
    /// <param name="root">The waiver record root.</param>
    /// <param name="renames">The finding code renames in manifest order.</param>
    /// <returns>The number of entries renamed.</returns>
    static int ApplyFindingRenames(JsonObject root, IReadOnlyList<UpgradeManifest.CodeRename> renames)
    {
        if (root["waives"] is not JsonArray list)
        {
            return 0;
        }

        var count = 0;

        for (var index = 0; index < list.Count; index++)
        {
            if (list[index] is not JsonValue value || !value.TryGetValue<string>(out var entry))
            {
                continue;
            }

            foreach (var rename in renames)
            {
                var renamed = RenamedCode(entry, rename);

                if (renamed is null)
                {
                    continue;
                }

                list[index] = renamed;
                count++;
                break;
            }
        }

        return count;
    }

    /// <summary>The renamed form of one finding code entry, or null when the rename does not match it.</summary>
    /// <param name="entry">The waives entry text.</param>
    /// <param name="rename">The finding code rename.</param>
    /// <returns>The renamed entry, or null.</returns>
    static string? RenamedCode(string entry, UpgradeManifest.CodeRename rename)
    {
        if (rename.From.EndsWith('*'))
        {
            var prefix = rename.From[..^1];

            if (!entry.StartsWith(prefix, StringComparison.Ordinal))
            {
                return null;
            }

            var targetPrefix = rename.To.EndsWith('*') ? rename.To[..^1] : rename.To;
            return targetPrefix + entry[prefix.Length..];
        }

        return string.Equals(entry, rename.From, StringComparison.Ordinal) ? rename.To : null;
    }

    /// <summary>Renames analyzer IDs in every editorconfig file of the consumer and deletes the lines of removed analyzers.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="applies">The applying migrations in version order.</param>
    /// <returns>The occurrences renamed, the lines deleted, the manual items, and the changed files as consumer-relative paths.</returns>
    /// <exception cref="IOException">A changed editorconfig file fails to write due to an I/O error.</exception>
    /// <exception cref="UnauthorizedAccessException">The process lacks permission to write a changed editorconfig file.</exception>
    static (int Renames, int RemovedLines, List<string> Manual, List<string> Changed) ApplyEditorConfigs(
        ConsumerConfig config, IReadOnlyList<UpgradeManifest.Migration> applies)
    {
        var manual = new List<string>();
        var changed = new List<string>();
        var renames = applies.SelectMany(migration => migration.AnalyzerRenames).ToList();
        var removed = applies.SelectMany(migration => migration.AnalyzerRemoved)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var renamedCount = 0;
        var removedLines = 0;

        foreach (var file in EditorConfigFilesOf(config.Root))
        {
            var display = PathText.Relative(config.Root, file);
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                manual.Add($"{display}: could not be read ({exception.Message}); skipped.");
                continue;
            }

            var kept = new List<string>();
            var fileChanged = false;

            foreach (var line in text.Split('\n'))
            {
                var trimmed = line.TrimStart();

                if (removed.Any(id => trimmed.StartsWith($"dotnet_diagnostic.{id}.", StringComparison.Ordinal)))
                {
                    removedLines++;
                    fileChanged = true;
                    continue;
                }

                var renamedLine = line;

                foreach (var rename in renames)
                {
                    renamedLine = ReplaceBounded(renamedLine, rename.From, rename.To, out var hits);
                    renamedCount += hits;

                    if (hits > 0)
                    {
                        fileChanged = true;
                    }
                }

                kept.Add(renamedLine);
            }

            if (fileChanged)
            {
                File.WriteAllText(file, string.Join("\n", kept));
                changed.Add(display);
            }
        }

        return (renamedCount, removedLines, manual, changed);
    }

    /// <summary>Every editorconfig file under the consumer root, outside skipped folders, in path order.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>The absolute editorconfig paths in order.</returns>
    static List<string> EditorConfigFilesOf(string root)
    {
        var files = new List<string>();
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var folder = pending.Pop();

            string[] entries;

            try
            {
                entries = Directory.GetFileSystemEntries(folder);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var entry in entries.OrderBy(path => path, StringComparer.Ordinal))
            {
                var name = Path.GetFileName(entry);

                if (Directory.Exists(entry))
                {
                    if (!SourceTree.SkippedFolders.Contains(name))
                    {
                        pending.Push(entry);
                    }
                }
                else if (string.Equals(name, ".editorconfig", StringComparison.OrdinalIgnoreCase))
                {
                    files.Add(entry);
                }
            }
        }

        files.Sort(StringComparer.Ordinal);
        return files;
    }

    /// <summary>Replaces every bounded occurrence of one analyzer ID in a line.</summary>
    /// <param name="line">The line text.</param>
    /// <param name="from">The old analyzer ID.</param>
    /// <param name="to">The new analyzer ID.</param>
    /// <param name="hits">The number of occurrences replaced.</param>
    /// <returns>The line with each bounded occurrence replaced.</returns>
    static string ReplaceBounded(string line, string from, string to, out int hits)
    {
        hits = 0;
        var builder = new StringBuilder();
        var at = 0;

        while (true)
        {
            var found = line.IndexOf(from, at, StringComparison.Ordinal);

            if (found < 0)
            {
                builder.Append(line, at, line.Length - at);
                break;
            }

            var beforeOk = found == 0 || !char.IsLetterOrDigit(line[found - 1]);
            var afterAt = found + from.Length;
            var afterOk = afterAt >= line.Length || !char.IsLetterOrDigit(line[afterAt]);

            if (beforeOk && afterOk)
            {
                builder.Append(line, at, found - at);
                builder.Append(to);
                hits++;
            }
            else
            {
                builder.Append(line, at, found + from.Length - at);
            }

            at = found + from.Length;
        }

        return builder.ToString();
    }

    /// <summary>Records the carried release as the reviewed version in the project file.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="carried">The carried release version.</param>
    /// <param name="changed">True when the project file was rewritten.</param>
    /// <returns>True when the project file now records the carried release.</returns>
    /// <exception cref="IOException">The project file fails to read or write due to an I/O error.</exception>
    /// <exception cref="UnauthorizedAccessException">The process lacks permission to read or write the project file.</exception>
    static bool UpdateReviewedVersion(ConsumerConfig config, string carried, out bool changed)
    {
        changed = false;
        var file = ConsumerRoot.ProjectFile(config.Root);
        var text = File.ReadAllText(file);
        var lines = text.Split('\n');
        var rewritten = false;

        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var bare = line.TrimEnd('\r');
            var ending = line.EndsWith('\r') ? "\r" : "";

            if (bare.TrimStart().StartsWith("reviewedLiteSpecVersion:", StringComparison.Ordinal))
            {
                var colon = bare.IndexOf(':');
                lines[index] = bare[..(colon + 1)] + " " + carried + ending;
                rewritten = true;
            }
            else if (bare.Contains("\"reviewedLiteSpecVersion\"", StringComparison.Ordinal))
            {
                var replaced = ReplaceJsonVersion(bare, carried);

                if (replaced is not null)
                {
                    lines[index] = replaced + ending;
                    rewritten = true;
                }
            }
        }

        if (rewritten)
        {
            var joined = string.Join("\n", lines);

            if (joined != text)
            {
                File.WriteAllText(file, joined);
                changed = true;
            }

            return true;
        }

        if (RecordText.Read(file) is JsonObject node
            && node["reviewedLiteSpecVersion"] is not null)
        {
            node["reviewedLiteSpecVersion"] = carried;
            File.WriteAllText(file, RecordFile.Write(node));
            changed = true;
            return true;
        }

        return false;
    }

    /// <summary>Replaces the string value of the reviewed version key in one JSON line.</summary>
    /// <param name="line">The line holding the key.</param>
    /// <param name="carried">The carried release version.</param>
    /// <returns>The line with the new value, or null when the line holds no string value for the key.</returns>
    static string? ReplaceJsonVersion(string line, string carried)
    {
        var keyAt = line.IndexOf("\"reviewedLiteSpecVersion\"", StringComparison.Ordinal);

        if (keyAt < 0)
        {
            return null;
        }

        var colon = line.IndexOf(':', keyAt);

        if (colon < 0)
        {
            return null;
        }

        var open = line.IndexOf('"', colon + 1);

        if (open < 0)
        {
            return null;
        }

        var close = line.IndexOf('"', open + 1);

        if (close < 0)
        {
            return null;
        }

        return line[..(open + 1)] + carried + line[close..];
    }

    /// <summary>The string a field holds, or empty when it holds none.</summary>
    /// <param name="obj">The object holding the field.</param>
    /// <param name="field">The field name.</param>
    /// <returns>The field string, or empty.</returns>
    static string StringOf(JsonObject obj, string field) =>
        obj[field] is JsonValue value && value.TryGetValue<string>(out var text) ? text : "";
}


