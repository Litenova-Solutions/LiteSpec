using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Analyzers.ModelBridge;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2013: a command handler adds no audit value that the message already carries.</summary>
/// <follows>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerAuditValueAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2013);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the handler audit value analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var model = new Lazy<LiteSpecModelIndex>(
            () => LiteSpecModelIndex.Load(context.Options.AdditionalFiles, context.CancellationToken));
        context.RegisterOperationAction(c => AnalyzeInvocation(c, scope, model), OperationKind.Invocation);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="model">The model bridge index, loaded once per compilation on first use.</param>
    private static void AnalyzeInvocation(OperationAnalysisContext context, FileScope scope, Lazy<LiteSpecModelIndex> model)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        if (invocation.TargetMethod.Name is not ("WithTarget" or "WithReason"))
        {
            return;
        }

        if (ReceiverType(invocation)?.Name != "IAuditScope")
        {
            return;
        }

        var handler = InnermostType(context.ContainingSymbol);
        if (handler == null || !IsCommandHandler(handler))
        {
            return;
        }

        var message = MessageParameter(InnermostMethod(context.ContainingSymbol));
        if (message == null || invocation.Arguments.Length == 0)
        {
            return;
        }

        var isReason = invocation.TargetMethod.Name == "WithReason";
        if (isReason && model.Value.IsRuntimeAuditReason(message.Type.Name))
        {
            return;
        }

        var auditDefinitions = AuditDefinitionsFor(context.Compilation, message.Type);
        if (auditDefinitions.Length > 0)
        {
            if (isReason && !SetsReasonFromMessageOnly(context.Compilation, message.Type, auditDefinitions))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2013, MemberLocation(invocation), handler.Name, invocation.TargetMethod.Name));
            return;
        }

        var assignments = LocalAssignmentsOf(context.Operation);

        // A static call through an unreduced extension method carries the scope as its first argument.
        var first = invocation.Instance == null
            && invocation.TargetMethod.IsExtensionMethod
            && invocation.TargetMethod.ReducedFrom == null
            ? 1
            : 0;

        var sawMessage = false;
        for (var index = first; index < invocation.Arguments.Length; index++)
        {
            if (!ReadsOnlyMessage(invocation.Arguments[index].Value, message, assignments, new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default), ref sawMessage))
            {
                return;
            }
        }

        if (!sawMessage)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2013, MemberLocation(invocation), handler.Name, invocation.TargetMethod.Name));
    }

    /// <summary>Returns the type.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The type, or null when none applies.</returns>
    private static ITypeSymbol? ReceiverType(IInvocationOperation invocation)
    {
        if (invocation.Instance != null)
        {
            return invocation.Instance.Type;
        }

        if (invocation.TargetMethod.IsExtensionMethod
            && invocation.TargetMethod.ReducedFrom == null
            && invocation.Arguments.Length > 0)
        {
            return invocation.Arguments[0].Value.Type;
        }

        return invocation.TargetMethod.ContainingType;
    }

    /// <summary>Returns the parameter.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The parameter, or null when none applies.</returns>
    private static IParameterSymbol? MessageParameter(IMethodSymbol? method)
    {
        if (method == null || method.Parameters.Length == 0)
        {
            return null;
        }

        foreach (var parameter in method.Parameters)
        {
            if (parameter.Type.Name.EndsWith("Command", StringComparison.Ordinal))
            {
                return parameter;
            }
        }

        return method.Parameters[0];
    }

    /// <summary>Returns the single-assignment values of the locals in the enclosing member body.</summary>
    /// <param name="operation">An operation inside the member body.</param>
    /// <returns>The assignment values by local symbol, for locals assigned exactly once.</returns>
    private static Dictionary<ILocalSymbol, IOperation> LocalAssignmentsOf(IOperation operation)
    {
        IOperation root = operation;
        while (root.Parent is not null)
        {
            root = root.Parent;
        }

        var counts = new Dictionary<ILocalSymbol, int>(SymbolEqualityComparer.Default);
        var values = new Dictionary<ILocalSymbol, IOperation>(SymbolEqualityComparer.Default);
        foreach (var candidate in root.DescendantsAndSelf())
        {
            ILocalSymbol? local = null;
            IOperation? assigned = null;
            if (candidate is IVariableDeclaratorOperation declarator && declarator.Initializer?.Value is { } declared)
            {
                local = declarator.Symbol;
                assigned = declared;
            }
            else if (candidate is ISimpleAssignmentOperation assignment
                && assignment.Target is ILocalReferenceOperation target)
            {
                local = target.Local;
                assigned = assignment.Value;
            }

            if (local is null || assigned is null)
            {
                continue;
            }

            counts[local] = counts.TryGetValue(local, out var count) ? count + 1 : 1;
            values[local] = assigned;
        }

        var single = new Dictionary<ILocalSymbol, IOperation>(SymbolEqualityComparer.Default);
        foreach (var pair in values)
        {
            if (counts[pair.Key] == 1)
            {
                single[pair.Key] = pair.Value;
            }
        }

        return single;
    }

    /// <summary>Returns the source types that declare an audit definition for the message.</summary>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <param name="messageType">The handler message type.</param>
    /// <returns>Every source type that implements IAuditDefinition for the message type.</returns>
    private static ImmutableArray<INamedTypeSymbol> AuditDefinitionsFor(Compilation compilation, ITypeSymbol messageType)
    {
        var found = new List<INamedTypeSymbol>();
        CollectAuditDefinitions(compilation.SourceModule.GlobalNamespace, messageType, found);
        return found.ToImmutableArray();
    }

    /// <summary>Collects the audit definitions declared in a namespace subtree for the message.</summary>
    /// <param name="space">The namespace under inspection.</param>
    /// <param name="messageType">The handler message type.</param>
    /// <param name="found">The audit definitions collected so far.</param>
    private static void CollectAuditDefinitions(INamespaceSymbol space, ITypeSymbol messageType, List<INamedTypeSymbol> found)
    {
        foreach (var type in space.GetTypeMembers())
        {
            CollectAuditDefinitions(type, messageType, found);
        }

        foreach (var nested in space.GetNamespaceMembers())
        {
            CollectAuditDefinitions(nested, messageType, found);
        }
    }

    /// <summary>Collects the audit definition declared by a type and its nested types for the message.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="messageType">The handler message type.</param>
    /// <param name="found">The audit definitions collected so far.</param>
    private static void CollectAuditDefinitions(INamedTypeSymbol type, ITypeSymbol messageType, List<INamedTypeSymbol> found)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.OriginalDefinition.Name.Equals("IAuditDefinition", StringComparison.Ordinal)
                && contract.TypeArguments.Length == 1
                && SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], messageType))
            {
                found.Add(type);
                break;
            }
        }

        foreach (var nested in type.GetTypeMembers())
        {
            CollectAuditDefinitions(nested, messageType, found);
        }
    }

    /// <summary>Returns true when an audit definition sets the reason statically from the message only; otherwise false.</summary>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <param name="messageType">The handler message type.</param>
    /// <param name="definitions">The audit definitions declared for the message.</param>
    /// <returns>True when a definition chains a reason selector that reads only its message parameter.</returns>
    private static bool SetsReasonFromMessageOnly(
        Compilation compilation, ITypeSymbol messageType, ImmutableArray<INamedTypeSymbol> definitions)
    {
        foreach (var definition in definitions)
        {
            foreach (var reference in definition.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is not TypeDeclarationSyntax typeDeclaration)
                {
                    continue;
                }

#pragma warning disable RS1030 // The declaration tree belongs to this compilation.
                var model = compilation.GetSemanticModel(typeDeclaration.SyntaxTree);
#pragma warning restore RS1030
                foreach (var candidate in typeDeclaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (model.GetOperation(candidate) is not IInvocationOperation invocation
                        || invocation.TargetMethod.Name is not ("WithReasonFrom" or "WithReasonFromResult"))
                    {
                        continue;
                    }

                    if (SelectorReadsOnlyMessage(invocation, messageType))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when a reason selector invocation reads its reason from the message only; otherwise false.</summary>
    /// <param name="invocation">The reason selector invocation under inspection.</param>
    /// <param name="messageType">The handler message type.</param>
    /// <returns>True when a selector argument is a lambda over the message parameter that reads only that parameter.</returns>
    private static bool SelectorReadsOnlyMessage(IInvocationOperation invocation, ITypeSymbol messageType)
    {
        foreach (var argument in invocation.Arguments)
        {
            var value = UnwrapConversions(argument.Value);
            if (value is IDelegateCreationOperation creation)
            {
                value = UnwrapConversions(creation.Target);
            }

            if (value is not IAnonymousFunctionOperation lambda
                || lambda.Symbol.Parameters.Length == 0
                || lambda.Body is null)
            {
                continue;
            }

            var messageParameter = lambda.Symbol.Parameters[0];
            if (!SymbolEqualityComparer.Default.Equals(messageParameter.Type, messageType))
            {
                continue;
            }

            var sawMessage = false;
            if (ReadsOnlyMessage(
                    lambda.Body, messageParameter,
                    new Dictionary<ILocalSymbol, IOperation>(SymbolEqualityComparer.Default),
                    new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default), ref sawMessage)
                && sawMessage)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the operation under any conversion operations.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <returns>The innermost operand operation.</returns>
    private static IOperation UnwrapConversions(IOperation operation)
    {
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    /// <summary>Returns true when the reads-only-message condition holds; otherwise false.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <param name="message">The message type under inspection.</param>
    /// <param name="assignments">The single-assignment values of locals in the member body.</param>
    /// <param name="visitedLocals">The locals already traced on this path.</param>
    /// <param name="sawMessage">Whether a message handler has been seen in the type.</param>
    /// <returns>True when the reads-only-message condition holds; otherwise false.</returns>
    private static bool ReadsOnlyMessage(
        IOperation operation, IParameterSymbol message, Dictionary<ILocalSymbol, IOperation> assignments,
        HashSet<ILocalSymbol> visitedLocals, ref bool sawMessage)
    {
        switch (operation)
        {
            case IParameterReferenceOperation parameter:
                if (!SymbolEqualityComparer.Default.Equals(parameter.Parameter, message))
                {
                    return false;
                }

                sawMessage = true;
                return true;
            case ILocalReferenceOperation localReference:
                // Only a simple read traces back to the message: a local loaded through a
                // repository call or another invocation keeps its own source, even when the
                // call took a message value as an argument.
                return visitedLocals.Add(localReference.Local)
                    && assignments.TryGetValue(localReference.Local, out var assigned)
                    && IsSimpleTrace(assigned)
                    && ReadsOnlyMessage(assigned, message, assignments, visitedLocals, ref sawMessage);
            case IAnonymousFunctionOperation:
                return false;
            case IFieldReferenceOperation field:
                return field.Field.IsConst
                    || (field.Instance != null && ReadsOnlyMessage(field.Instance, message, assignments, visitedLocals, ref sawMessage));
            case IPropertyReferenceOperation property:
                return property.Instance != null
                    ? ReadsOnlyMessage(property.Instance, message, assignments, visitedLocals, ref sawMessage)
                        && ArgumentsClean(property.Arguments, message, assignments, visitedLocals, ref sawMessage)
                    : InSystem(property.Property.ContainingNamespace);
            case IInvocationOperation invocation:
                if (invocation.Instance != null
                    && !ReadsOnlyMessage(invocation.Instance, message, assignments, visitedLocals, ref sawMessage))
                {
                    return false;
                }

                if (invocation.Instance == null
                    && !InSystem(invocation.TargetMethod.ContainingNamespace))
                {
                    return false;
                }

                return ArgumentsClean(invocation.Arguments, message, assignments, visitedLocals, ref sawMessage);
            case IObjectCreationOperation creation:
                return creation.Type != null
                    && InSystem(creation.Type.ContainingNamespace)
                    && ArgumentsClean(creation.Arguments, message, assignments, visitedLocals, ref sawMessage)
                    && (creation.Initializer == null
                        || ReadsOnlyMessage(creation.Initializer, message, assignments, visitedLocals, ref sawMessage));
            default:
                foreach (var child in operation.ChildOperations)
                {
                    if (!ReadsOnlyMessage(child, message, assignments, visitedLocals, ref sawMessage))
                    {
                        return false;
                    }
                }

                return true;
        }
    }

    /// <summary>Returns true when the assigned value is a simple read a local may trace through; otherwise false.</summary>
    /// <param name="operation">The assigned value under inspection.</param>
    /// <returns>True for a member, parameter, local, literal, conversion, or composed binary or unary read.</returns>
    private static bool IsSimpleTrace(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
        {
            operation = conversion.Operand;
        }

        return operation switch
        {
            IPropertyReferenceOperation or IFieldReferenceOperation or IParameterReferenceOperation
                or ILocalReferenceOperation or ILiteralOperation or IParenthesizedOperation => true,
            IBinaryOperation binary => IsSimpleTrace(binary.LeftOperand) && IsSimpleTrace(binary.RightOperand),
            IUnaryOperation unary => IsSimpleTrace(unary.Operand),
            _ => false,
        };
    }

    /// <summary>Returns true when the arguments-clean condition holds; otherwise false.</summary>
    /// <param name="arguments">The argument list under inspection.</param>
    /// <param name="message">The message type under inspection.</param>
    /// <param name="assignments">The single-assignment values of locals in the member body.</param>
    /// <param name="visitedLocals">The locals already traced on this path.</param>
    /// <param name="sawMessage">Whether a message handler has been seen in the type.</param>
    /// <returns>True when the arguments-clean condition holds; otherwise false.</returns>
    private static bool ArgumentsClean(
        ImmutableArray<IArgumentOperation> arguments, IParameterSymbol message,
        Dictionary<ILocalSymbol, IOperation> assignments, HashSet<ILocalSymbol> visitedLocals, ref bool sawMessage)
    {
        foreach (var argument in arguments)
        {
            if (!ReadsOnlyMessage(argument.Value, message, assignments, visitedLocals, ref sawMessage))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when the in-system condition holds; otherwise false.</summary>
    /// <param name="space">The space supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>True when the in-system condition holds; otherwise false.</returns>
    private static bool InSystem(INamespaceSymbol? space)
    {
        var name = space?.ToDisplayString();
        return name != null
            && (name.Equals("System", StringComparison.Ordinal)
                || name.StartsWith("System.", StringComparison.Ordinal));
    }

    /// <summary>Returns true when the type is command handler; otherwise false.</summary>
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

    /// <summary>Returns the type.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The type, or null when none applies.</returns>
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

    /// <summary>Returns the method.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The method, or null when none applies.</returns>
    private static IMethodSymbol? InnermostMethod(ISymbol symbol)
    {
        for (var current = symbol; current != null; current = current.ContainingSymbol)
        {
            if (current is IMethodSymbol method)
            {
                return method;
            }
        }

        return null;
    }

    /// <summary>Returns the location.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The location.</returns>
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
