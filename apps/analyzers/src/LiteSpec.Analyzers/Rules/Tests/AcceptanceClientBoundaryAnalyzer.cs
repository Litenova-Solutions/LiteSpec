using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4011: acceptance tests outside Support/ justify any raw HTTP call with a comment directly above it.</summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class AcceptanceClientBoundaryAnalyzer : LayerAnalyzer
{
    private static readonly string[] RawHttpClientMethods =
    [
        "SendAsync",
        "GetAsync",
        "PostAsync",
        "PutAsync",
        "PatchAsync",
        "DeleteAsync",
        "GetStringAsync",
        "GetByteArrayAsync",
        "GetStreamAsync",
        "GetFromJsonAsync",
        "PostAsJsonAsync",
        "PutAsJsonAsync",
        "PatchAsJsonAsync",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4011);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
        if (assemblyName.IndexOf("Acceptance", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return;
        }

        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(c => AnalyzeInvocation(c, scope), SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var path = (context.Node.SyntaxTree.FilePath ?? string.Empty).Replace('\\', '/');
        if (path.IndexOf("/Support/", StringComparison.OrdinalIgnoreCase) >= 0
            || path.IndexOf("/Harness/", StringComparison.OrdinalIgnoreCase) >= 0
            || !scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return;
        }

        var method = access.Name.Identifier.ValueText;
        if (Array.IndexOf(RawHttpClientMethods, method) < 0)
        {
            return;
        }

        var symbolInfo = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken);
        if (symbolInfo.Symbol is not IMethodSymbol called)
        {
            return;
        }

        var receiverType = called.IsExtensionMethod
            ? called.Parameters.FirstOrDefault()?.Type
            : called.ContainingType;
        if (receiverType is null
            || !string.Equals(receiverType.Name, "HttpClient", StringComparison.Ordinal)
            || !string.Equals(receiverType.ContainingNamespace?.ToDisplayString(), "System.Net.Http", StringComparison.Ordinal))
        {
            return;
        }

        var text = context.Node.SyntaxTree.GetText(context.CancellationToken);
        var lineIndex = text.Lines.GetLineFromPosition(invocation.SpanStart).LineNumber;
        var checkLine = lineIndex - 1;
        while (checkLine >= 0 && string.IsNullOrWhiteSpace(text.Lines[checkLine].ToString()))
        {
            checkLine--;
        }

        if (checkLine < 0 || !text.Lines[checkLine].ToString().TrimStart().StartsWith("//", StringComparison.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS4011,
                invocation.GetLocation(),
                $"{receiverType.Name}.{method}(...)"));
        }
    }
}
#pragma warning restore SA1600, SA1611, SA1615
