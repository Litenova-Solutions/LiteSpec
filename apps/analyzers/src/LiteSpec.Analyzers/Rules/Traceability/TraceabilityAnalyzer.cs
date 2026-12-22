using System;
using System.Collections.Generic;
using System.Threading;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Analyzers.Records;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Rules.Traceability;

/// <summary>
///     The base of every traceability rule: loads the consumer's records once per
///     compilation, stays silent without them, and hands the rule its context
///     with the record layers the project claims. The layer base gates the
///     rule by that level before this base loads any record. A compilation whose
///     source holds no mark tag or mark attribute registers nothing, before any
///     record file is read: every traceability rule reports only on marks.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
/// <follows>litespec/core/scope#claim-the-record-layers-the-project-uses</follows>
public abstract class TraceabilityAnalyzer : LayerAnalyzer
{
    /// <summary>Loads the records for the compilation and hands the rule its traceability context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected sealed override void Register(CompilationStartAnalysisContext context)
    {
        if (TraceabilityContext.TryGet(context.Compilation, out var cached) && cached is not null)
        {
            RegisterTraceability(context, cached);
            return;
        }

        if (!CompilationHasMarks(context.Compilation, context.CancellationToken))
        {
            return;
        }

        var records = CompilationRecords.Load(context.Options, context.CancellationToken);

        if (records is null)
        {
            return;
        }

        var state = TraceabilityContext.GetOrCreate(
            context.Compilation,
            ClaimGate.Declared(context.Options),
            records);

        RegisterTraceability(context, state);
    }

    /// <summary>Registers the rule's actions for one compilation with records.</summary>
    /// <param name="context">The compilation start context.</param>
    /// <param name="state">The compilation's traceability context.</param>
    private protected abstract void RegisterTraceability(
        CompilationStartAnalysisContext context, TraceabilityContext state);

