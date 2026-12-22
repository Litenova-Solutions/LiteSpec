using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1028: an aggregate root stays within 500 executable lines and 25 public or internal methods summed across all partial declarations.</summary>
/// <follows>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AggregateCohesionBudgetAnalyzer : LayerAnalyzer
{
    /// <summary>The maximum executable lines an aggregate root may declare across its partial declarations.</summary>
    private const int MaxExecutableLines = 500;

    /// <summary>The maximum public or internal methods an aggregate root may declare across its partial declarations.</summary>
    private const int MaxMethods = 25;

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1028);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the aggregate cohesion budget analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterCompilationEndAction(c => Analyze(c, scope));
    }

    /// <summary>Analyzes every aggregate root in the compilation against its cohesion budgets.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(CompilationAnalysisContext context, FileScope scope)
    {
        var types = new List<INamedTypeSymbol>();
        CollectTypes(context.Compilation.Assembly.GlobalNamespace, types);

        foreach (var type in types)
        {
            if (!IsAggregate(type) || !scope.AppliesTo(type))
            {
                continue;
            }

            var declarations = NonGeneratedDeclarations(type);
            if (declarations.Count == 0)
            {
                continue;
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
                    Descriptors.LS1028, location, type.Name,
                    "declares " + lines + " executable lines across its partial declarations, exceeding the maximum of " + MaxExecutableLines));
            }

            var methods = CountBudgetMethods(type);
            if (methods > MaxMethods)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS1028, location, type.Name,
                    "declares " + methods + " public or internal methods across its partial declarations, exceeding the maximum of " + MaxMethods));
            }
        }
    }

    /// <summary>Collects the types of one namespace and every child namespace.</summary>
    /// <param name="space">The namespace that contains the types under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectTypes(INamespaceSymbol space, List<INamedTypeSymbol> types)
    {
        foreach (var member in space.GetTypeMembers())
        {
            CollectType(member, types);
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            CollectTypes(child, types);
        }
    }

    /// <summary>Collects one type and its nested types.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectType(INamedTypeSymbol type, List<INamedTypeSymbol> types)
    {
        types.Add(type);
        foreach (var nested in type.GetTypeMembers())
        {
            CollectType(nested, types);
        }
    }

    /// <summary>Returns true when the type is an aggregate root declared in source; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type derives from AggregateRoot with one type argument and is no abstract base; otherwise false.</returns>
    private static bool IsAggregate(INamedTypeSymbol type)
    {
        if (type.DeclaringSyntaxReferences.Length == 0 || type.TypeKind != TypeKind.Class || type.IsAbstract)
        {
            return false;
        }

        for (var current = type.BaseType; current != null; current = current.BaseType)
        {
            var definition = current.OriginalDefinition;
            if (definition.TypeKind == TypeKind.Class && definition.Arity == 1 && definition.Name == "AggregateRoot")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the non-generated type declarations of one aggregate root, ordered by file and position.</summary>
    /// <param name="type">The aggregate root under inspection.</param>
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

    /// <summary>Counts the public and internal methods the aggregate root declares itself across its partial declarations.</summary>
    /// <param name="type">The aggregate root under inspection.</param>
    /// <returns>The count of public or internal ordinary methods and user-defined operators declared on the root; constructors, properties including auto-properties and data getters, events, fields, nested types, accessors and inherited members never count.</returns>
    private static int CountBudgetMethods(INamedTypeSymbol type)
    {
        var count = 0;
        foreach (var member in type.GetMembers())
        {
            if (member is not IMethodSymbol method
                || method.IsImplicitlyDeclared
                || (method.DeclaredAccessibility != Accessibility.Public && method.DeclaredAccessibility != Accessibility.Internal)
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

    /// <summary>Returns true when the type declaration is generated by file name, auto-generated header, or a GeneratedCode attribute; otherwise false.</summary>
    /// <param name="declaration">The type declaration under inspection.</param>
    /// <returns>True when the declaring file is a generated file or the declaration carries GeneratedCode.</returns>
    private static bool IsGeneratedDeclaration(TypeDeclarationSyntax declaration)
    {
        if (IsGeneratedFile(declaration.SyntaxTree))
        {
            return true;
        }

        return declaration.AttributeLists.SelectMany(list => list.Attributes)
            .Any(attribute => SimpleName(attribute.Name).Equals("GeneratedCode", StringComparison.Ordinal));
    }

    /// <summary>Returns true when a syntax tree is a generated file by name or by an auto-generated header on one of its first two lines; otherwise false.</summary>
    /// <param name="tree">The syntax tree under inspection.</param>
    /// <returns>True when the file name ends in .generated.cs, .g.cs, or .g.i.cs, or a first-two-lines auto-generated marker is present.</returns>
    private static bool IsGeneratedFile(SyntaxTree tree)
    {
        var path = tree.FilePath?.Replace('\\', '/') ?? string.Empty;
        if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var text = tree.GetText();
        var limit = Math.Min(2, text.Lines.Count);
        for (var index = 0; index < limit; index++)
        {
            if (text.Lines[index].ToString().Contains("<auto-generated", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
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
        if (IsGeneratedFile(syntax.SyntaxTree))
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
