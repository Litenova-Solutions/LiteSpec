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

/// <summary>LS2092: a hand-written handler declares a closed customHandlerReason in the model bridge, and never matches a generatable template shape.</summary>
/// <follows>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CustomHandlerBudgetAnalyzer : LayerAnalyzer
{
    /// <summary>The most statements a handler body may hold and still read as a generatable pass-through.</summary>
    private const int MaxPassThroughStatements = 12;

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2092);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the custom handler budget analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var model = LiteSpecModelIndex.Load(context.Options.AdditionalFiles, context.CancellationToken);
        if (!model.IsPresent || model.SchemaVersion < 2)
        {
            return;
        }

        var compilation = context.Compilation;
        context.RegisterSymbolAction(c => Analyze(c, scope, model, compilation), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one hand-written handler type against its declared custom-handler entry.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="model">The model bridge index, loaded once at compilation start.</param>
    /// <param name="compilation">The compilation under analysis.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, LiteSpecModelIndex model, Compilation compilation)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || !scope.AppliesTo(type) || !IsHandler(type))
        {
            return;
        }

        var declarations = type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax())
            .OfType<TypeDeclarationSyntax>()
            .Where(declaration => !IsGeneratedFile(declaration.SyntaxTree.FilePath) && InUseCases(declaration, type))
            .ToList();
        if (declarations.Count == 0)
        {
            return;
        }

        var declared = model.CustomHandlersByType.TryGetValue(type.Name, out var entry)
            && entry is not null
            && !string.IsNullOrWhiteSpace(entry.Reason);
        var location = declarations[0].Identifier.GetLocation();
        if (!declared)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2092, location, type.Name,
                "is hand-written without a declared closed customHandlerReason in the model bridge"));
            return;
        }

        if (IsPassThrough(declarations, compilation))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2092, location, type.Name,
                "matches a generatable template (a single repository or mediator call within the statement budget)"));
        }
    }

    /// <summary>Returns true when every method body reads as a trivial single-call pass-through: at most twelve statements, no loop or conditional, and exactly one repository or mediator call; otherwise false.</summary>
    /// <param name="declarations">The hand-written declarations of the handler type.</param>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <returns>True when the handler matches a generatable template shape.</returns>
    private static bool IsPassThrough(IReadOnlyList<TypeDeclarationSyntax> declarations, Compilation compilation)
    {
        var methods = declarations
            .SelectMany(declaration => declaration.Members.OfType<MethodDeclarationSyntax>())
            .ToList();
        if (methods.Count == 0 || methods.Sum(CountStatements) > MaxPassThroughStatements)
        {
            return false;
        }

        var ownMethodNames = new HashSet<string>(
            methods.Select(method => method.Identifier.ValueText), StringComparer.Ordinal);
        var externalCalls = 0;
        var repositoryOrMediatorCalls = 0;
        foreach (var method in methods)
        {
            if (HasLoopOrConditional(method))
            {
                return false;
            }

#pragma warning disable RS1030 // The declaration tree belongs to this compilation.
            var model = compilation.GetSemanticModel(method.SyntaxTree);
#pragma warning restore RS1030
            foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (IsIgnoredInvocation(invocation, ownMethodNames))
                {
                    continue;
                }

                externalCalls++;
                if (IsRepositoryOrMediatorCall(invocation, model))
                {
                    repositoryOrMediatorCalls++;
                }
            }
        }

        return externalCalls == 1 && repositoryOrMediatorCalls == 1;
    }

    /// <summary>Counts the statements of one method body, counting an expression body as one statement.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The statement count.</returns>
    private static int CountStatements(MethodDeclarationSyntax method)
    {
        if (method.Body is not null)
        {
            return method.Body.Statements
                .SelectMany(statement => statement.DescendantNodesAndSelf())
                .OfType<StatementSyntax>()
                .Count();
        }

        return method.ExpressionBody is null ? 0 : 1;
    }

    /// <summary>Returns true when the method holds a loop, a conditional, a switch, or a conditional expression; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when any branch or loop shape appears in the method.</returns>
    private static bool HasLoopOrConditional(MethodDeclarationSyntax method) =>
        method.DescendantNodes().Any(node => node is
            IfStatementSyntax
            or ForStatementSyntax
            or ForEachStatementSyntax
            or WhileStatementSyntax
            or DoStatementSyntax
            or SwitchStatementSyntax
            or SwitchExpressionSyntax
            or ConditionalExpressionSyntax);

    /// <summary>Returns true when the invocation is a call the pass-through count ignores: a call to a method the handler declares itself, a call through this on such a method, or a Task or ValueTask yield; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="ownMethodNames">The method names the handler type declares.</param>
    /// <returns>True when the invocation is not an external call.</returns>
    private static bool IsIgnoredInvocation(InvocationExpressionSyntax invocation, HashSet<string> ownMethodNames)
    {
        switch (invocation.Expression)
        {
            case SimpleNameSyntax simple:
                return ownMethodNames.Contains(simple.Identifier.ValueText);
            case MemberAccessExpressionSyntax access when access.Expression is ThisExpressionSyntax:
                return ownMethodNames.Contains(access.Name.Identifier.ValueText);
            case MemberAccessExpressionSyntax access when access.Expression is IdentifierNameSyntax receiver
                && receiver.Identifier.ValueText is "Task" or "ValueTask":
                return true;
            default:
                return false;
        }
    }

    /// <summary>Returns true when the invocation receiver is a repository or a mediator, read through the semantic model with a written-name fallback; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="model">The semantic model of the invocation tree.</param>
    /// <returns>True when the call targets a repository or mediator dependency.</returns>
    private static bool IsRepositoryOrMediatorCall(InvocationExpressionSyntax invocation, SemanticModel model)
    {
        var receiverTypeName = ReceiverTypeNameOf(invocation, model);
        if (receiverTypeName is { Length: > 0 })
        {
            return IsRepositoryOrMediatorName(receiverTypeName);
        }

        return invocation.Expression is MemberAccessExpressionSyntax access
            && access.Expression is IdentifierNameSyntax receiver
            && IsRepositoryOrMediatorName(receiver.Identifier.ValueText);
    }

    /// <summary>Returns the simple name of the type the invocation receiver reads, or an empty string when no receiver resolves.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="model">The semantic model of the invocation tree.</param>
    /// <returns>The receiver type simple name, or empty.</returns>
    private static string ReceiverTypeNameOf(InvocationExpressionSyntax invocation, SemanticModel model)
    {
        if (model.GetOperation(invocation) is IInvocationOperation operation)
        {
            var receiver = operation.Instance?.Type;
            if (receiver is null
                && operation.TargetMethod.IsExtensionMethod
                && operation.TargetMethod.ReducedFrom is null
                && operation.Arguments.Length > 0)
            {
                receiver = operation.Arguments[0].Value.Type;
            }

            return receiver?.Name ?? string.Empty;
        }

        return string.Empty;
    }

    /// <summary>Returns true when a type name reads as a repository or a mediator; otherwise false.</summary>
    /// <param name="name">The type name under inspection.</param>
    /// <returns>True when the name contains Repository or Mediator.</returns>
    private static bool IsRepositoryOrMediatorName(string name) =>
        name.IndexOf("Repository", StringComparison.OrdinalIgnoreCase) >= 0
        || name.IndexOf("Mediator", StringComparison.OrdinalIgnoreCase) >= 0;

    /// <summary>Returns true when the type implements the command handler or query handler contract; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a hand-written command or query handler.</returns>
    private static bool IsHandler(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.OriginalDefinition.Name is "ICommandHandler" or "IQueryHandler")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the declaration sits in a use-case folder or namespace; otherwise false.</summary>
    /// <param name="declaration">The type declaration under inspection.</param>
    /// <param name="type">The declared type.</param>
    /// <returns>True when a path segment or namespace segment names UseCases.</returns>
    private static bool InUseCases(TypeDeclarationSyntax declaration, INamedTypeSymbol type)
    {
        var filePath = declaration.SyntaxTree.FilePath ?? string.Empty;
        var segments = filePath.Split('/', '\\');
        for (var i = 0; i < segments.Length; i++)
        {
            if (segments[i].Equals("UseCases", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (segments[i].Equals("Application", StringComparison.OrdinalIgnoreCase) && i + 2 < segments.Length)
            {
                var next = segments[i + 1];
                if (!next.Equals("Reactions", StringComparison.OrdinalIgnoreCase)
                    && !next.Equals("Jobs", StringComparison.OrdinalIgnoreCase)
                    && !next.Equals("Notifications", StringComparison.OrdinalIgnoreCase)
                    && !next.Equals("Startup", StringComparison.OrdinalIgnoreCase)
                    && !next.Equals("Settings", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        var space = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return space.Split('.').Any(segment => segment.Equals("UseCases", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Returns true when the file path names a generated source file; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the path ends in .generated.cs.</returns>
    private static bool IsGeneratedFile(string? filePath) =>
        filePath is { Length: > 0 } && filePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase);
}
