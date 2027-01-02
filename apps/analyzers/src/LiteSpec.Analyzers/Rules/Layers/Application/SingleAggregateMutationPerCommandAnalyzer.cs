using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS1037: enforces at most one distinct mutated aggregate root type per ICommandHandler.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SingleAggregateMutationPerCommandAnalyzer : LayerAnalyzer
{
    /// <summary>Method names considered repository or write-session mutations.</summary>
    private static readonly HashSet<string> MutationMethodNames = new(StringComparer.Ordinal)
    {
        "Store",
        "StoreAsync",
        "Add",
        "AddAsync",
        "Update",
        "Save",
        "SaveAsync",
        "Delete",
        "DeleteAsync",
        "Remove",
        "RemoveAsync",
    };

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1037);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolStartAction(c => AnalyzeTypeStart(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Tracks mutated aggregate types across all invocations inside a single command handler class.</summary>
    /// <param name="context">The symbol start analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void AnalyzeTypeStart(SymbolStartAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not INamedTypeSymbol type
            || type.TypeKind != TypeKind.Class
            || type.IsAbstract
            || !scope.AppliesTo(type)
            || !IsCommandHandler(type))
        {
            return;
        }

        var mutatedTypes = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);

        context.RegisterOperationAction(c =>
        {
            var path = c.Operation.Syntax.SyntaxTree.FilePath ?? string.Empty;
            if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (c.Operation is not IInvocationOperation op
                || !MutationMethodNames.Contains(op.TargetMethod.Name))
            {
                return;
            }

            var receiverType = op.Instance?.Type ?? op.TargetMethod.ReceiverType;
            if (receiverType is not INamedTypeSymbol namedReceiver || !IsRepositoryOrWriteSession(namedReceiver))
            {
                return;
            }

            var targetType = ResolveMutatedEntityType(op, namedReceiver);
            if (targetType is not null)
            {
                mutatedTypes.TryAdd(targetType.Name, 0);
            }
        }, OperationKind.Invocation);

        context.RegisterSymbolEndAction(c =>
        {
            if (mutatedTypes.Count < 2)
            {
                return;
            }

            var location = type.Locations.FirstOrDefault(l => l.IsInSource);
            if (location is not null)
            {
                var names = string.Join(", ", mutatedTypes.Keys.OrderBy(k => k, StringComparer.Ordinal));
                c.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS1037,
                    location,
                    type.Name,
                    names));
            }
        });
    }

    /// <summary>Resolves the mutated aggregate/entity type from the first argument or the repository interface.</summary>
    /// <param name="invocation">The invocation operation.</param>
    /// <param name="receiver">The repository or write-session receiver type.</param>
    /// <returns>The mutated type symbol, or null when indeterminate.</returns>
    private static ITypeSymbol? ResolveMutatedEntityType(IInvocationOperation invocation, INamedTypeSymbol receiver)
    {
        if (invocation.Arguments.Length > 0 && invocation.Arguments[0].Value.Type is ITypeSymbol argType)
        {
            if (argType.TypeKind != TypeKind.Error)
            {
                return argType;
            }
        }

        foreach (var iface in receiver.AllInterfaces.Concat([receiver]))
        {
            if (iface.TypeArguments.Length == 1 && iface.Name.StartsWith("I", StringComparison.Ordinal))
            {
                return iface.TypeArguments[0];
            }
        }

        return null;
    }

    /// <summary>Returns true when the type implements ICommandHandler with 1 or 2 generic arguments.</summary>
    /// <param name="type">The named type symbol.</param>
    /// <returns>True when the type is a command handler.</returns>
    private static bool IsCommandHandler(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(i => i.Name.Equals("ICommandHandler", StringComparison.Ordinal) && i.Arity is 1 or 2);

    /// <summary>Returns true when the type is an I*Repository or IWriteSession interface.</summary>
    /// <param name="type">The receiver type symbol.</param>
    /// <returns>True when it matches a repository or write session contract.</returns>
    private static bool IsRepositoryOrWriteSession(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Interface)
        {
            return false;
        }

        return type.Name.Equals("IWriteSession", StringComparison.Ordinal)
            || (type.Name.StartsWith("I", StringComparison.Ordinal) && type.Name.EndsWith("Repository", StringComparison.Ordinal));
    }
}
