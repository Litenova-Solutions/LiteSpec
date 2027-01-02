using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2110: flags invoking two or more distinct mutating methods on the same aggregate instance inside one ICommandHandler.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommandHandlerMultipleAggregateMutationsAnalyzer : LayerAnalyzer
{
    /// <summary>Method name prefixes identifying non-mutating precondition guard methods on an aggregate root.</summary>
    private static readonly string[] GuardMethodPrefixes =
    [
        "Ensure",
        "Validate",
        "Check",
    ];

    /// <summary>Method name prefixes identifying pure query/read methods on an aggregate root when returning a value.</summary>
    private static readonly string[] ReadMethodPrefixes =
    [
        "Get",
        "Find",
        "Has",
        "Is",
        "Can",
        "To",
        "Try",
        "Compute",
        "Calculate",
        "Format",
        "Extract",
        "Project",
        "Matches",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2110);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationBlockStartAction(c => AnalyzeBlockStart(c, scope));
    }

    /// <summary>Tracks distinct mutating aggregate methods per receiver variable within one command handler method.</summary>
    /// <param name="context">The operation block start context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void AnalyzeBlockStart(OperationBlockStartAnalysisContext context, FileScope scope)
    {
        if (context.OwningSymbol is not IMethodSymbol method
            || method.ContainingType is not INamedTypeSymbol handler
            || handler.TypeKind != TypeKind.Class
            || handler.IsAbstract
            || !scope.AppliesTo(handler)
            || !IsCommandHandler(handler))
        {
            return;
        }

        var mutationsByReceiver = new Dictionary<ISymbol, MutationTracker>(SymbolEqualityComparer.Default);
        var gate = new object();

        context.RegisterOperationAction(c =>
        {
            var tree = c.Operation.Syntax.SyntaxTree;
            var path = tree.FilePath ?? string.Empty;
            if (!scope.AppliesTo(tree)
                || path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (c.Operation is not IInvocationOperation invocation)
            {
                return;
            }

            var target = invocation.TargetMethod;
            if (target.IsStatic
                || target.MethodKind != MethodKind.Ordinary
                || target.ContainingType is not INamedTypeSymbol owner
                || !IsAggregateRoot(owner)
                || IsNonMutatingMethod(target))
            {
                return;
            }

            var receiverSymbol = ResolveReceiverSymbol(invocation.Instance);
            if (receiverSymbol is null)
            {
                return;
            }

            lock (gate)
            {
                if (!mutationsByReceiver.TryGetValue(receiverSymbol, out var tracker))
                {
                    tracker = new MutationTracker(owner.Name);
                    mutationsByReceiver[receiverSymbol] = tracker;
                }

                tracker.Record(target.Name, invocation.Syntax.GetLocation());
            }
        }, OperationKind.Invocation);

        context.RegisterOperationBlockEndAction(c =>
        {
            foreach (var tracker in mutationsByReceiver.Values)
            {
                if (tracker.Methods.Count < 2 || tracker.SecondMutationLocation is null)
                {
                    continue;
                }

                var ordered = string.Join(", ", tracker.Methods.OrderBy(static m => m, StringComparer.Ordinal));
                c.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2110,
                    tracker.SecondMutationLocation,
                    handler.Name,
                    tracker.AggregateName,
                    ordered));
            }
        });
    }

    /// <summary>Resolves the underlying local, parameter, or field symbol referenced as the invocation receiver.</summary>
    /// <param name="instance">The receiver operation.</param>
    /// <returns>The receiver symbol, or null when not a simple variable reference.</returns>
    private static ISymbol? ResolveReceiverSymbol(IOperation? instance)
    {
        var current = instance;
        while (current is IConversionOperation conversion)
        {
            current = conversion.Operand;
        }

        return current switch
        {
            ILocalReferenceOperation local => local.Local,
            IParameterReferenceOperation parameter => parameter.Parameter,
            IFieldReferenceOperation field => field.Field,
            _ => null,
        };
    }

    /// <summary>Returns true when <paramref name="method"/> is an Object method, domain-event clear, precondition guard, or pure read method.</summary>
    /// <param name="method">The invoked aggregate method.</param>
    /// <returns>True when excluded from mutation tracking.</returns>
    private static bool IsNonMutatingMethod(IMethodSymbol method)
    {
        var name = method.Name;
        if (name is "ClearDomainEvents" or "Equals" or "GetHashCode" or "ToString" or "GetType")
        {
            return true;
        }

        foreach (var prefix in GuardMethodPrefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        if (!method.ReturnsVoid)
        {
            foreach (var prefix in ReadMethodPrefixes)
            {
                if (name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements ICommandHandler.</summary>
    /// <param name="type">The named type symbol.</param>
    /// <returns>True when the type is a command handler.</returns>
    private static bool IsCommandHandler(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(static i => i.Name.Equals("ICommandHandler", StringComparison.Ordinal));

    /// <summary>Returns true when the type is an aggregate root.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when deriving from AggregateRoot&lt;T&gt; or implementing IAggregateRoot.</returns>
    private static bool IsAggregateRoot(INamedTypeSymbol type) =>
        Aggregates.IsRoot(type)
        || type.AllInterfaces.Any(static i => i.Name.Equals("IAggregateRoot", StringComparison.Ordinal));

    /// <summary>Tracks distinct mutating method names invoked on one aggregate receiver symbol.</summary>
    private sealed class MutationTracker
    {
        /// <summary>Initializes a new instance of the <see cref="MutationTracker" /> class.</summary>
        /// <param name="aggregateName">The aggregate type name.</param>
        public MutationTracker(string aggregateName)
        {
            AggregateName = aggregateName;
        }

        /// <summary>Gets the aggregate root type name.</summary>
        public string AggregateName { get; }

        /// <summary>Gets the distinct mutating method names invoked on this receiver.</summary>
        public HashSet<string> Methods { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the source location of the second distinct mutating call.</summary>
        public Location? SecondMutationLocation { get; private set; }

        /// <summary>Records one mutating invocation against this aggregate receiver.</summary>
        /// <param name="methodName">The invoked method name.</param>
        /// <param name="location">The invocation source location.</param>
        public void Record(string methodName, Location location)
        {
            if (Methods.Add(methodName) && Methods.Count == 2)
            {
                SecondMutationLocation = location;
            }
        }
    }
}
