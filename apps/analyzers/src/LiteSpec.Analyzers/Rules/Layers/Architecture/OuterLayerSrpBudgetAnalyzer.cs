using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2078: a non-generated outer-layer class or interface stays within 250 executable lines and 12 methods, or 20 methods for a repository type.</summary>
/// <follows>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OuterLayerSrpBudgetAnalyzer : LayerAnalyzer
{
    /// <summary>The maximum executable lines an outer-layer class or interface may declare.</summary>
    private const int MaxExecutableLines = 250;

    /// <summary>The maximum methods an outer-layer class or interface may declare.</summary>
    private const int MaxMethods = 12;

    /// <summary>The maximum methods a repository interface or repository class may declare.</summary>
    private const int MaxRepositoryMethods = 20;

    /// <summary>The folder segments that hold data carriers rather than services.</summary>
    private static readonly string[] DataCarrierFolders =
    [
        "Inputs", "Outputs", "Requests", "Responses", "Events", "Models", "Values",
    ];

    /// <summary>The code kinds that carry data rather than service behavior.</summary>
    private static readonly CodeKind[] DataCarrierKinds =
    [
        CodeKind.DomainEvent, CodeKind.ContractEvent, CodeKind.InputPart, CodeKind.OutputPart,
        CodeKind.TransportPart, CodeKind.PortPart, CodeKind.ReadModelDocument,
        CodeKind.TypedIdentifier, CodeKind.AggregateState, CodeKind.RuleTableRow, CodeKind.ProcessPart,
        CodeKind.AggregatePart,
    ];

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

    /// <summary>Analyzes one outer-layer class or interface against its line and method budgets.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if ((type.TypeKind != TypeKind.Class && type.TypeKind != TypeKind.Interface)
            || IsDataCarrier(type)
            || type.ContainingType != null
            || type.IsImplicitlyDeclared
            || IsDbContext(type)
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
        var maxMethods = IsRepositoryType(type) ? MaxRepositoryMethods : MaxMethods;
        if (methods > maxMethods)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2078, location, type.Name,
                "declares " + methods + " methods, exceeding the maximum of " + maxMethods));
        }
    }

    /// <summary>Returns true when the type is a data carrier by its folder or its code kind; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a declaring file sits in a data carrier folder or the kind reader reads a data kind; otherwise false.</returns>
    private static bool IsDataCarrier(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var segments = (reference.SyntaxTree.FilePath ?? string.Empty).Split('/', '\\');
            foreach (var segment in segments)
            {
                if (DataCarrierFolders.Contains(segment, StringComparer.Ordinal))
                {
                    return true;
                }
            }
        }

        var kind = KindReader.KindOf(type, KindContext.Empty, type.ContainingAssembly?.Name);
        return kind is { } found && DataCarrierKinds.Contains(found);
    }

    /// <summary>Returns true when the type is a repository interface or a repository class; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for an interface named I and ending in Repository, or for a class ending in Repository.</returns>
    private static bool IsRepositoryType(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Interface
            ? type.Name.StartsWith("I", StringComparison.Ordinal) && type.Name.EndsWith("Repository", StringComparison.Ordinal)
            : type.Name.EndsWith("Repository", StringComparison.Ordinal);

    /// <summary>Returns the non-generated type declarations of one type, ordered by file and position.</summary>
    /// <param name="type">The type under inspection.</param>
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

    /// <summary>Counts the methods the type declares itself across its partial declarations.</summary>
    /// <param name="type">The type under inspection.</param>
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
    /// <summary>Returns true when <paramref name="type"/> inherits from EF Core's DbContext; otherwise false.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>True when the base-type chain contains <c>Microsoft.EntityFrameworkCore.DbContext</c>.</returns>
    private static bool IsDbContext(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current != null; current = current.BaseType)
        {
            if (current.Name == "DbContext"
                && current.ContainingNamespace?.ToDisplayString() == "Microsoft.EntityFrameworkCore")
            {
                return true;
            }
        }

        return false;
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
