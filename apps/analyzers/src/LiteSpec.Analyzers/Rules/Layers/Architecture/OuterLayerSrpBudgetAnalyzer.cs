using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2078: a non-generated outer-layer class stays within 250 executable lines and 12 methods.</summary>
/// <follows>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OuterLayerSrpBudgetAnalyzer : LayerAnalyzer
{
    /// <summary>The maximum executable lines an outer-layer class may declare.</summary>
    private const int MaxExecutableLines = 250;

    /// <summary>The maximum methods an outer-layer class may declare.</summary>
    private const int MaxMethods = 12;

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2078);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Infrastructure
        || layer == ArchitectureLayer.ReadModels
        || layer == ArchitectureLayer.WebApi
        || layer == ArchitectureLayer.Mcp;

    /// <summary>
    ///     Registers the analysis actions for the outer-layer SRP budget analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one outer-layer class against its line and method budgets.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class
            || type.IsRecord
            || type.ContainingType != null
            || type.IsImplicitlyDeclared
            || !scope.AppliesTo(type))
        {
            return;
        }

        var declarations = NonGeneratedDeclarations(type);
        if (declarations.Count == 0)
        {
            return;
        }

        var location = declarations[0].Identifier.GetLocation();

        var lines = 0;
        foreach (var declaration in declarations)
        {
            lines += CountExecutableLines(declaration);
        }

        if (lines > MaxExecutableLines)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2078, location, type.Name,
                "declares " + lines + " executable lines, exceeding the maximum of " + MaxExecutableLines));
        }

        var methods = CountMethods(type);
        if (methods > MaxMethods)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2078, location, type.Name,
                "declares " + methods + " methods, exceeding the maximum of " + MaxMethods));
        }
    }

    /// <summary>Returns the non-generated type declarations of one class, ordered by file and position.</summary>
    /// <param name="type">The class under inspection.</param>
    /// <returns>The hand-written declarations, or an empty list when every declaration is generated.</returns>
    private static List<TypeDeclarationSyntax> NonGeneratedDeclarations(INamedTypeSymbol type)
    {
        var declarations = new List<TypeDeclarationSyntax>();
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is TypeDeclarationSyntax declaration && !IsGeneratedDeclaration(declaration))
            {
                declarations.Add(declaration);
            }
        }

        declarations.Sort(static (left, right) =>
        {
            var files = string.Compare(left.SyntaxTree.FilePath, right.SyntaxTree.FilePath, StringComparison.Ordinal);
            return files != 0
                ? files
                : left.SpanStart.CompareTo(right.SpanStart);
        });

        return declarations;
    }

    /// <summary>Counts the methods the class declares itself across its partial declarations.</summary>
    /// <param name="type">The class under inspection.</param>
    /// <returns>The count of declared methods at any accessibility; constructors, accessors and inherited members never count.</returns>
    private static int CountMethods(INamedTypeSymbol type)
    {
        var count = 0;
        foreach (var member in type.GetMembers())
        {
            if (member is not IMethodSymbol method
                || method.IsImplicitlyDeclared
                || method.AssociatedSymbol != null
                || method.MethodKind is not (MethodKind.Ordinary or MethodKind.UserDefinedOperator))
            {
                continue;
            }

            if (!IsGeneratedMember(method))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Counts the non-blank lines of one type declaration.</summary>
    /// <param name="declaration">The type declaration under inspection.</param>
    /// <returns>The count of lines between the first and last line of the declaration that hold text.</returns>
    private static int CountExecutableLines(TypeDeclarationSyntax declaration)
    {
        var span = declaration.GetLocation().SourceSpan;
        var text = declaration.SyntaxTree.GetText();
        var lines = text.Lines;
        var count = 0;
        var startLine = lines.GetLineFromPosition(span.Start).LineNumber;
        var endLine = lines.GetLineFromPosition(span.End).LineNumber;
        for (var index = startLine; index <= endLine && index < lines.Count; index++)
        {
            if (lines[index].ToString().Trim().Length > 0)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Returns true when the type declaration is generated: its file ends in .generated.cs or it carries a GeneratedCode attribute; otherwise false.</summary>
    /// <param name="declaration">The type declaration under inspection.</param>
    /// <returns>True when the declaring file is a generated file or the declaration carries GeneratedCode.</returns>
    private static bool IsGeneratedDeclaration(TypeDeclarationSyntax declaration)
    {
        var path = declaration.SyntaxTree.FilePath?.Replace('\\', '/') ?? string.Empty;
        if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return declaration.AttributeLists.SelectMany(list => list.Attributes)
            .Any(attribute => SimpleName(attribute.Name).Equals("GeneratedCode", StringComparison.Ordinal));
    }

    /// <summary>Returns true when every declaration of the member is generated; otherwise false.</summary>
    /// <param name="member">The member under inspection.</param>
    /// <returns>True when the member has declaring syntax and every declaring file is generated or every declaring syntax carries GeneratedCode.</returns>
    private static bool IsGeneratedMember(ISymbol member)
    {
        var references = member.DeclaringSyntaxReferences;
        if (references.Length == 0)
        {
            return false;
        }

        foreach (var reference in references)
        {
            if (!IsGeneratedSyntax(reference.GetSyntax()))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when the declaring syntax is generated by its file path, its own GeneratedCode attribute, or a containing GeneratedCode type; otherwise false.</summary>
    /// <param name="syntax">The declaring syntax under inspection.</param>
    /// <returns>True when the syntax sits in a generated file or carries GeneratedCode itself or on a containing type declaration.</returns>
    private static bool IsGeneratedSyntax(SyntaxNode syntax)
    {
        var path = syntax.SyntaxTree.FilePath?.Replace('\\', '/') ?? string.Empty;
        if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (syntax.Ancestors().OfType<TypeDeclarationSyntax>().Any(IsGeneratedDeclaration))
        {
            return true;
        }

        return syntax is MemberDeclarationSyntax declaration
            && declaration.AttributeLists.SelectMany(list => list.Attributes)
                .Any(attribute => SimpleName(attribute.Name).Equals("GeneratedCode", StringComparison.Ordinal));
    }
    /// <summary>Returns the last identifier of a written name.</summary>
    /// <param name="name">The written name under inspection.</param>
    /// <returns>The last identifier text.</returns>
    private static string SimpleName(NameSyntax name) => name switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.Text,
        SimpleNameSyntax simple => simple.Identifier.Text,
        _ => name.ToString(),
    };
}
