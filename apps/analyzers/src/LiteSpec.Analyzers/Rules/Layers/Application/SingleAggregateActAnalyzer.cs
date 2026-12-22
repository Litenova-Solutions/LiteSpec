using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var hasAggregateBase = HasAggregateRootBase(context.Compilation);
        context.RegisterOperationAction(c => AnalyzeBody(c, scope, hasAggregateBase), OperationKind.MethodBody);
    }

    /// <summary>Analyzes the method body for multiple acts on one root and for duplicated state guards.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="hasAggregateBase">True when the compilation or its references declare an AggregateRoot base type.</param>
    private static void AnalyzeBody(OperationAnalysisContext context, FileScope scope, bool hasAggregateBase)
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

        // A private helper is analyzed through the handler entry point that calls it,
        // so its acts and guards report once at the expanded call.
        if (method.DeclaredAccessibility == Accessibility.Private)
        {
            return;
        }

        if (context.Operation.Syntax is not MethodDeclarationSyntax declaration
            || declaration.Body is null && declaration.ExpressionBody is null
            || context.Operation.SemanticModel is not { } model)
        {
            return;
        }
        var roots = RootSymbols(method, declaration, model, context.Compilation, hasAggregateBase);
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
        var guardSeen = new HashSet<string>(StringComparer.Ordinal);
        CollectOperationGuards(
            context.Operation, handler, rootMap, context.Compilation,
            new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default) { method.OriginalDefinition },
            guardViolations, guardSeen);
        CollectGuardViolations(
            declaration, model, new HashSet<ISymbol>(rootMap.Keys, SymbolEqualityComparer.Default), guardViolations, guardSeen);

        foreach (var (location, clause) in guardViolations)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2065, location, handler.Name, clause));
        }

        // No consistency mode exempts a repeated act on the same root instance or a
        // duplicated state guard: an atomic group may act once on each distinct
        // aggregate instance, and each act group here already holds one root.
        foreach (var (location, clause) in actViolations)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2065, location, handler.Name, clause));
        }
    }

    /// <summary>Collects a violation for each act after the first on one root, and for each separate guard call before an act.</summary>
    /// <param name="operation">The operation supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="method">The handler method under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="violations">The violations collected so far, as location and clause pairs.</param>
    private static void CollectActViolations(
        IOperation operation, IMethodSymbol method, Dictionary<ISymbol, ISymbol> rootMap, Compilation compilation, List<(Location, string)> violations)
    {
        var actsByRoot = new Dictionary<ISymbol, List<(Location Location, string Name)>>(SymbolEqualityComparer.Default);
        var ordered = new List<(ISymbol Root, IInvocationOperation Call, bool IsGuard)>();
        var visited = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default) { method.OriginalDefinition };
        CollectActs(operation, method.ContainingType, rootMap, actsByRoot, ordered, compilation, visited);

        for (var index = 0; index < ordered.Count; index++)
        {
            var entry = ordered[index];
            if (!entry.IsGuard)
            {
                continue;
            }

            var hasLaterAct = ordered.Skip(index + 1).Any(later => !later.IsGuard
                && SymbolEqualityComparer.Default.Equals(later.Root, entry.Root));
            if (hasLaterAct)
            {
                var rootTypeName = TypeOfRoot(entry.Root)?.Name ?? entry.Root.Name;
                violations.Add((
                    MemberLocation(entry.Call),
                    $"calls guard '{entry.Call.TargetMethod.Name}' on '{rootTypeName}' before its act instead of leaving the guard to the act"));
            }
        }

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
                    act.Location,
                    $"invokes multiple acts on '{rootTypeName}' ('{first.Name}' then '{act.Name}')"));
            }
        }
    }

    /// <summary>Collects the domain acts and separate guard calls on root receivers, grouped by canonical root symbol.</summary>
    /// <param name="operation">The operation supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="handler">The handler type holding the method under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <param name="actsByRoot">The acts collected so far, grouped by root symbol.</param>
    /// <param name="ordered">The acts and guard calls in traversal order.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="visited">The helper methods on the current expansion stack, by original definition.</param>
    private static void CollectActs(
        IOperation? operation, INamedTypeSymbol? handler, Dictionary<ISymbol, ISymbol> rootMap,
        Dictionary<ISymbol, List<(Location Location, string Name)>> actsByRoot,
        List<(ISymbol Root, IInvocationOperation Call, bool IsGuard)> ordered,
        Compilation compilation, HashSet<IMethodSymbol> visited)
    {
        if (operation is null || operation is ILocalFunctionOperation)
        {
            return;
        }

        if (operation is IInvocationOperation invocation)
        {
            if (ReceiverSymbol(invocation.Instance) is { } receiver
                && rootMap.TryGetValue(receiver, out var canonical))
            {
                if (IsAct(invocation.TargetMethod))
                {
                    AddAct(actsByRoot, canonical, MemberLocation(invocation), invocation.TargetMethod.Name);
                    ordered.Add((canonical, invocation, IsGuard: false));
                }
                else if (IsSeparateGuard(invocation.TargetMethod))
                {
                    ordered.Add((canonical, invocation, IsGuard: true));
                }
            }
            else if (CanonicalRoot(invocation.Instance, rootMap) is { } mutatedRoot
                && IsCollectionMutation(invocation.TargetMethod))
            {
                AddAct(actsByRoot, mutatedRoot, MemberLocation(invocation), invocation.TargetMethod.Name);
            }

            ExpandHelperCall(invocation, handler, rootMap, actsByRoot, ordered, compilation, visited);
        }
        else if (operation is ISimpleAssignmentOperation simpleAssignment
            && MutationActOf(simpleAssignment.Target, rootMap) is { } simpleAct)
        {
            AddAct(actsByRoot, simpleAct.Root, simpleAct.Location, simpleAct.Name);
        }
        else if (operation is ICompoundAssignmentOperation compoundAssignment
            && MutationActOf(compoundAssignment.Target, rootMap) is { } compoundAct)
        {
            AddAct(actsByRoot, compoundAct.Root, compoundAct.Location, compoundAct.Name);
        }

        foreach (var child in operation.ChildOperations)
        {
            CollectActs(child, handler, rootMap, actsByRoot, ordered, compilation, visited);
        }
    }

    /// <summary>Returns the mutating act a member assignment target performs on its root, or null when the target writes no root member.</summary>
    /// <param name="target">The assignment target operation under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <returns>The canonical root, name location, and member name of the write, or null for a bare local or parameter write.</returns>
    private static (ISymbol Root, Location Location, string Name)? MutationActOf(IOperation target, Dictionary<ISymbol, ISymbol> rootMap)
    {
        switch (UnwrapOperation(target))
        {
            case IPropertyReferenceOperation property when property.Instance is not null:
                return CanonicalRoot(property.Instance, rootMap) is { } propertyRoot
                    ? (propertyRoot, MemberNameLocation(property), property.Property.Name)
                    : null;
            case IFieldReferenceOperation field when field.Instance is not null:
                return CanonicalRoot(field.Instance, rootMap) is { } fieldRoot
                    ? (fieldRoot, MemberNameLocation(field), field.Field.Name)
                    : null;
            case IArrayElementReferenceOperation element:
                return CanonicalRoot(element.ArrayReference, rootMap) is { } elementRoot
                    ? (elementRoot, element.Syntax.GetLocation(), "element")
                    : null;
            default:
                return null;
        }
    }

    /// <summary>Returns the location of the written member name of a member reference.</summary>
    /// <param name="member">The member reference operation under inspection.</param>
    /// <returns>The member name location, or the reference location.</returns>
    private static Location MemberNameLocation(IMemberReferenceOperation member)
    {
        if (member.Syntax is MemberAccessExpressionSyntax access)
        {
            return access.Name.GetLocation();
        }

        if (member.Syntax is MemberBindingExpressionSyntax binding)
        {
            return binding.Name.GetLocation();
        }

        return member.Syntax.GetLocation();
    }

    /// <summary>Returns true when the method mutates a collection it runs on; otherwise false.</summary>
    /// <param name="method">The invoked method under inspection.</param>
    /// <returns>True for Add, Insert, Remove, Clear, and their kin on a collection type.</returns>
    private static bool IsCollectionMutation(IMethodSymbol method)
    {
        if (method.MethodKind != MethodKind.Ordinary || method.IsStatic)
        {
            return false;
        }

        if (method.Name is not ("Add" or "AddRange" or "Insert" or "InsertRange" or "Remove" or "RemoveAt"
            or "RemoveAll" or "Clear" or "Push" or "Pop" or "NonBlockingPush" or "NonBlockingPop"
            or "Enqueue" or "Dequeue" or "TryAdd" or "TryRemove" or "TryTake" or "SetItem" or "UnionWith"
            or "IntersectWith" or "ExceptWith" or "SymmetricExceptWith" or "Sort" or "Reverse"))
        {
            return false;
        }

        var containing = method.ContainingType;
        if (containing is null)
        {
            return false;
        }

        return containing.Name is "List" or "HashSet" or "SortedSet" or "Dictionary" or "SortedDictionary"
            or "Collection" or "ObservableCollection" or "Queue" or "Stack" or "ConcurrentQueue"
            or "ConcurrentStack" or "ConcurrentBag" or "BlockingCollection"
            || ImplementsCollectionContract(containing);
    }

    /// <summary>Returns true when the type implements a generic collection contract; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when one implemented contract is ICollection, IList, IDictionary, ISet, or IReadOnlyCollection with a mutating shape.</returns>
    private static bool ImplementsCollectionContract(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "ICollection" or "IList" or "IDictionary" or "ISet")
            {
                return true;
            }
        }

        return type.Name.EndsWith("Collection", StringComparison.Ordinal)
            || type.Name.EndsWith("List", StringComparison.Ordinal)
            || type.Name.EndsWith("Set", StringComparison.Ordinal)
            || type.Name.EndsWith("Bag", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the method is a separate state guard call on a root; otherwise false.</summary>
    /// <param name="method">The invoked method under inspection.</param>
    /// <returns>True for a Validate, Check, Require, or Ensure call.</returns>
    private static bool IsSeparateGuard(IMethodSymbol method) =>
        method.MethodKind == MethodKind.Ordinary
        && !method.IsStatic
        && (method.Name.StartsWith("Validate", StringComparison.Ordinal)
            || method.Name.StartsWith("Check", StringComparison.Ordinal)
            || method.Name.StartsWith("Require", StringComparison.Ordinal)
            || method.Name.StartsWith("Ensure", StringComparison.Ordinal));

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
    /// <param name="ordered">The acts and guard calls in traversal order.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="visited">The helper methods on the current expansion stack, by original definition.</param>
    private static void ExpandHelperCall(
        IInvocationOperation invocation, INamedTypeSymbol? handler, Dictionary<ISymbol, ISymbol> rootMap,
        Dictionary<ISymbol, List<(Location Location, string Name)>> actsByRoot,
        List<(ISymbol Root, IInvocationOperation Call, bool IsGuard)> ordered,
        Compilation compilation, HashSet<IMethodSymbol> visited)
    {
        var target = invocation.TargetMethod;
        if (handler is null
            || target.MethodKind is not (MethodKind.Ordinary or MethodKind.LocalFunction)
            || visited.Contains(target.OriginalDefinition)
            || !IsHandlerHelper(target, invocation, handler)
            || !TryGetHelperExpansion(invocation, handler, rootMap, compilation, out var helperOperation, out var helperMap))
        {
            return;
        }

        visited.Add(target.OriginalDefinition);
        try
        {
            CollectActs(helperOperation, handler, helperMap, actsByRoot, ordered, compilation, visited);
        }
        finally
        {
            visited.Remove(target.OriginalDefinition);
        }
    }

    /// <summary>Returns the body operation and root map of a handler helper call the handler itself declares.</summary>
    /// <param name="invocation">The invocation operation whose target the check reads.</param>
    /// <param name="handler">The handler type holding the method under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="helperOperation">The helper body operation, when the expansion resolves one.</param>
    /// <param name="helperMap">The root map extended with the roots the call passes, when the expansion resolves one.</param>
    /// <returns>True when the call targets a helper of the handler with a readable body.</returns>
    private static bool TryGetHelperExpansion(
        IInvocationOperation invocation, INamedTypeSymbol handler, Dictionary<ISymbol, ISymbol> rootMap,
        Compilation compilation, out IOperation helperOperation, out Dictionary<ISymbol, ISymbol> helperMap)
    {
        helperOperation = null!;
        helperMap = new Dictionary<ISymbol, ISymbol>(SymbolEqualityComparer.Default);
        var target = invocation.TargetMethod;
        if (target.MethodKind is not (MethodKind.Ordinary or MethodKind.LocalFunction)
            || !IsHandlerHelper(target, invocation, handler))
        {
            return false;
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

            var map = new Dictionary<ISymbol, ISymbol>(rootMap, SymbolEqualityComparer.Default);
            foreach (var argument in invocation.Arguments)
            {
                if (argument.Parameter is { } parameter
                    && ReceiverSymbol(argument.Value) is { } passed
                    && rootMap.TryGetValue(passed, out var canonical))
                {
                    map[parameter] = canonical;
                }
            }

#pragma warning disable RS1030 // The expansion reads only the handler own helper bodies.
            var model = compilation.GetSemanticModel(syntax.SyntaxTree);
#pragma warning restore RS1030
            var operation = model.GetOperation(body);
            if (operation is null)
            {
                return false;
            }

            MapRootAliases(operation, map);
            helperOperation = operation;
            helperMap = map;
            return true;
        }

        return false;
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
    /// <param name="location">The location of the act name.</param>
    /// <param name="name">The act name.</param>
    private static void AddAct(Dictionary<ISymbol, List<(Location Location, string Name)>> actsByRoot, ISymbol root, Location location, string name)
    {
        if (!actsByRoot.TryGetValue(root, out var acts))
        {
            acts = [];
            actsByRoot[root] = acts;
        }

        acts.Add((location, name));
    }

    /// <summary>Collects a violation for each handler branch on root state.</summary>
    /// <param name="declaration">The method declaration under inspection.</param>
    /// <param name="model">The semantic model of the declaration tree.</param>
    /// <param name="roots">The root symbols whose state the handler must not branch on.</param>
    /// <param name="violations">The violations collected so far, as location and clause pairs.</param>
    /// <param name="seen">The guard locations already reported, so the operation and syntax walks report each guard once.</param>
    private static void CollectGuardViolations(
        MethodDeclarationSyntax declaration, SemanticModel model, HashSet<ISymbol> roots, List<(Location, string)> violations, HashSet<string> seen)
    {
        foreach (var branch in declaration.DescendantNodes().OfType<IfStatementSyntax>())
        {
            if (violations.Any(v => v.Item1.SourceTree == branch.SyntaxTree && branch.Condition.Span.Contains(v.Item1.SourceSpan)))
            {
                continue;
            }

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

                AddGuardViolation(
                    violations, seen, access.GetLocation(),
                    $"branches on '{accessed.ContainingType?.Name}' state '{accessed.Name}' instead of leaving the guard to the aggregate act");
                break;
            }
        }
    }

    /// <summary>Adds a guard violation once per location.</summary>
    /// <param name="violations">The violations collected so far, as location and clause pairs.</param>
    /// <param name="seen">The guard locations already reported.</param>
    /// <param name="location">The location of the guard.</param>
    /// <param name="clause">The clause describing the guard.</param>
    private static void AddGuardViolation(List<(Location, string)> violations, HashSet<string> seen, Location location, string clause)
    {
        var key = (location.SourceTree?.FilePath ?? string.Empty) + "|" + location.SourceSpan.Start + ":" + location.SourceSpan.Length;
        if (seen.Add(key))
        {
            violations.Add((location, clause));
        }
    }

    /// <summary>Walks the handler body and its helpers for branches on root-reachable state.</summary>
    /// <param name="operation">The operation under inspection, or null when the compilation does not provide it.</param>
    /// <param name="handler">The handler type holding the method under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="visited">The helper methods on the current expansion stack, by original definition.</param>
    /// <param name="violations">The violations collected so far, as location and clause pairs.</param>
    /// <param name="seen">The guard locations already reported.</param>
    private static void CollectOperationGuards(
        IOperation? operation, INamedTypeSymbol handler, Dictionary<ISymbol, ISymbol> rootMap, Compilation compilation,
        HashSet<IMethodSymbol> visited, List<(Location, string)> violations, HashSet<string> seen)
    {
        if (operation is null || operation is ILocalFunctionOperation)
        {
            return;
        }

        CheckBranch(operation, rootMap, violations, seen);

        if (operation is IInvocationOperation invocation
            && !visited.Contains(invocation.TargetMethod.OriginalDefinition)
            && TryGetHelperExpansion(invocation, handler, rootMap, compilation, out var helperOperation, out var helperMap))
        {
            visited.Add(invocation.TargetMethod.OriginalDefinition);
            try
            {
                CollectOperationGuards(helperOperation, handler, helperMap, compilation, visited, violations, seen);
            }
            finally
            {
                visited.Remove(invocation.TargetMethod.OriginalDefinition);
            }
        }

        foreach (var child in operation.ChildOperations)
        {
            CollectOperationGuards(child, handler, rootMap, compilation, visited, violations, seen);
        }
    }

    /// <summary>Reports a branch on root-reachable state when an arm throws, returns, or acts.</summary>
    /// <param name="operation">The branch operation under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <param name="violations">The violations collected so far, as location and clause pairs.</param>
    /// <param name="seen">The guard locations already reported.</param>
    private static void CheckBranch(
        IOperation operation, Dictionary<ISymbol, ISymbol> rootMap, List<(Location, string)> violations, HashSet<string> seen)
    {
        switch (operation)
        {
            case IConditionalOperation conditional:
                ReportGuard(
                    conditional.Condition, conditional, rootMap, violations, seen,
                    ArmsQualify(conditional.WhenTrue, rootMap) || ArmsQualify(conditional.WhenFalse, rootMap));
                break;
            case ISwitchOperation switchOperation:
                ReportGuard(
                    switchOperation.Value, switchOperation, rootMap, violations, seen,
                    ArmsQualify(switchOperation, rootMap));
                break;
            case ISwitchExpressionOperation switchExpression:
                ReportGuard(
                    switchExpression.Value, switchExpression, rootMap, violations, seen,
                    ArmsQualify(switchExpression, rootMap));
                break;
            case IIsPatternOperation pattern:
                ReportPatternGuard(pattern, rootMap, violations, seen);
                break;
            case ICoalesceOperation coalesce:
                ReportGuard(
                    coalesce.Value, coalesce, rootMap, violations, seen,
                    ArmsQualify(coalesce.WhenNull, rootMap));
                break;
        }
    }

    /// <summary>Reports the first root-reachable state reference in a branch condition when its arms qualify.</summary>
    /// <param name="condition">The branch condition or tested value operation.</param>
    /// <param name="branch">The whole branch operation, whose pattern members count too.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <param name="violations">The violations collected so far, as location and clause pairs.</param>
    /// <param name="seen">The guard locations already reported.</param>
    /// <param name="qualifies">Whether an arm throws, returns, or acts.</param>
    private static void ReportGuard(
        IOperation condition, IOperation branch, Dictionary<ISymbol, ISymbol> rootMap,
        List<(Location, string)> violations, HashSet<string> seen, bool qualifies)
    {
        if (!qualifies || IsNullOnlyCondition(condition))
        {
            return;
        }

        foreach (var reference in RootStateReferences(condition, branch, rootMap))
        {
            AddGuardViolation(
                violations, seen, reference.Location,
                $"branches on '{reference.TypeName}' state '{reference.MemberName}' instead of leaving the guard to the aggregate act");
            return;
        }
    }

    /// <summary>Reports a pattern on root-reachable state when the enclosing conditional arms qualify.</summary>
    /// <param name="pattern">The pattern operation under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <param name="violations">The violations collected so far, as location and clause pairs.</param>
    /// <param name="seen">The guard locations already reported.</param>
    private static void ReportPatternGuard(
        IIsPatternOperation pattern, Dictionary<ISymbol, ISymbol> rootMap, List<(Location, string)> violations, HashSet<string> seen)
    {
        if (IsNullPattern(pattern))
        {
            return;
        }

        for (IOperation? current = pattern.Parent; current is not null; current = current.Parent)
        {
            if (current is IConditionalOperation conditional)
            {
                ReportGuard(
                    pattern, conditional, rootMap, violations, seen,
                    ArmsQualify(conditional.WhenTrue, rootMap) || ArmsQualify(conditional.WhenFalse, rootMap));
                return;
            }
        }
    }

    /// <summary>Returns the root-reachable state references in a condition or tested value.</summary>
    /// <param name="condition">The condition operation under inspection.</param>
    /// <param name="branch">The whole branch operation, whose pattern members count too.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <returns>The member references whose receiver chain bottoms at a root.</returns>
    private static List<(Location Location, string MemberName, string TypeName)> RootStateReferences(
        IOperation condition, IOperation branch, Dictionary<ISymbol, ISymbol> rootMap)
    {
        var references = new List<(Location, string, string)>();
        foreach (var node in condition.DescendantsAndSelf())
        {
            if (node is IPropertyReferenceOperation property
                && !property.Property.IsStatic
                && !property.Property.Name.Equals("Id", StringComparison.Ordinal)
                && !IsIntermediateMemberReceiver(property, condition)
                && ReceiverBottomsAtRoot(property.Instance, rootMap))
            {
                references.Add((node.Syntax.GetLocation(), property.Property.Name, property.Property.ContainingType?.Name ?? string.Empty));
            }
            else if (node is IFieldReferenceOperation field
                && !field.Field.IsStatic
                && !field.Field.Name.Equals("Id", StringComparison.Ordinal)
                && !IsIntermediateMemberReceiver(field, condition)
                && ReceiverBottomsAtRoot(field.Instance, rootMap))
            {
                references.Add((node.Syntax.GetLocation(), field.Field.Name, field.Field.ContainingType?.Name ?? string.Empty));
            }
        }

        foreach (var node in branch.DescendantsAndSelf().OfType<IPropertySubpatternOperation>())
        {
            var patternMember = (node.Member as IMemberReferenceOperation)?.Member;
            if (patternMember is null || patternMember.Name.Equals("Id", StringComparison.Ordinal))
            {
                continue;
            }

            if (!PatternTestsRoot(node, condition, rootMap))
            {
                continue;
            }

            Location location = node.Syntax is SubpatternSyntax subpattern && subpattern.ExpressionColon is not null
                ? subpattern.ExpressionColon.Expression.GetLocation()
                : node.Syntax.GetLocation();
            references.Add((location, patternMember.Name, patternMember.ContainingType?.Name ?? string.Empty));
        }

        return references;
    }

    /// <summary>Returns true when the member reference serves only as the receiver of a longer member reference in the same condition; otherwise false.</summary>
    /// <param name="member">The member reference operation under inspection.</param>
    /// <param name="condition">The enclosing condition operation.</param>
    /// <returns>True when an enclosing property or field reference in the condition reads through this member.</returns>
    private static bool IsIntermediateMemberReceiver(IOperation member, IOperation condition)
    {
        var child = member;
        for (var parent = member.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IConversionOperation or IParenthesizedOperation)
            {
                child = parent;
                continue;
            }

            if (parent is IPropertyReferenceOperation outerProperty && ReferenceEquals(outerProperty.Instance, child))
            {
                if (outerProperty.Property.IsIndexer)
                {
                    child = parent;
                    continue;
                }

                return !outerProperty.Property.IsStatic && !outerProperty.Property.Name.Equals("Id", StringComparison.Ordinal);
            }

            if (parent is IArrayElementReferenceOperation arrayElement && ReferenceEquals(arrayElement.ArrayReference, child))
            {
                child = parent;
                continue;
            }

            if (parent is IImplicitIndexerReferenceOperation implicitIndexer && ReferenceEquals(implicitIndexer.Instance, child))
            {
                child = parent;
                continue;
            }

            if (parent is IFieldReferenceOperation outerField && ReferenceEquals(outerField.Instance, child))
            {
                return !outerField.Field.IsStatic && !outerField.Field.Name.Equals("Id", StringComparison.Ordinal);
            }

            return false;
        }

        return false;
    }

    /// <summary>Returns true when a property pattern tests a value reachable from a root; otherwise false.</summary>
    /// <param name="pattern">The property subpattern operation under inspection.</param>
    /// <param name="condition">The branch condition holding the pattern.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <returns>True when the enclosing pattern tests a root-reachable value.</returns>
    private static bool PatternTestsRoot(IPropertySubpatternOperation pattern, IOperation condition, Dictionary<ISymbol, ISymbol> rootMap)
    {
        for (IOperation? current = pattern.Parent; current is not null; current = current.Parent)
        {
            if (current is IIsPatternOperation tested)
            {
                return ReceiverBottomsAtRoot(tested.Value, rootMap);
            }

            if (current is ISwitchExpressionOperation switchExpr)
            {
                return ReceiverBottomsAtRoot(switchExpr.Value, rootMap);
            }

            if (current is ISwitchOperation switchOp)
            {
                return ReceiverBottomsAtRoot(switchOp.Value, rootMap);
            }

            if (ReferenceEquals(current, condition))
            {
                break;
            }
        }

        return false;
    }

    /// <summary>Returns true when a receiver chain bottoms at a root symbol; otherwise false.</summary>
    /// <param name="instance">The receiver operation under inspection, or null when the call has none.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <returns>True when the chain reaches a root local, parameter, field, or property.</returns>
    private static bool ReceiverBottomsAtRoot(IOperation? instance, Dictionary<ISymbol, ISymbol> rootMap) =>
        CanonicalRoot(instance, rootMap) is not null;

    /// <summary>Returns the canonical root a receiver chain bottoms at, or null when it bottoms at none.</summary>
    /// <param name="instance">The receiver operation under inspection, or null when the call has none.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <returns>The canonical root symbol the chain reaches, or null.</returns>
    private static ISymbol? CanonicalRoot(IOperation? instance, Dictionary<ISymbol, ISymbol> rootMap)
    {
        var current = instance;
        while (current is not null)
        {
            current = UnwrapOperation(current);
            switch (current)
            {
                case IPropertyReferenceOperation property:
                    if (property.Instance is null)
                    {
                        return rootMap.TryGetValue(property.Property, out var propertyRoot) ? propertyRoot : null;
                    }

                    current = property.Instance;
                    break;
                case IFieldReferenceOperation field:
                    if (field.Instance is null)
                    {
                        return rootMap.TryGetValue(field.Field, out var fieldRoot) ? fieldRoot : null;
                    }

                    current = field.Instance;
                    break;
                case IArrayElementReferenceOperation arrayElement:
                    current = arrayElement.ArrayReference;
                    break;
                case IImplicitIndexerReferenceOperation implicitIndexer:
                    current = implicitIndexer.Instance;
                    break;
                case IInvocationOperation invocation:
                    current = invocation.Instance;
                    break;
                default:
                    return ReceiverSymbol(current) is { } symbol && rootMap.TryGetValue(symbol, out var canonical)
                        ? canonical
                        : null;
            }
        }

        return null;
    }

    /// <summary>Returns the underlying operation after stripping conversions and parentheses.</summary>
    /// <param name="operation">The operation to unwrap.</param>
    /// <returns>The unwrapped operation, or null.</returns>
    private static IOperation? UnwrapOperation(IOperation? operation)
    {
        while (operation is IConversionOperation or IParenthesizedOperation)
        {
            operation = operation is IConversionOperation conversion
                ? conversion.Operand
                : ((IParenthesizedOperation)operation).Operand;
        }

        return operation;
    }

    /// <summary>Returns true when an arm subtree throws, returns, or acts on a root; otherwise false.</summary>
    /// <param name="operation">The arm operation under inspection.</param>
    /// <param name="rootMap">The receiver symbols mapped to the canonical root each one aliases.</param>
    /// <returns>True when the arm holds a throw, a return, or a root act.</returns>
    private static bool ArmsQualify(IOperation? operation, Dictionary<ISymbol, ISymbol> rootMap)
    {
        if (operation is null)
        {
            return false;
        }

        foreach (var node in operation.DescendantsAndSelf())
        {
            if (node is IThrowOperation or IReturnOperation)
            {
                return true;
            }

            if (node is IInvocationOperation invocation
                && IsAct(invocation.TargetMethod)
                && ReceiverBottomsAtRoot(invocation.Instance, rootMap))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the condition only tests for null; otherwise false.</summary>
    /// <param name="condition">The condition operation under inspection.</param>
    /// <returns>True for a null equality, a null pattern, or a composition of null tests.</returns>
    private static bool IsNullOnlyCondition(IOperation condition)
    {
        var unwrapped = UnwrapOperation(condition);
        return unwrapped switch
        {
            IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } binary
                => IsNullConstant(binary.LeftOperand) || IsNullConstant(binary.RightOperand),
            IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr } binary
                => IsNullOnlyCondition(binary.LeftOperand) && IsNullOnlyCondition(binary.RightOperand),
            IUnaryOperation { OperatorKind: UnaryOperatorKind.Not } unary => IsNullOnlyCondition(unary.Operand),
            IIsPatternOperation pattern => IsNullPattern(pattern),
            _ => false,
        };
    }

    /// <summary>Returns true when the operation is a null literal; otherwise false.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <returns>True for a null constant.</returns>
    private static bool IsNullConstant(IOperation operation) =>
        UnwrapOperation(operation)?.Syntax is LiteralExpressionSyntax literal
        && literal.IsKind(SyntaxKind.NullLiteralExpression);

    /// <summary>Returns true when the pattern only matches null; otherwise false.</summary>
    /// <param name="pattern">The pattern operation under inspection.</param>
    /// <returns>True for a constant null pattern.</returns>
    private static bool IsNullPattern(IIsPatternOperation pattern) =>
        pattern.Pattern is IConstantPatternOperation { Value: { } value } && IsNullConstant(value);

    /// <summary>Returns the root symbols every method of the handler type loads or receives as its aggregate root.</summary>
    /// <param name="method">The handler method under inspection.</param>
    /// <param name="declaration">The method declaration under inspection.</param>
    /// <param name="model">The semantic model of the declaration tree.</param>
    /// <param name="compilation">The compilation whose semantic models resolve the sibling methods.</param>
    /// <param name="hasAggregateBase">True when the compilation or its references declare an AggregateRoot base type.</param>
    /// <returns>The parameter and local symbols typed as an aggregate root, across the entry method and its helpers.</returns>
    private static HashSet<ISymbol> RootSymbols(IMethodSymbol method, MethodDeclarationSyntax declaration, SemanticModel model, Compilation compilation, bool hasAggregateBase)
    {
        var roots = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

        CollectMethodRoots(method, declaration, model, hasAggregateBase, roots);
        CollectSiblingMethodRoots(method.ContainingType, compilation, hasAggregateBase, roots);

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

    /// <summary>Collects the root parameters and locals of one method into the root set.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <param name="declaration">The method declaration under inspection.</param>
    /// <param name="model">The semantic model of the declaration tree.</param>
    /// <param name="hasAggregateBase">True when the compilation or its references declare an AggregateRoot base type.</param>
    /// <param name="roots">The root symbols collected so far.</param>
    private static void CollectMethodRoots(IMethodSymbol method, MethodDeclarationSyntax declaration, SemanticModel model, bool hasAggregateBase, HashSet<ISymbol> roots)
    {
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
    }

    /// <summary>Collects the root parameters and locals of every sibling method the handler type declares, entry points and private helpers alike.</summary>
    /// <param name="handler">The handler type holding the method under inspection.</param>
    /// <param name="compilation">The compilation whose semantic models resolve the sibling methods.</param>
    /// <param name="hasAggregateBase">True when the compilation or its references declare an AggregateRoot base type.</param>
    /// <param name="roots">The root symbols collected so far.</param>
    private static void CollectSiblingMethodRoots(INamedTypeSymbol? handler, Compilation compilation, bool hasAggregateBase, HashSet<ISymbol> roots)
    {
        if (handler is null)
        {
            return;
        }

        foreach (var reference in handler.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not TypeDeclarationSyntax typeDeclaration)
            {
                continue;
            }

#pragma warning disable RS1030 // The collection reads only the handler own method bodies.
            var model = compilation.GetSemanticModel(typeDeclaration.SyntaxTree);
#pragma warning restore RS1030
            foreach (var sibling in typeDeclaration.Members.OfType<MethodDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(sibling) is IMethodSymbol siblingSymbol)
                {
                    CollectMethodRoots(siblingSymbol, sibling, model, hasAggregateBase, roots);
                }
            }
        }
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
