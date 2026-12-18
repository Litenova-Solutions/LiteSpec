using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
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
        context.RegisterOperationAction(c => AnalyzeInvocation(c, scope), OperationKind.Invocation);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeInvocation(OperationAnalysisContext context, FileScope scope)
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

        if (HasAuditDefinition(context.Compilation, message.Type))
        {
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

    /// <summary>Returns true when a compilation type declares an audit definition for the message; otherwise false.</summary>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <param name="messageType">The handler message type.</param>
    /// <returns>True when a source type implements IAuditDefinition for the message type.</returns>
    private static bool HasAuditDefinition(Compilation compilation, ITypeSymbol messageType) =>
        NamespaceHasAuditDefinition(compilation.SourceModule.GlobalNamespace, messageType);

    /// <summary>Returns true when a namespace subtree declares an audit definition for the message; otherwise false.</summary>
    /// <param name="space">The namespace under inspection.</param>
    /// <param name="messageType">The handler message type.</param>
    /// <returns>True when a type in the subtree implements IAuditDefinition for the message type.</returns>
    private static bool NamespaceHasAuditDefinition(INamespaceSymbol space, ITypeSymbol messageType)
    {
        foreach (var type in space.GetTypeMembers())
        {
            if (TypeHasAuditDefinition(type, messageType))
            {
                return true;
            }
        }

        foreach (var nested in space.GetNamespaceMembers())
        {
            if (NamespaceHasAuditDefinition(nested, messageType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type or a nested type declares an audit definition for the message; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="messageType">The handler message type.</param>
    /// <returns>True when the type implements IAuditDefinition for the message type.</returns>
    private static bool TypeHasAuditDefinition(INamedTypeSymbol type, ITypeSymbol messageType)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.OriginalDefinition.Name.Equals("IAuditDefinition", StringComparison.Ordinal)
                && contract.TypeArguments.Length == 1
                && SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], messageType))
            {
                return true;
            }
        }

        foreach (var nested in type.GetTypeMembers())
        {
            if (TypeHasAuditDefinition(nested, messageType))
            {
                return true;
            }
        }

        return false;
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
