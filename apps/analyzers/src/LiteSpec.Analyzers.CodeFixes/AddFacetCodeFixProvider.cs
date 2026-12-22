using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using LiteSpec.Analyzers.Rules.Traceability;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Analyzers.CodeFixes;

/// <summary>
///     Corrects the mark facet LS5016 reports: appends the facet the diagnostic names to a
///     bare supporting mark, replaces a wrong or malformed facet with it, or strips the facet
///     from a primary mark that must carry none. On a <c>proves</c> mark it strips a proof
///     plane outside the closed plane vocabulary, since a bare proves mark carries no plane.
///     The edit replaces only the identifier text, so it serves a documentation tag and an
///     attribute alike. Fix All corrects every reported mark in scope.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddFacetCodeFixProvider))]
[Shared]
public sealed class AddFacetCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public sealed override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create("LS5016");

    /// <inheritdoc />
    public sealed override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics[0];

        if (!diagnostic.Properties.TryGetValue(MarkFacetAnalyzer.ExpectedFacetProperty, out var expected)
            || expected is null)
        {
            return;
        }

        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);

        if (root is null
            || TraceabilityFix.FindMember(root, diagnostic.Location.SourceSpan) is not MemberDeclarationSyntax member
            || MarkAt(member, diagnostic.Location.SourceSpan) is not Mark mark
            || CorrectedRawId(mark, expected) == mark.RawId)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                TitleOf(mark, expected),
                createChangedSolution: token => CorrectAsync(context.Document, diagnostic, expected, token),
                equivalenceKey: "AddFacet"),
            diagnostic);
    }

    /// <summary>Corrects the solution.</summary>
    /// <param name="document">The document that holds the element being fixed.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="expected">The facet the mark must carry, or empty when it must carry none.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>A task whose result is the solution.</returns>
    private static async Task<Solution> CorrectAsync(
        Document document, Diagnostic diagnostic, string expected, System.Threading.CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);
        var span = diagnostic.Location.SourceSpan;

        if (root is null
            || text is null
            || TraceabilityFix.FindMember(root, span) is not MemberDeclarationSyntax member
            || MarkAt(member, span) is not Mark mark)
        {
            return document.Project.Solution;
        }

        return document.WithText(MarkEdits.ReplaceMarkSpan(text, span, CorrectedRawId(mark, expected)))
            .Project.Solution;
    }

    /// <summary>The mark holding the diagnostic span, or null.</summary>
    /// <param name="member">The member declaration under inspection.</param>
    /// <param name="span">The source span the diagnostic covers.</param>
    /// <returns>The at, or null when none applies.</returns>
    private static Mark? MarkAt(MemberDeclarationSyntax member, Microsoft.CodeAnalysis.Text.TextSpan span)
    {
        foreach (var mark in MarkReader.Read(member))
        {
            if (mark.Span == span)
            {
                return mark;
            }
        }

        return null;
    }

    /// <summary>The identifier as written after the fix: the bare record identifier with the expected facet, or bare alone.</summary>
    /// <param name="mark">The mark read from the element.</param>
    /// <param name="expected">The facet the mark must carry, or empty when it must carry none.</param>
    /// <returns>The corrected identifier, facet included.</returns>
    private static string CorrectedRawId(Mark mark, string expected)
    {
        var hash = mark.RawId.IndexOf('#');
        var bare = hash < 0 ? mark.RawId : mark.RawId.Substring(0, hash);

        return expected.Length == 0 ? bare : bare + "#" + expected;
    }

    /// <summary>The fix title for the correction the mark needs.</summary>
    /// <param name="mark">The mark read from the element.</param>
    /// <param name="expected">The facet the mark must carry, or empty when it must carry none.</param>
    /// <returns>The fix title.</returns>
    private static string TitleOf(Mark mark, string expected)
    {
        if (mark.Verb == MarkVerb.Proves)
        {
            return expected.Length == 0
                ? "Remove plane from mark"
                : "Correct mark plane to '#" + expected + "'";
        }

        if (expected.Length == 0)
        {
            return "Remove facet from mark";
        }

        return mark.Facet is null && !mark.HasMalformedFacet
            ? "Add facet '#" + expected + "' to mark"
            : "Correct mark facet to '#" + expected + "'";
    }
}
