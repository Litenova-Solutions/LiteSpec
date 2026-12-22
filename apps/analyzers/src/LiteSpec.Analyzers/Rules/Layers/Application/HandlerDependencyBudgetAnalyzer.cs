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

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2043: a command or query handler injects at most the configured number of business dependencies.</summary>
/// <follows>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerDependencyBudgetAnalyzer : LayerAnalyzer
{
    /// <summary>The default maximum constructor dependencies a handler injects.</summary>
    private const int DefaultMaximum = 6;

    /// <summary>The aggregates one atomic use case writes at most before its handlers gain extra dependencies.</summary>
    private const int AtomicWriteCap = 4;

    /// <summary>The most extra dependencies an atomic command handler gains for its further writes.</summary>
    private const int MaxAtomicExtra = 2;

    /// <summary>The options key carrying the configured maximum dependency count.</summary>
    private const string OptionsKey = "litespec.LS2043.max_dependencies";

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2043);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the handler dependency budget analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var options = context.Options;
        var cancellationToken = context.CancellationToken;
        var records = new Lazy<CompilationRecords?>(() => CompilationRecords.Load(options, cancellationToken));
        context.RegisterSymbolAction(c => Analyze(c, scope, records), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the named type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="records">The consumer's records, loaded once per compilation on the first handler the rule budgets.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, Lazy<CompilationRecords?> records)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (!IsBudgetedHandler(type))
        {
            return;
        }

        var maximum = Maximum(context.Options, type);
        var highest = 0;
        foreach (var constructor in type.InstanceConstructors)
        {
            if (constructor.IsImplicitlyDeclared)
            {
                continue;
            }

            var count = CountBusinessDependencies(constructor);
            if (count > highest)
            {
                highest = count;
            }
        }

        if (highest <= maximum)
        {
            return;
        }

        // The records load only for a handler past the configured budget.
        maximum += WriteAllowance(type, records.Value);
        if (highest > maximum)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2043, type.Locations[0], type.Name, highest, maximum));
        }
    }

    /// <summary>Returns the business dependency count of the constructor, without the execution context and parsed message plumbing.</summary>
    /// <param name="constructor">The constructor whose parameters the check counts.</param>
    /// <returns>The number of parameters that are not execution context or parsed message plumbing.</returns>
    private static int CountBusinessDependencies(IMethodSymbol constructor)
    {
        var count = 0;
        foreach (var parameter in constructor.Parameters)
        {
            if (parameter.IsImplicitlyDeclared)
            {
                continue;
            }

            var unwrapped = Unwrap(parameter.Type);
            if (!IsPlumbing(unwrapped))
            {
                count += UnwrappedDependencyCount(unwrapped);
            }
        }

        return count;
    }

    /// <summary>Returns the configured maximum dependency count, or the default when no valid value is configured.</summary>
    /// <param name="options">The analyzer options carrying the additional files.</param>
    /// <param name="type">The handler type under inspection.</param>
    /// <returns>The configured maximum, or 6 when none is configured.</returns>
    private static int Maximum(AnalyzerOptions options, INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (options.AnalyzerConfigOptionsProvider.GetOptions(reference.SyntaxTree).TryGetValue(OptionsKey, out var value)
                && int.TryParse(value.Trim(), out var parsed)
                && parsed > 0)
            {
                return parsed;
            }

            return DefaultMaximum;
        }

        return DefaultMaximum;
    }

    /// <summary>Returns the extra budget a command handler gains for the aggregates its use case writes beyond the atomic cap, capped at two.</summary>
    /// <param name="handler">The command or query handler type whose marks name its use case.</param>
    /// <param name="records">The consumer's records, or null when no project file is in reach.</param>
    /// <returns>The aggregates the named use case writes beyond four up to two, or 0 for a query handler, with no records, no mark, or four or fewer writes.</returns>
    private static int WriteAllowance(INamedTypeSymbol handler, CompilationRecords? records)
    {
        if (records is null || !IsCommandHandler(handler))
        {
            return 0;
        }

        var allowance = 0;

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
                    && page.Type == RecordTypes.UseCase)
                {
                    var extra = page.Ids(RecordFields.Writes).Count - AtomicWriteCap;
                    if (extra > allowance)
                    {
                        allowance = Math.Min(extra, MaxAtomicExtra);
                    }
                }
            }
        }

        return allowance;
    }

    /// <summary>Returns the true dependency count of a parameter type, unwrapping a dependency bag to its leaves.</summary>
    /// <param name="type">The parameter type under inspection.</param>
    /// <returns>The leaf dependency count for a bag holding at least two store dependencies, otherwise one.</returns>
    private static int UnwrappedDependencyCount(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named)
        {
            return 1;
        }

        var leafCount = BagLeafCount(named, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default));
        return leafCount >= 2 ? leafCount : 1;
    }

    /// <summary>Returns the number of store leaves a dependency bag holds, or zero when the type is no bag.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="visited">The types already visited on this walk, which bounds the walk against cycles.</param>
    /// <returns>The store leaf count, counting a nested bag by its own leaves.</returns>
    private static int BagLeafCount(INamedTypeSymbol type, HashSet<INamedTypeSymbol> visited)
    {
        if (!visited.Add(type.OriginalDefinition))
        {
            return 0;
        }

        var leaves = 0;
        foreach (var memberType in MemberTypesOf(type))
        {
            var member = Unwrap(memberType);
            if (IsPlumbing(member))
            {
                continue;
            }

            if (IsStoreLeaf(member))
            {
                leaves++;
            }
            else if (member is INamedTypeSymbol nested)
            {
                var nestedLeaves = BagLeafCount(nested, visited);
                if (nestedLeaves >= 2)
                {
                    leaves += nestedLeaves;
                }
            }
        }

        return leaves;
    }

    /// <summary>Returns the property, field, and constructor parameter types a bag exposes.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The member types.</returns>
    private static IEnumerable<ITypeSymbol> MemberTypesOf(INamedTypeSymbol type)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in type.GetMembers())
        {
            if (member is IPropertySymbol { IsStatic: false } property && seen.Add(property.Name + "|" + property.Type.ToDisplayString()))
            {
                yield return property.Type;
            }
            else if (member is IFieldSymbol { IsStatic: false } field && seen.Add(field.Name + "|" + field.Type.ToDisplayString()))
            {
                yield return field.Type;
            }
        }

        foreach (var constructor in type.InstanceConstructors)
        {
            if (!constructor.IsImplicitlyDeclared)
            {
                foreach (var parameter in constructor.Parameters)
                {
                    if (seen.Add(parameter.Name + "|" + parameter.Type.ToDisplayString()))
                    {
                        yield return parameter.Type;
                    }
                }
            }
        }
    }

    /// <summary>Returns true when the type is a store dependency a bag may hide; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a repository, session, database context, read context, or port type.</returns>
    private static bool IsStoreLeaf(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
        {
            return IsStoreLeaf(array.ElementType);
        }

        if (type.Name.Equals("IDocumentSession", StringComparison.Ordinal)
            || type.Name.EndsWith("Repository", StringComparison.Ordinal)
            || type.Name.EndsWith("Session", StringComparison.Ordinal)
            || type.Name.EndsWith("DbContext", StringComparison.Ordinal))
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

        return type.ContainingNamespace is { } space
            && space.ToDisplayString().Split('.').Contains("Ports");
    }

    /// <summary>Returns true when the type is execution context, parsed message, message context, or audit scope plumbing; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is IExecutionContext, IParsedMessage, IMessageContext, or IAuditScope plumbing the pipeline supplies.</returns>
    private static bool IsPlumbing(ITypeSymbol type) =>
        type is INamedTypeSymbol named
        && (named.Name.Equals("IExecutionContext", StringComparison.Ordinal)
            || named.Name.Equals("IParsedMessage", StringComparison.Ordinal)
            || named.Name.Equals("IMessageContext", StringComparison.Ordinal)
            || named.Name.Equals("IAuditScope", StringComparison.Ordinal));

    /// <summary>Returns true when the type is a command handler, query handler, event reaction, or job; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the name ends in CommandHandler, QueryHandler, or Job, or the type implements ICommandHandler, IQueryHandler, or IEventHandler.</returns>
    private static bool IsBudgetedHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("CommandHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("QueryHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("Job", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "ICommandHandler" or "IQueryHandler" or "IEventHandler")
            {
                return true;
            }
        }

        return false;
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

    /// <summary>Returns the i type symbol.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The i type symbol.</returns>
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
}
