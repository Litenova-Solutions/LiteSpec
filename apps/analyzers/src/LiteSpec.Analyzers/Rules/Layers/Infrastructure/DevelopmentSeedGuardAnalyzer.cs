using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2069: a type carrying a seeds mark compiles only inside a build that defines DEBUG, so development seed code cannot ship in release binaries.</summary>
/// <follows>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DevelopmentSeedGuardAnalyzer : LayerAnalyzer
{
    /// <summary>The compilation symbol every Debug build defines.</summary>
    private const string DebugSymbol = "DEBUG";

    /// <summary>Matches one seeds tag, reading its entries, or none for a self-closing tag.</summary>
    private static readonly Regex SeedsTag = new(
        @"<seeds\b[^>]*?(?:/>|>(?<entries>[\s\S]*?)</seeds\s*>)",
        RegexOptions.Compiled);

    /// <summary>Matches the comment marker at the start of each documentation line.</summary>
    private static readonly Regex DocumentationMarker = new(
        @"^[ \t]*///",
        RegexOptions.Multiline | RegexOptions.Compiled);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2069);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer != ArchitectureLayer.None;

    /// <summary>
    ///     Registers the analysis actions for the development seed guard analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Reports a seed type whose declarations compile without DEBUG.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;

        if (type.IsImplicitlyDeclared || type.TypeKind is not (TypeKind.Class or TypeKind.Struct or TypeKind.Interface))
        {
            return;
        }

        if (!scope.AppliesTo(type))
        {
            return;
        }

        var tagged = false;
        var withoutDebug = false;

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(context.CancellationToken) is not TypeDeclarationSyntax part)
            {
                continue;
            }

            if (CarriesSeedsMark(part))
            {
                tagged = true;
                withoutDebug |= !DefinesDebug(part.SyntaxTree);
            }
        }

        if (tagged && withoutDebug)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2069, type.Locations[0], type.Name));
        }
    }

    /// <summary>Returns true when one declaration carries a seeds mark, as a documentation tag the mark reader reads, a Seeds attribute, or a seeds tag in plain comment text; otherwise false.</summary>
    /// <param name="part">One declaration of the type.</param>
    /// <returns>True when a seeds mark stands on the declaration.</returns>
    private static bool CarriesSeedsMark(TypeDeclarationSyntax part) =>
        MarkReader.Read(part).Any(mark => mark.Verb == MarkVerb.Seeds)
        || part.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => IsSeedsAttribute(attribute.Name))
        || CarriesSeedsTag(part);

    /// <summary>Returns true when the attribute name is the generated Seeds mark name: unqualified, or qualified with LiteSpec or global::LiteSpec, with or without the Attribute suffix; otherwise false.</summary>
    /// <param name="name">The attribute name as written.</param>
    /// <returns>True when the attribute writes the Seeds mark.</returns>
    private static bool IsSeedsAttribute(NameSyntax name)
    {
        string? simple;
        switch (name)
        {
            case IdentifierNameSyntax identifier:
                simple = identifier.Identifier.ValueText;
                break;
            case QualifiedNameSyntax qualified when qualified.Left.ToString() is "LiteSpec" or "global::LiteSpec":
                simple = qualified.Right.Identifier.ValueText;
                break;
            default:
                return false;
        }

        const string suffix = "Attribute";
        var bare = simple.Length > suffix.Length && simple.EndsWith(suffix, StringComparison.Ordinal)
            ? simple.Substring(0, simple.Length - suffix.Length)
            : simple;
        return bare.Equals("Seeds", StringComparison.Ordinal);
    }

    /// <summary>Returns true when one declaration carries a seeds tag in its documentation comment text.</summary>
    /// <param name="part">One declaration of the type.</param>
    /// <returns>True when a seeds tag stands on the declaration.</returns>
    private static bool CarriesSeedsTag(TypeDeclarationSyntax part)
    {
        var documentation = new StringBuilder();

        foreach (var trivia in part.GetLeadingTrivia())
        {
            if (IsDocumentation(trivia))
            {
                documentation.Append(trivia.ToFullString()).Append('\n');
            }
        }

        var text = DocumentationMarker.Replace(documentation.ToString(), string.Empty);
        return SeedsTag.IsMatch(text);
    }

    /// <summary>Returns true when the trivia is an XML documentation comment, parsed or as plain text.</summary>
    /// <param name="trivia">The trivia under inspection.</param>
    /// <returns>True when the trivia is a documentation comment; otherwise false.</returns>
    private static bool IsDocumentation(SyntaxTrivia trivia)
    {
        if (trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
        {
            return true;
        }

        // Without a documentation file the compiler parses "///" as an ordinary single-line comment.
        if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
        {
            return false;
        }

        var text = trivia.ToString();
        return text.StartsWith("///", StringComparison.Ordinal) && !text.StartsWith("////", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the tree's parse options define DEBUG, which the compiler uses for the build's #if blocks.</summary>
    /// <param name="tree">The syntax tree of one declaration.</param>
    /// <returns>True when the tree defines DEBUG; otherwise false.</returns>
    private static bool DefinesDebug(SyntaxTree tree) =>
        tree.Options is CSharpParseOptions options
        && options.PreprocessorSymbolNames.Any(symbol => symbol == DebugSymbol);
}
