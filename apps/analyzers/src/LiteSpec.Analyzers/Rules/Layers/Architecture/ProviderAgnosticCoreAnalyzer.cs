using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2105: Domain and Application layers stay vendor-agnostic and never name payment processor brands directly; vendor adapters live in Infrastructure and WebApi/Webhooks.</summary>
/// <follows>litespec/core/backend-architecture#point-dependencies-inward</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ProviderAgnosticCoreAnalyzer : LayerAnalyzer
{
    /// <summary>Payment processor vendor tokens forbidden inside Domain and Application core declarations.</summary>
    private static readonly string[] PaymentVendors =
    [
        "Stripe",
        "Mollie",
        "Adyen",
        "PayNl",
        "Braintree",
        "Paypal",
        "Paddle",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2105);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True for Domain and Application layers; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Domain || layer == ArchitectureLayer.Application;

    /// <summary>Registers the analysis actions for the provider-agnostic core rule with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
        if (IsKernelOrPlatform(assemblyName))
        {
            return;
        }

        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one Domain or Application type and its declared members for payment vendor names.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsImplicitlyDeclared || type.Locations.Length == 0 || !type.Locations[0].IsInSource)
        {
            return;
        }

        if (FindVendorToken(type.Name) is string typeVendor)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2105, type.Locations[0], type.Name, typeVendor));
            return;
        }

        foreach (var member in type.GetMembers())
        {
            if (member.IsImplicitlyDeclared || member.Locations.Length == 0 || !member.Locations[0].IsInSource)
            {
                continue;
            }

            if (member is IMethodSymbol { MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove })
            {
                continue;
            }

            if (FindVendorToken(member.Name) is string memberVendor)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2105, member.Locations[0], type.Name + "." + member.Name, memberVendor));
            }

            if (member is IMethodSymbol method)
            {
                foreach (var parameter in method.Parameters)
                {
                    if (FindVendorToken(parameter.Name) is string paramVendor && parameter.Locations.Length > 0)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            Descriptors.LS2105, parameter.Locations[0], parameter.Name, paramVendor));
                    }
                }
            }
        }
    }

    /// <summary>Returns the forbidden payment vendor token found in a PascalCase or camelCase identifier; otherwise null.</summary>
    /// <param name="identifier">The identifier to tokenize and inspect.</param>
    /// <returns>The matched vendor name, or null when clean.</returns>
    private static string? FindVendorToken(string identifier)
    {
        var tokens = SplitTokens(identifier);
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            foreach (var vendor in PaymentVendors)
            {
                if (token.Equals(vendor, StringComparison.OrdinalIgnoreCase))
                {
                    return vendor;
                }
            }

            // Catch two-token vendor names such as PayNl ("Pay" + "Nl").
            if (index + 1 < tokens.Count
                && tokens[index].Equals("Pay", StringComparison.OrdinalIgnoreCase)
                && tokens[index + 1].Equals("Nl", StringComparison.OrdinalIgnoreCase))
            {
                return "PayNl";
            }
        }

        return null;
    }

    /// <summary>Splits an identifier into word tokens across underscore and PascalCase boundaries.</summary>
    /// <param name="value">The identifier to split.</param>
    /// <returns>The word tokens in source order.</returns>
    private static List<string> SplitTokens(string value)
    {
        var tokens = new List<string>();
        foreach (var part in value.Split('_', '-', '.'))
        {
            if (part.Length == 0)
            {
                continue;
            }

            var start = 0;
            for (var index = 1; index < part.Length; index++)
            {
                if (char.IsUpper(part[index])
                    && (char.IsLower(part[index - 1])
                        || char.IsDigit(part[index - 1])
                        || (char.IsUpper(part[index - 1]) && index + 1 < part.Length && char.IsLower(part[index + 1]))))
                {
                    tokens.Add(part.Substring(start, index - start));
                    start = index;
                }
            }

            tokens.Add(part.Substring(start));
        }

        return tokens;
    }

    /// <summary>Returns true when the assembly is Kernel or Platform; otherwise false.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <returns>True for Kernel or Platform assemblies; otherwise false.</returns>
    private static bool IsKernelOrPlatform(string assemblyName) =>
        assemblyName.Equals("Kernel", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal)
        || assemblyName.Equals("Platform", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Platform", StringComparison.Ordinal);
}
