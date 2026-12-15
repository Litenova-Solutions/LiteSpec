using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Text.RegularExpressions;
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
///     Adds the phase comments LS4010 reports as missing, in phase order:
///     Arrange before the first statement, Act before the Assert comment or
///     after the Arrange comment, and Assert before the closing brace. A
///     test whose phase comments stand out of order gets the three comments
///     rewritten in order before the first statement. Fix All applies the
///     fix to every reported test in scope.
/// </summary>
/// <follows>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</follows>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddArrangeActAssertCommentsCodeFixProvider))]
[Shared]
public sealed class AddArrangeActAssertCommentsCodeFixProvider : CodeFixProvider
{
    /// <summary>Matches one phase comment, such as // Arrange, // Act, or // Assert, alone or followed by a colon or a dash.</summary>
    private static readonly Regex PhaseComment = new(
        @"^//\s*(Arrange|Act|Assert)(?:\s*$|\s*[:\-])",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <inheritdoc />
    public sealed override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create("LS4010");

    /// <inheritdoc />
    public sealed override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics[0];
        var title = await TitleAsync(context.Document, diagnostic, context.CancellationToken).ConfigureAwait(false);

        if (title is null)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                title,
                createChangedSolution: token => FixAsync(context.Document, diagnostic, token),
                equivalenceKey: "AddArrangeActAssertComments"),
            diagnostic);
    }

    /// <summary>The title of the fix for one diagnostic, or null when no fix applies.</summary>
    /// <param name="document">The document holding the diagnostic.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>The action title, or null when the provider offers no fix.</returns>
    private static async Task<string?> TitleAsync(Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);

        if (root is null || text is null || PlanOf(root, text, diagnostic) is not { } plan)
        {
            return null;
        }

        return plan.Missing.Count > 0 ? "Add missing phase comments" : "Put phase comments in order";
    }

    /// <summary>Returns the solution with the phase comments added or put in order.</summary>
    /// <param name="document">The document that holds the element being fixed.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>A task whose result is the solution.</returns>
    private static async Task<Solution> FixAsync(
        Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);

        if (root is null || text is null || PlanOf(root, text, diagnostic) is not { } plan)
        {
            return document.Project.Solution;
        }

        return document.WithText(text.WithChanges(plan.Changes)).Project.Solution;
    }

    /// <summary>The text changes that add or reorder the phase comments, or null.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="text">The document text under inspection.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The plan, or null when the span names no test body to fix.</returns>
    private static Plan? PlanOf(SyntaxNode root, SourceText text, Diagnostic diagnostic)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not MethodDeclarationSyntax method
            || method.Body is null)
        {
            return null;
        }

        var body = method.Body;
        var comments = PhaseCommentsOf(body);
        var present = new bool[3];
        var highest = -1;
        var outOfOrder = false;
        foreach (var comment in comments)
        {
            present[comment.Phase] = true;
            if (comment.Phase < highest)
            {
                outOfOrder = true;
            }

            if (comment.Phase > highest)
            {
                highest = comment.Phase;
            }
        }

        var missing = new List<int>();
        for (var phase = 0; phase < 3; phase++)
        {
            if (!present[phase])
            {
                missing.Add(phase);
            }
        }

        if (missing.Count == 0 && !outOfOrder)
        {
            return null;
        }

        var first = body.Statements.FirstOrDefault();
        if (first is null && missing.Count > 0 && !missing.Contains(2))
        {
            return null;
        }

        var indent = first is null
            ? IndentOf(text, method) + "    "
            : IndentOf(text, first);
        var changes = new List<TextChange>();

        if (missing.Count == 0)
        {
            foreach (var comment in comments)
            {
                changes.Add(RemovalOf(text, comment.Span));
            }

            if (first is null)
            {
                return null;
            }

            changes.Add(new TextChange(
                new TextSpan(first.SpanStart, 0),
                "// Arrange\n" + indent + "// Act\n" + indent + "// Assert\n" + indent));
            return new Plan(missing, changes);
        }

        var atBodyStart = string.Empty;
        if (missing.Contains(0))
        {
            atBodyStart += "// Arrange\n" + indent;
        }

        if (missing.Contains(1))
        {
            var assert = comments.FirstOrDefault(comment => comment.Phase == 2);
            var arrange = comments.FirstOrDefault(comment => comment.Phase == 0);
            if (assert is not null)
            {
                changes.Add(new TextChange(
                    new TextSpan(assert.Span.Start, 0),
                    "// Act\n" + IndentOf(text, assert.Span.Start)));
            }
            else if (arrange is not null)
            {
                var arrangeLine = text.Lines.GetLineFromPosition(arrange.Span.Start);
                changes.Add(new TextChange(
                    new TextSpan(arrangeLine.End, 0),
                    "\n" + IndentOf(text, arrange.Span.Start) + "// Act"));
            }
            else
            {
                atBodyStart += "// Act\n" + indent;
            }
        }

        if (atBodyStart.Length > 0 && first is not null)
        {
            changes.Add(new TextChange(new TextSpan(BodyStartOf(text, body, first, comments), 0), atBodyStart));
        }

        if (missing.Contains(2))
        {
            var braceIndent = IndentOf(text, body.CloseBraceToken.SpanStart);
            var relative = indent.StartsWith(braceIndent, StringComparison.Ordinal)
                ? indent.Substring(braceIndent.Length)
                : "    ";
            changes.Add(new TextChange(
                new TextSpan(body.CloseBraceToken.SpanStart, 0),
                relative + "// Assert\n" + braceIndent));
        }

        return changes.Count == 0 ? null : new Plan(missing, changes);
    }

    /// <summary>
    ///     The position where a comment added at the body start stands: before
    ///     the first phase comment in the gap before the first statement when
    ///     one stands there, else at the first statement line indent.
    /// </summary>
    /// <param name="text">The document text under inspection.</param>
    /// <param name="body">The test method body under inspection.</param>
    /// <param name="first">The first statement of the body.</param>
    /// <param name="comments">The phase comments the body already carries.</param>
    /// <returns>The insert position.</returns>
    private static int BodyStartOf(SourceText text, BlockSyntax body, StatementSyntax first, List<FoundPhaseComment> comments)
    {
        var anchor = -1;
        foreach (var comment in comments)
        {
            if (comment.Span.Start >= body.OpenBraceToken.Span.End
                && comment.Span.End <= first.SpanStart
                && (anchor < 0 || comment.Span.Start < anchor))
            {
                anchor = comment.Span.Start;
            }
        }

        if (anchor >= 0)
        {
            return anchor;
        }

        var line = text.Lines.GetLineFromPosition(first.SpanStart);
        return line.Start + IndentOf(text, first.SpanStart).Length;
    }

    /// <summary>The phase comments in a test body, in source order, outside local functions.</summary>
    /// <param name="body">The test method body under inspection.</param>
    /// <returns>The phase comments with their phase indexes.</returns>
    private static List<FoundPhaseComment> PhaseCommentsOf(BlockSyntax body)
    {
        var localSpans = new List<(int Start, int End)>();
        foreach (var local in body.DescendantNodes().OfType<LocalFunctionStatementSyntax>())
        {
            localSpans.Add((local.SpanStart, local.Span.End));
        }

        var comments = new List<FoundPhaseComment>();
        foreach (var trivia in body.DescendantTrivia())
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
            {
                continue;
            }

            var inside = false;
            foreach (var (start, end) in localSpans)
            {
                if (trivia.SpanStart >= start && trivia.Span.End <= end)
                {
                    inside = true;
                    break;
                }
            }

            if (inside)
            {
                continue;
            }

            var match = PhaseComment.Match(trivia.ToString().Trim());
            if (!match.Success)
            {
                continue;
            }

            var phase = match.Groups[1].Value == "Arrange" ? 0 : match.Groups[1].Value == "Act" ? 1 : 2;
            comments.Add(new FoundPhaseComment(phase, trivia.Span));
        }

        return comments;
    }

    /// <summary>The removal that takes one phase comment out, its whole line when it stands alone.</summary>
    /// <param name="text">The document text under inspection.</param>
    /// <param name="span">The comment span under inspection.</param>
    /// <returns>The removal change.</returns>
    private static TextChange RemovalOf(SourceText text, TextSpan span)
    {
        var line = text.Lines.GetLineFromPosition(span.Start);
        var before = text.GetSubText(new TextSpan(line.Start, span.Start - line.Start)).ToString();
        var after = text.GetSubText(new TextSpan(span.End, line.End - span.End)).ToString();

        if (IsBlank(before) && IsBlank(after))
        {
            var end = line.End;
            if (end < text.Length && text[end] == '\r')
            {
                end++;
            }

            if (end < text.Length && text[end] == '\n')
            {
                end++;
            }

            return new TextChange(new TextSpan(line.Start, end - line.Start), string.Empty);
        }

        return new TextChange(span, string.Empty);
    }

    /// <summary>The whitespace that opens the line holding a node.</summary>
    /// <param name="text">The document text under inspection.</param>
    /// <param name="node">The node under inspection.</param>
    /// <returns>The indent text.</returns>
    private static string IndentOf(SourceText text, SyntaxNode node) => IndentOf(text, node.SpanStart);

    /// <summary>The whitespace that opens the line holding a position.</summary>
    /// <param name="text">The document text under inspection.</param>
    /// <param name="position">The position under inspection.</param>
    /// <returns>The indent text.</returns>
    private static string IndentOf(SourceText text, int position)
    {
        var line = text.Lines.GetLineFromPosition(position);
        var indent = string.Empty;
        for (var at = line.Start; at < position; at++)
        {
            var character = text[at];
            if (character != ' ' && character != '\t')
            {
                break;
            }

            indent += character;
        }

        return indent;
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

    /// <summary>What one fix changes: the missing phases, and the text changes that add or reorder the comments.</summary>
    private sealed class Plan
    {
        /// <summary>Initializes a new instance of the <see cref="Plan"/> class.</summary>
        /// <param name="missing">The phase indexes the test omits, in phase order.</param>
        /// <param name="changes">The text changes applying the fix.</param>
        public Plan(List<int> missing, List<TextChange> changes)
        {
            Missing = missing;
            Changes = changes;
        }

        /// <summary>Gets the phase indexes the test omits, in phase order.</summary>
        public List<int> Missing { get; }

        /// <summary>Gets the text changes applying the fix.</summary>
        public List<TextChange> Changes { get; }
    }

    /// <summary>One phase comment found in a test body.</summary>
    private sealed class FoundPhaseComment
    {
        /// <summary>Initializes a new instance of the <see cref="FoundPhaseComment"/> class.</summary>
        /// <param name="phase">The phase index: 0 Arrange, 1 Act, 2 Assert.</param>
        /// <param name="span">The comment span.</param>
        public FoundPhaseComment(int phase, TextSpan span)
        {
            Phase = phase;
            Span = span;
        }

        /// <summary>Gets the phase index: 0 Arrange, 1 Act, 2 Assert.</summary>
        public int Phase { get; }

        /// <summary>Gets the comment span.</summary>
        public TextSpan Span { get; }
    }
}
