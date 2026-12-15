using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.CodeFixes;

/// <summary>
///     Removes the SaveChanges statement LS2062 reports: a handler or
///     repository stages its changes and the command pipeline post-handler
///     commits once. The fix removes the whole statement line when the
///     statement stands alone on it. Fix All removes every reported direct
///     commit in scope.
/// </summary>
/// <follows>litespec/core/backend-persistence#commit-each-command-pipeline-once</follows>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RemoveDirectCommitCodeFixProvider))]
[Shared]
public sealed class RemoveDirectCommitCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public sealed override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create("LS2062");

    /// <inheritdoc />
    public sealed override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics[0];
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);

        if (root is null || StatementAt(root, diagnostic.Location.SourceSpan) is null)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                "Remove direct commit",
                createChangedSolution: token => FixAsync(context.Document, diagnostic, token),
                equivalenceKey: "RemoveDirectCommit"),
            diagnostic);
    }

    /// <summary>Returns the solution with the direct commit statement removed.</summary>
    /// <param name="document">The document that holds the element being fixed.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>A task whose result is the solution.</returns>
    private static async Task<Solution> FixAsync(
        Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);

        if (root is null || text is null || StatementAt(root, diagnostic.Location.SourceSpan) is not { } statement)
        {
            return document.Project.Solution;
        }

        var change = RemovalOf(text, statement);
        return document.WithText(text.WithChanges(change)).Project.Solution;
    }

    /// <summary>The statement the diagnostic covers, when the commit stands as its own statement.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="span">The source span the diagnostic covers.</param>
    /// <returns>The statement, or null when the commit is a return or assigned value.</returns>
    private static ExpressionStatementSyntax? StatementAt(SyntaxNode root, TextSpan span)
    {
        var node = root.FindNode(span, getInnermostNodeForTie: true);
        return node.FirstAncestorOrSelf<ExpressionStatementSyntax>();
    }

    /// <summary>The removal that takes the statement out without leaving its line behind.</summary>
    /// <param name="text">The document text under inspection.</param>
    /// <param name="statement">The statement to remove.</param>
    /// <returns>The text change that removes it.</returns>
    private static TextChange RemovalOf(SourceText text, ExpressionStatementSyntax statement)
    {
        var firstLine = text.Lines.GetLineFromPosition(statement.SpanStart);
        var lastLine = text.Lines.GetLineFromPosition(statement.Span.End - 1);
        var prefix = text.GetSubText(new TextSpan(firstLine.Start, statement.SpanStart - firstLine.Start)).ToString();
        var suffix = text.GetSubText(new TextSpan(statement.Span.End, lastLine.End - statement.Span.End)).ToString();

        if (IsBlank(prefix) && IsBlank(suffix))
        {
            var end = lastLine.End;
            if (end < text.Length && text[end] == '\r')
            {
                end++;
            }

            if (end < text.Length && text[end] == '\n')
            {
                end++;
            }

            return new TextChange(new TextSpan(firstLine.Start, end - firstLine.Start), string.Empty);
        }

        var trailing = suffix.Length - suffix.TrimStart(' ', '\t').Length;
        return new TextChange(
            new TextSpan(statement.SpanStart, statement.Span.Length + trailing),
            string.Empty);
    }

    /// <summary>Returns true when the text holds only spaces and tabs; otherwise false.</summary>
    /// <param name="text">The text under inspection.</param>
    /// <returns>True when every character is a space or a tab; otherwise false.</returns>
    private static bool IsBlank(string text)
    {
        foreach (var character in text)
        {
            if (character != ' ' && character != '\t')
            {
                return false;
            }
        }

        return true;
    }
}
