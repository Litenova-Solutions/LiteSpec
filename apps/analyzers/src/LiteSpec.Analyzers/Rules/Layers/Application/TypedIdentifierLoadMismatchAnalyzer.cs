using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2070: a Marten load, delete, or exists check on a typed-identifier document passes the typed identifier, never its underlying value.</summary>
/// <follows>litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypedIdentifierLoadMismatchAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2070);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the typed identifier load mismatch analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => Analyze(c, scope), OperationKind.Invocation);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(OperationAnalysisContext context, FileScope scope)
    {
        if (context.Operation.Syntax is null || !scope.AppliesTo(context.Operation.Syntax.SyntaxTree))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!IsDocumentKeyCall(method.Name))
        {
            return;
        }

        if (!MartenQuerySurface.IsMartenSessionCall(method, invocation))
        {
            return;
        }

        if (method.TypeArguments.Length == 0 || method.TypeArguments[0] is not INamedTypeSymbol document)
        {
            return;
        }

        if (!MartenQuerySurface.TryGetDocumentIdType(document, out var idType)
            || idType is null
            || idType.TypeKind == TypeKind.Error
            || !MartenQuerySurface.IsTypedIdentifier(idType))
        {
            return;
        }

        var argument = IdArgumentOf(invocation);
        if (argument is null)
        {
            return;
        }

        var passedType = UnwrappedArgumentType(argument.Value);
        if (passedType is null || passedType.TypeKind == TypeKind.Error)
        {
            return;
        }

        if (IsNullLiteral(argument.Value))
        {
            return;
        }

        var isDelete = method.Name.Equals("Delete", StringComparison.Ordinal);
        if (MatchesId(passedType, idType))
        {
            return;
        }

        if (isDelete && IsAssignableTo(passedType, document))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2070,
            argument.Value.Syntax.GetLocation(),
            method.Name,
            passedType.Name,
            document.Name,
            idType.Name));
    }

    /// <summary>Returns true when the method name is a Marten document key call; otherwise false.</summary>
    /// <param name="name">The invoked method name.</param>
    /// <returns>True for LoadAsync, Load, Delete, or CheckExistsAsync; otherwise false.</returns>
    private static bool IsDocumentKeyCall(string name) =>
        name.Equals("LoadAsync", StringComparison.Ordinal)
        || name.Equals("Load", StringComparison.Ordinal)
        || name.Equals("Delete", StringComparison.Ordinal)
        || name.Equals("CheckExistsAsync", StringComparison.Ordinal);

    /// <summary>Returns the argument that carries the document key: the first parameter's argument.</summary>
    /// <param name="invocation">The invocation operation whose arguments the check reads.</param>
    /// <returns>The key argument, or null when the invocation carries none.</returns>
    private static IArgumentOperation? IdArgumentOf(IInvocationOperation invocation)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (!argument.IsImplicit)
            {
                return argument;
            }
        }

        return invocation.Arguments.Length > 0 ? invocation.Arguments[0] : null;
    }

    /// <summary>Returns the type an argument value carries after conversions and nullable wrapping are unwrapped.</summary>
    /// <param name="value">The argument value operation under inspection.</param>
    /// <returns>The unwrapped type, or null when the value carries no type.</returns>
    private static ITypeSymbol? UnwrappedArgumentType(IOperation value)
    {
        var current = value;
        while (current is IConversionOperation conversion)
        {
            current = conversion.Operand;
        }

        return UnwrapNullable(current.Type);
    }

    /// <summary>Returns the type inside a Nullable wrapper, or the type itself when it carries none.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The unwrapped type.</returns>
    private static ITypeSymbol? UnwrapNullable(ITypeSymbol? type)
    {
        if (type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && named.TypeArguments.Length == 1)
        {
            return named.TypeArguments[0];
        }

        return type;
    }

    /// <summary>Returns true when the value is a null literal behind any conversion; otherwise false.</summary>
    /// <param name="value">The argument value operation under inspection.</param>
    /// <returns>True for a null literal; otherwise false.</returns>
    private static bool IsNullLiteral(IOperation value)
    {
        var current = value;
        while (current is IConversionOperation conversion)
        {
            current = conversion.Operand;
        }

        return current is ILiteralOperation literal
            && literal.ConstantValue is { HasValue: true, Value: null };
    }

    /// <summary>Returns true when the passed type is the document identifier type; otherwise false.</summary>
    /// <param name="passedType">The type the argument carries.</param>
    /// <param name="idType">The document identifier type.</param>
    /// <returns>True when the types match exactly or by original definition.</returns>
    private static bool MatchesId(ITypeSymbol passedType, ITypeSymbol idType)
    {
        if (SymbolEqualityComparer.Default.Equals(passedType, idType))
        {
            return true;
        }

        return passedType is INamedTypeSymbol passedNamed
            && idType is INamedTypeSymbol idNamed
            && SymbolEqualityComparer.Default.Equals(passedNamed.OriginalDefinition, idNamed.OriginalDefinition)
            && TypeArgumentsEqual(passedNamed, idNamed);
    }

    /// <summary>Returns true when two constructed types carry equal type arguments; otherwise false.</summary>
    /// <param name="first">The first constructed type.</param>
    /// <param name="second">The second constructed type.</param>
    /// <returns>True when every type argument matches.</returns>
    private static bool TypeArgumentsEqual(INamedTypeSymbol first, INamedTypeSymbol second)
    {
        if (first.TypeArguments.Length != second.TypeArguments.Length)
        {
            return false;
        }

        for (var index = 0; index < first.TypeArguments.Length; index++)
        {
            if (!SymbolEqualityComparer.Default.Equals(first.TypeArguments[index], second.TypeArguments[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when the passed type is assignable to the document type; otherwise false.</summary>
    /// <param name="passedType">The type the argument carries.</param>
    /// <param name="document">The document type.</param>
    /// <returns>True when the passed type is the document, derives from it, or implements it.</returns>
    private static bool IsAssignableTo(ITypeSymbol passedType, INamedTypeSymbol document)
    {
        if (SymbolEqualityComparer.Default.Equals(passedType, document))
        {
            return true;
        }

        if (passedType is not INamedTypeSymbol named)
        {
            return false;
        }

        if (SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, document.OriginalDefinition))
        {
            return true;
        }

        for (INamedTypeSymbol? current = named.BaseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, document)
                || SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, document.OriginalDefinition))
            {
                return true;
            }
        }

        foreach (var contract in named.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(contract, document)
                || SymbolEqualityComparer.Default.Equals(contract.OriginalDefinition, document.OriginalDefinition))
            {
                return true;
            }
        }

        return false;
    }
}
