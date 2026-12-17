using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Analyzers.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2065: a command handler calls at most one mutating act on its loaded aggregate root and keeps state guards in the aggregate.</summary>
/// <follows>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SingleAggregateActAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2065);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the single aggregate act analyzer rule with the compilation
    ///     context. The records load once per compilation, on the first handler the rule reports on.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var options = context.Options;
        var cancellationToken = context.CancellationToken;
        var hasAggregateBase = HasAggregateRootBase(context.Compilation);
        var records = new Lazy<CompilationRecords?>(() => CompilationRecords.Load(options, cancellationToken));
        context.RegisterOperationAction(c => AnalyzeBody(c, scope, hasAggregateBase, records), OperationKind.MethodBody);
    }

    /// <summary>Analyzes the method body for multiple acts on one root and for duplicated state guards.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="hasAggregateBase">True when the compilation or its references declare an AggregateRoot base type.</param>
    /// <param name="records">The consumer's records, loaded once per compilation on the first violation the rule reports.</param>
    private static void AnalyzeBody(OperationAnalysisContext context, FileScope scope, bool hasAggregateBase, Lazy<CompilationRecords?> records)
    {
        if (context.ContainingSymbol is not IMethodSymbol method
            || method.MethodKind != MethodKind.Ordinary
            || method.IsImplicitlyDeclared
            || !scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var handler = method.ContainingType;
        if (handler is null || !IsCommandHandler(handler))
        {
            return;
        }

        if (context.Operation.Syntax is not MethodDeclarationSyntax declaration
            || declaration.Body is null && declaration.ExpressionBody is null
            || context.Operation.SemanticModel is not { } model)
        {
            return;
        }
        var roots = RootSymbols(method, declaration, model, hasAggregateBase);
        if (roots.Count == 0)
        {
            return;
        }

        var rootMap = new Dictionary<ISymbol, ISymbol>(SymbolEqualityComparer.Default);
        foreach (var root in roots)
        {
            rootMap[root] = root;
        }

        MapRootAliases(context.Operation, rootMap);

        var actViolations = new List<(Location Location, string Clause)>();
        CollectActViolations(context.Operation, method, rootMap, context.Compilation, actViolations);

        var guardViolations = new List<(Location Location, string Clause)>();
        CollectGuardViolations(
            declaration, model, new HashSet<ISymbol>(rootMap.Keys, SymbolEqualityComparer.Default), guardViolations);

        foreach (var (location, clause) in guardViolations)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2065, location, handler.Name, clause));
        }

        // An atomic group command may call several acts in one transaction, but it never
        // exempts a duplicated state guard: the guard stays in the aggregate either way.
        if (actViolations.Count == 0 || IsAtomicGroupCommand(handler, records.Value))
        {
            return;
        }

        foreach (var (location, clause) in actViolations)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2065, location, handler.Name, clause));
        }
    }

    /// <summary>Collects a violation for each act after the first on one root.</summary>
    /// <param name="operation">The operation supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="method">The handler method under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="violations">The violations collected so far, as location and clause pairs.</param>
    private static void CollectActViolations(
        IOperation operation, IMethodSymbol method, Dictionary<ISymbol, ISymbol> rootMap, Compilation compilation, List<(Location, string)> violations)
    {
        var actsByRoot = new Dictionary<ISymbol, List<IInvocationOperation>>(SymbolEqualityComparer.Default);
        var visited = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default) { method.OriginalDefinition };
        CollectActs(operation, method.ContainingType, rootMap, actsByRoot, compilation, visited);

        foreach (var pair in actsByRoot)
        {
            var acts = pair.Value;
            if (acts.Count < 2)
            {
                continue;
            }

            var rootTypeName = TypeOfRoot(pair.Key)?.Name ?? pair.Key.Name;
            var first = acts[0];
            for (var index = 1; index < acts.Count; index++)
            {
                var act = acts[index];
                violations.Add((
                    MemberLocation(act),
                    $"invokes multiple acts on '{rootTypeName}' ('{first.TargetMethod.Name}' then '{act.TargetMethod.Name}')"));
            }
        }
    }

    /// <summary>Collects the domain acts on root receivers, grouped by canonical root symbol.</summary>
    /// <param name="operation">The operation supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="handler">The handler type holding the method under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <param name="actsByRoot">The acts collected so far, grouped by root symbol.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="visited">The helper methods on the current expansion stack, by original definition.</param>
    private static void CollectActs(
        IOperation? operation, INamedTypeSymbol? handler, Dictionary<ISymbol, ISymbol> rootMap,
        Dictionary<ISymbol, List<IInvocationOperation>> actsByRoot, Compilation compilation, HashSet<IMethodSymbol> visited)
    {
        if (operation is null || operation is ILocalFunctionOperation)
        {
            return;
        }

        if (operation is IInvocationOperation invocation)
        {
            if (ReceiverSymbol(invocation.Instance) is { } receiver
                && rootMap.TryGetValue(receiver, out var canonical)
                && IsAct(invocation.TargetMethod))
            {
                AddAct(actsByRoot, canonical, invocation);
            }

            ExpandHelperCall(invocation, handler, rootMap, actsByRoot, compilation, visited);
        }

        foreach (var child in operation.ChildOperations)
        {
            CollectActs(child, handler, rootMap, actsByRoot, compilation, visited);
        }
    }

    /// <summary>Returns the symbol an instance operation reads, or null when it reads no local, parameter, field, or property.</summary>
    /// <param name="instance">The receiver operation under inspection, or null when the call has none.</param>
    /// <returns>The receiver symbol, with conversions removed.</returns>
    private static ISymbol? ReceiverSymbol(IOperation? instance)
    {
        while (instance is IConversionOperation conversion)
        {
            instance = conversion.Operand;
        }

        return instance switch
        {
            ILocalReferenceOperation { Local: { } local } => local,
            IParameterReferenceOperation { Parameter: { } parameter } => parameter,
            IFieldReferenceOperation { Field: { } field } => field,
            IPropertyReferenceOperation { Property: { } property } => property,
            _ => null,
        };
    }

    /// <summary>Maps each local assigned from a root (or an alias of one) to that canonical root.</summary>
    /// <param name="operation">The operation supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    private static void MapRootAliases(IOperation? operation, Dictionary<ISymbol, ISymbol> rootMap)
    {
        if (operation is null)
        {
            return;
        }

        if (operation is IVariableDeclarationGroupOperation group)
        {
            foreach (var declaration in group.Declarations)
            {
                foreach (var declarator in declaration.Declarators)
                {
                    if (declarator.Initializer?.Value is { } value
                        && ReceiverSymbol(value) is { } source
                        && rootMap.TryGetValue(source, out var canonical))
                    {
                        rootMap[declarator.Symbol] = canonical;
                    }
                }
            }
        }
        else if (operation is ISimpleAssignmentOperation { Target: ILocalReferenceOperation { Local: { } local }, Value: { } assigned }
            && ReceiverSymbol(assigned) is { } source
            && rootMap.TryGetValue(source, out var canonical))
        {
            rootMap[local] = canonical;
        }

        foreach (var child in operation.ChildOperations)
        {
            MapRootAliases(child, rootMap);
        }
    }

    /// <summary>Expands a call to a helper the handler itself declares, following the roots it passes.</summary>
    /// <param name="invocation">The invocation operation whose target the check reads.</param>
    /// <param name="handler">The handler type holding the method under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <param name="actsByRoot">The acts collected so far, grouped by root symbol.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="visited">The helper methods on the current expansion stack, by original definition.</param>
    private static void ExpandHelperCall(
        IInvocationOperation invocation, INamedTypeSymbol? handler, Dictionary<ISymbol, ISymbol> rootMap,
        Dictionary<ISymbol, List<IInvocationOperation>> actsByRoot, Compilation compilation, HashSet<IMethodSymbol> visited)
    {
        var target = invocation.TargetMethod;
        if (handler is null
            || target.MethodKind is not (MethodKind.Ordinary or MethodKind.LocalFunction)
            || visited.Contains(target.OriginalDefinition)
            || !IsHandlerHelper(target, invocation, handler))
        {
            return;
        }

        foreach (var reference in target.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax();
            SyntaxNode? body = syntax switch
            {
                MethodDeclarationSyntax method => method.Body ?? (SyntaxNode?)method.ExpressionBody?.Expression,
                LocalFunctionStatementSyntax local => local.Body ?? (SyntaxNode?)local.ExpressionBody?.Expression,
                _ => null,
            };
            if (body is null)
            {
                continue;
            }

            var helperMap = new Dictionary<ISymbol, ISymbol>(rootMap, SymbolEqualityComparer.Default);
            foreach (var argument in invocation.Arguments)
            {
                if (argument.Parameter is { } parameter
                    && ReceiverSymbol(argument.Value) is { } passed
                    && rootMap.TryGetValue(passed, out var canonical))
                {
                    helperMap[parameter] = canonical;
                }
            }

#pragma warning disable RS1030 // The expansion reads only the handler own helper bodies.
            var model = compilation.GetSemanticModel(syntax.SyntaxTree);
#pragma warning restore RS1030
            var helperOperation = model.GetOperation(body);
            if (helperOperation is null)
            {
                return;
            }

            visited.Add(target.OriginalDefinition);
            try
            {
                MapRootAliases(helperOperation, helperMap);
                CollectActs(helperOperation, handler, helperMap, actsByRoot, compilation, visited);
            }
            finally
            {
                visited.Remove(target.OriginalDefinition);
            }

            return;
        }
    }

    /// <summary>Returns true when the target is a method the handler type declares and the call runs on the handler itself; otherwise false.</summary>
    /// <param name="target">The invoked method under inspection.</param>
    /// <param name="invocation">The invocation operation whose receiver the check reads.</param>
    /// <param name="handler">The handler type holding the method under inspection.</param>
    /// <returns>True for an instance helper of the handler or a local function inside it.</returns>
    private static bool IsHandlerHelper(IMethodSymbol target, IInvocationOperation invocation, INamedTypeSymbol handler)
    {
        if (target.MethodKind == MethodKind.LocalFunction)
        {
            for (var current = target.ContainingSymbol; current is not null; current = current.ContainingSymbol)
            {
                if (SymbolEqualityComparer.Default.Equals(current, handler))
                {
                    return true;
                }
            }

            return false;
        }

        return (invocation.Instance is null || invocation.Instance is IInstanceReferenceOperation)
            && target.ContainingType is not null
            && SymbolEqualityComparer.Default.Equals(target.ContainingType, handler);
    }

    /// <summary>Adds one act to its root group.</summary>
    /// <param name="actsByRoot">The acts collected so far, grouped by root symbol.</param>
    /// <param name="root">The root symbol the act runs on.</param>
    /// <param name="invocation">The invocation operation whose target the check reads.</param>
    private static void AddAct(Dictionary<ISymbol, List<IInvocationOperation>> actsByRoot, ISymbol root, IInvocationOperation invocation)
    {
        if (!actsByRoot.TryGetValue(root, out var acts))
        {
            acts = [];
            actsByRoot[root] = acts;
        }

        acts.Add(invocation);
    }

    /// <summary>Collects a violation for each handler branch on root state.</summary>
    /// <param name="declaration">The method declaration under inspection.</param>
    /// <param name="model">The semantic model of the declaration tree.</param>
    /// <param name="roots">The root symbols whose state the handler must not branch on.</param>
    /// <param name="violations">The violations collected so far, as location and clause pairs.</param>
    private static void CollectGuardViolations(
        MethodDeclarationSyntax declaration, SemanticModel model, HashSet<ISymbol> roots, List<(Location, string)> violations)
    {
        foreach (var branch in declaration.DescendantNodes().OfType<IfStatementSyntax>())
        {
            foreach (var access in branch.Condition.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
            {
                var accessed = model.GetSymbolInfo(access).Symbol;
                if (accessed is not (IPropertySymbol or IFieldSymbol) || accessed.IsStatic
                    || accessed.Name == "Id"
                    || RootOf(access, model) is not { } root
                    || !roots.Contains(root)
                    || !IsDeclaredOnRootOrBase(accessed.ContainingType, TypeOfRoot(root)))
                {
                    continue;
                }

                violations.Add((
                    access.GetLocation(),
                    $"branches on '{accessed.ContainingType?.Name}' state '{accessed.Name}' instead of leaving the guard to the aggregate act"));
                break;
            }
        }
    }

    /// <summary>Returns the root symbols a handler method loads or receives as its aggregate root.</summary>
    /// <param name="method">The handler method under inspection.</param>
    /// <param name="declaration">The method declaration under inspection.</param>
    /// <param name="model">The semantic model of the declaration tree.</param>
    /// <param name="hasAggregateBase">True when the compilation or its references declare an AggregateRoot base type.</param>
    /// <returns>The parameter and local symbols typed as an aggregate root.</returns>
    private static HashSet<ISymbol> RootSymbols(IMethodSymbol method, MethodDeclarationSyntax declaration, SemanticModel model, bool hasAggregateBase)
    {
        var roots = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

        foreach (var parameter in method.Parameters)
        {
            if (!parameter.IsImplicitlyDeclared && IsRootType(parameter.Type, hasAggregateBase))
            {
                roots.Add(parameter);
            }
        }

        foreach (var declarator in declaration.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            if (model.GetDeclaredSymbol(declarator) is ILocalSymbol local && IsRootType(local.Type, hasAggregateBase))
            {
                roots.Add(local);
            }
        }

        foreach (var designation in declaration.DescendantNodes().OfType<SingleVariableDesignationSyntax>())
        {
            if (model.GetDeclaredSymbol(designation) is ILocalSymbol local && IsRootType(local.Type, hasAggregateBase))
            {
                roots.Add(local);
            }
        }

        if (method.ContainingType is INamedTypeSymbol handler)
        {
            for (var current = handler; current is not null; current = current.BaseType)
            {
                foreach (var field in current.GetMembers().OfType<IFieldSymbol>())
                {
                    if (!field.IsStatic && !field.IsImplicitlyDeclared && IsRootType(field.Type, hasAggregateBase))
                    {
                        roots.Add(field);
                    }
                }

                foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
                {
                    if (!property.IsStatic && !property.IsIndexer && IsRootType(property.Type, hasAggregateBase))
                    {
                        roots.Add(property);
                    }
                }
            }
        }

        return roots;
    }

    /// <summary>Returns true when the compilation or any referenced assembly declares an AggregateRoot generic base type; otherwise false.</summary>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <returns>True when a real AggregateRoot base exists in the compilation graph.</returns>
    private static bool HasAggregateRootBase(Compilation compilation)
    {
        if (compilation.GetSymbolsWithName("AggregateRoot", SymbolFilter.Type)
            .OfType<INamedTypeSymbol>()
            .Any(symbol => symbol.Arity == 1))
        {
            return true;
        }

        foreach (var reference in compilation.References)
        {
            if (compilation.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol assembly
                && ContainsAggregateRootBase(assembly.GlobalNamespace))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the namespace subtree contains a generic AggregateRoot type with one type parameter; otherwise false.</summary>
    /// <param name="space">The namespace to inspect.</param>
    /// <returns>True when AggregateRoot&lt;T&gt; is declared under the namespace.</returns>
    private static bool ContainsAggregateRootBase(INamespaceSymbol space)
    {
        foreach (var type in space.GetTypeMembers("AggregateRoot"))
        {
            if (type.Arity == 1)
            {
                return true;
            }
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            if (ContainsAggregateRootBase(child))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type can serve as a loaded aggregate root; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="hasAggregateBase">True when the compilation graph declares an AggregateRoot base type.</param>
    /// <returns>True for a declared aggregate root (or, in standalone compilations without AggregateRoot, a non-system class filed under a Domain aggregate folder).</returns>
    private static bool IsRootType(ITypeSymbol type, bool hasAggregateBase)
    {
        if (type is not INamedTypeSymbol named
            || named.TypeKind != TypeKind.Class
            || named.IsStatic
            || type.ContainingNamespace.ToDisplayString().StartsWith("System", StringComparison.Ordinal))
        {
            return false;
        }

        if (hasAggregateBase)
        {
            return Aggregates.IsRoot(named);
        }

        // Without a real AggregateRoot base in reach, only a type filed under a Domain
        // aggregate folder may stand in for a loaded root: an ordinary class elsewhere
        // (a command, a result, a service) is not an aggregate the handler acts on.
        return IsUnderDomainAggregateFolder(named)
            && !named.Name.EndsWith("Command", StringComparison.Ordinal)
            && !named.Name.EndsWith("Query", StringComparison.Ordinal)
            && !named.Name.EndsWith("Event", StringComparison.Ordinal)
            && !named.Name.EndsWith("Result", StringComparison.Ordinal)
            && !named.Name.EndsWith("Notification", StringComparison.Ordinal)
            && !named.Name.EndsWith("Repository", StringComparison.Ordinal)
            && !named.Name.EndsWith("Mediator", StringComparison.Ordinal)
            && !named.Name.EndsWith("Session", StringComparison.Ordinal)
            && !named.Name.EndsWith("DbContext", StringComparison.Ordinal)
            && !named.Name.EndsWith("Validator", StringComparison.Ordinal)
            && !named.Name.EndsWith("Parser", StringComparison.Ordinal)
            && !named.Name.EndsWith("DomainService", StringComparison.Ordinal)
            && !named.Name.EndsWith("Options", StringComparison.Ordinal)
            && !named.Name.EndsWith("ReadModel", StringComparison.Ordinal);
    }

    /// <summary>Returns true when any declaring file of the type sits below a Domain aggregate folder: a Domain segment with an aggregate folder and the file beneath it; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a declaring file sits under Domain and its aggregate folder.</returns>
    private static bool IsUnderDomainAggregateFolder(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var segments = (reference.SyntaxTree.FilePath ?? string.Empty).Replace('\\', '/').Split('/');
            for (var index = 0; index + 2 < segments.Length; index++)
            {
                if (segments[index].Equals("Domain", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the method is a state-mutating domain act; otherwise false.</summary>
    /// <param name="method">The invoked method under inspection.</param>
    /// <returns>True for an ordinary instance method that is not a getter, load, or object member.</returns>
    private static bool IsAct(IMethodSymbol method)
    {
        if (method.MethodKind != MethodKind.Ordinary || method.IsStatic || method.ContainingType is null
            || method.ContainingType.SpecialType == SpecialType.System_Object)
        {
            return false;
        }

        var name = method.Name;
        return name is not ("Equals" or "GetHashCode" or "ToString" or "Deconstruct" or "DrainDomainEvents" or "ClearDomainEvents" or "PullDomainEvents")
            && !name.StartsWith("Validate", StringComparison.Ordinal)
            && !name.StartsWith("Check", StringComparison.Ordinal)
            && !name.StartsWith("Require", StringComparison.Ordinal)
            && !name.StartsWith("Ensure", StringComparison.Ordinal)
            && !name.StartsWith("Get", StringComparison.Ordinal)
            && !name.StartsWith("Find", StringComparison.Ordinal)
            && !name.StartsWith("Load", StringComparison.Ordinal)
            && !name.StartsWith("Query", StringComparison.Ordinal)
            && !name.StartsWith("Is", StringComparison.Ordinal)
            && !name.StartsWith("Has", StringComparison.Ordinal)
            && !name.StartsWith("Can", StringComparison.Ordinal)
            && !name.StartsWith("Try", StringComparison.Ordinal)
            && !name.StartsWith("To", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the member's containing type is the root type or one of its base types; otherwise false.</summary>
    /// <param name="containingType">The type declaring the accessed member.</param>
    /// <param name="rootType">The type a root symbol carries, or null when it carries none.</param>
    /// <returns>True when the containing type sits on the root type's base chain.</returns>
    private static bool IsDeclaredOnRootOrBase(ITypeSymbol? containingType, ITypeSymbol? rootType)
    {
        if (containingType is null)
        {
            return false;
        }

        for (ITypeSymbol? current = rootType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(containingType, current))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the root symbol an access starts from, or null when it starts from none.</summary>
    /// <param name="access">The member access under inspection.</param>
    /// <param name="model">The semantic model of the access tree.</param>
    /// <returns>The symbol the leftmost identifier resolves to, or null.</returns>
    private static ISymbol? RootOf(MemberAccessExpressionSyntax access, SemanticModel model)
    {
        ExpressionSyntax current = access.Expression;
        while (current is MemberAccessExpressionSyntax inner)
        {
            if (inner.Expression is ThisExpressionSyntax)
            {
                return model.GetSymbolInfo(inner).Symbol;
            }

            current = inner.Expression;
        }

        return current is IdentifierNameSyntax identifier
            ? model.GetSymbolInfo(identifier).Symbol
            : null;
    }

    /// <summary>Returns the type a root symbol carries.</summary>
    /// <param name="root">The root symbol under inspection.</param>
    /// <returns>The declared type of the local or parameter, or null.</returns>
    private static ITypeSymbol? TypeOfRoot(ISymbol root) => root switch
    {
        ILocalSymbol local => local.Type,
        IParameterSymbol parameter => parameter.Type,
        IFieldSymbol field => field.Type,
        IPropertySymbol property => property.Type,
        _ => null,
    };

    /// <summary>Whether the handler's use case declares an atomic multi-step group, which may call several acts in one transaction.</summary>
    /// <param name="handler">The command handler type whose marks name its use case.</param>
    /// <param name="records">The consumer's records, or null when no project file is in reach.</param>
    /// <returns>True when an implements mark names a use case whose consistency mode is atomic.</returns>
    private static bool IsAtomicGroupCommand(INamedTypeSymbol handler, CompilationRecords? records)
    {
        if (records is null)
        {
            return false;
        }

        foreach (var reference in handler.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not MemberDeclarationSyntax member)
            {
                continue;
            }

            foreach (var mark in MarkReader.Read(member))
            {
                if (mark.Verb != MarkVerb.Implements
                    || !mark.ProvesImplementation
                    || !mark.RecordId.StartsWith(RecordTypes.UseCase + "/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (records.Index.ById(mark.RecordId) is IndexRecord page
                    && page.Type == RecordTypes.UseCase
                    && page.Tree.TryGetProperty(RecordFields.Consistency, out var consistency)
                    && consistency.Kind == JsonKind.Object
                    && consistency.TryGetProperty(RecordFields.Mode, out var mode)
                    && mode.GetString() == "atomic")
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a command handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is command handler; otherwise false.</returns>
    private static bool IsCommandHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("CommandHandler", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "ICommandHandler")
            {
                return true;
            }
        }

        return false;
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
}
