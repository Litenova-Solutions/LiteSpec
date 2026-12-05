using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2047: a command handler runs one targeted business act per transaction, never a batch sweep, a polling wait, or a broad catch.</summary>
/// <follows>litespec/core/backend-application#issue-per-record-work-from-a-job</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommandBatchSweepAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2047);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the command batch sweep analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => AnalyzeLoop(c, scope), OperationKind.Loop);
        context.RegisterOperationAction(c => AnalyzeCatch(c, scope), OperationKind.CatchClause);
    }

    /// <summary>Analyzes the loop.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeLoop(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var loop = (ILoopOperation)context.Operation;
        if (loop.LoopKind != LoopKind.While)
        {
            return;
        }

        var handler = InnermostType(context.ContainingSymbol);
        if (handler == null || !IsCommandHandler(handler))
        {
            return;
        }

        var reason = ContainsDelay(loop.Body)
            ? "polls with 'Task.Delay'"
            : "runs a cursor pagination loop";
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2047, LoopLocation(loop), handler.Name, reason));
    }

    /// <summary>Analyzes the catch.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeCatch(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var clause = (ICatchClauseOperation)context.Operation;
        if (clause.ExceptionType is not INamedTypeSymbol caught
            || !caught.Name.Equals("Exception", StringComparison.Ordinal)
            || !caught.ContainingNamespace.ToDisplayString().Equals("System", StringComparison.Ordinal))
        {
            return;
        }

        var handler = InnermostType(context.ContainingSymbol);
        if (handler == null || !IsCommandHandler(handler))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2047, CatchLocation(clause), handler.Name, "catches 'System.Exception' broadly"));
    }

    /// <summary>Returns true when the loop body waits on a task delay; otherwise false.</summary>
    /// <param name="operation">The operation supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>True when the body awaits Task.Delay.</returns>
    private static bool ContainsDelay(IOperation? operation)
    {
        if (operation == null)
        {
            return false;
        }

        if (operation is IInvocationOperation invocation
            && invocation.TargetMethod.Name.Equals("Delay", StringComparison.Ordinal)
            && invocation.TargetMethod.ContainingType?.Name.Equals("Task", StringComparison.Ordinal) == true)
        {
            return true;
        }

        return operation.ChildOperations.Any(ContainsDelay);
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

    /// <summary>Returns the location.</summary>
    /// <param name="loop">The loop operation under inspection.</param>
    /// <returns>The location of the loop keyword.</returns>
    private static Location LoopLocation(ILoopOperation loop) =>
        loop.Syntax switch
        {
            WhileStatementSyntax statement => statement.WhileKeyword.GetLocation(),
            DoStatementSyntax statement => statement.DoKeyword.GetLocation(),
            _ => loop.Syntax.GetLocation(),
        };

    /// <summary>Returns the location.</summary>
    /// <param name="clause">The catch clause operation under inspection.</param>
    /// <returns>The location of the caught exception type.</returns>
    private static Location CatchLocation(ICatchClauseOperation clause) =>
        clause.Syntax is CatchClauseSyntax { Declaration.Type: { } caught } ? caught.GetLocation() : clause.Syntax.GetLocation();
}
