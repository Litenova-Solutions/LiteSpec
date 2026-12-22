using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2063: a tenant-scoped query handler filters Marten Query calls by tenant with a Where predicate or ForTenant.</summary>
/// <follows>litespec/core/tenancy#scope-tenant-owned-records</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class QueryTenantFilterAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2063);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the query tenant filter analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var reach = TenancyReach.For(context.Compilation, context.Options, context.CancellationToken);
        context.RegisterOperationAction(c => Analyze(c, scope, reach), OperationKind.Invocation);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="reach">The tenancy reach each tenancy definition declares for its message.</param>
    private static void Analyze(OperationAnalysisContext context, FileScope scope, TenancyReach reach)
    {
        if (context.Operation.Syntax is null || !scope.AppliesTo(context.Operation.Syntax.SyntaxTree))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (method.TypeArguments.Length != 1
            || !(method.Name.Equals("Query", StringComparison.Ordinal)
                || method.Name.Equals("Set", StringComparison.Ordinal)))
        {
            return;
        }

        var isMartenQuery = method.Name.Equals("Query", StringComparison.Ordinal)
            && MartenQuerySurface.IsMartenSessionCall(method, invocation);
        var isReadContextQuery = method.Name.Equals("Query", StringComparison.Ordinal)
            && IsReadContextCall(method, invocation);
        var isContextSet = method.Name.Equals("Set", StringComparison.Ordinal)
            && IsDbContextSetCall(method, invocation);
        if (!isMartenQuery && !isReadContextQuery && !isContextSet)
        {
            return;
        }

        var holder = InnermostType(context.ContainingSymbol);
        if (holder is null || !IsQueryHandler(holder))
        {
            return;
        }

        if (method.TypeArguments[0] is not INamedTypeSymbol document)
        {
            return;
        }

        if (!IsTenantScoped(holder, document, reach))
        {
            return;
        }

        if (HasTenantFilter(invocation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2063, MemberLocation(invocation), holder.Name, document.Name));
    }

    /// <summary>Returns true when the call runs on the read context; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <param name="invocation">The invocation operation whose receiver the check reads.</param>
    /// <returns>True when the containing type or the receiver is the read context.</returns>
    private static bool IsReadContextCall(IMethodSymbol method, IInvocationOperation invocation)
    {
        if (method.ContainingType?.Name.Equals("IReadDbContext", StringComparison.Ordinal) == true)
        {
            return true;
        }

        return invocation.Instance?.Type is { } receiver && NamesReadContext(receiver);
    }

    /// <summary>Returns true when the type names or reaches the read context; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is or implements the read context.</returns>
    private static bool NamesReadContext(ITypeSymbol type)
    {
        if (type.Name.Equals("IReadDbContext", StringComparison.Ordinal))
        {
            return true;
        }

        return type is INamedTypeSymbol named
            && named.AllInterfaces.Any(contract => contract.Name.Equals("IReadDbContext", StringComparison.Ordinal));
    }

    /// <summary>Returns true when the call is DbContext.Set on a database context; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <param name="invocation">The invocation operation whose receiver the check reads.</param>
    /// <returns>True when the containing type or the receiver is a database context.</returns>
    private static bool IsDbContextSetCall(IMethodSymbol method, IInvocationOperation invocation)
    {
        if (IsDbContextLike(method.ContainingType))
        {
            return true;
        }

        return invocation.Instance?.Type is { } receiver && IsDbContextLike(receiver);
    }

    /// <summary>Returns true when the type is a database context; otherwise false.</summary>
    /// <param name="type">The type under inspection, or null.</param>
    /// <returns>True when the type is DbContext, ends in DbContext, or derives from DbContext.</returns>
    private static bool IsDbContextLike(ITypeSymbol? type)
    {
        for (ITypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            if (current.Name.Equals("DbContext", StringComparison.Ordinal)
                || current.Name.EndsWith("DbContext", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the handler is tenant-scoped; otherwise false.</summary>
    /// <param name="holder">The query handler type holding the query call.</param>
    /// <param name="document">The queried document type.</param>
    /// <param name="reach">The tenancy reach the message tenancy definitions and records declare.</param>
    /// <returns>True when a required tenancy, a tenant identifier on the message or document, or a held tenant value scopes the handler.</returns>
    private static bool IsTenantScoped(INamedTypeSymbol holder, INamedTypeSymbol document, TenancyReach reach)
    {
        var message = MessageTypeOf(holder);
        if (message is not null)
        {
            var requirement = reach.Resolve(message, holder);
            if (requirement == TenancyReach.Requirement.Required)
            {
                return true;
            }

            if (requirement == TenancyReach.Requirement.CrossTenant || requirement == TenancyReach.Requirement.NoTenant)
            {
                return false;
            }
        }

        if (message is not null && HasTenantIdentifier(message))
        {
            return true;
        }

        if (HasTenantIdentifier(document))
        {
            return true;
        }

        return HolderHoldsTenant(holder);
    }

    /// <summary>Returns true when the handler holds a tenant value; otherwise false.</summary>
    /// <param name="holder">The query handler type under inspection.</param>
    /// <returns>True when a field, property, constructor parameter, or method parameter carries a tenant identifier.</returns>
    private static bool HolderHoldsTenant(INamedTypeSymbol holder)
    {
        foreach (var member in holder.GetMembers())
        {
            if (member is IFieldSymbol field && IsTenantIdentifier(field.Name, field.Type))
            {
                return true;
            }

            if (member is IPropertySymbol property && IsTenantIdentifier(property.Name, property.Type))
            {
                return true;
            }

            if (member is IMethodSymbol method)
            {
                foreach (var parameter in method.Parameters)
                {
                    if (IsTenantIdentifier(parameter.Name, parameter.Type))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type declares a tenant identifier member; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a property or field names or types a tenant identifier.</returns>
    private static bool HasTenantIdentifier(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IPropertySymbol property && IsTenantIdentifier(property.Name, property.Type))
                {
                    return true;
                }

                if (member is IFieldSymbol field && IsTenantIdentifier(field.Name, field.Type))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the name or type identifies a tenant; otherwise false.</summary>
    /// <param name="name">The member or parameter name.</param>
    /// <param name="type">The member or parameter type.</param>
    /// <returns>True when the name or type carries the tenant term or the implied workspace term.</returns>
    private static bool IsTenantIdentifier(string name, ITypeSymbol? type)
    {
        if (name.IndexOf("Tenant", StringComparison.OrdinalIgnoreCase) >= 0
            || name.Equals("Workspace", StringComparison.Ordinal)
            || name.Equals("WorkspaceId", StringComparison.Ordinal))
        {
            return true;
        }

        var typeName = (type as INamedTypeSymbol)?.Name ?? type?.Name ?? string.Empty;
        return typeName.IndexOf("Tenant", StringComparison.OrdinalIgnoreCase) >= 0
            || typeName.Equals("WorkspaceId", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the query operation is tenant-filtered; otherwise false.</summary>
    /// <param name="invocation">The Query invocation operation under inspection.</param>
    /// <returns>True when the receiver chain, the enclosing chain, or a use of an assigned local filters by tenant.</returns>
    private static bool HasTenantFilter(IInvocationOperation invocation)
    {
        if (ReceiverChainHasForTenant(invocation))
        {
            return true;
        }

        if (ChainHasTenantFilter(invocation))
        {
            return true;
        }

        var local = AssignedLocalOf(invocation);
        if (local is null)
        {
            return false;
        }

        var root = EnclosingRootOf(invocation);
        foreach (var operation in root.Descendants())
        {
            if (operation is ILocalReferenceOperation reference
                && SymbolEqualityComparer.Default.Equals(reference.Local, local)
                && ChainHasTenantFilter(reference))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the receiver chain runs ForTenant before Query, including through local or parameter assignments; otherwise false.</summary>
    /// <param name="invocation">The Query invocation operation whose receiver chain the check reads.</param>
    /// <returns>True when an invocation named ForTenant sits in the receiver chain.</returns>
    private static bool ReceiverChainHasForTenant(IInvocationOperation invocation) =>
        OperationHasForTenant(
            ReceiverOf(invocation),
            EnclosingRootOf(invocation),
            new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default),
            new HashSet<IParameterSymbol>(SymbolEqualityComparer.Default));

    /// <summary>Returns true when the receiver operation or its assigned session originates from a ForTenant invocation; otherwise false.</summary>
    /// <param name="operation">The receiver operation under inspection.</param>
    /// <param name="root">The root operation of the enclosing member body.</param>
    /// <param name="visitedLocals">Locals already inspected along the current path.</param>
    /// <param name="visitedParameters">Parameters already inspected along the current path.</param>
    /// <returns>True when a ForTenant invocation appears along the receiver chain or assigned session source.</returns>
    private static bool OperationHasForTenant(
        IOperation? operation,
        IOperation root,
        HashSet<ILocalSymbol> visitedLocals,
        HashSet<IParameterSymbol> visitedParameters)
    {
        operation = Unwrap(operation);
        while (operation is IAwaitOperation awaitOperation)
        {
            operation = Unwrap(awaitOperation.Operation);
        }

        switch (operation)
        {
            case IInvocationOperation step:
                if (step.TargetMethod.Name.Equals("ForTenant", StringComparison.Ordinal))
                {
                    return true;
                }

                return OperationHasForTenant(ReceiverOf(step), root, visitedLocals, visitedParameters);

            case ILocalReferenceOperation localReference:
                if (!visitedLocals.Add(localReference.Local))
                {
                    return false;
                }

                return AssignedValuesOf(localReference.Local, root)
                    .Any(assigned => OperationHasForTenant(assigned, root, visitedLocals, visitedParameters));

            case IParameterReferenceOperation parameterReference:
                if (!visitedParameters.Add(parameterReference.Parameter))
                {
                    return false;
                }

                return AssignedValuesOf(parameterReference.Parameter, root)
                    .Any(assigned => OperationHasForTenant(assigned, root, visitedLocals, visitedParameters));

            case IPropertyReferenceOperation property:
                return property.Instance is not null
                    && OperationHasForTenant(property.Instance, root, visitedLocals, visitedParameters);

            case IFieldReferenceOperation field:
                return field.Instance is not null
                    && OperationHasForTenant(field.Instance, root, visitedLocals, visitedParameters);

            default:
                return false;
        }
    }

    /// <summary>Returns true when the enclosing invocation chain filters by tenant; otherwise false.</summary>
    /// <param name="start">The operation the upward chain walk starts from.</param>
    /// <returns>True when an enclosing ForTenant call or a Where predicate referencing the tenant is found.</returns>
    private static bool ChainHasTenantFilter(IOperation start)
    {
        IOperation current = start;
        var root = EnclosingRootOf(start);
        while (current.Parent is { } parent)
        {
            if (parent is IInvocationOperation step)
            {
                if (!IsSourceOf(current, step))
                {
                    break;
                }

                if (step.TargetMethod.Name.Equals("ForTenant", StringComparison.Ordinal))
                {
                    return true;
                }

                if (step.TargetMethod.Name.Equals("Where", StringComparison.Ordinal)
                    && PredicateHasTenantEquality(step, root))
                {
                    return true;
                }

                current = step;
                continue;
            }

            if (parent is IArgumentOperation or IConversionOperation or IParenthesizedOperation)
            {
                current = parent;
                continue;
            }

            break;
        }

        return false;
    }

    /// <summary>Returns true when the operation is the receiver or first source argument of the invocation; otherwise false.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <param name="invocation">The invocation the operation feeds.</param>
    /// <returns>True when the operation is the invocation instance or its first static argument.</returns>
    private static bool IsSourceOf(IOperation operation, IInvocationOperation invocation)
    {
        var unwrapped = Unwrap(operation is IArgumentOperation argument ? argument.Value : operation);
        if (invocation.Instance is not null)
        {
            return !ReferenceEquals(unwrapped, null) && EqualsOperation(unwrapped, Unwrap(invocation.Instance));
        }

        if (invocation.TargetMethod.IsStatic && invocation.TargetMethod.IsExtensionMethod)
        {
            var source = SourceArgumentOf(invocation);
            return source is not null && EqualsOperation(unwrapped, Unwrap(source));
        }

        return false;
    }

    /// <summary>Returns true when two operations are the same operation; otherwise false.</summary>
    /// <param name="first">The first operation.</param>
    /// <param name="second">The second operation, or null.</param>
    /// <returns>True when both operations are the same node.</returns>
    private static bool EqualsOperation(IOperation? first, IOperation? second) =>
        first is not null && ReferenceEquals(first, second);

    /// <summary>Returns true when a Where predicate compares a tenant member with an equal tenant value; otherwise false.</summary>
    /// <param name="where">The Where invocation whose predicate arguments the check reads.</param>
    /// <param name="root">The root operation of the enclosing member body.</param>
    /// <returns>True when a predicate argument, or an assigned predicate local it names, holds a tenant equality outside any disjunction.</returns>
    private static bool PredicateHasTenantEquality(IInvocationOperation where, IOperation root)
    {
        foreach (var argument in where.Arguments)
        {
            if (where.TargetMethod.IsStatic && argument.Parameter is { Ordinal: 0 } && where.TargetMethod.IsExtensionMethod)
            {
                continue;
            }

            var value = argument.Value;
            if (SubtreeHasTenantEquality(value))
            {
                return true;
            }

            foreach (var operation in value.DescendantsAndSelf())
            {
                if (operation is ILocalReferenceOperation reference
                    && AssignedValuesOf(reference.Local, root).Any(SubtreeHasTenantEquality))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the operation subtree holds a tenant equality outside any disjunction; otherwise false.</summary>
    /// <param name="operation">The predicate operation under inspection.</param>
    /// <returns>True when an equality compares two tenant references and no enclosing operation in the subtree is a disjunction.</returns>
    private static bool SubtreeHasTenantEquality(IOperation operation)
    {
        foreach (var candidate in operation.DescendantsAndSelf())
        {
            IOperation? left = null;
            IOperation? right = null;
            if (candidate is IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals } binary)
            {
                left = binary.LeftOperand;
                right = binary.RightOperand;
            }
            else if (candidate is IInvocationOperation invocation
                && IsEqualsCall(invocation, out var instanceSide, out var argumentSide))
            {
                left = instanceSide;
                right = argumentSide;
            }

            if (left is null || right is null)
            {
                continue;
            }

            if (IsUnderDisjunction(candidate, operation))
            {
                continue;
            }

            if (SubtreeReferencesTenant(left) && SubtreeReferencesTenant(right))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the operation is an Equals call and reads its two compared sides; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="instanceSide">The receiver side, when the call reads one.</param>
    /// <param name="argumentSide">The argument side, when the call reads one.</param>
    /// <returns>True for an instance or static Equals call with two sides.</returns>
    private static bool IsEqualsCall(IInvocationOperation invocation, out IOperation? instanceSide, out IOperation? argumentSide)
    {
        instanceSide = null;
        argumentSide = null;
        if (!invocation.TargetMethod.Name.Equals("Equals", StringComparison.Ordinal))
        {
            return false;
        }

        if (invocation.Instance is not null && invocation.Arguments.Length > 0)
        {
            instanceSide = invocation.Instance;
            argumentSide = invocation.Arguments[0].Value;
            return true;
        }

        if (invocation.TargetMethod.IsStatic && invocation.Arguments.Length >= 2)
        {
            instanceSide = invocation.Arguments[0].Value;
            argumentSide = invocation.Arguments[1].Value;
            return true;
        }

        return false;
    }

    /// <summary>Returns true when an ancestor within the predicate root is a disjunction; otherwise false.</summary>
    /// <param name="candidate">The equality operation under inspection.</param>
    /// <param name="root">The predicate root operation.</param>
    /// <returns>True when a conditional-or operation encloses the candidate below the root.</returns>
    private static bool IsUnderDisjunction(IOperation candidate, IOperation root)
    {
        for (IOperation? current = candidate.Parent; current is not null; current = current.Parent)
        {
            if (current is IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalOr })
            {
                return true;
            }

            if (ReferenceEquals(current, root))
            {
                break;
            }
        }

        return false;
    }

    /// <summary>Returns the values assigned to a local in the member body.</summary>
    /// <param name="local">The local symbol under inspection.</param>
    /// <param name="root">The root operation of the enclosing member body.</param>
    /// <returns>The assigned value operations.</returns>
    private static IEnumerable<IOperation> AssignedValuesOf(ILocalSymbol local, IOperation root)
    {
        foreach (var operation in root.Descendants())
        {
            IOperation? assigned = operation switch
            {
                IVariableDeclaratorOperation declarator
                    when SymbolEqualityComparer.Default.Equals(declarator.Symbol, local) => declarator.Initializer?.Value,
                ISimpleAssignmentOperation assignment
                    when assignment.Target is ILocalReferenceOperation assignedLocal
                    && SymbolEqualityComparer.Default.Equals(assignedLocal.Local, local) => assignment.Value,
                _ => null,
            };
            if (assigned is not null)
            {
                yield return assigned;
            }
        }
    }

    /// <summary>Returns the values assigned to a parameter in the member body.</summary>
    /// <param name="parameter">The parameter symbol under inspection.</param>
    /// <param name="root">The root operation of the enclosing member body.</param>
    /// <returns>The assigned value operations.</returns>
    private static IEnumerable<IOperation> AssignedValuesOf(IParameterSymbol parameter, IOperation root)
    {
        foreach (var operation in root.Descendants())
        {
            if (operation is ISimpleAssignmentOperation assignment
                && assignment.Target is IParameterReferenceOperation assignedParameter
                && SymbolEqualityComparer.Default.Equals(assignedParameter.Parameter, parameter))
            {
                yield return assignment.Value;
            }
        }
    }

    /// <summary>Returns true when the operation subtree references a tenant identifier; otherwise false.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <returns>True when a member, parameter, local, or field in the subtree names or types a tenant identifier.</returns>
    private static bool SubtreeReferencesTenant(IOperation operation)
    {
        foreach (var node in operation.DescendantsAndSelf())
        {
            var found = node switch
            {
                IPropertyReferenceOperation property => IsTenantIdentifier(property.Property.Name, property.Property.Type),
                IFieldReferenceOperation field => IsTenantIdentifier(field.Field.Name, field.Field.Type),
                IParameterReferenceOperation parameter => IsTenantIdentifier(parameter.Parameter.Name, parameter.Parameter.Type),
                ILocalReferenceOperation local => IsTenantIdentifier(local.Local.Name, local.Local.Type),
                _ => false,
            };
            if (found)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the local a query result is assigned to, or null when it is not assigned to one.</summary>
    /// <param name="invocation">The Query invocation operation under inspection.</param>
    /// <returns>The assigned local symbol, or null.</returns>
    private static ILocalSymbol? AssignedLocalOf(IInvocationOperation invocation)
    {
        IOperation current = invocation;
        while (current.Parent is IConversionOperation or IParenthesizedOperation or IVariableInitializerOperation)
        {
            current = current.Parent;
        }

        return current.Parent switch
        {
            IVariableDeclaratorOperation declarator => declarator.Symbol as ILocalSymbol,
            ISimpleAssignmentOperation assignment when assignment.Target is ILocalReferenceOperation target => target.Local,
            _ => null,
        };
    }

    /// <summary>Returns the receiver operation of an invocation, or null when it has none.</summary>
    /// <param name="invocation">The invocation operation under inspection.</param>
    /// <returns>The instance operation, or the first argument of a static extension call.</returns>
    private static IOperation? ReceiverOf(IInvocationOperation invocation)
    {
        if (invocation.Instance is not null)
        {
            return invocation.Instance;
        }

        return invocation.TargetMethod.IsStatic ? SourceArgumentOf(invocation) : null;
    }

    /// <summary>Returns the first parameter's argument of a static invocation, or null when none exists.</summary>
    /// <param name="invocation">The static invocation under inspection.</param>
    /// <returns>The source argument value, or null.</returns>
    private static IOperation? SourceArgumentOf(IInvocationOperation invocation)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter is { Ordinal: 0 })
            {
                return argument.Value;
            }
        }

        return invocation.Arguments.Length > 0 ? invocation.Arguments[0].Value : null;
    }

    /// <summary>Returns the underlying operation after stripping conversions and parentheses.</summary>
    /// <param name="operation">The operation to unwrap.</param>
    /// <returns>The unwrapped operation, or null.</returns>
    private static IOperation? Unwrap(IOperation? operation)
    {
        while (operation is IConversionOperation or IParenthesizedOperation)
        {
            operation = operation is IConversionOperation conversion
                ? conversion.Operand
                : ((IParenthesizedOperation)operation).Operand;
        }

        return operation;
    }

    /// <summary>Returns the root operation of the enclosing member body.</summary>
    /// <param name="operation">An operation inside the member body.</param>
    /// <returns>The outermost enclosing operation.</returns>
    private static IOperation EnclosingRootOf(IOperation operation)
    {
        IOperation current = operation;
        while (current.Parent is not null)
        {
            current = current.Parent;
        }

        return current;
    }

    /// <summary>Returns true when the type is a query handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type name ends in QueryHandler or it implements IQueryHandler.</returns>
    private static bool IsQueryHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("QueryHandler", StringComparison.Ordinal))
        {
            return true;
        }

        return MessageTypeOf(type) is not null;
    }

    /// <summary>Returns the query message type the handler implements, or null when none applies.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The first type argument of IQueryHandler, or null.</returns>
    private static INamedTypeSymbol? MessageTypeOf(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.OriginalDefinition.Name.Equals("IQueryHandler", StringComparison.Ordinal)
                && contract.TypeArguments.Length > 0
                && contract.TypeArguments[0] is INamedTypeSymbol message)
            {
                return message;
            }
        }

        return null;
    }

    /// <summary>Returns the type.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The type, or null when none applies.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol symbol)
    {
        for (ISymbol? current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type;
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
                return access.Name is GenericNameSyntax generic
                    ? generic.Identifier.GetLocation()
                    : access.Name.GetLocation();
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
