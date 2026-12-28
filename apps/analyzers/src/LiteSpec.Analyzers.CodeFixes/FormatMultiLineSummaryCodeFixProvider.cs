using System;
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
///     Fixes LS1011 on Domain types and members by expanding single-line <c>&lt;summary&gt;</c>
///     tags into clean multi-line XML doc summaries or inserting a multi-line summary scaffold
///     when documentation is absent.
/// </summary>
/// <follows>litespec/core/backend-domain#document-every-public-domain-contract</follows>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(FormatMultiLineSummaryCodeFixProvider))]
[Shared]
public sealed class FormatMultiLineSummaryCodeFixProvider : CodeFixProvider
{
    /// <summary>Matches a single-line XML summary comment line.</summary>
    private static readonly Regex SingleLineSummaryPattern = new(
        @"^([ \t]*)///[ \t]*<summary>(.+?)</summary>[ \t]*$",
        RegexOptions.Compiled | RegexOptions.Singleline);

    /// <inheritdoc />
    public sealed override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create("LS1011");

    /// <inheritdoc />
    public sealed override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics[0];
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || TraceabilityFix.FindMember(root, diagnostic.Location.SourceSpan) is null)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                "Format multi-line XML summary documentation",
                createChangedDocument: token => FixAsync(context.Document, diagnostic, token),
                equivalenceKey: "FormatMultiLineSummary"),
            diagnostic);
    }

    /// <summary>Reformats a single-line summary comment or inserts a multi-line summary scaffold.</summary>
    /// <param name="document">The document containing the diagnostic.</param>
    /// <param name="diagnostic">The LS1011 diagnostic to fix.</param>
    /// <param name="token">Cancellation token.</param>
    /// <returns>The updated document.</returns>
    private static async Task<Document> FixAsync(Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);
        if (root is null
            || text is null
            || TraceabilityFix.FindMember(root, diagnostic.Location.SourceSpan) is not MemberDeclarationSyntax member)
        {
            return document;
        }

        var leadingTrivia = member.GetLeadingTrivia();
        foreach (var trivia in leadingTrivia)
        {
            if (trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia))
            {
                var line = text.Lines.GetLineFromPosition(trivia.SpanStart);
                var raw = line.ToString();
                var match = SingleLineSummaryPattern.Match(raw);
                if (match.Success)
                {
                    var indent = match.Groups[1].Value;
                    var body = match.Groups[2].Value.Trim();
                    var formatted = indent + "/// <summary>" + Environment.NewLine
                        + indent + "///     " + body + Environment.NewLine
                        + indent + "/// </summary>";
                    return document.WithText(text.WithChanges(new TextChange(line.Span, formatted)));
                }
            }
        }

        var memberLine = text.Lines.GetLineFromPosition(member.SpanStart);
        var memberText = memberLine.ToString();
        var spaces = 0;
        while (spaces < memberText.Length && (memberText[spaces] == ' ' || memberText[spaces] == '\t'))
        {
            spaces++;
        }

        var memberIndent = memberText.Substring(0, spaces);
        var name = MemberNameOf(member);
        var scaffold = memberIndent + "/// <summary>" + Environment.NewLine
            + memberIndent + $"///     Describes <see cref=\"{name}\" />." + Environment.NewLine
            + memberIndent + "/// </summary>" + Environment.NewLine;

        return document.WithText(text.WithChanges(new TextChange(new TextSpan(memberLine.Start, 0), scaffold)));
    }

    /// <summary>Returns the declared identifier name of a member declaration.</summary>
    /// <param name="member">The member declaration syntax.</param>
    /// <returns>The identifier text.</returns>
    private static string MemberNameOf(MemberDeclarationSyntax member) => member switch
    {
        BaseTypeDeclarationSyntax type => type.Identifier.ValueText,
        MethodDeclarationSyntax method => method.Identifier.ValueText,
        PropertyDeclarationSyntax property => property.Identifier.ValueText,
        EventDeclarationSyntax @event => @event.Identifier.ValueText,
        ConstructorDeclarationSyntax ctor => ctor.Identifier.ValueText,
        FieldDeclarationSyntax field => field.Declaration.Variables.FirstOrDefault()?.Identifier.ValueText ?? "member",
        EventFieldDeclarationSyntax eventField => eventField.Declaration.Variables.FirstOrDefault()?.Identifier.ValueText ?? "member",
        DelegateDeclarationSyntax del => del.Identifier.ValueText,
        _ => "member",
    };
}
