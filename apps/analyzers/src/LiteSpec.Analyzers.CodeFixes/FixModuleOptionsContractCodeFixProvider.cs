using System;
using System.Collections.Generic;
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
///     Fixes LS2104 on module-root <c>Options/*Options.cs</c> classes by declaring them
///     <c>public sealed</c> and adding a <c>public const string SectionName</c> constant
///     when absent.
/// </summary>
/// <follows>litespec/packs/dotnet/config#bind-every-keyed-setting-in-one-options-class</follows>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(FixModuleOptionsContractCodeFixProvider))]
[Shared]
public sealed class FixModuleOptionsContractCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public sealed override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create("LS2104");

    /// <inheritdoc />
    public sealed override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics[0];
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null
            || TraceabilityFix.FindMember(root, diagnostic.Location.SourceSpan) is not ClassDeclarationSyntax type)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                "Make Options class public sealed with SectionName",
                createChangedDocument: token => FixAsync(context.Document, diagnostic, token),
                equivalenceKey: "FixModuleOptionsContract"),
            diagnostic);
    }

    /// <summary>Applies the <c>public sealed</c> and <c>SectionName</c> edits to the target document.</summary>
    /// <param name="document">The document containing the options class.</param>
    /// <param name="diagnostic">The LS2104 diagnostic to fix.</param>
    /// <param name="token">Cancellation token.</param>
    /// <returns>The updated document.</returns>
    private static async Task<Document> FixAsync(Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);
        if (root is null
            || text is null
            || TraceabilityFix.FindMember(root, diagnostic.Location.SourceSpan) is not ClassDeclarationSyntax type)
        {
            return document;
        }

        var changes = new List<TextChange>();
        var modifiers = type.Modifiers;
        var hasPublic = modifiers.Any(SyntaxKind.PublicKeyword);
        var hasSealed = modifiers.Any(SyntaxKind.SealedKeyword);

        if (!hasPublic)
        {
            var access = modifiers.FirstOrDefault(m =>
                m.IsKind(SyntaxKind.InternalKeyword)
                || m.IsKind(SyntaxKind.PrivateKeyword)
                || m.IsKind(SyntaxKind.ProtectedKeyword));
            if (access != default)
            {
                changes.Add(new TextChange(access.Span, "public"));
            }
            else
            {
                changes.Add(new TextChange(new TextSpan(type.Keyword.SpanStart, 0), "public "));
            }
        }

        if (!hasSealed && !modifiers.Any(SyntaxKind.AbstractKeyword) && !modifiers.Any(SyntaxKind.StaticKeyword))
        {
            changes.Add(new TextChange(new TextSpan(type.Keyword.SpanStart, 0), "sealed "));
        }

        var hasSectionName = type.Members
            .OfType<FieldDeclarationSyntax>()
            .SelectMany(f => f.Declaration.Variables)
            .Any(v => v.Identifier.ValueText == "SectionName");

        if (!hasSectionName && !type.OpenBraceToken.IsMissing)
        {
            var indent = LineIndentOf(text, type.OpenBraceToken.SpanStart) + "    ";
            var section = DeriveSectionName(type.Identifier.ValueText);
            var memberText = Environment.NewLine
                + indent + "/// <summary>" + Environment.NewLine
                + indent + $"///     Configuration section path for <see cref=\"{type.Identifier.ValueText}\" />." + Environment.NewLine
                + indent + "/// </summary>" + Environment.NewLine
                + indent + $"public const string SectionName = \"{section}\";" + Environment.NewLine;
            changes.Add(new TextChange(new TextSpan(type.OpenBraceToken.Span.End, 0), memberText));
        }

        return changes.Count == 0 ? document : document.WithText(text.WithChanges(changes));
    }

    /// <summary>Derives a default configuration section name from an options class name.</summary>
    /// <param name="typeName">The options class name.</param>
    /// <returns>The derived section name without any trailing <c>Options</c> suffix.</returns>
    private static string DeriveSectionName(string typeName) =>
        typeName.EndsWith("Options", StringComparison.Ordinal) && typeName.Length > "Options".Length
            ? typeName.Substring(0, typeName.Length - "Options".Length)
            : typeName;

    /// <summary>Returns the leading whitespace indentation of the line containing <paramref name="position" />.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="position">A character offset on the line.</param>
    /// <returns>The leading whitespace prefix.</returns>
    private static string LineIndentOf(SourceText text, int position)
    {
        var line = text.Lines.GetLineFromPosition(position).ToString();
        var count = 0;
        while (count < line.Length && (line[count] == ' ' || line[count] == '\t'))
        {
            count++;
        }

        return line.Substring(0, count);
    }
}
