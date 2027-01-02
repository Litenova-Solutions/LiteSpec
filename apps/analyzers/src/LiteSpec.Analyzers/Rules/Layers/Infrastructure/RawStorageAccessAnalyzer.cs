using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2090: raw storage access stays inside sanctioned Persistence slots. A string literal naming a raw document table, sqlite_master, or a PRAGMA statement, a raw SQL invocation, or an NpgsqlCommand/SqliteCommand/SqliteConnection creation outside Infrastructure/Persistence or Platform/Persistence is reported. Generated files and test projects are skipped.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RawStorageAccessAnalyzer : LayerAnalyzer
{
    /// <summary>The raw SQL method names banned outside sanctioned Persistence slots.</summary>
    private static readonly ImmutableHashSet<string> RawSqlMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "FromSql",
        "FromSqlRaw",
        "FromSqlInterpolated",
        "ExecuteSql",
        "ExecuteSqlRaw",
        "ExecuteSqlRawAsync",
        "ExecuteSqlInterpolated",
        "ExecuteSqlInterpolatedAsync",
        "ExecuteSqlAsync");

    /// <summary>The database command and connection type names banned outside sanctioned Persistence slots.</summary>
    private static readonly ImmutableHashSet<string> RawConnectionTypes = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "NpgsqlCommand",
        "SqliteCommand",
        "SqliteConnection");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2090);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.Test && layer != ArchitectureLayer.None;

    /// <summary>
    ///     Registers the analysis actions for the raw storage access analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(c => AnalyzeStringLiteral(c, scope), SyntaxKind.StringLiteralExpression);
        context.RegisterSyntaxNodeAction(c => AnalyzeInterpolatedText(c, scope), SyntaxKind.InterpolatedStringText);
        context.RegisterOperationAction(c => AnalyzeInvocation(c, scope), OperationKind.Invocation);
        context.RegisterOperationAction(c => AnalyzeCreation(c, scope), OperationKind.ObjectCreation);
    }

    /// <summary>Analyzes the string literal.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeStringLiteral(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var literal = (LiteralExpressionSyntax)context.Node;
        if (!IsReportableFile(context, scope) || !IsRawStorageLiteral(literal.Token.ValueText))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2090, literal.GetLocation(), OwnerName(context.ContainingSymbol), literal.Token.ValueText));
    }

    /// <summary>Analyzes one interpolated string text part.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeInterpolatedText(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var text = (InterpolatedStringTextSyntax)context.Node;
        if (!IsReportableFile(context, scope) || !IsRawStorageLiteral(text.TextToken.ValueText))
        {
            return;
        }

        var literal = text.Parent as InterpolatedStringExpressionSyntax;
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2090,
            (literal?.GetLocation() ?? text.GetLocation()),
            OwnerName(context.ContainingSymbol),
            text.TextToken.ValueText));
    }

    /// <summary>Returns true when a string literal references raw Postgres or SQLite storage internals.</summary>
    /// <param name="value">The literal text to inspect.</param>
    /// <returns>True when the literal names mt_doc_, sqlite_master, or starts with PRAGMA .</returns>
    private static bool IsRawStorageLiteral(string value) =>
        value.Contains("mt_doc_", StringComparison.Ordinal)
        || value.IndexOf("sqlite_master", StringComparison.OrdinalIgnoreCase) >= 0
        || value.StartsWith("PRAGMA ", StringComparison.OrdinalIgnoreCase);

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeInvocation(OperationAnalysisContext context, FileScope scope)
    {
        if (context.Operation.Syntax is null || !IsReportableFile(context.Operation.Syntax.SyntaxTree, scope))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        if (!RawSqlMethods.Contains(invocation.TargetMethod.Name))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2090, MemberLocation(invocation), OwnerName(context.ContainingSymbol), invocation.TargetMethod.Name));
    }

    /// <summary>Analyzes the object creation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeCreation(OperationAnalysisContext context, FileScope scope)
    {
        if (context.Operation.Syntax is null || !IsReportableFile(context.Operation.Syntax.SyntaxTree, scope))
        {
            return;
        }

        var creation = (IObjectCreationOperation)context.Operation;
        if (creation.Type is null || !RawConnectionTypes.Contains(creation.Type.Name))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2090, TypeLocation(creation), OwnerName(context.ContainingSymbol), creation.Type.Name));
    }

    /// <summary>Returns true when the file is in scope for the rule and outside every sanctioned Persistence slot; otherwise false.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <returns>True when the rule reports in this file.</returns>
    private static bool IsReportableFile(SyntaxNodeAnalysisContext context, FileScope scope) =>
        IsReportableFile(context.Node.SyntaxTree, scope);

    /// <summary>Returns true when the file is in scope for the rule and outside every sanctioned Persistence slot; otherwise false.</summary>
    /// <param name="tree">The syntax tree under inspection, or null when the element has none.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <returns>True when the rule reports in this file.</returns>
    private static bool IsReportableFile(SyntaxTree? tree, FileScope scope)
    {
        if (tree is null || !scope.AppliesTo(tree))
        {
            return false;
        }

        return !IsSkippedFile(tree.FilePath) && !IsSanctionedPersistenceFile(tree.FilePath);
    }

    /// <summary>Returns true when the file is generated code or sits in a test project; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the rule never reports in this file.</returns>
    private static bool IsSkippedFile(string filePath)
    {
        var unified = filePath.Replace('\\', '/');
        if (unified.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var segment in unified.Split('/'))
        {
            if (segment.Equals("Tests", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Test", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Tests", StringComparison.Ordinal)
                || segment.EndsWith(".Test", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the file sits under Infrastructure/Persistence or Platform/Persistence; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when a sanctioned Persistence slot holds the file.</returns>
    private static bool IsSanctionedPersistenceFile(string filePath)
    {
        var segments = filePath.Replace('\\', '/').Split('/');
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            var sanctionedParent = segments[index].Equals("Infrastructure", StringComparison.Ordinal)
                || segments[index].Equals("Platform", StringComparison.Ordinal)
                || segments[index].EndsWith(".Platform", StringComparison.Ordinal);
            if (sanctionedParent && segments[index + 1].Equals("Persistence", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the name of the type holding the access, or the member when no type does.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection, or null when none does.</param>
    /// <returns>The holding type name.</returns>
    private static string OwnerName(ISymbol? symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type.Name;
            }
        }

        return symbol?.Name ?? string.Empty;
    }

    /// <summary>Returns the location of the invoked member name.</summary>
    /// <param name="invocation">The invocation operation whose target the check reads.</param>
    /// <returns>The location of the member name.</returns>
    private static Location MemberLocation(IInvocationOperation invocation)
    {
        if (invocation.Syntax is InvocationExpressionSyntax syntax)
        {
            if (syntax.Expression is MemberAccessExpressionSyntax access)
            {
                return access.Name.GetLocation();
            }

            if (syntax.Expression is MemberBindingExpressionSyntax binding)
            {
                return binding.Name.GetLocation();
            }

            return syntax.Expression.GetLocation();
        }

        return invocation.Syntax.GetLocation();
    }

    /// <summary>Returns the location of the created type name.</summary>
    /// <param name="creation">The creation operation whose type the check reads.</param>
    /// <returns>The location of the type name.</returns>
    private static Location TypeLocation(IObjectCreationOperation creation)
    {
        if (creation.Syntax is ObjectCreationExpressionSyntax syntax)
        {
            return syntax.Type.GetLocation();
        }

        return creation.Syntax.GetLocation();
    }
}
