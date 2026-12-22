using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS2085: anchored public Domain names repeat no concept word and carry no redundant reference suffix.</summary>
/// <follows>litespec/workspace/naming#use-architectural-suffixes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class DomainNamingConceptAnalyzer : LayerAnalyzer
{
    private static readonly string[] RedundantSuffixes = ["EvidenceReference", "IdentityReference", "BindingReference", "IdReference"];

    private static readonly ImmutableHashSet<string> RoleSuffixes =
        ImmutableHashSet.Create(StringComparer.Ordinal, "Event", "Exception", "State", "Transitions", "Id", "Service", "Repository");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2085);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
    }

    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not INamedTypeSymbol type
            || !scope.AppliesTo(type)
            || type.ContainingType is not null
            || type.DeclaredAccessibility != Accessibility.Public)
        {
            return;
        }

        var name = type.Name;
        foreach (var suffix in RedundantSuffixes)
        {
            if (name.EndsWith(suffix, StringComparison.Ordinal))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2085,
                    type.Locations[0],
                    name,
                    $"ends in redundant suffix '{suffix}'"));
                return;
            }
        }

        var stem = type.TypeKind == TypeKind.Interface && name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1])
            ? name.Substring(1)
            : name;
        var words = StripRoleSuffix(stem);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var word in words)
        {
            if (!seen.Add(word))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2085,
                    type.Locations[0],
                    name,
                    $"repeats concept word '{word}'"));
                return;
            }
        }
    }

    private static string[] StripRoleSuffix(string name)
    {
        var words = SplitWords(name);
        if (words.Length > 2 && words[words.Length - 1] == "Service" && words[words.Length - 2] == "Domain")
        {
            return words.Take(words.Length - 2).ToArray();
        }

        if (words.Length > 2 && words[words.Length - 1] == "Exception" && words[words.Length - 2] == "Domain")
        {
            return words.Take(words.Length - 2).ToArray();
        }

        if (words.Length > 1 && RoleSuffixes.Contains(words[words.Length - 1]))
        {
            return words.Take(words.Length - 1).ToArray();
        }

        return words;
    }

    private static string[] SplitWords(string name)
    {
        var words = new List<string>();
        var current = new StringBuilder();
        foreach (var ch in name)
        {
            if (char.IsUpper(ch) && current.Length > 0)
            {
                words.Add(current.ToString());
                current.Clear();
            }

            current.Append(ch);
        }

        if (current.Length > 0)
        {
            words.Add(current.ToString());
        }

        return words.ToArray();
    }
}
#pragma warning restore SA1600, SA1611, SA1615
