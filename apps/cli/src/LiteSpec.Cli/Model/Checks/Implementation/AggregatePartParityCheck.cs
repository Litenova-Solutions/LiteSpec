using System.Text.Json;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The aggregate part parity check: the parts an aggregate record declares in
///     <c>parts</c> match the types the Domain code implements for that aggregate, one
///     class in its <c>Entities/</c> folder per part with <c>identity: true</c> and one
///     record in its <c>Values/</c> folder per part without an identity, named for the
///     aggregate root and the part, with no part type left undocumented.
/// </summary>
/// <follows>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</follows>
internal static class AggregatePartParityCheck
{
    /// <summary>Reports aggregate-part-drift.</summary>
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
        var implementedByFolder = ImplementedPartsOf(model, roots);

        foreach (var aggregate in aggregates)
        {
            if (!roots.TryGetValue(aggregate.Id, out var root))
            {
                continue;
            }

            var declared = DeclaredParts(aggregate);
            var implemented = implementedByFolder.TryGetValue(root.Folder, out var found)
                ? found
                : [];

            var parts = new List<string>();

            foreach (var part in declared)
            {
                var kind = part.Identity ? "Entities" : "Values";
                var expected = root.Class + part.Pascal;

                if (!implemented.Any(done => done.Kind == kind && done.Name == expected))
                {
                    parts.Add(part.Identity
                        ? $"declares identity part '{part.Written}' but no '{expected}' class implements it in Entities/"
                        : $"declares part '{part.Written}' but no '{expected}' record implements it in Values/");
                }
            }

            foreach (var done in implemented)
            {
                if (done.Name == root.Class)
                {
                    continue;
                }

                var segment = done.Name.StartsWith(root.Class, StringComparison.Ordinal)
                    ? done.Name[root.Class.Length..]
                    : done.Name;
                var identity = done.Kind == "Entities";

                if (!declared.Any(part => part.Identity == identity && part.Pascal == segment))
                {
                    parts.Add(identity
                        ? $"type '{done.Name}' in Entities/ implements an identity part no declared part names"
                        : $"type '{done.Name}' in Values/ implements a part no declared part names");
                }
            }

            if (parts.Count == 0)
            {
                continue;
            }

            findings.Add(new Finding(
                "aggregate-part-drift",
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

    /// <summary>The parts an aggregate declares, each as written, in PascalCase, with its identity standing.</summary>
    /// <param name="aggregate">The aggregate record whose parts array is read.</param>
    /// <returns>Each declared part once, in declaration order.</returns>
    private static List<DeclaredPart> DeclaredParts(Record aggregate)
    {
        var declared = new List<DeclaredPart>();

        foreach (var entry in aggregate.Objects(RecordFields.Parts))
        {
            if (Str(entry, RecordFields.Name) is { Length: > 0 } written)
            {
                var identity = entry.ValueKind == JsonValueKind.Object
                    && entry.TryGetProperty(RecordFields.Identity, out var flag)
                    && flag.ValueKind == JsonValueKind.True;
                declared.Add(new DeclaredPart(written, Naming.Pascal(written), identity));
            }
        }

        return declared;
    }

    /// <summary>Every part type the Domain code implements in the Entities or Values folder of each aggregate root, by root folder.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <param name="roots">The aggregate roots whose folders bound the part types.</param>
    /// <returns>Each top-level part type with its folder kind, name, file and line, by root folder, in file order.</returns>
    private static Dictionary<string, List<ImplementedPart>> ImplementedPartsOf(
        ProjectModel model, Dictionary<string, RootFact> roots)
    {
        var byFolder = new Dictionary<string, List<ImplementedPart>>(StringComparer.Ordinal);
        var folders = new HashSet<string>(StringComparer.Ordinal);

        foreach (var root in roots.Values)
        {
            folders.Add(root.Folder);
        }

        if (folders.Count == 0)
        {
            return byFolder;
        }

        var config = model.Config;

        foreach (var source in ReviewSources.Trees(model))
        {
            if (SourceRoots.LayerOf(config, source.File) != "Domain")
            {
                continue;
            }

            List<TypeDeclarationSyntax>? topLevel = null;

            for (var folder = Path.GetDirectoryName(source.File);
                !string.IsNullOrEmpty(folder);
                folder = Path.GetDirectoryName(folder))
            {
                if (!folders.Contains(folder) || !SourceRoots.IsUnder(folder, source.File))
                {
                    continue;
                }

                var relative = PathText.Relative(folder, source.File).Split('/');
                var kind = relative.Length > 1 ? relative[0] : string.Empty;

                if (kind != "Entities" && kind != "Values")
                {
                    continue;
                }

                topLevel ??= TopLevelTypesOf(source.Tree);

                if (!byFolder.TryGetValue(folder, out var implemented))
                {
                    implemented = [];
                    byFolder[folder] = implemented;
                }

                foreach (var declared in topLevel)
                {
                    if (GeneratedCode.HasGeneratedCodeAttribute(declared)
                        || GeneratedCode.IsMigration(declared))
                    {
                        continue;
                    }

                    // An identity part is an Entities class and a value part is a Values
                    // record; an interface, struct or enum in either folder implements no part.
                    if (kind == "Entities" && declared is not ClassDeclarationSyntax
                        || kind == "Values" && declared is not RecordDeclarationSyntax)
                    {
                        continue;
                    }

                    var line = source.Tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
                    implemented.Add(new ImplementedPart(kind, declared.Identifier.ValueText, source.File, line));
                }
            }
        }

        return byFolder;
    }

    /// <summary>The top-level type declarations one tree holds, in document order.</summary>
    /// <param name="tree">The parsed backend tree to read.</param>
    /// <returns>Each top-level type declaration, in document order.</returns>
    private static List<TypeDeclarationSyntax> TopLevelTypesOf(SyntaxTree tree)
    {
        var types = new List<TypeDeclarationSyntax>();

        if (tree.GetRoot() is CompilationUnitSyntax root)
        {
            CollectTopLevelTypes(root.Members, types);
        }

        return types;
    }

    /// <summary>Adds the top-level type declarations among one member list, descending through namespaces.</summary>
    /// <param name="members">The members to read.</param>
    /// <param name="types">The type declarations collected so far.</param>
    private static void CollectTopLevelTypes(
        SyntaxList<MemberDeclarationSyntax> members, List<TypeDeclarationSyntax> types)
    {
        foreach (var member in members)
        {
            switch (member)
            {
                case BaseNamespaceDeclarationSyntax space:
                    CollectTopLevelTypes(space.Members, types);
                    break;
                case TypeDeclarationSyntax declared:
                    types.Add(declared);
                    break;
            }
        }
    }

    /// <summary>One aggregate root element: its class and the folder its file sits in.</summary>
    /// <param name="Class">The root type name, such as Loan.</param>
    /// <param name="Folder">The folder holding the root file.</param>
    private sealed record RootFact(string Class, string Folder);

    /// <summary>One declared aggregate part: its name as written, in PascalCase, and whether it carries its own identity.</summary>
    /// <param name="Written">The part name as the aggregate record writes it.</param>
    /// <param name="Pascal">The part name in PascalCase, as its type name carries it after the root name.</param>
    /// <param name="Identity">Whether the part carries its own identity, so its type is an Entities class.</param>
    private sealed record DeclaredPart(string Written, string Pascal, bool Identity);

    /// <summary>One part type found in Domain code.</summary>
    /// <param name="Kind">The folder holding the type: Entities or Values.</param>
    /// <param name="Name">The type name, such as LoanLedgerEntry.</param>
    /// <param name="File">The absolute file path of the type declaration.</param>
    /// <param name="Line">The 1-based line of the type name.</param>
    private sealed record ImplementedPart(string Kind, string Name, string File, int Line);
}
