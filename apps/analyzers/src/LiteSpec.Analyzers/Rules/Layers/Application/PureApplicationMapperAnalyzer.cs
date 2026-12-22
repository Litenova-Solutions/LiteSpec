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
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2049: an Application mappings class translates loaded data to results with no tasks, no services, and no refusals.</summary>
/// <follows>litespec/core/backend-application#project-queries-directly</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PureApplicationMapperAnalyzer : LayerAnalyzer
{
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
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2049);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the pure application mapper analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeMethod(c, scope), SymbolKind.Method);
        context.RegisterSymbolAction(c => AnalyzeHeldService(c, scope), SymbolKind.Field, SymbolKind.Property);
        context.RegisterOperationAction(c => AnalyzeThrow(c, scope), OperationKind.Throw);
        context.RegisterOperationAction(c => AnalyzeCreation(c, scope), OperationKind.ObjectCreation);
        context.RegisterOperationAction(c => AnalyzeAppend(c, scope), OperationKind.Invocation);
    }

    /// <summary>Analyzes one method of a mappings class for an asynchronous member or a service parameter.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeMethod(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var method = (IMethodSymbol)context.Symbol;
        if (method.IsImplicitlyDeclared
            || (method.MethodKind != MethodKind.Ordinary && method.MethodKind != MethodKind.Constructor))
        {
            return;
        }

        var mapper = method.ContainingType;
        if (mapper is null || !IsMapper(mapper))
        {
            return;
        }

        if (method.MethodKind == MethodKind.Ordinary && (method.IsAsync || ReturnsTaskLike(method.ReturnType)))
        {
            if (MethodLocation(method) is Location name)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2049, name, mapper.Name, $"declares asynchronous member '{method.Name}'"));
            }
        }

        foreach (var parameter in method.Parameters)
        {
            if (parameter.IsImplicitlyDeclared)
            {
                continue;
            }

            var type = Unwrap(parameter.Type);
            if (!IsServiceDependency(type))
            {
                continue;
            }

            foreach (var declaration in parameter.DeclaringSyntaxReferences)
            {
                if (declaration.GetSyntax() is ParameterSyntax syntax && syntax.Type != null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2049, syntax.Type.GetLocation(), mapper.Name, $"takes '{type.Name}' as a parameter"));
                    break;
                }
            }
        }
    }

    /// <summary>Analyzes one throw of a mappings class for a domain exception or an invalid operation exception.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeThrow(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var mapper = InnermostType(context.ContainingSymbol);
        if (mapper == null || !IsMapper(mapper))
        {
            return;
        }

        var thrown = ((IThrowOperation)context.Operation).Exception;
        while (thrown is IConversionOperation { IsImplicit: true } conversion)
        {
            thrown = conversion.Operand;
        }

        if (thrown?.Type is not INamedTypeSymbol thrownType
            || !(thrownType.Name.EndsWith("DomainException", StringComparison.Ordinal)
                || thrownType.Name.Equals("InvalidOperationException", StringComparison.Ordinal)))
        {
            return;
        }

        var location = thrown is IObjectCreationOperation ? CreationLocation(thrown.Syntax) : thrown.Syntax.GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2049, location, mapper.Name, $"throws '{thrownType.Name}'"));
    }

    /// <summary>Analyzes a field or property held by a mappings class.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeHeldService(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol) || context.Symbol.IsImplicitlyDeclared)
        {
            return;
        }

        INamedTypeSymbol? owner = context.Symbol.ContainingType;
        if (owner is null || !IsMapper(owner))
        {
            return;
        }

        ITypeSymbol? held = context.Symbol switch
        {
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            _ => null,
        };
        if (held is null)
        {
            return;
        }
        var type = Unwrap(held);
        if (!IsServiceDependency(type) || TypeLocation(context.Symbol) is not Location location)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2049, location, owner.Name, $"holds '{type.Name}'"));
    }

    /// <summary>Analyzes a creation inside a mappings class for document building.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeCreation(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var mapper = InnermostType(context.ContainingSymbol);
        if (mapper == null || !IsMapper(mapper))
        {
            return;
        }

        var creation = (IObjectCreationOperation)context.Operation;
        if (creation.Type is null || !IsDocumentBuildingType(creation.Type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2049, CreationLocation(creation.Syntax), mapper.Name, $"creates '{creation.Type.Name}'"));
    }

    /// <summary>Analyzes a text-building call inside a mappings class.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeAppend(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var mapper = InnermostType(context.ContainingSymbol);
        if (mapper == null || !IsMapper(mapper))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        var receiverName = invocation.Instance?.Type?.Name;
        if (receiverName is null && invocation.TargetMethod.IsExtensionMethod && invocation.Arguments.Length > 0)
        {
            receiverName = invocation.Arguments[0].Value.Type?.Name;
        }

        var isBuilderAppend = receiverName?.Equals("StringBuilder", StringComparison.Ordinal) == true
            && invocation.TargetMethod.Name is "Append" or "AppendLine" or "AppendFormat";
        var isXmlWrite = receiverName?.Contains("XmlWriter", StringComparison.Ordinal) == true
            || invocation.TargetMethod.ContainingType?.Name.Contains("XmlWriter", StringComparison.Ordinal) == true;
        if (!isBuilderAppend && !isXmlWrite)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2049, MemberLocation(invocation), mapper.Name, $"calls '{invocation.TargetMethod.Name}'"));
    }

    /// <summary>Returns true when the type builds text or a document; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a text builder, an XML document type, or a JSON document type.</returns>
    private static bool IsDocumentBuildingType(ITypeSymbol type) =>
        type.Name is "StringBuilder" or "XmlDocument" or "XDocument" or "XElement" or "JsonDocument"
            or "JsonObject" or "JsonArray" or "JObject" or "JArray"
        || type.Name.Contains("XmlWriter", StringComparison.Ordinal);

    /// <summary>Returns true when the type is an Application mappings class; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type name ends in Mappings.</returns>
    private static bool IsMapper(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class && type.Name.EndsWith("Mappings", StringComparison.Ordinal);

    /// <summary>Returns true when the return type is task-like; otherwise false.</summary>
    /// <param name="returns">The return type under inspection.</param>
    /// <returns>True for Task, ValueTask, or an asynchronous stream.</returns>
    private static bool ReturnsTaskLike(ITypeSymbol returns) =>
        returns.Name is "Task" or "ValueTask" or "IAsyncEnumerable";

    /// <summary>Returns true when the type is a service a mapper must not take; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a repository, session, mediator, read context, rulebook, or port.</returns>
    private static bool IsServiceDependency(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
        {
            return IsServiceDependency(array.ElementType);
        }

        if (type is IPointerTypeSymbol pointer)
        {
            return IsServiceDependency(pointer.PointedAtType);
        }

        if (IsDirectServiceDependency(type))
        {
            return true;
        }

        if (type is INamedTypeSymbol named
            && HoldsServiceDependency(named, depth: 0, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default)))
        {
            return true;
        }

        return false;
    }

    /// <summary>Returns true when the type directly names a service a mapper must not take; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a repository, session, mediator, read context, database context, service, rulebook, or port.</returns>
    private static bool IsDirectServiceDependency(ITypeSymbol type)
    {
        var isDomainAggregateOrEntity = type.TypeKind == TypeKind.Class
            && type.ContainingNamespace is { } ns
            && ns.ToDisplayString().Split('.').Contains("Domain");
        var isServiceShape = !type.IsRecord && !IsDataCarrier(type) && !type.IsValueType && type.TypeKind != TypeKind.Enum && !isDomainAggregateOrEntity;

        if (type.Name.EndsWith("Repository", StringComparison.Ordinal)
            || (isServiceShape && type.Name.EndsWith("Session", StringComparison.Ordinal))
            || type.Name.EndsWith("Mediator", StringComparison.Ordinal)
            || type.Name.Equals("IReadDbContext", StringComparison.Ordinal)
            || type.Name.EndsWith("DbContext", StringComparison.Ordinal)
            || type.Name.EndsWith("Service", StringComparison.Ordinal)
            || type.Name.Contains("Rulebook", StringComparison.Ordinal))
        {
            return true;
        }

        if (type is INamedTypeSymbol named)
        {
            for (var current = named; current != null; current = current.BaseType)
            {
                if (current.Name.Equals("DbContext", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return isServiceShape
            && type.ContainingNamespace is { } containingNamespace
            && containingNamespace.ToDisplayString().Split('.').Contains("Ports");
    }

    /// <summary>Returns true when the type is a data carrier by its folder or its code kind; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a declaring file sits in a data carrier folder or the kind reader reads a data kind; otherwise false.</returns>
    private static bool IsDataCarrier(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        foreach (var reference in named.DeclaringSyntaxReferences)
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

        var kind = KindReader.KindOf(named, KindContext.Empty);
        return kind is { } found && DataCarrierKinds.Contains(found);
    }

    /// <summary>Returns true when the type holds a service dependency through its members; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="depth">The current unwrapping depth.</param>
    /// <param name="visited">The types already visited on this walk.</param>
    /// <returns>True when a member, transitively within three steps, is a direct service dependency.</returns>
    private static bool HoldsServiceDependency(INamedTypeSymbol type, int depth, HashSet<INamedTypeSymbol> visited)
    {
        if (depth > 3 || !visited.Add(type.OriginalDefinition))
        {
            return false;
        }

        foreach (var memberType in MemberTypesOf(type))
        {
            var member = Unwrap(memberType);
            if (IsDirectServiceDependency(member))
            {
                return true;
            }

            if (member is INamedTypeSymbol nested && HoldsServiceDependency(nested, depth + 1, visited))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the member types a wrapper type exposes.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The property, field, and constructor parameter types.</returns>
    private static IEnumerable<ITypeSymbol> MemberTypesOf(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IPropertySymbol { IsStatic: false } property)
            {
                yield return property.Type;
            }
            else if (member is IFieldSymbol { IsStatic: false } field)
            {
                yield return field.Type;
            }
        }

        foreach (var constructor in type.InstanceConstructors)
        {
            foreach (var parameter in constructor.Parameters)
            {
                yield return parameter.Type;
            }
        }
    }

    /// <summary>Returns the location of the declared type of a field or property, or null when it has none.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The location of the type syntax, or null.</returns>
    private static Location? TypeLocation(ISymbol symbol)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            TypeSyntax? type = reference.GetSyntax() switch
            {
                VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } => declaration.Type,
                PropertyDeclarationSyntax property => property.Type,
                _ => null,
            };
            if (type is not null)
            {
                return type.GetLocation();
            }
        }

        return null;
    }

    /// <summary>Returns the location of the invoked method name.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The location of the method name.</returns>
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

    /// <summary>Returns the type behind a nullable wrapper.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The type behind the nullable wrapper, or the type itself.</returns>
    private static ITypeSymbol Unwrap(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && named.TypeArguments.Length == 1)
        {
            return named.TypeArguments[0];
        }

        return type;
    }

    /// <summary>Returns the innermost named type containing a symbol.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The nearest containing named type, or null when the symbol sits outside any named type.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol symbol)
    {
        for (var current = symbol; current != null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns the location of a method name.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The location of the method name, or null when it has none.</returns>
    private static Location? MethodLocation(IMethodSymbol method)
    {
        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is MethodDeclarationSyntax syntax)
            {
                return syntax.Identifier.GetLocation();
            }
        }

        return null;
    }

    /// <summary>Returns the location of a created type name.</summary>
    /// <param name="syntax">The syntax node under inspection.</param>
    /// <returns>The location of the created type name, or the syntax location when the creation names no type.</returns>
    private static Location CreationLocation(SyntaxNode syntax) =>
        syntax is ObjectCreationExpressionSyntax creation && !creation.Type.IsMissing
            ? creation.Type.GetLocation()
            : syntax.GetLocation();
}
