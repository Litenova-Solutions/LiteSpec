using System.Text.Json;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.Implementation
{

/// <summary>
///     The aggregate state parity check: the states an aggregate record declares in
///     <c>states</c> match the sealed state records the Domain code implements for that
///     aggregate, one sealed <c>{Root}{State}State</c> record per declared state over the
///     abstract <c>{Root}State</c> record, or one sealed record nested in that abstract
///     record per declared state, with no sealed state record left undocumented.
/// </summary>
/// <follows>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</follows>
internal static class AggregateStateParityCheck
{
    /// <summary>The source count past which the tree walk runs in parallel; at or below it the walk stays sequential.</summary>
    private const int ParallelThreshold = 16;

    /// <summary>Reports aggregate-state-drift.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record, each aggregate root element and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var aggregates = model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived)
            .ToList();

        if (aggregates.Count == 0)
        {
            return;
        }

        var roots = RootsOf(model);
        var discovered = Discover(model);

        foreach (var aggregate in aggregates)
        {
            roots.TryGetValue(aggregate.Id, out var root);
            var rootName = root?.Class
                ?? (Identifiers.TrySplit(aggregate.Id, out _, out _, out var name) && name.Length > 0
                    ? Naming.Pascal(name)
                    : null);

            if (rootName is null)
            {
                continue;
            }

            var bases = new HashSet<string>(StringComparer.Ordinal) { rootName + "State" };

            if (Identifiers.TrySplit(aggregate.Id, out _, out _, out var idName) && idName.Length > 0)
            {
                bases.Add(Naming.Pascal(idName) + "State");
            }

            var folder = root?.Folder;
            var implemented = ImplementedStates(discovered, bases, folder);

            // Parity is judged only once the aggregate has state code at all: an abstract
            // base or any record deriving from it, in any layer. An aggregate whose root
            // class exists but whose state hierarchy is not written yet is left to the
            // analyzer that requires the State property, not reported as drift here.
            var hasStateCode = discovered.Any(record =>
                bases.Contains(record.Name) || record.Bases.Any(baseName => bases.Contains(baseName)));

            if (!hasStateCode)
            {
                continue;
            }

            var declared = DeclaredStates(aggregate);
            var missing = declared
                .Where(state => !implemented.ContainsKey(state.Pascal))
                .OrderBy(state => state.Pascal, StringComparer.Ordinal)
                .ToList();
            var extra = implemented
                .Where(pair => !declared.Any(state => state.Pascal == pair.Key))
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToList();

            if (missing.Count == 0 && extra.Count == 0)
            {
                continue;
            }

            var parts = new List<string>();

            foreach (var state in missing)
            {
                parts.Add($"declares state '{state.Written}' but no sealed '{rootName}{state.Pascal}State' record or nested '{rootName}State.{state.Pascal}' record implements it");
            }

            foreach (var pair in extra)
            {
                var recordName = pair.Value.ParentName is { } parentName
                    ? $"{parentName}.{pair.Value.Name}"
                    : pair.Value.Name;
                parts.Add($"sealed state record '{recordName}' implements a state no declared state names");
            }

            findings.Add(new Finding(
                "aggregate-state-drift",
                $"Aggregate '{aggregate.Id}' {string.Join("; ", parts)}.",
                aggregate.File, aggregate.Line, SubjectOf(aggregate)));
        }
    }

    /// <summary>The aggregate root each aggregate record carries in code: its class and folder, by aggregate identifier.</summary>
    /// <param name="model">The loaded project model that holds each aggregate root element and its marks.</param>
    /// <returns>The first root element per aggregate identifier, in element order.</returns>
    private static Dictionary<string, RootFact> RootsOf(ProjectModel model)
    {
        var roots = new Dictionary<string, RootFact>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements.Where(element => element.Kind == CodeKind.AggregateRoot))
        {
            string? found = null;

            foreach (var mark in element.Marks)
            {
                if (mark.Verb == MarkVerb.Follows
                    || !mark.RecordId.StartsWith("aggregate/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (found is not null)
                {
                    found = null;
                    break;
                }

                found = mark.RecordId;
            }

            if (found is not null)
            {
                roots.TryAdd(found, new RootFact(
                    element.Class,
                    Path.GetDirectoryName(element.File) ?? element.File));
            }
        }

        return roots;
    }

    /// <summary>The sealed state records the Domain code implements over one of the bases, by the PascalCase state segment.</summary>
    /// <param name="discovered">Every backend state record, top-level or nested in a record, in any layer.</param>
    /// <param name="bases">The abstract state record names of the aggregate, such as LoanState.</param>
    /// <param name="folder">The folder holding the aggregate root, or null when no root carries the aggregate mark.</param>
    /// <returns>The sealed state record of each implemented state segment; the first in file order wins.</returns>
    private static Dictionary<string, StateRecordFact> ImplementedStates(
        List<StateRecordFact> discovered, HashSet<string> bases, string? folder)
    {
        var implemented = new Dictionary<string, StateRecordFact>(StringComparer.Ordinal);

        foreach (var record in discovered)
        {
            if (!record.Sealed
                || record.Layer != "Domain"
                || (folder is not null && !SourceRoots.IsUnder(folder, record.File)))
            {
                continue;
            }

            foreach (var baseName in bases)
            {
                if (SegmentOf(record, baseName) is { } segment)
                {
                    implemented.TryAdd(Naming.Pascal(segment), record);
                    break;
                }
            }
        }

        return implemented;
    }

    /// <summary>The state segment a sealed record names over its base, top-level or nested in the base record.</summary>
    /// <param name="record">The sealed state record under test.</param>
    /// <param name="baseName">The abstract state record name the record must derive from, such as LoanState.</param>
    /// <returns>The state segment, or null when the record derives from no such base or names no state over it.</returns>
    private static string? SegmentOf(StateRecordFact record, string baseName)
    {
        if (!record.Bases.Contains(baseName, StringComparer.Ordinal))
        {
            return null;
        }

        // A sealed case nested in the {Aggregate}State base is named for the state
        // itself, such as Active or ActiveState inside LoanState, so the segment is
        // the nested record name without a trailing State suffix.
        if (string.Equals(record.ParentName, baseName, StringComparison.Ordinal))
        {
            return record.Name.Length > "State".Length
                && record.Name.EndsWith("State", StringComparison.Ordinal)
                ? record.Name[..^"State".Length]
                : record.Name;
        }

        // A top-level sealed case is {Aggregate}{Segment}State over the
        // {Aggregate}State base, so the segment sits between the aggregate name and
        // the State suffix, never between the full base name and the suffix.
        var prefix = baseName.EndsWith("State", StringComparison.Ordinal)
            ? baseName[..^"State".Length]
            : baseName;

        if (!record.Name.StartsWith(prefix, StringComparison.Ordinal)
            || !record.Name.EndsWith("State", StringComparison.Ordinal)
            || record.Name.Length <= prefix.Length + "State".Length)
        {
            return null;
        }

        return record.Name[prefix.Length..^"State".Length];
    }

    /// <summary>The states an aggregate declares, each as written and in PascalCase.</summary>
    /// <param name="aggregate">The aggregate record whose states array is read.</param>
    /// <returns>Each declared state once, in declaration order.</returns>
    private static List<DeclaredState> DeclaredStates(Record aggregate)
    {
        var declared = new List<DeclaredState>();

        if (aggregate.Raw.ValueKind != JsonValueKind.Object
            || !aggregate.Raw.TryGetProperty(RecordFields.States, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return declared;
        }

        foreach (var entry in value.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty(RecordFields.Name, out var name)
                && name.ValueKind == JsonValueKind.String
                && name.GetString() is { Length: > 0 } written)
            {
                var state = new DeclaredState(written, StatePascal(written));

                if (!declared.Any(existing => existing.Pascal == state.Pascal))
                {
                    declared.Add(state);
                }
            }
        }

        return declared;
    }

    /// <summary>Converts a declared state name (which may contain spaces, hyphens, or underscores) into PascalCase.</summary>
    /// <param name="written">The state name as written in the aggregate record.</param>
    /// <returns>The PascalCase state segment.</returns>
    private static string StatePascal(string written) =>
        string.Concat(written
            .Split([' ', '\t', '-', '_'], StringSplitOptions.RemoveEmptyEntries)
            .Select(Naming.Pascal));

    /// <summary>Every backend state record, top-level or nested in a record, in file order, with the layer of its file.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <returns>Each state record with its sealed standing, base names, enclosing record name, layer, file and line.</returns>
    private static List<StateRecordFact> Discover(ProjectModel model)
    {
        var config = model.Config;
        var trees = ReviewSources.Trees(model);

        if (trees.Count <= ParallelThreshold)
        {
            var discovered = new List<StateRecordFact>();

            foreach (var source in trees)
            {
                discovered.AddRange(DiscoverSource(config, source));
            }

            return discovered;
        }

        // Each source is walked into its own list in parallel, and the lists join in
        // source order, so the records match the sequential walk exactly.
        var slots = new List<StateRecordFact>[trees.Count];

        Parallel.ForEach(
            Enumerable.Range(0, trees.Count),
            index => slots[index] = DiscoverSource(config, trees[index]));

        var merged = new List<StateRecordFact>();

        foreach (var slot in slots)
        {
            merged.AddRange(slot);
        }

        return merged;
    }

    /// <summary>Every state record one source file declares, in declaration order.</summary>
    /// <param name="config">The consumer configuration naming the backend source roots.</param>
    /// <param name="source">The file with its parsed tree.</param>
    /// <returns>Each state record the file declares, with its sealed standing, base names, enclosing record name, layer, file and line.</returns>
    private static List<StateRecordFact> DiscoverSource(ConsumerConfig config, ReviewSources.ReviewSource source)
    {
        var discovered = new List<StateRecordFact>();
        var layer = SourceRoots.LayerOf(config, source.File);

        foreach (var declared in source.Tree.GetRoot().DescendantNodes().OfType<RecordDeclarationSyntax>())
        {
            var parentName = (declared.Parent as RecordDeclarationSyntax)?.Identifier.ValueText;
            var isNestedInRecord = parentName is not null;

            if ((declared.Parent is TypeDeclarationSyntax && !isNestedInRecord)
                || declared.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword)
                || GeneratedCode.HasGeneratedCodeAttribute(declared)
                || GeneratedCode.IsMigration(declared))
            {
                continue;
            }

            var name = declared.Identifier.ValueText;

            if (!isNestedInRecord
                && (name.Length <= "State".Length || !name.EndsWith("State", StringComparison.Ordinal)))
            {
                continue;
            }

            var bases = declared.BaseList is null
                ? []
                : declared.BaseList.Types.Select(baseType => SimpleName(baseType.Type)).ToList();
            var line = source.Tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;

            discovered.Add(new StateRecordFact(
                name,
                parentName,
                declared.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.SealedKeyword)),
                bases,
                layer,
                source.File,
                line));
        }

        return discovered;
    }

    /// <summary>The simple name of a base type as written, without qualification or type arguments.</summary>
    /// <param name="type">The base type syntax.</param>
    /// <returns>The simple base name.</returns>
    private static string SimpleName(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax plain => plain.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        _ => type.ToString(),
    };

    /// <summary>One aggregate root element: its class and the folder its file sits in.</summary>
    /// <param name="Class">The root type name, such as Loan.</param>
    /// <param name="Folder">The folder holding the root file.</param>
    private sealed record RootFact(string Class, string Folder);

    /// <summary>One declared aggregate state: its name as written and in PascalCase.</summary>
    /// <param name="Written">The state name as the aggregate record writes it.</param>
    /// <param name="Pascal">The state name in PascalCase, as a sealed record name carries it.</param>
    private sealed record DeclaredState(string Written, string Pascal);

    /// <summary>One state backend record found in code, top-level or nested in a record.</summary>
    /// <param name="Name">The record name, such as LoanActiveState or Active for a nested record.</param>
    /// <param name="ParentName">The enclosing record name when the record is nested in a record, or null at top level.</param>
    /// <param name="Sealed">Whether the record declares the sealed modifier.</param>
    /// <param name="Bases">The simple names of the base types the record derives from.</param>
    /// <param name="Layer">The layer of the record file, or null when no layer claims it.</param>
    /// <param name="File">The absolute file path of the record declaration.</param>
    /// <param name="Line">The 1-based line of the record name.</param>
    private sealed record StateRecordFact(string Name, string? ParentName, bool Sealed, List<string> Bases, string? Layer, string File, int Line);
}

}

#pragma warning disable SA1402 // The partial checker hook lives beside its check in this file.
namespace LiteSpec.Cli.Model
{

/// <summary>The aggregate state parity part of the checker.</summary>
static partial class Checker
{
    /// <summary>Runs the aggregate state parity check when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    static partial void RunAggregateStateParity(ProjectModel model, List<Finding> findings) =>
        LiteSpec.Cli.Model.Checks.Implementation.AggregateStateParityCheck.Run(model, findings);
}
}
#pragma warning restore SA1402
