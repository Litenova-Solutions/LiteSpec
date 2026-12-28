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
///     <c>parts</c> match the types the Domain code implements directly under the
///     aggregate folder or inside PascalCase concept folders (excluding universal
///     lifecycle folders such as <c>States/</c>, <c>Events/</c>, <c>Exceptions/</c>,
///     and <c>Policies/</c>).
/// </summary>
internal static class AggregatePartParityCheck
{
    /// <summary>Lifecycle and mechanical folders whose types are not aggregate data parts.</summary>
    private static readonly HashSet<string> NonPartFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "States",
        "Events",
        "Exceptions",
        "Policies",
        "Identifiers",
    };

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
            var expectedNames = new HashSet<string>(StringComparer.Ordinal);

            foreach (var part in declared)
            {
                var expected = ExpectedTypeName(root.Class, part.Pascal);
                expectedNames.Add(expected);

                var match = implemented.Any(done =>
                    string.Equals(done.Name, expected, StringComparison.Ordinal)
                    && (part.Identity ? done.IsEntity : !done.IsEntity));

                if (!match)
                {
                    parts.Add(part.Identity
                        ? $"declares identity part '{part.Written}' but no '{expected}' entity class implements it under '{Path.GetFileName(root.Folder)}/'"
                        : $"declares part '{part.Written}' but no '{expected}' value record implements it under '{Path.GetFileName(root.Folder)}/'");
                }
            }

            foreach (var done in implemented)
            {
                if (done.Name == root.Class || expectedNames.Contains(done.Name))
                {
                    continue;
                }

                // Concrete sealed cases of a polymorphic union whose base record is a declared part belong to that part.
                if (done.BaseTypeName is { Length: > 0 } baseName && expectedNames.Contains(baseName))
                {
                    continue;
                }

                parts.Add(done.IsEntity
                    ? $"type '{done.Name}' implements an identity part no declared part names"
                    : $"type '{done.Name}' implements a value part no declared part names");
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

    /// <summary>Computes the expected root-prefixed C# type name without duplicating the root prefix.</summary>
    /// <param name="rootClass">The aggregate root class name.</param>
    /// <param name="partPascal">The declared part name in PascalCase.</param>
    /// <returns>The expected C# type name.</returns>
    private static string ExpectedTypeName(string rootClass, string partPascal) =>
        partPascal.StartsWith(rootClass, StringComparison.Ordinal)
            ? partPascal
            : rootClass + partPascal;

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

    /// <summary>Every part type implemented inside each aggregate root folder or its PascalCase concept folders.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <param name="roots">The aggregate roots whose folders bound the part types.</param>
    /// <returns>Each top-level part type with its entity flag, name, base type name, file, and line, by root folder.</returns>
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
                if (relative.Length > 1 && NonPartFolders.Contains(relative[0]))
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

                    if (declared is not (ClassDeclarationSyntax or RecordDeclarationSyntax))
                    {
                        continue;
                    }

                    var isEntity = declared is ClassDeclarationSyntax;
                    var baseTypeName = declared.BaseList?.Types
                        .Select(static t => t.Type.ToString().Split('.').Last())
                        .FirstOrDefault(static name => !name.StartsWith('I') || (name.Length > 1 && !char.IsUpper(name[1])));

                    var line = source.Tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
                    implemented.Add(new ImplementedPart(isEntity, declared.Identifier.ValueText, baseTypeName, source.File, line));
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
    /// <param name="Class">The root type name, such as ExpenseClaim.</param>
    /// <param name="Folder">The folder holding the root file.</param>
    private sealed record RootFact(string Class, string Folder);

    /// <summary>One declared aggregate part: its name as written, in PascalCase, and whether it carries its own identity.</summary>
    /// <param name="Written">The part name as the aggregate record writes it.</param>
    /// <param name="Pascal">The part name in PascalCase.</param>
    /// <param name="Identity">Whether the part carries its own identity.</param>
    private sealed record DeclaredPart(string Written, string Pascal, bool Identity);

    /// <summary>One part type found in Domain code.</summary>
    /// <param name="IsEntity">Whether the type is a class implementing an identity part.</param>
    /// <param name="Name">The type name, such as ExpenseClaimTitle.</param>
    /// <param name="BaseTypeName">Optional base class or record name for polymorphic union cases.</param>
    /// <param name="File">The absolute file path of the type declaration.</param>
    /// <param name="Line">The 1-based line of the type name.</param>
    private sealed record ImplementedPart(bool IsEntity, string Name, string? BaseTypeName, string File, int Line);
}
