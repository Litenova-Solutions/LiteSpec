using System;
using System.Collections.Immutable;
using System.Composition;
using System.IO;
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
///     Renames the file LS3003 reports to the primary type it holds: the
///     first top-level type in the file gives the new file name. A report on
///     a later type offers no rename, because moving the file name to that
///     type would strand the primary type. The provider offers no Fix All:
///     each file rename applies on its own.
/// </summary>
/// <follows>litespec/packs/dotnet/naming#match-c-files-and-primary-types</follows>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RenameFileToPrimaryTypeCodeFixProvider))]
[Shared]
public sealed class RenameFileToPrimaryTypeCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public sealed override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create("LS3003");

    /// <inheritdoc />
    public sealed override FixAllProvider? GetFixAllProvider() => null;

    /// <inheritdoc />
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics[0];
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);

        if (root is null || PrimaryTypeAt(root, diagnostic) is not { } primary)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                "Rename file to '" + primary.Name + ".cs'",
                createChangedSolution: token => FixAsync(context.Document, diagnostic, token),
                equivalenceKey: "RenameFileToPrimaryType"),
            diagnostic);
    }

    /// <summary>Returns the solution with the document file renamed to its primary type.</summary>
    /// <param name="document">The document that holds the element being fixed.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>A task whose result is the solution.</returns>
    private static async Task<Solution> FixAsync(
        Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);

        if (root is null || PrimaryTypeAt(root, diagnostic) is not { } primary || document.FilePath is null)
        {
            return document.Project.Solution;
        }

        var folder = Path.GetDirectoryName(document.FilePath);
        var renamed = string.IsNullOrEmpty(folder)
            ? primary.Name + ".cs"
            : Path.Combine(folder, primary.Name + ".cs");

        return document.Project.Solution.WithDocumentFilePath(document.Id, renamed);
    }

    /// <summary>The primary type identifier the diagnostic names, or null when it names another type.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <returns>The primary type, or null when the report covers a later type.</returns>
    private static (string Name, TextSpan Span)? PrimaryTypeAt(SyntaxNode root, Diagnostic diagnostic)
    {
        foreach (var node in root.DescendantNodes())
        {
            var identifier = default(SyntaxToken);
            if (node is BaseTypeDeclarationSyntax typeDeclaration && IsTopLevel(node) && !IsFileScoped(typeDeclaration.Modifiers))
            {
                identifier = typeDeclaration.Identifier;
            }
            else if (node is DelegateDeclarationSyntax delegateDeclaration && IsTopLevel(node) && !IsFileScoped(delegateDeclaration.Modifiers))
            {
                identifier = delegateDeclaration.Identifier;
            }
            else
            {
                continue;
            }

            if (!identifier.IsMissing)
            {
                return diagnostic.Location.SourceSpan == identifier.Span
                    ? (identifier.ValueText, identifier.Span)
                    : null;
            }
        }

        return null;
    }

    /// <summary>Returns true when the node is top level; otherwise false.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <returns>True when the parent is the compilation unit or a namespace declaration; otherwise false.</returns>
    private static bool IsTopLevel(SyntaxNode node) =>
        node.Parent is CompilationUnitSyntax || node.Parent is BaseNamespaceDeclarationSyntax;

    /// <summary>Returns true when the declaration is file-scoped and stays with its owner; otherwise false.</summary>
    /// <param name="modifiers">The modifiers under inspection.</param>
    /// <returns>True when a file modifier stands among them; otherwise false.</returns>
    private static bool IsFileScoped(SyntaxTokenList modifiers)
    {
        foreach (var modifier in modifiers)
        {
            if (modifier.IsKind(SyntaxKind.FileKeyword))
            {
                return true;
            }
        }

        return false;
    }
}
