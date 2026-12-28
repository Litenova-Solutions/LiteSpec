using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Style;

/// <summary>
///     LS3006: a method or non-DI constructor takes at most 5 business parameters, a record at most 6.
///     CancellationToken, framework-injected parameters and DI services on endpoint and middleware methods
///     stay outside the budget.
/// </summary>
/// <follows>litespec/packs/dotnet/naming#keep-implementation-style-consistent</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ParameterBudgetAnalyzer : LayerAnalyzer
{
    /// <summary>The maximum business parameters a method or non-DI constructor takes, excluding CancellationToken and framework-injected parameters.</summary>
    private const int MaxMethodParameters = 5;

    /// <summary>The maximum business parameters an aggregate root static creation factory takes so every mandatory invariant arrives explicitly at creation.</summary>
    private const int MaxAggregateFactoryParameters = 9;

    /// <summary>The maximum positional parameters a record declares.</summary>
    private const int MaxRecordParameters = 6;

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS3006);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test && layer != ArchitectureLayer.Unknown;

    /// <summary>
    ///     Registers the analysis actions for the parameter budget analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var cancellationToken = context.Compilation.GetTypeByMetadataName("System.Threading.CancellationToken");
        context.RegisterSymbolAction(
            c => AnalyzeMethod(c, scope, cancellationToken), SymbolKind.Method);
        context.RegisterSyntaxNodeAction(
            c => AnalyzeRecord(c, scope),
            SyntaxKind.RecordDeclaration,
            SyntaxKind.RecordStructDeclaration);
    }

    /// <summary>Analyzes the method.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="cancellationToken">The cancellation token type supplied for the check, or null when the compilation does not provide it.</param>
    private static void AnalyzeMethod(SymbolAnalysisContext context, FileScope scope, INamedTypeSymbol? cancellationToken)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var method = (IMethodSymbol)context.Symbol;
        if (method.MethodKind != MethodKind.Ordinary && method.MethodKind != MethodKind.Constructor)
        {
            return;
        }

        if (method.IsImplicitlyDeclared || method.DeclaringSyntaxReferences.Length == 0)
        {
            return;
        }

        if (CodeMap.IsWireType(method.DeclaringSyntaxReferences[0].SyntaxTree.FilePath))
        {
            return;
        }

        if (method.IsStatic
            && method.Name.Equals("ForSystem", StringComparison.Ordinal)
            && (method.ContainingType.Name.EndsWith("Command", StringComparison.Ordinal)
                || method.ContainingType.Name.EndsWith("CommandDispatch", StringComparison.Ordinal)))
        {
            return;
        }

        if (method.MethodKind == MethodKind.Constructor &&
            method.DeclaringSyntaxReferences[0].GetSyntax() is RecordDeclarationSyntax)
        {
            return;
        }

        // A private constructor only rehydrates an aggregate or entity from stored state,
        // so it is not a construction surface the budget governs.
        if (method.MethodKind == MethodKind.Constructor &&
            method.DeclaredAccessibility == Accessibility.Private)
        {
            return;
        }

        if (method.MethodKind == MethodKind.Constructor && IsDependencyConstructor(method, cancellationToken))
        {
            return;
        }

        var maxParameters = IsAggregateRootFactory(method) ? MaxAggregateFactoryParameters : MaxMethodParameters;
        var count = CountParameters(method, scope, cancellationToken);
        if (count <= maxParameters)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS3006, method.Locations[0], DisplayName(method), count, maxParameters));
    }

    /// <summary>Returns true when the method is a static creation factory on an AggregateRoot returning that aggregate root; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True for a static AggregateRoot creation factory; otherwise false.</returns>
    private static bool IsAggregateRootFactory(IMethodSymbol method) =>
        method.IsStatic
        && method.MethodKind == MethodKind.Ordinary
        && method.ContainingType is not null
        && Aggregates.IsRoot(method.ContainingType)
        && SymbolEqualityComparer.Default.Equals(method.ReturnType, method.ContainingType);

    /// <summary>Analyzes the record.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeRecord(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        if (context.Node is not TypeDeclarationSyntax record || record.ParameterList is null)
        {
            return;
        }

        if (CodeMap.IsWireType(context.Node.SyntaxTree.FilePath))
        {
            return;
        }

        if (record.Identifier.ValueText.Equals("NotificationEnvelope", StringComparison.Ordinal)
            && CodeMap.IsPlatformFile(context.Node.SyntaxTree.FilePath, context.Compilation.AssemblyName ?? string.Empty))
        {
            return;
        }

        var count = record.ParameterList.Parameters.Count;
        if (count <= MaxRecordParameters)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS3006,
            record.Identifier.GetLocation(),
            record.Identifier.ValueText,
            count,
            MaxRecordParameters));
    }

    /// <summary>Returns the display name.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The display name as text.</returns>
    private static string DisplayName(IMethodSymbol method) =>
        method.MethodKind == MethodKind.Constructor ? method.ContainingType.Name : method.Name;

    /// <summary>Counts the business parameters: framework-injected parameters and an extension method this receiver never count, and DI services count only outside endpoint and middleware methods.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="cancellationToken">The cancellation token type supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>The business parameters.</returns>
    private static int CountParameters(IMethodSymbol method, FileScope scope, INamedTypeSymbol? cancellationToken)
    {
        var count = 0;
        var hosted = IsEndpointHandler(method, scope) || IsMiddlewareInvoke(method);
        for (var index = 0; index < method.Parameters.Length; index++)
        {
            // The this receiver is the value the method extends, not an argument it takes.
            if (index == 0 && method.IsExtensionMethod)
            {
                continue;
            }

            var parameter = method.Parameters[index];
            if (IsCancellationToken(parameter.Type, cancellationToken) || IsFrameworkParameter(parameter.Type))
            {
                continue;
            }

            if (hosted && IsService(parameter.Type))
            {
                continue;
            }

            count++;
        }

        return count;
    }

    /// <summary>Returns true when the method handles an endpoint: its type implements IEndpoint, or its Endpoint type lives in WebApi; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <returns>True when the method is an endpoint handler.</returns>
    private static bool IsEndpointHandler(IMethodSymbol method, FileScope scope)
    {
        var containing = method.ContainingType;
        if (containing is null)
        {
            return false;
        }

        foreach (var contract in containing.AllInterfaces)
        {
            if (contract.Name.Equals("IEndpoint", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return scope.LayerOf(method) == ArchitectureLayer.WebApi
            && containing.Name.EndsWith("Endpoint", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the method is an ASP.NET Core middleware entry point; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method is named InvokeAsync.</returns>
    private static bool IsMiddlewareInvoke(IMethodSymbol method) =>
        method.Name.Equals("InvokeAsync", StringComparison.Ordinal);

    /// <summary>Returns true when the type is a framework-injected endpoint or middleware parameter; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for HttpContext, HttpRequest, HttpResponse, ClaimsPrincipal, VerifiedWorkspace, VerifiedSession and MatchedWorkspace.</returns>
    private static bool IsFrameworkParameter(ITypeSymbol type)
    {
        var current = type;
        if (current is INamedTypeSymbol nullable
            && nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && nullable.TypeArguments.Length == 1)
        {
            current = nullable.TypeArguments[0];
        }

        return current.Name is "HttpContext" or "HttpRequest" or "HttpResponse" or "ClaimsPrincipal" or "VerifiedWorkspace" or "VerifiedSession" or "MatchedWorkspace";
    }

    /// <summary>Returns true when the method is dependency constructor; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <param name="cancellationToken">The cancellation token type supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>True when the method is dependency constructor; otherwise false.</returns>
    private static bool IsDependencyConstructor(IMethodSymbol method, INamedTypeSymbol? cancellationToken)
    {
        foreach (var parameter in method.Parameters)
        {
            if (IsCancellationToken(parameter.Type, cancellationToken))
            {
                continue;
            }

            if (!IsService(parameter.Type))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns true when the type is a service the container supplies: an interface, or a class that is not a record,
    /// a string, or a collection. A record, a struct, a string or a collection is a value, and a constructor taking one
    /// stays within the value budget.
    /// </summary>
    /// <param name="type">The parameter type under inspection.</param>
    /// <returns>True when the type is a service; otherwise false.</returns>
    private static bool IsService(ITypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Interface)
        {
            return true;
        }

        if (type.TypeKind != TypeKind.Class || type.IsRecord || type.SpecialType == SpecialType.System_String)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.SpecialType == SpecialType.System_Collections_IEnumerable)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when the type is the cancellation token; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="cancellationToken">The cancellation token type supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>True when the type is the cancellation token; otherwise false.</returns>
    private static bool IsCancellationToken(ITypeSymbol? type, INamedTypeSymbol? cancellationToken)
    {
        if (type is null)
        {
            return false;
        }

        if (cancellationToken is not null)
        {
            return SymbolEqualityComparer.Default.Equals(type, cancellationToken);
        }

        return type.Name.Equals("CancellationToken", StringComparison.Ordinal);
    }
}
