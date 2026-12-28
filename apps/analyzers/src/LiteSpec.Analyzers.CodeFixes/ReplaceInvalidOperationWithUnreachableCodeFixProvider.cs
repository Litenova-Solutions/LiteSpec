using System;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.CodeFixes;

/// <summary>
///     Fixes LS2076 when an Application handler or mapping throws <c>InvalidOperationException</c>
///     by replacing it with <c>UnreachableException</c> and adding <c>using System.Diagnostics;</c>
///     when absent.
/// </summary>
/// <follows>litespec/core/backend-application#build-collaborators-through-the-container</follows>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ReplaceInvalidOperationWithUnreachableCodeFixProvider))]
[Shared]
public sealed class ReplaceInvalidOperationWithUnreachableCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public sealed override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create("LS2076");

    /// <inheritdoc />
    public sealed override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics[0];
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || FindInvalidOperationCreation(root, diagnostic.Location.SourceSpan) is null)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                "Replace InvalidOperationException with UnreachableException",
                createChangedDocument: token => FixAsync(context.Document, diagnostic, token),
                equivalenceKey: "ReplaceInvalidOperationWithUnreachable"),
            diagnostic);
    }

    /// <summary>Replaces <c>InvalidOperationException</c> with <c>UnreachableException</c> in the target document.</summary>
    /// <param name="document">The document containing the diagnostic.</param>
    /// <param name="diagnostic">The LS2076 diagnostic to fix.</param>
    /// <param name="token">Cancellation token.</param>
    /// <returns>The updated document.</returns>
    private static async Task<Document> FixAsync(Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);
        if (root is not CompilationUnitSyntax unit
            || text is null
            || FindInvalidOperationCreation(unit, diagnostic.Location.SourceSpan) is not ObjectCreationExpressionSyntax creation)
        {
            return document;
        }

        var changes = ImmutableArray.CreateBuilder<TextChange>();
        var typeText = creation.Type.ToString();
        var replacement = typeText.StartsWith("System.", StringComparison.Ordinal)
            ? "System.Diagnostics.UnreachableException"
            : "UnreachableException";
        changes.Add(new TextChange(creation.Type.Span, replacement));

        var hasDiagnosticsUsing = unit.Usings.Any(u =>
            string.Equals(u.Name?.ToString(), "System.Diagnostics", StringComparison.Ordinal));
        if (!hasDiagnosticsUsing && replacement == "UnreachableException")
        {
            var insertAt = unit.Usings.Count > 0 ? unit.Usings[0].SpanStart : 0;
            changes.Add(new TextChange(new TextSpan(insertAt, 0), "using System.Diagnostics;" + Environment.NewLine));
        }

        return document.WithText(text.WithChanges(changes.ToImmutable()));
    }

    /// <summary>Locates the <c>new InvalidOperationException(...)</c> creation expression covered by <paramref name="span" />.</summary>
    /// <param name="root">The syntax tree root.</param>
    /// <param name="span">The diagnostic source span.</param>
    /// <returns>The matching object creation syntax, or null when the diagnostic is not an <c>InvalidOperationException</c> throw.</returns>
    private static ObjectCreationExpressionSyntax? FindInvalidOperationCreation(SyntaxNode root, TextSpan span)
    {
        var node = root.FindNode(span, getInnermostNodeForTie: true);
        var creation = node.AncestorsAndSelf().OfType<ObjectCreationExpressionSyntax>().FirstOrDefault()
            ?? node.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().FirstOrDefault();
        if (creation is null)
        {
            return null;
        }

        var typeName = creation.Type.ToString();
        return typeName.Equals("InvalidOperationException", StringComparison.Ordinal)
            || typeName.EndsWith(".InvalidOperationException", StringComparison.Ordinal)
            ? creation
            : null;
    }
}
