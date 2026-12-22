using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Review;

/// <summary>The flat nullable state bag signal: a type states its required values plainly and groups the optional ones instead of carrying a flat bag of maybes.</summary>
/// <follows>litespec/packs/dotnet/naming#keep-implementation-style-consistent</follows>
internal static class FlatNullableChecks
{
    /// <summary>
    ///     The most flat nullable properties one type declares: a type past four nullable
    ///     properties carries a state bag whose optional values belong in one optional record or
    ///     a closed union. Only properties declared directly on the type count; inherited and
    ///     nested properties keep their own home, and record positional parameters are governed
    ///     by the parameter budget instead.
    /// </summary>
    internal const int MaxNullableProperties = 4;

    /// <summary>The source count past which the tree walk runs in parallel; at or below it the walk stays sequential.</summary>
    private const int ParallelThreshold = 16;

    /// <summary>Reports each class or record declaring more than the flat nullable budget, in file order.</summary>
    /// <param name="model">The loaded project model that holds the consumer configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers("flat-state-wide", model.Config.Extensions))
        {
            return;
        }

        var trees = ReviewSources.Trees(model);

        if (trees.Count <= ParallelThreshold)
        {
            foreach (var source in trees)
            {
                CheckSource(source, findings);
            }

            return;
        }

        // Each source is judged into its own list in parallel, and the lists join in
        // source order, so the findings match the sequential walk exactly.
        var slots = new List<Finding>[trees.Count];

        Parallel.ForEach(
            Enumerable.Range(0, trees.Count),
            index =>
            {
                var local = new List<Finding>();
                CheckSource(trees[index], local);
                slots[index] = local;
            });

        foreach (var slot in slots)
        {
            findings.AddRange(slot);
        }
    }

    /// <summary>Reports each class or record in one source file declaring more than the flat nullable budget.</summary>
    /// <param name="source">The file with its parsed tree.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSource(ReviewSources.ReviewSource source, List<Finding> findings)
    {
        foreach (var declared in source.Tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declared is InterfaceDeclarationSyntax)
            {
                continue;
            }

            if (GeneratedCode.HasGeneratedCodeAttribute(declared) || GeneratedCode.IsMigration(declared))
            {
                continue;
            }

            var count = declared.Members.OfType<PropertyDeclarationSyntax>().Count(IsNullableProperty);

            if (count <= MaxNullableProperties)
            {
                continue;
            }

            var name = declared.Identifier.ValueText;

            findings.Add(new Finding(
                "flat-state-wide",
                $"Type '{name}' declares {count} flat nullable properties; group the optional values into one optional record or a closed union so the type keeps {MaxNullableProperties} or fewer.",
                source.File,
                source.Tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1,
                null));
        }
    }

    /// <summary>Whether the property carries a nullable type: a suffixed maybe or a Nullable of one value.</summary>
    /// <param name="property">The property declaration.</param>
    /// <returns>True when the property type is nullable.</returns>
    private static bool IsNullableProperty(PropertyDeclarationSyntax property) =>
        property.Type is NullableTypeSyntax
        || (property.Type is GenericNameSyntax generic && IsNullableOf(generic))
        || (property.Type is QualifiedNameSyntax qualified && qualified.Right is GenericNameSyntax right && IsNullableOf(right));

    /// <summary>Whether the generic name states a Nullable of one value.</summary>
    /// <param name="generic">The generic type name.</param>
    /// <returns>True when the name is Nullable with one type argument.</returns>
    private static bool IsNullableOf(GenericNameSyntax generic) =>
        generic.Identifier.ValueText.Equals("Nullable", StringComparison.Ordinal)
        && generic.TypeArgumentList.Arguments.Count == 1;
}