    /// <summary>Whether the compilation holds a mark tag or mark attribute in any source text.</summary>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="cancellationToken">The analysis cancellation token.</param>
    /// <returns>True when a source text holds a mark; otherwise false.</returns>
    private static bool CompilationHasMarks(Compilation compilation, CancellationToken cancellationToken)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!tree.TryGetText(out var text))
            {
                return true;
            }

            if (TextHasMark(text))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the source text holds a mark tag or mark attribute.</summary>
    /// <param name="text">The source text to scan.</param>
    /// <returns>True when the text holds a mark; otherwise false.</returns>
    private static bool TextHasMark(SourceText text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            var current = text[index];

            if (current == '<'
                ? IsMarkTag(text, index + 1)
                : current is 'I' or 'P' or 'F' && IsMarkAttribute(text, index))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a mark tag name starts at the offset: implements, proves, follows or seeds.</summary>
    /// <param name="text">The source text to scan.</param>
    /// <param name="offset">The offset just past the opening angle bracket.</param>
    /// <returns>True when a mark tag name starts at the offset.</returns>
    private static bool IsMarkTag(SourceText text, int offset) =>
        MatchesAt(text, offset, "implements")
        || MatchesAt(text, offset, "proves")
        || MatchesAt(text, offset, "follows")
        || MatchesAt(text, offset, "seeds");

    /// <summary>Whether a mark attribute name starts at the offset: Implements, Proves or Follows.</summary>
    /// <param name="text">The source text to scan.</param>
    /// <param name="offset">The offset to test.</param>
    /// <returns>True when a mark attribute name starts at the offset.</returns>
    private static bool IsMarkAttribute(SourceText text, int offset) =>
        MatchesAt(text, offset, "Implements")
        || MatchesAt(text, offset, "Proves")
        || MatchesAt(text, offset, "Follows");

    /// <summary>Whether the value occurs in the source text at the offset.</summary>
    /// <param name="text">The source text to scan.</param>
    /// <param name="offset">The offset to test.</param>
    /// <param name="value">The value to match.</param>
    /// <returns>True when the value occurs at the offset.</returns>
    private static bool MatchesAt(SourceText text, int offset, string value)
    {
        if (offset < 0 || offset + value.Length > text.Length)
        {
            return false;
        }

        for (var index = 0; index < value.Length; index++)
        {
            if (text[offset + index] != value[index])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Every member declaration of the symbol in this compilation, for reading
    ///     its marks across partial parts.
    /// </summary>
    /// <param name="symbol">The type or method symbol.</param>
    /// <returns>The member declarations.</returns>
    protected static IReadOnlyList<MemberDeclarationSyntax> Declarations(ISymbol symbol)
    {
        var declarations = new List<MemberDeclarationSyntax>();

        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is MemberDeclarationSyntax member)
            {
                declarations.Add(member);
            }
        }

        return declarations;
    }

    /// <summary>Every mark on the symbol, across its partial parts, in source order.</summary>
    /// <param name="symbol">The type or method symbol.</param>
    /// <returns>The marks.</returns>
    protected static IReadOnlyList<Mark> MarksOf(ISymbol symbol)
    {
        var marks = new List<Mark>();

        foreach (var member in Declarations(symbol))
        {
            marks.AddRange(MarkReader.Read(member));
        }

        return marks;
    }

    /// <summary>
    ///     Whether the type is a hoisted payload or structural type: the same
    ///     name-and-folder test <see cref="KindReader" /> applies before it reads
    ///     a type as a technical class. A hoisted type is a
    ///     non-event payload or row type under <c>Events/</c>, a payload helper
    ///     under <c>States/</c>, a <c>*Transitions</c> or <c>*Data</c> type under
    ///     <c>Domain/</c>, or a type named <c>*Parsed</c>, <c>*EndpointContract</c>,
    ///     <c>*RefusalFields</c>, <c>*Permissions</c>, or <c>*RefusalCodes</c>.
    ///     Traceability rules read this sub-kind because a hoisted type takes
    ///     exactly one faceted mark, while a technical class takes one or more.
    /// </summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a hoisted payload or structural type; otherwise false.</returns>
    internal static bool IsHoistedOrStructural(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        return IsHoistedOrStructuralName(type.Name, SegmentsOf(type));
    }

    /// <summary>Shared name-and-folder test for hoisted payload and structural types.</summary>
    /// <param name="name">The simple type name.</param>
    /// <param name="segments">The file path or namespace segments.</param>
    /// <returns>True when the type is a hoisted payload or structural type; otherwise false.</returns>
    private static bool IsHoistedOrStructuralName(string name, IReadOnlyList<string> segments)
    {
        if (name.EndsWith("Parsed", StringComparison.Ordinal)
            || name.EndsWith("EndpointContract", StringComparison.Ordinal)
            || name.EndsWith("RefusalFields", StringComparison.Ordinal)
            || name.EndsWith("Permissions", StringComparison.Ordinal)
            || name.EndsWith("RefusalCodes", StringComparison.Ordinal))
        {
            return true;
        }

        if (HasSegment(segments, "Events")
            && !name.EndsWith("DomainEvent", StringComparison.Ordinal)
            && !name.EndsWith("ModuleEvent", StringComparison.Ordinal)
            && !name.EndsWith("IntegrationEvent", StringComparison.Ordinal))
        {
            return true;
        }

        if (HasSegment(segments, "States") && !name.EndsWith("State", StringComparison.Ordinal))
        {
            return true;
        }

        return HasSegment(segments, "Domain")
            && (name.EndsWith("Transitions", StringComparison.Ordinal)
                || name.EndsWith("Data", StringComparison.Ordinal));
    }

    /// <summary>The folder or namespace segments that place a type symbol, from its source path or its namespace.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>The segments in path order.</returns>
    private static IReadOnlyList<string> SegmentsOf(INamedTypeSymbol type)
    {
        var path = FilePathOf(type);
        if (!string.IsNullOrEmpty(path))
        {
            return path!.Replace('\\', '/').Split('/');
        }

        var chain = new List<string>();
        for (var space = type.ContainingNamespace; space is not null && !space.IsGlobalNamespace; space = space.ContainingNamespace)
        {
            chain.Add(space.Name);
        }

        chain.Reverse();
        return chain;
    }

    /// <summary>The source file path of a type symbol, or null when it has none.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>The file path, or null.</returns>
    private static string? FilePathOf(INamedTypeSymbol type)
    {
        foreach (var location in type.Locations)
        {
            if (location.SourceTree is { } tree && !string.IsNullOrEmpty(tree.FilePath))
            {
                return tree.FilePath;
            }
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath;
            if (!string.IsNullOrEmpty(path))
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>Whether the segments hold the folder name, compared case-insensitively.</summary>
    /// <param name="segments">The placement segments.</param>
    /// <param name="name">The folder name.</param>
    /// <returns>True when one segment matches; otherwise false.</returns>
    private static bool HasSegment(IReadOnlyList<string> segments, string name)
    {
        foreach (var segment in segments)
        {
            if (string.Equals(segment, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The location of one mark's identifier inside its declaration tree.</summary>
    /// <param name="member">The declaration carrying the mark.</param>
    /// <param name="mark">The mark.</param>
    /// <returns>The mark location.</returns>
    protected static Location MarkLocation(MemberDeclarationSyntax member, Mark mark) =>
        Location.Create(member.SyntaxTree, mark.Span);
}
