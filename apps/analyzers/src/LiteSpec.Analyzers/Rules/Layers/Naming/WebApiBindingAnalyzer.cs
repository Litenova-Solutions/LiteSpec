using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2060: a WebApi QueryString record binds every property from the query string, and a Route record binds every property from the route.</summary>
/// <follows>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WebApiBindingAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2060);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.WebApi;

    /// <summary>
    ///     Registers the analysis actions for the WebApi binding analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the void.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.ContainingType is not null)
        {
            return;
        }

        if (type.TypeKind != TypeKind.Class && type.TypeKind != TypeKind.Struct)
        {
            return;
        }

        if (type.Name.EndsWith("Filter", StringComparison.Ordinal))
        {
            Report(context, type, "must be named '*QueryString' for a GET query binding, never '*Filter'");
            return;
        }

        if (type.Name.EndsWith("QueryString", StringComparison.Ordinal))
        {
            CheckQueryString(context, type);
            return;
        }

        if (type.Name.EndsWith("Route", StringComparison.Ordinal))
        {
            CheckRoute(context, type);
            return;
        }

        if (type.Name.EndsWith("Request", StringComparison.Ordinal) && HasFromQuery(type))
        {
            Report(context, type, "must not carry [FromQuery] bindings; name a GET query binding '*QueryString', never '*Request'");
        }
    }

    /// <summary>Checks the query string record: every property carries a camelCase FromQuery name and no FromRoute.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The query string record under inspection.</param>
    private static void CheckQueryString(SymbolAnalysisContext context, INamedTypeSymbol type)
    {
        foreach (var property in PublicPropertiesOf(type))
        {
            if (AttributeOf(property, "FromRoute") is not null)
            {
                ReportProperty(context, property, "must not carry [FromRoute] in a '*QueryString' record; declare route values in the '*Route' record");
                continue;
            }

            var fromQuery = AttributeOf(property, "FromQuery");
            if (fromQuery is null || !HasCamelCaseName(fromQuery))
            {
                ReportProperty(context, property, "must carry [FromQuery(Name = \"camelCase\")] in a '*QueryString' record");
            }
        }
    }

    /// <summary>Checks the route record: every property carries FromRoute and no FromQuery.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The route record under inspection.</param>
    private static void CheckRoute(SymbolAnalysisContext context, INamedTypeSymbol type)
    {
        foreach (var property in PublicPropertiesOf(type))
        {
            if (AttributeOf(property, "FromQuery") is not null)
            {
                ReportProperty(context, property, "must not carry [FromQuery] in a '*Route' record; declare query values in the '*QueryString' record");
                continue;
            }

            if (AttributeOf(property, "FromRoute") is null)
            {
                ReportProperty(context, property, "must carry [FromRoute] in a '*Route' record");
            }
        }
    }

    /// <summary>Returns the public instance properties of the type, in declaration order.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The public instance properties.</returns>
    private static List<IPropertySymbol> PublicPropertiesOf(INamedTypeSymbol type)
    {
        var properties = new List<IPropertySymbol>();
        foreach (var member in type.GetMembers().OfType<IPropertySymbol>())
        {
            if (!member.IsStatic && member.DeclaredAccessibility == Accessibility.Public)
            {
                properties.Add(member);
            }
        }

        return properties;
    }

    /// <summary>Returns true when any public instance property of the type carries a FromQuery attribute; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a property binds from the query string.</returns>
    private static bool HasFromQuery(INamedTypeSymbol type)
    {
        foreach (var property in PublicPropertiesOf(type))
        {
            if (AttributeOf(property, "FromQuery") is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the first attribute with the short name on the property or its matching primary-constructor parameter, or null when neither carries one.</summary>
    /// <param name="property">The property under inspection.</param>
    /// <param name="shortName">The attribute short name, such as FromQuery.</param>
    /// <returns>The attribute data, or null when no attribute matches.</returns>
    private static AttributeData? AttributeOf(IPropertySymbol property, string shortName)
    {
        if (FindAttribute(property.GetAttributes(), shortName) is { } onProperty)
        {
            return onProperty;
        }

        if (property.ContainingType is INamedTypeSymbol owner)
        {
            foreach (var constructor in owner.InstanceConstructors)
            {
                if (constructor.IsImplicitlyDeclared)
                {
                    continue;
                }

                foreach (var parameter in constructor.Parameters)
                {
                    if (parameter.Name.Equals(property.Name, StringComparison.Ordinal))
                    {
                        if (FindAttribute(parameter.GetAttributes(), shortName) is { } onParameter)
                        {
                            return onParameter;
                        }
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Returns the first attribute in the list matching the short name.</summary>
    /// <param name="attributes">The attributes to inspect.</param>
    /// <param name="shortName">The attribute short name, such as FromQuery.</param>
    /// <returns>The matching attribute, or null.</returns>
    private static AttributeData? FindAttribute(ImmutableArray<AttributeData> attributes, string shortName)
    {
        foreach (var attribute in attributes)
        {
            if (attribute.AttributeClass is INamedTypeSymbol holder
                && (holder.Name.Equals(shortName, StringComparison.Ordinal)
                    || holder.Name.Equals(shortName + "Attribute", StringComparison.Ordinal)))
            {
                return attribute;
            }
        }

        return null;
    }

    /// <summary>Returns true when the FromQuery attribute names a lowerCamelCase query key; otherwise false.</summary>
    /// <param name="attribute">The FromQuery attribute data under inspection.</param>
    /// <returns>True when Name is present and starts with an ASCII lowercase letter.</returns>
    private static bool HasCamelCaseName(AttributeData attribute)
    {
        foreach (var pair in attribute.NamedArguments)
        {
            if (pair.Key.Equals("Name", StringComparison.Ordinal)
                && pair.Value.Value is string name
                && name.Length > 0
                && name[0] >= 'a'
                && name[0] <= 'z')
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports the type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type under inspection.</param>
    /// <param name="reason">The reason the type reports.</param>
    private static void Report(SymbolAnalysisContext context, INamedTypeSymbol type, string reason)
    {
        if (type.Locations.Length > 0 && type.Locations[0].IsInSource)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2060, type.Locations[0], type.Name, reason));
        }
    }

    /// <summary>Reports the property.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="property">The property under inspection.</param>
    /// <param name="reason">The reason the property reports.</param>
    private static void ReportProperty(SymbolAnalysisContext context, IPropertySymbol property, string reason)
    {
        if (property.Locations.Length > 0 && property.Locations[0].IsInSource)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2060, property.Locations[0], property.Name, reason));
        }
    }
}
