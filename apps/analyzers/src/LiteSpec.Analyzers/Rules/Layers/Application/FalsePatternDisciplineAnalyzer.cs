using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2097: Application declares no Mappings or Orchestrator suffix types, no no-op Add extensions, no extensions on mediators, repositories, or aggregates, and no guard types outside the guard contracts.</summary>
/// <follows>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FalsePatternDisciplineAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2097);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer is ArchitectureLayer.Application
            or ArchitectureLayer.Infrastructure
            or ArchitectureLayer.Ports
            or ArchitectureLayer.ReadModels;

    /// <summary>
    ///     Registers the analysis actions for the false-pattern discipline analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
        context.RegisterSymbolAction(c => AnalyzeMethod(c, scope), SymbolKind.Method);
    }

    /// <summary>Analyzes one type for a banned Application suffix or an unguarded guard shape.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!scope.AppliesTo(type))
        {
            return;
        }

        var declaration = type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax())
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(candidate => IsHandWrittenModuleFile(candidate.SyntaxTree.FilePath));
        if (declaration is null || !InApplicationFolder(declaration.SyntaxTree.FilePath))
        {
            return;
        }

        var location = declaration.Identifier.GetLocation();
        if ((type.TypeKind is TypeKind.Class or TypeKind.Struct)
            && type.Name.Length > "Mappings".Length
            && type.Name.EndsWith("Mappings", StringComparison.Ordinal))
        {
            Report(context, location, type.Name, "uses the banned *Mappings suffix in Application");
            return;
        }

        if ((type.TypeKind is TypeKind.Class or TypeKind.Struct)
            && type.Name.Length > "Orchestrator".Length
            && type.Name.EndsWith("Orchestrator", StringComparison.Ordinal)
            && !IsSaga(type, declaration.SyntaxTree.FilePath))
        {
            Report(context, location, type.Name, "uses the banned *Orchestrator suffix in Application outside a saga process");
            return;
        }

        if (type.TypeKind == TypeKind.Class
            && !type.IsAbstract
            && type.Name.Length > "Guard".Length
            && type.Name.EndsWith("Guard", StringComparison.Ordinal)
            && !ImplementsGuardContract(type))
        {
            Report(context, location, type.Name, "is a *Guard type in Application that does not implement a message guard contract");
        }
    }

    /// <summary>Analyzes one method for a no-op service registration extension or an extension on a mediator, repository, or aggregate.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeMethod(SymbolAnalysisContext context, FileScope scope)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (method.MethodKind != MethodKind.Ordinary
            || method.IsImplicitlyDeclared
            || !scope.AppliesTo(method)
            || method.Parameters.Length == 0
            || !method.IsExtensionMethod)
        {
            return;
        }

        var declarations = method.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax())
            .OfType<MethodDeclarationSyntax>()
            .Where(candidate => IsHandWrittenModuleFile(candidate.SyntaxTree.FilePath))
            .ToList();
        if (declarations.Count == 0)
        {
            return;
        }

        var target = method.Parameters[0].Type;
        if (method.IsStatic
            && method.Name.Length > 3
            && method.Name.StartsWith("Add", StringComparison.Ordinal)
            && target.Name.Equals("IServiceCollection", StringComparison.Ordinal)
            && declarations.Any(declaration => IsNoOpBody(declaration, method.Parameters[0].Name)))
        {
            var declaration = declarations.First(candidate => IsNoOpBody(candidate, method.Parameters[0].Name));
            Report(context, declaration.Identifier.GetLocation(), method.Name,
                "is a no-op IServiceCollection extension that registers nothing");
            return;
        }

        if (target.Name.Equals("ICommandMediator", StringComparison.Ordinal))
        {
            Report(context, declarations[0].Identifier.GetLocation(), method.Name,
                "extends ICommandMediator outside Platform and Kernel");
            return;
        }

        if (target.TypeKind == TypeKind.Interface
            && target.Name.StartsWith("I", StringComparison.Ordinal)
            && target.Name.EndsWith("Repository", StringComparison.Ordinal))
        {
            Report(context, declarations[0].Identifier.GetLocation(), method.Name,
                "extends repository interface '" + target.Name + "' outside Platform and Kernel");
            return;
        }

        if (DerivesFromAggregateRoot(target))
        {
            Report(context, declarations[0].Identifier.GetLocation(), method.Name,
                "extends aggregate root type '" + target.Name + "' outside Platform and Kernel");
        }
    }

    /// <summary>Reports one false-pattern violation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="location">The location the diagnostic sits on.</param>
    /// <param name="name">The declared name the diagnostic names.</param>
    /// <param name="violation">The violation phrase completing the descriptor message.</param>
    private static void Report(SymbolAnalysisContext context, Location location, string name, string violation) =>
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2097, location, name, violation));

    /// <summary>Returns true when the type is a real saga: a process folder declaration, or a SagaOrchestrator derivation or ISagaOrchestrator implementation; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the orchestrator suffix names a saga.</returns>
    private static bool IsSaga(INamedTypeSymbol type, string? filePath)
    {
        if (HasSegment(filePath, "Processes"))
        {
            return true;
        }

        for (INamedTypeSymbol? current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name.Equals("SagaOrchestrator", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return type.AllInterfaces.Any(contract =>
            contract.OriginalDefinition.Name.Equals("ISagaOrchestrator", StringComparison.Ordinal));
    }

    /// <summary>Returns true when the type implements IMessageGuard, ICommandGuard, or IQueryGuard; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a guard contract is implemented.</returns>
    private static bool ImplementsGuardContract(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(contract => contract.OriginalDefinition.Name is
            "IMessageGuard" or "ICommandGuard" or "IQueryGuard");

    /// <summary>Returns true when the type or any base type is named AggregateRoot; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type derives from an aggregate root.</returns>
    private static bool DerivesFromAggregateRoot(ITypeSymbol type)
    {
        for (ITypeSymbol? current = type; current is not null; current = (current as INamedTypeSymbol)?.BaseType)
        {
            if (current.Name.Equals("AggregateRoot", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the method body only returns its service collection parameter; otherwise false.</summary>
    /// <param name="declaration">The method declaration under inspection.</param>
    /// <param name="parameterName">The first parameter name.</param>
    /// <returns>True when the body is a no-op return of the parameter.</returns>
    private static bool IsNoOpBody(MethodDeclarationSyntax declaration, string parameterName)
    {
        if (declaration.Body is not null)
        {
            return declaration.Body.Statements.Count == 1
                && declaration.Body.Statements[0] is ReturnStatementSyntax { Expression: IdentifierNameSyntax returned }
                && returned.Identifier.ValueText.Equals(parameterName, StringComparison.Ordinal);
        }

        return declaration.ExpressionBody?.Expression is IdentifierNameSyntax expression
            && expression.Identifier.ValueText.Equals(parameterName, StringComparison.Ordinal);
    }

    /// <summary>Returns true when the file is hand-written module code: not generated and under no Platform, Kernel, or test folder; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the rule reads the file.</returns>
    private static bool IsHandWrittenModuleFile(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        if (filePath!.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (var segment in filePath.Replace('\\', '/').Split('/'))
        {
            if (segment.Equals("Platform", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Kernel", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Tests", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Test", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Platform", StringComparison.Ordinal)
                || segment.EndsWith(".Kernel", StringComparison.Ordinal)
                || segment.EndsWith(".Tests", StringComparison.Ordinal)
                || segment.EndsWith(".Test", StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when a path segment names an Application folder; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the file sits below an Application segment.</returns>
    private static bool InApplicationFolder(string? filePath) => HasSegment(filePath, "Application");

    /// <summary>Returns true when a path segment equals the given name; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <param name="segmentName">The segment name under inspection.</param>
    /// <returns>True when the segment appears in the path.</returns>
    private static bool HasSegment(string? filePath, string segmentName)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        foreach (var segment in filePath!.Split('/', '\\'))
        {
            if (segment.Equals(segmentName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
