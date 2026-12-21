using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2064: an input validator stays structural, holding no repository, write session, mediator, rulebook, or port, and declares at least one rule.</summary>
/// <follows>litespec/core/backend-application#separate-input-validation-from-invariants</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PureInputValidatorAnalyzer : LayerAnalyzer
{
    /// <summary>The input member names that mark a query as paged or filtered.</summary>
    private static readonly ImmutableHashSet<string> PagingOrFilterInputNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Page",
        "PageIndex",
        "PageSize",
        "PageToken",
        "Limit",
        "Offset",
        "Cursor",
        "NextCursor",
        "Filter",
        "SearchText",
        "SortBy",
        "OrderBy",
        "Take",
        "Skip",
        "Criteria");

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
        ImmutableArray.Create(Descriptors.LS2064);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the pure input validator analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeSymbol(c, scope), SymbolKind.Parameter, SymbolKind.Field, SymbolKind.Property);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
        context.RegisterSyntaxNodeAction(c => AnalyzeLocal(c, scope), SyntaxKind.VariableDeclaration);
    }

    /// <summary>Analyzes a parameter, field or property holding a validator dependency.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeSymbol(SymbolAnalysisContext context, FileScope scope)
    {
        var symbol = context.Symbol;
        if (symbol.IsImplicitlyDeclared || !scope.AppliesTo(symbol))
        {
            return;
        }

        ITypeSymbol held;
        INamedTypeSymbol? owner;
        switch (symbol)
        {
            case IParameterSymbol { ContainingSymbol: IMethodSymbol { ContainingType: INamedTypeSymbol containing } } parameter:
                held = parameter.Type;
                owner = containing;
                break;
            case IFieldSymbol field:
                held = field.Type;
                owner = field.ContainingType;
                break;
            case IPropertySymbol property:
                held = property.Type;
                owner = property.ContainingType;
                break;
            case ILocalSymbol local:
                held = local.Type;
                owner = ContainingTypeOf(local);
                break;
            default:
                return;
        }

        if (owner is null || !IsValidator(owner))
        {
            return;
        }

        if (ForbiddenDependencyName(held) is not string dependency || TypeLocation(symbol) is not Location location)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2064, location, owner.Name, $"depends on '{dependency}'"));
    }

    /// <summary>Analyzes a local variable holding a validator dependency.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeLocal(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        var declaration = (VariableDeclarationSyntax)context.Node;
        foreach (var declarator in declaration.Variables)
        {
            if (context.SemanticModel.GetDeclaredSymbol(declarator, context.CancellationToken) is not ILocalSymbol local
                || ContainingTypeOf(local) is not INamedTypeSymbol owner
                || !IsValidator(owner)
                || ForbiddenDependencyName(local.Type) is not string dependency)
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2064, declaration.Type.GetLocation(), owner.Name, $"depends on '{dependency}'"));
        }
    }

    /// <summary>Analyzes a validator for declared rules and a paged or filtered query for its validator.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsImplicitlyDeclared || !scope.AppliesTo(type)
            || type.TypeKind != TypeKind.Class && type.TypeKind != TypeKind.Struct)
        {
            return;
        }

        if (IsValidator(type) && type.TypeKind == TypeKind.Class && !DeclaresARule(type, context.Compilation)
            && TypeLocation(type) is Location validatorLocation)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2064, validatorLocation, type.Name, "declares no validation rules"));
        }

        if (IsQuery(type) && HasPagingOrFilterInput(type) && !IsContractsAssembly(scope.AssemblyName, type))
        {
            var expected = $"{type.Name}Validator";
            var searchSpace = type.ContainingNamespace.Name == "Inputs"
                && type.ContainingNamespace.ContainingNamespace is { IsGlobalNamespace: false } parent
                ? parent
                : type.ContainingNamespace;
            if (!HasQueryValidator(searchSpace, expected)
                && TypeLocation(type) is Location queryLocation)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2064, queryLocation, expected,
                    $"is missing for query '{type.Name}', which declares paging or filter inputs"));
            }
        }
    }

    /// <summary>Returns true when a validator named for the query exists in the query namespace or any namespace nested under it, such as a Validators sub-namespace; otherwise false.</summary>
    /// <param name="space">The query namespace under inspection.</param>
    /// <param name="expected">The validator type name the query requires.</param>
    /// <returns>True when the namespace or a nested namespace declares the validator.</returns>
    private static bool HasQueryValidator(INamespaceSymbol space, string expected)
    {
        if (space.GetMembers(expected).Any())
        {
            return true;
        }

        if (space.IsGlobalNamespace)
        {
            return false;
        }

        foreach (var nested in space.GetNamespaceMembers())
        {
            if (HasQueryValidator(nested, expected))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type lives in a Contracts assembly or Contracts folder, which publishes data only and holds no validators; otherwise false.</summary>
    /// <param name="assemblyName">The assembly name holding the compilation.</param>
    /// <param name="type">The query type under inspection.</param>
    /// <returns>True when the query is published from Contracts.</returns>
    private static bool IsContractsAssembly(string assemblyName, INamedTypeSymbol type)
    {
        if (assemblyName.EndsWith(".Contracts", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (CodeMap.IsContracts(reference.SyntaxTree.FilePath))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is an input validator; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type name ends in Validator or it implements a validator contract.</returns>
    private static bool IsValidator(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("Validator", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Contains("Validator", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a query message; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a query record or class that is not a handler, result, or transport shape.</returns>
    private static bool IsQuery(INamedTypeSymbol type) =>
        type.Name.EndsWith("Query", StringComparison.Ordinal)
        && !type.Name.EndsWith("QueryHandler", StringComparison.Ordinal)
        && !type.Name.EndsWith("QueryResult", StringComparison.Ordinal)
        && !type.Name.EndsWith("QueryString", StringComparison.Ordinal);

    /// <summary>Returns the name of the forbidden dependency a held type carries, or null when it carries none.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The simple name of a repository, write session or context, mediator, rulebook, or port inside the type, following generic collections and arrays.</returns>
    private static string? ForbiddenDependencyName(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
        {
            return ForbiddenDependencyName(array.ElementType);
        }

        var unwrapped = Unwrap(type);
        if (!SymbolEqualityComparer.Default.Equals(unwrapped, type))
        {
            return ForbiddenDependencyName(unwrapped);
        }

        if (IsDirectlyForbidden(type))
        {
            return type.Name;
        }

        if (type is INamedTypeSymbol named)
        {
            foreach (var argument in named.TypeArguments)
            {
                if (ForbiddenDependencyName(argument) is string inner)
                {
                    return inner;
                }
            }
        }

        return null;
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

    /// <summary>Returns true when the type itself is a dependency a validator must not hold; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a repository, write session or context, mediator, rulebook, or port named directly.</returns>
    private static bool IsDirectlyForbidden(ITypeSymbol type)
    {
        var isServiceShape = !IsDataCarrier(type) && !type.IsValueType && type.TypeKind != TypeKind.Enum;

        if (type.Name.EndsWith("Repository", StringComparison.Ordinal)
            || (isServiceShape && type.Name.EndsWith("Session", StringComparison.Ordinal))
            || type.Name.EndsWith("Mediator", StringComparison.Ordinal)
            || type.Name.Equals("IReadDbContext", StringComparison.Ordinal)
            || type.Name.EndsWith("DbContext", StringComparison.Ordinal)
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

        var namespaceName = type.ContainingNamespace.ToDisplayString();
        return (isServiceShape && namespaceName.Split('.').Contains("Ports"))
            || namespaceName.Split('.').Contains("Rulebooks");
    }

    /// <summary>Returns the type holding a local symbol, or null when none does.</summary>
    /// <param name="symbol">The local symbol under inspection.</param>
    /// <returns>The holding named type, or null.</returns>
    private static INamedTypeSymbol? ContainingTypeOf(ISymbol symbol)
    {
        for (var current = symbol.ContainingSymbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol named)
            {
                return named;
            }
        }

        return null;
    }

    /// <summary>Returns true when the type declares paging or filter inputs; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a property names a paging or filter input or carries a filter or paging type.</returns>
    private static bool HasPagingOrFilterInput(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
            {
                if (property.IsStatic || property.IsIndexer)
                {
                    continue;
                }

                var propertyType = Unwrap(property.Type);
                if (PagingOrFilterInputNames.Contains(property.Name)
                    || property.Name.Contains("Filter", StringComparison.Ordinal)
                    || property.Name.Contains("Criteria", StringComparison.Ordinal)
                    || propertyType.Name.Contains("Filter", StringComparison.Ordinal)
                    || propertyType.Name.Contains("Paging", StringComparison.Ordinal)
                    || propertyType.Name.Contains("Criteria", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the validator declares at least one rule; otherwise false.</summary>
    /// <param name="type">The validator under inspection.</param>
    /// <param name="compilation">The compilation whose semantic models resolve the validator bodies.</param>
    /// <returns>True when a constructor declares a fluent rule, or a validation method on the type or a base type branches, throws, declares a fluent rule, records through an Add, Check, Require, or Ensure call, returns a judged condition, or calls a same-type helper that does.</returns>
    private static bool DeclaresARule(INamedTypeSymbol type, Compilation compilation)
    {
        var chain = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var declarations = new List<(TypeDeclarationSyntax Declared, SemanticModel? Model)>();
        var helpers = new Dictionary<string, List<(MethodDeclarationSyntax Method, SemanticModel? Model)>>(StringComparer.Ordinal);
        for (var current = type; current is not null; current = current.BaseType)
        {
            chain.Add(current);
            foreach (var reference in current.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is not TypeDeclarationSyntax declared)
                {
                    continue;
                }

                SemanticModel? model = null;
                if (compilation.SyntaxTrees.Contains(declared.SyntaxTree))
                {
#pragma warning disable RS1030 // The declaration tree belongs to this compilation.
                    model = compilation.GetSemanticModel(declared.SyntaxTree);
#pragma warning restore RS1030
                }

                declarations.Add((declared, model));
                foreach (var method in declared.Members.OfType<MethodDeclarationSyntax>())
                {
                    var name = method.Identifier.ValueText;
                    if (!helpers.TryGetValue(name, out var targets))
                    {
                        targets = [];
                        helpers[name] = targets;
                    }

                    targets.Add((method, model));
                }
            }
        }

        var visited = new HashSet<MethodDeclarationSyntax>();
        foreach (var (declared, model) in declarations)
        {
            foreach (var member in declared.Members.OfType<BaseMethodDeclarationSyntax>())
            {
                var nodes = BodyNodes(member);
                if (nodes.SelectMany(static node => node.DescendantNodesAndSelf()).Any(IsFluentRuleSignal))
                {
                    return true;
                }

                if (member is MethodDeclarationSyntax method
                    && IsValidationMethod(method.Identifier.ValueText)
                    && BodyHasRuleSignal(method, model, helpers, chain, visited))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when a validation method body, or a same-type helper it calls transitively, carries a rule signal; otherwise false.</summary>
    /// <param name="method">The validation or helper method under inspection.</param>
    /// <param name="model">The semantic model of the method tree, or null when none reads there.</param>
    /// <param name="helpers">The methods the type and its bases declare, by name.</param>
    /// <param name="chain">The validator type and its base types.</param>
    /// <param name="visited">The methods already scanned on this search.</param>
    /// <returns>True when the method or a followed helper carries a rule signal.</returns>
    private static bool BodyHasRuleSignal(
        MethodDeclarationSyntax method,
        SemanticModel? model,
        Dictionary<string, List<(MethodDeclarationSyntax Method, SemanticModel? Model)>> helpers,
        HashSet<INamedTypeSymbol> chain,
        HashSet<MethodDeclarationSyntax> visited)
    {
        if (!visited.Add(method))
        {
            return false;
        }

        foreach (var node in BodyNodes(method).SelectMany(static body => body.DescendantNodesAndSelf()))
        {
            if (IsRuleSignal(node, model))
            {
                return true;
            }

            if (node is InvocationExpressionSyntax invocation
                && InvocationName(invocation) is string callee
                && helpers.TryGetValue(callee, out var targets)
                && IsSameTypeCall(invocation, model, chain))
            {
                foreach (var (target, targetModel) in targets)
                {
                    if (BodyHasRuleSignal(target, targetModel, helpers, chain, visited))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when an invocation resolves to a method of the validator chain, or resolves to nothing the model can name; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="model">The semantic model of the invocation tree, or null when none reads there.</param>
    /// <param name="chain">The validator type and its base types.</param>
    /// <returns>True for a same-type helper call or an unresolved call followed by name.</returns>
    private static bool IsSameTypeCall(InvocationExpressionSyntax invocation, SemanticModel? model, HashSet<INamedTypeSymbol> chain)
    {
        if (model?.GetSymbolInfo(invocation).Symbol is IMethodSymbol resolved)
        {
            return resolved.ContainingType is not null && chain.Contains(resolved.ContainingType);
        }

        return true;
    }

    /// <summary>Returns the simple name an invocation calls, or null when it calls no simple member.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The called member name, or null.</returns>
    private static string? InvocationName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        _ => null,
    };

    /// <summary>Returns the body nodes a member declares, or an empty list when it declares none.</summary>
    /// <param name="member">The method or constructor under inspection.</param>
    /// <returns>The body node, or the expression node of an expression body, when the member declares one.</returns>
    private static List<SyntaxNode> BodyNodes(BaseMethodDeclarationSyntax member)
    {
        var nodes = new List<SyntaxNode>();
        if (member.Body is { } body)
        {
            nodes.Add(body);
        }
        else if (member.ExpressionBody is { } expression)
        {
            nodes.Add(expression.Expression);
        }

        return nodes;
    }

    /// <summary>Returns true when the method name reads as the validation entry point; otherwise false.</summary>
    /// <param name="name">The method name under inspection.</param>
    /// <returns>True for Validate, ValidateAsync, and names built on them.</returns>
    private static bool IsValidationMethod(string name) =>
        name.StartsWith("Validate", StringComparison.Ordinal)
        || name.StartsWith("TryValidate", StringComparison.Ordinal)
        || name.Equals("IsValid", StringComparison.Ordinal)
        || name.EndsWith("Validate", StringComparison.Ordinal)
        || name.EndsWith("ValidateAsync", StringComparison.Ordinal);

    /// <summary>Returns true when the node declares a fluent validation rule; otherwise false.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <returns>True for a RuleFor or RuleForEach call.</returns>
    private static bool IsFluentRuleSignal(SyntaxNode node) =>
        node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "RuleFor" or "RuleForEach" } }
        || node is InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "RuleFor" or "RuleForEach" } };

    /// <summary>Returns true when the node can fail validation; otherwise false.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <param name="model">The semantic model of the node tree, or null when none reads there.</param>
    /// <returns>True for a branch, a throw, a fluent rule declaration, a judged return condition, or a resolved call whose name starts with Add, Check, Require, or Ensure.</returns>
    private static bool IsRuleSignal(SyntaxNode node, SemanticModel? model)
    {
        if (node is IfStatementSyntax or ThrowStatementSyntax or ThrowExpressionSyntax)
        {
            return true;
        }

        if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "RuleFor" or "RuleForEach" } })
        {
            return true;
        }

        if (node is InvocationExpressionSyntax invocation)
        {
            var name = model?.GetSymbolInfo(invocation).Symbol is IMethodSymbol resolved
                ? resolved.Name
                : InvocationName(invocation);
            if (name is not null
                && (name.StartsWith("Add", StringComparison.Ordinal)
                    || name.StartsWith("Check", StringComparison.Ordinal)
                    || name.StartsWith("Require", StringComparison.Ordinal)
                    || name.StartsWith("Ensure", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return node is ReturnStatementSyntax { Expression: { } returned }
            && returned.DescendantNodesAndSelf()
                .Any(part => part is BinaryExpressionSyntax or ConditionalExpressionSyntax);
    }

    /// <summary>Returns the unwrapped type: the element type behind a nullable wrapper.</summary>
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

    /// <summary>Returns the location of the declared type or name of a symbol, or null when it has none.</summary>
    /// <param name="symbol">The symbol whose declared location the diagnostic sits on.</param>
    /// <returns>The location of the type or identifier syntax, or null.</returns>
    private static Location? TypeLocation(ISymbol symbol)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax();
            TypeSyntax? type = syntax switch
            {
                ParameterSyntax parameter => parameter.Type,
                VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } => declaration.Type,
                PropertyDeclarationSyntax property => property.Type,
                _ => null,
            };
            if (type is not null)
            {
                return type.GetLocation();
            }

            if (syntax is BaseTypeDeclarationSyntax declared)
            {
                return declared.Identifier.GetLocation();
            }
        }

        return null;
    }
}
