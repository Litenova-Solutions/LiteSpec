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
        var reach = TenancyReach.For(context.Compilation);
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
        if (!method.Name.Equals("Query", StringComparison.Ordinal) || method.TypeArguments.Length != 1)
        {
            return;
        }

        if (!MartenQuerySurface.IsMartenSessionCall(method, invocation))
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

    /// <summary>Returns true when the handler is tenant-scoped; otherwise false.</summary>
    /// <param name="holder">The query handler type holding the query call.</param>
    /// <param name="document">The queried document type.</param>
    /// <param name="reach">The tenancy reach each tenancy definition declares for its message.</param>
    /// <returns>True when a required tenancy definition, a tenant identifier on the message or document, or a held tenant value scopes the handler.</returns>
    private static bool IsTenantScoped(INamedTypeSymbol holder, INamedTypeSymbol document, TenancyReach reach)
    {
        var message = MessageTypeOf(holder);
        if (message is not null && reach.TryGetReach(message, out var required))
        {
            if (!required)
            {
                return false;
            }

            return true;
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

    /// <summary>Returns true when the receiver chain runs ForTenant before Query; otherwise false.</summary>
    /// <param name="invocation">The Query invocation operation whose receiver chain the check reads.</param>
    /// <returns>True when an invocation named ForTenant sits in the receiver chain.</returns>
    private static bool ReceiverChainHasForTenant(IInvocationOperation invocation)
    {
        var current = Unwrap(ReceiverOf(invocation));
        while (current is IInvocationOperation step)
        {
            if (step.TargetMethod.Name.Equals("ForTenant", StringComparison.Ordinal))
            {
                return true;
            }

            current = Unwrap(ReceiverOf(step));
        }

        return false;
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
                    && PredicateReferencesTenant(step, root))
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

    /// <summary>Returns true when a Where predicate references the tenant identifier; otherwise false.</summary>
    /// <param name="where">The Where invocation whose predicate arguments the check reads.</param>
    /// <param name="root">The root operation of the enclosing member body.</param>
    /// <returns>True when a predicate argument, or an assigned predicate local it names, references a tenant identifier.</returns>
    private static bool PredicateReferencesTenant(IInvocationOperation where, IOperation root)
    {
        foreach (var argument in where.Arguments)
        {
            if (where.TargetMethod.IsStatic && argument.Parameter is { Ordinal: 0 } && where.TargetMethod.IsExtensionMethod)
            {
                continue;
            }

            var value = argument.Value;
            if (SubtreeReferencesTenant(value))
            {
                return true;
            }

            foreach (var operation in value.DescendantsAndSelf())
            {
                if (operation is ILocalReferenceOperation reference
                    && AssignedValuesOf(reference.Local, root).Any(SubtreeReferencesTenant))
                {
                    return true;
                }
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

    /// <summary>The tenancy reach each tenancy definition in the compilation declares for its message.</summary>
    private sealed class TenancyReach
    {
        /// <summary>The required flag each tenancy definition declares for its message.</summary>
        private readonly Dictionary<INamedTypeSymbol, bool> _requiredByMessage;

        /// <summary>Initializes a new instance of the <see cref="TenancyReach"/> class.</summary>
        /// <param name="requiredByMessage">The required flag each tenancy definition declares for its message.</param>
        private TenancyReach(Dictionary<INamedTypeSymbol, bool> requiredByMessage) =>
            _requiredByMessage = requiredByMessage;

        /// <summary>Returns true when a definition declares the message tenant reach; otherwise false.</summary>
        /// <param name="message">The query message type under inspection.</param>
        /// <param name="required">True when the definition requires tenant scope; false for a cross, none, or public reach.</param>
        /// <returns>True when a tenancy definition names the message.</returns>
        public bool TryGetReach(INamedTypeSymbol message, out bool required) =>
            _requiredByMessage.TryGetValue(message, out required);

        /// <summary>Builds the reach map from the tenancy definitions the compilation declares.</summary>
        /// <param name="compilation">The compilation under inspection.</param>
        /// <returns>The reach map.</returns>
        public static TenancyReach For(Compilation compilation)
        {
            var requiredByMessage = new Dictionary<INamedTypeSymbol, bool>(SymbolEqualityComparer.Default);
            WalkNamespace(compilation.Assembly.GlobalNamespace, requiredByMessage);
            return new TenancyReach(requiredByMessage);
        }

        /// <summary>Walks a namespace and its nested namespaces collecting tenancy definitions.</summary>
        /// <param name="namespaceSymbol">The namespace under inspection.</param>
        /// <param name="requiredByMessage">The reach map being built.</param>
        private static void WalkNamespace(INamespaceSymbol namespaceSymbol, Dictionary<INamedTypeSymbol, bool> requiredByMessage)
        {
            foreach (var member in namespaceSymbol.GetMembers())
            {
                if (member is INamespaceSymbol nested)
                {
                    WalkNamespace(nested, requiredByMessage);
                }
                else if (member is INamedTypeSymbol type)
                {
                    WalkType(type, requiredByMessage);
                }
            }
        }

        /// <summary>Walks a type and its nested types collecting tenancy definitions.</summary>
        /// <param name="type">The type under inspection.</param>
        /// <param name="requiredByMessage">The reach map being built.</param>
        private static void WalkType(INamedTypeSymbol type, Dictionary<INamedTypeSymbol, bool> requiredByMessage)
        {
            Collect(type, requiredByMessage);
            foreach (var nested in type.GetTypeMembers())
            {
                WalkType(nested, requiredByMessage);
            }
        }

        /// <summary>Records the reach a tenancy definition declares for its message.</summary>
        /// <param name="type">The type under inspection.</param>
        /// <param name="requiredByMessage">The reach map being built.</param>
        private static void Collect(INamedTypeSymbol type, Dictionary<INamedTypeSymbol, bool> requiredByMessage)
        {
            if (!type.Name.EndsWith("TenancyDefinition", StringComparison.Ordinal))
            {
                return;
            }

            foreach (var contract in type.AllInterfaces)
            {
                if (contract.OriginalDefinition.Name.Equals("ITenancyDefinition", StringComparison.Ordinal)
                    && contract.TypeArguments.Length == 1
                    && contract.TypeArguments[0] is INamedTypeSymbol message)
                {
                    var required = DeclaresRequired(type);
                    requiredByMessage[message] =
                        required || (requiredByMessage.TryGetValue(message, out var existing) && existing);
                }
            }
        }

        /// <summary>Returns true when the definition declares a required tenant reach; otherwise false.</summary>
        /// <param name="type">The tenancy definition type under inspection.</param>
        /// <returns>True when the Tenancy property declares Required, or when no reach marker is readable.</returns>
        private static bool DeclaresRequired(INamedTypeSymbol type)
        {
            foreach (var member in type.GetMembers())
            {
                if (member is not IPropertySymbol property
                    || !property.Name.EndsWith("Tenancy", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var reference in property.DeclaringSyntaxReferences)
                {
                    var text = reference.GetSyntax().ToString();
                    if (text.Contains("CrossTenant", StringComparison.Ordinal)
                        || text.Contains("Public", StringComparison.Ordinal)
                        || text.Contains("None", StringComparison.Ordinal))
                    {
                        return false;
                    }

                    return true;
                }
            }

            return true;
        }
    }
}
