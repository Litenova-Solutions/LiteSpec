using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>
///     Identifies Marten and Npgsql query and session surfaces while excluding Entity Framework Core
///     and plain in-memory queries.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</follows>
internal static class MartenQuerySurface
{
    /// <summary>The query provider family a query expression originates from.</summary>
    private enum QuerySurfaceKind
    {
        /// <summary>Neither Marten or Npgsql nor Entity Framework Core.</summary>
        None,

        /// <summary>Marten or non-Entity Framework Npgsql query or session surface.</summary>
        Marten,

        /// <summary>Entity Framework Core DbContext, DbSet, or queryable extension surface.</summary>
        EfCore,
    }

    /// <summary>Returns true when the operation sits in a lambda passed directly to a Marten or Npgsql queryable operator; otherwise false.</summary>
    /// <param name="operation">The operation inside the lambda under inspection.</param>
    /// <returns>True when an enclosing lambda converts to an expression tree argument of a Marten or Npgsql queryable operator; otherwise false.</returns>
    public static bool InsideMartenQueryableExpression(IOperation operation)
    {
        for (IOperation? current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation anonymous
                && anonymous.Parent is IConversionOperation conversion
                && conversion.Type is INamedTypeSymbol converted
                && converted.Name.Equals("Expression", StringComparison.Ordinal)
                && conversion.Parent is IArgumentOperation argument
                && argument.Parent is IInvocationOperation outer
                && IsMartenQueryableOperator(outer))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the call runs on a Marten document or query session; otherwise false.</summary>
    /// <param name="method">The invoked session method.</param>
    /// <param name="invocation">The invocation operation whose receiver and arguments the check reads.</param>
    /// <returns>True when the receiver is Marten IDocumentSession or IQuerySession; otherwise false.</returns>
    public static bool IsMartenSessionCall(IMethodSymbol method, IInvocationOperation invocation)
    {
        if (IsEfCoreType(method.ContainingType))
        {
            return false;
        }

        ITypeSymbol? receiver = invocation.Instance?.Type;
        if (receiver is null && method.IsStatic)
        {
            receiver = method.IsExtensionMethod
                ? SourceArgumentOf(invocation)?.Type
                : method.ContainingType;
        }

        return receiver is INamedTypeSymbol named && IsMartenSessionType(named);
    }

    /// <summary>Returns true when the type is a typed identifier; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the struct is named *Id or implements IStronglyTypedId or ITypedId; otherwise false.</returns>
    public static bool IsTypedIdentifier(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named || named.TypeKind != TypeKind.Struct)
        {
            return false;
        }

        if (named.Name.EndsWith("Id", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (INamedTypeSymbol contract in named.AllInterfaces)
        {
            if (contract.Name.Equals("IStronglyTypedId", StringComparison.Ordinal)
                || contract.Name.Equals("ITypedId", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the type of the document's identifier: the first instance Id member declared walking the base chain upward, or AggregateRoot's type argument when the chain reaches it.</summary>
    /// <param name="document">The document type under inspection.</param>
    /// <param name="idType">The identifier type the first Id member on the chain carries, or AggregateRoot's type argument.</param>
    /// <returns>True when the chain declares an Id member or reaches AggregateRoot; otherwise false.</returns>
    public static bool TryGetDocumentIdType(ITypeSymbol document, out ITypeSymbol? idType)
    {
        for (INamedTypeSymbol? current = document as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            foreach (ISymbol member in current.GetMembers("Id"))
            {
                if (member is IPropertySymbol { IsStatic: false } property)
                {
                    idType = property.Type;
                    return true;
                }

                if (member is IFieldSymbol { IsStatic: false } field)
                {
                    idType = field.Type;
                    return true;
                }
            }

            if (current.Name.Equals("AggregateRoot", StringComparison.Ordinal) && current.TypeArguments.Length == 1)
            {
                idType = current.TypeArguments[0];
                return true;
            }
        }

        idType = null;
        return false;
    }

    /// <summary>Returns true when the invocation is a Marten or Npgsql queryable operator; otherwise false.</summary>
    /// <param name="outer">The invocation the lambda is an argument of.</param>
    /// <returns>True when the operator targets a Marten or Npgsql queryable surface; otherwise false.</returns>
    private static bool IsMartenQueryableOperator(IInvocationOperation outer)
    {
        INamedTypeSymbol containingType = outer.TargetMethod.ContainingType;
        if (IsEfCoreType(containingType) || !IsQueryableMethod(outer))
        {
            return false;
        }

        IOperation? source = outer.Instance ?? (outer.TargetMethod.IsStatic ? SourceArgumentOf(outer) : null);
        if (source is not null)
        {
            QuerySurfaceKind sourceKind = ClassifyQuerySurface(source, new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default));
            if (sourceKind == QuerySurfaceKind.EfCore)
            {
                return false;
            }

            if (sourceKind == QuerySurfaceKind.Marten)
            {
                return true;
            }
        }

        return IsMartenOrNpgsqlType(containingType);
    }

    /// <summary>Returns true when the invocation is a queryable operator; otherwise false.</summary>
    /// <param name="outer">The invocation under inspection.</param>
    /// <returns>True when the method belongs to Queryable, Marten, Npgsql, or an IQueryable receiver; otherwise false.</returns>
    private static bool IsQueryableMethod(IInvocationOperation outer)
    {
        INamedTypeSymbol containing = outer.TargetMethod.ContainingType;
        if (containing.Name.Equals("Queryable", StringComparison.Ordinal)
            && IsSystemLinqNamespace(containing.ContainingNamespace))
        {
            return true;
        }

        if (IsMartenOrNpgsqlType(containing))
        {
            return true;
        }

        return outer.Instance is { Type: INamedTypeSymbol receiver } && IsQueryable(receiver);
    }

    /// <summary>Returns true when the type is a queryable; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is named IQueryable or implements it; otherwise false.</returns>
    private static bool IsQueryable(INamedTypeSymbol type)
    {
        if (type.Name.Equals("IQueryable", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (INamedTypeSymbol contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IQueryable", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Classifies the query provider family an operation chain originates from.</summary>
    /// <param name="operation">The query source operation under inspection.</param>
    /// <param name="visitedLocals">The local symbols already inspected along the current path.</param>
    /// <returns>The classified query surface kind.</returns>
    private static QuerySurfaceKind ClassifyQuerySurface(IOperation? operation, HashSet<ILocalSymbol> visitedLocals)
    {
        operation = Unwrap(operation);
        if (operation is null)
        {
            return QuerySurfaceKind.None;
        }

        if (IsEfCoreType(operation.Type))
        {
            return QuerySurfaceKind.EfCore;
        }

        if (IsMartenOrNpgsqlType(operation.Type))
        {
            return QuerySurfaceKind.Marten;
        }

        switch (operation)
        {
            case IInvocationOperation invocation:
                if (IsEfCoreType(invocation.TargetMethod.ContainingType))
                {
                    return QuerySurfaceKind.EfCore;
                }

                if (IsMartenOrNpgsqlType(invocation.TargetMethod.ContainingType))
                {
                    return QuerySurfaceKind.Marten;
                }

                if (invocation.Instance is not null)
                {
                    return ClassifyQuerySurface(invocation.Instance, visitedLocals);
                }

                if (invocation.TargetMethod.IsStatic && SourceArgumentOf(invocation) is IOperation sourceArgument)
                {
                    return ClassifyQuerySurface(sourceArgument, visitedLocals);
                }

                return QuerySurfaceKind.None;

            case IPropertyReferenceOperation property:
                return ClassifyMemberReference(property.Property.ContainingType, property.Type, property.Instance, visitedLocals);

            case IFieldReferenceOperation field:
                return ClassifyMemberReference(field.Field.ContainingType, field.Type, field.Instance, visitedLocals);

            case ILocalReferenceOperation localReference:
                if (!visitedLocals.Add(localReference.Local))
                {
                    return QuerySurfaceKind.None;
                }

                IOperation root = EnclosingRootOf(localReference);
                QuerySurfaceKind localKind = QuerySurfaceKind.None;
                foreach (IOperation candidate in root.Descendants())
                {
                    IOperation? assignedValue = candidate switch
                    {
                        IVariableDeclaratorOperation declarator
                            when SymbolEqualityComparer.Default.Equals(declarator.Symbol, localReference.Local) => declarator.Initializer?.Value,
                        ISimpleAssignmentOperation assignment
                            when assignment.Target is ILocalReferenceOperation assignedLocal
                            && SymbolEqualityComparer.Default.Equals(assignedLocal.Local, localReference.Local) => assignment.Value,
                        _ => null,
                    };

                    if (assignedValue is null)
                    {
                        continue;
                    }

                    QuerySurfaceKind branchKind = ClassifyQuerySurface(assignedValue, visitedLocals);
                    if (branchKind == QuerySurfaceKind.EfCore)
                    {
                        return QuerySurfaceKind.EfCore;
                    }

                    if (branchKind == QuerySurfaceKind.Marten)
                    {
                        localKind = QuerySurfaceKind.Marten;
                    }
                }

                return localKind;

            case IConditionalOperation conditional:
                return CombineSurfaceKinds(
                    ClassifyQuerySurface(conditional.WhenTrue, visitedLocals),
                    ClassifyQuerySurface(conditional.WhenFalse, visitedLocals));

            case ICoalesceOperation coalesce:
                return CombineSurfaceKinds(
                    ClassifyQuerySurface(coalesce.Value, visitedLocals),
                    ClassifyQuerySurface(coalesce.WhenNull, visitedLocals));

            default:
                return QuerySurfaceKind.None;
        }
    }

    /// <summary>Classifies a property or field reference operation.</summary>
    /// <param name="containingType">The type declaring the member.</param>
    /// <param name="memberType">The type of the member.</param>
    /// <param name="instance">The receiver operation, or null for static members.</param>
    /// <param name="visitedLocals">The local symbols already inspected along the current path.</param>
    /// <returns>The classified query surface kind.</returns>
    private static QuerySurfaceKind ClassifyMemberReference(
        ITypeSymbol? containingType,
        ITypeSymbol? memberType,
        IOperation? instance,
        HashSet<ILocalSymbol> visitedLocals)
    {
        if (IsEfCoreType(containingType) || IsEfCoreType(memberType))
        {
            return QuerySurfaceKind.EfCore;
        }

        if (IsMartenOrNpgsqlType(containingType) || IsMartenOrNpgsqlType(memberType))
        {
            return QuerySurfaceKind.Marten;
        }

        return instance is not null ? ClassifyQuerySurface(instance, visitedLocals) : QuerySurfaceKind.None;
    }

    /// <summary>Combines two branch surface classifications, prioritizing Entity Framework Core exclusion.</summary>
    /// <param name="first">The first branch classification.</param>
    /// <param name="second">The second branch classification.</param>
    /// <returns>The combined classification.</returns>
    private static QuerySurfaceKind CombineSurfaceKinds(QuerySurfaceKind first, QuerySurfaceKind second)
    {
        if (first == QuerySurfaceKind.EfCore || second == QuerySurfaceKind.EfCore)
        {
            return QuerySurfaceKind.EfCore;
        }

        if (first == QuerySurfaceKind.Marten || second == QuerySurfaceKind.Marten)
        {
            return QuerySurfaceKind.Marten;
        }

        return QuerySurfaceKind.None;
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

    /// <summary>Returns the first parameter's argument of a static invocation, or null when none exists.</summary>
    /// <param name="invocation">The static invocation under inspection.</param>
    /// <returns>The source argument value, or null.</returns>
    private static IOperation? SourceArgumentOf(IInvocationOperation invocation)
    {
        if (invocation.Arguments.Length == 0)
        {
            return null;
        }

        foreach (IArgumentOperation argument in invocation.Arguments)
        {
            if (argument.Parameter is { Ordinal: 0 })
            {
                return argument.Value;
            }
        }

        return invocation.Arguments[0].Value;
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

    /// <summary>Returns true when the type is a Marten document or query session; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is or implements Marten IDocumentSession or IQuerySession; otherwise false.</returns>
    private static bool IsMartenSessionType(INamedTypeSymbol type)
    {
        if (IsEfCoreType(type))
        {
            return false;
        }

        if (IsMartenNamespace(type.ContainingNamespace)
            && (type.Name.Equals("IDocumentSession", StringComparison.Ordinal)
                || type.Name.Equals("IQuerySession", StringComparison.Ordinal)))
        {
            return true;
        }

        foreach (INamedTypeSymbol contract in type.AllInterfaces)
        {
            if (IsMartenNamespace(contract.ContainingNamespace)
                && (contract.Name.Equals("IDocumentSession", StringComparison.Ordinal)
                    || contract.Name.Equals("IQuerySession", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type belongs to Marten or non-EF Npgsql; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type or a contract or base belongs to Marten or non-EF Npgsql; otherwise false.</returns>
    private static bool IsMartenOrNpgsqlType(ITypeSymbol? type)
    {
        if (type is not INamedTypeSymbol named || IsEfCoreType(named))
        {
            return false;
        }

        if (IsMartenOrNpgsqlNamespace(named.ContainingNamespace))
        {
            return true;
        }

        foreach (INamedTypeSymbol contract in named.AllInterfaces)
        {
            if (!IsEfCoreType(contract) && IsMartenOrNpgsqlNamespace(contract.ContainingNamespace))
            {
                return true;
            }
        }

        for (INamedTypeSymbol? current = named.BaseType; current is not null; current = current.BaseType)
        {
            if (IsEfCoreType(current))
            {
                return false;
            }

            if (IsMartenOrNpgsqlNamespace(current.ContainingNamespace))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type belongs to Entity Framework Core; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type or any base or interface belongs to Entity Framework Core; otherwise false.</returns>
    private static bool IsEfCoreType(ITypeSymbol? type)
    {
        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        if (IsEfCoreNamespace(named.ContainingNamespace))
        {
            return true;
        }

        foreach (INamedTypeSymbol contract in named.AllInterfaces)
        {
            if (IsEfCoreNamespace(contract.ContainingNamespace))
            {
                return true;
            }
        }

        for (INamedTypeSymbol? current = named.BaseType; current is not null; current = current.BaseType)
        {
            if (IsEfCoreNamespace(current.ContainingNamespace))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the namespace is System.Linq; otherwise false.</summary>
    /// <param name="namespaceSymbol">The namespace under inspection.</param>
    /// <returns>True when the namespace is System.Linq; otherwise false.</returns>
    private static bool IsSystemLinqNamespace(INamespaceSymbol? namespaceSymbol) =>
        namespaceSymbol is { IsGlobalNamespace: false, Name: "Linq", ContainingNamespace: { IsGlobalNamespace: false, Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    /// <summary>Returns true when the namespace is Marten or nested under Marten; otherwise false.</summary>
    /// <param name="namespaceSymbol">The namespace under inspection.</param>
    /// <returns>True when the root namespace is Marten; otherwise false.</returns>
    private static bool IsMartenNamespace(INamespaceSymbol? namespaceSymbol) =>
        HasRootNamespace(namespaceSymbol, "Marten");

    /// <summary>Returns true when the namespace is Marten or non-EF Npgsql; otherwise false.</summary>
    /// <param name="namespaceSymbol">The namespace under inspection.</param>
    /// <returns>True when the namespace is under Marten or under Npgsql outside EntityFrameworkCore; otherwise false.</returns>
    private static bool IsMartenOrNpgsqlNamespace(INamespaceSymbol? namespaceSymbol) =>
        !IsEfCoreNamespace(namespaceSymbol)
        && (HasRootNamespace(namespaceSymbol, "Marten") || HasRootNamespace(namespaceSymbol, "Npgsql"));

    /// <summary>Returns true when the namespace contains an EntityFrameworkCore segment; otherwise false.</summary>
    /// <param name="namespaceSymbol">The namespace under inspection.</param>
    /// <returns>True when any namespace segment is EntityFrameworkCore; otherwise false.</returns>
    private static bool IsEfCoreNamespace(INamespaceSymbol? namespaceSymbol)
    {
        for (INamespaceSymbol? current = namespaceSymbol; current is not null && !current.IsGlobalNamespace; current = current.ContainingNamespace)
        {
            if (current.Name.Equals("EntityFrameworkCore", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the namespace's top-level segment equals the specified root name; otherwise false.</summary>
    /// <param name="namespaceSymbol">The namespace under inspection.</param>
    /// <param name="rootName">The expected top-level namespace name.</param>
    /// <returns>True when the top-level namespace segment matches; otherwise false.</returns>
    private static bool HasRootNamespace(INamespaceSymbol? namespaceSymbol, string rootName)
    {
        for (INamespaceSymbol? current = namespaceSymbol; current is not null && !current.IsGlobalNamespace; current = current.ContainingNamespace)
        {
            if (current.ContainingNamespace is { IsGlobalNamespace: true })
            {
                return current.Name.Equals(rootName, StringComparison.Ordinal);
            }
        }

        return false;
    }
}
