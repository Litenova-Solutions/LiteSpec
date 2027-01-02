using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2109: forbids throwing non-lookup/non-conflict DomainExceptions directly inside an ICommandHandler.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommandHandlerDomainExceptionAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2109);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => AnalyzeThrow(c, scope), OperationKind.Throw);
    }

    /// <summary>Inspects throw operations inside ICommandHandler methods and private helpers.</summary>
    /// <param name="context">The operation analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void AnalyzeThrow(OperationAnalysisContext context, FileScope scope)
    {
        var tree = context.Operation.Syntax.SyntaxTree;
        var path = tree.FilePath ?? string.Empty;
        if (!scope.AppliesTo(tree)
            || path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (context.ContainingSymbol?.ContainingType is not INamedTypeSymbol handler
            || handler.TypeKind != TypeKind.Class
            || handler.IsAbstract
            || !IsCommandHandler(handler))
        {
            return;
        }

        if (context.Operation is not IThrowOperation throwOp || throwOp.Exception is null)
        {
            return;
        }

        var exceptionType = UnwrapConversion(throwOp.Exception).Type as INamedTypeSymbol;
        if (exceptionType is null || !IsDomainException(exceptionType))
        {
            return;
        }

        if (IsAllowedLookupOrConflictException(exceptionType.Name))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2109,
            throwOp.Syntax.GetLocation(),
            handler.Name,
            exceptionType.Name));
    }

    /// <summary>Unwraps implicit conversions around a thrown expression.</summary>
    /// <param name="operation">The thrown value operation.</param>
    /// <returns>The innermost unwrapped operation.</returns>
    private static IOperation UnwrapConversion(IOperation operation)
    {
        var current = operation;
        while (current is IConversionOperation conversion)
        {
            current = conversion.Operand;
        }

        return current;
    }

    /// <summary>Returns true when <paramref name="type"/> derives from a DomainException base type.</summary>
    /// <param name="type">The thrown exception type.</param>
    /// <returns>True when any type in the hierarchy is named DomainException.</returns>
    private static bool IsDomainException(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.Name.Equals("DomainException", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the exception represents an async repository lookup or uniqueness/conflict guard.</summary>
    /// <param name="exceptionName">The exception type simple name.</param>
    /// <returns>True for *NotFoundDomainException, *AlreadyExists*, *AlreadySubmitted*, *Duplicate*, or *Conflict*.</returns>
    private static bool IsAllowedLookupOrConflictException(string exceptionName) =>
        exceptionName.EndsWith("NotFoundDomainException", StringComparison.Ordinal)
        || exceptionName.Contains("AlreadyExists", StringComparison.Ordinal)
        || exceptionName.Contains("AlreadySubmitted", StringComparison.Ordinal)
        || exceptionName.Contains("Duplicate", StringComparison.Ordinal)
        || exceptionName.Contains("Conflict", StringComparison.Ordinal);

    /// <summary>Returns true when the type implements ICommandHandler.</summary>
    /// <param name="type">The named type symbol.</param>
    /// <returns>True when the type is a command handler.</returns>
    private static bool IsCommandHandler(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(static i => i.Name.Equals("ICommandHandler", StringComparison.Ordinal));
}
