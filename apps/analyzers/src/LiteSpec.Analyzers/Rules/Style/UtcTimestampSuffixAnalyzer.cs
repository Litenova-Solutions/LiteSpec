using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Style;

/// <summary>LS3012: a DateTimeOffset property, field, or parameter in production code omits redundant Utc word tokens.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UtcTimestampSuffixAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS3012);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>Registers the analysis actions for the Utc timestamp suffix analyzer rule with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeProperty(c, scope), SymbolKind.Property);
        context.RegisterSymbolAction(c => AnalyzeField(c, scope), SymbolKind.Field);
        context.RegisterSymbolAction(c => AnalyzeMethod(c, scope), SymbolKind.Method);
    }

    /// <summary>Analyzes a property symbol typed DateTimeOffset or DateTimeOffset? for a redundant Utc token.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current symbol.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeProperty(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var property = (IPropertySymbol)context.Symbol;
        if (property.IsImplicitlyDeclared
            || property.IsOverride
            || property.ExplicitInterfaceImplementations.Length > 0
            || ImplementsExternalInterface(property))
        {
            return;
        }

        if (HandWrittenLocationOf(property) is not Location location)
        {
            return;
        }

        if (IsDateTimeOffset(property.Type) && HasUtcToken(property.Name))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS3012, location, property.Name));
        }
    }

    /// <summary>Analyzes an explicit field symbol typed DateTimeOffset or DateTimeOffset? for a redundant Utc token.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current symbol.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeField(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var field = (IFieldSymbol)context.Symbol;
        if (field.IsImplicitlyDeclared || field.IsConst)
        {
            return;
        }

        if (HandWrittenLocationOf(field) is not Location location)
        {
            return;
        }

        if (IsDateTimeOffset(field.Type) && HasUtcToken(field.Name))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS3012, location, field.Name));
        }
    }

    /// <summary>Analyzes parameters of methods, constructors, and record primary constructors for a redundant Utc token.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current symbol.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeMethod(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var method = (IMethodSymbol)context.Symbol;
        if (method.IsImplicitlyDeclared
            || method.IsOverride
            || method.ExplicitInterfaceImplementations.Length > 0
            || method.MethodKind is MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove
            || ImplementsExternalInterface(method))
        {
            return;
        }

        foreach (var parameter in method.Parameters)
        {
            if (parameter.IsImplicitlyDeclared)
            {
                continue;
            }

            if (IsDuplicateRecordPropertyParameter(method, parameter))
            {
                continue;
            }

            if (HandWrittenLocationOf(parameter) is not Location location)
            {
                continue;
            }

            if (IsDateTimeOffset(parameter.Type) && HasUtcToken(parameter.Name))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS3012, location, parameter.Name));
            }
        }
    }

    /// <summary>Returns true when the parameter mirrors a positional record property that is already analyzed by <see cref="AnalyzeProperty" />.</summary>
    /// <param name="method">The constructor or method owning the parameter.</param>
    /// <param name="parameter">The parameter under inspection.</param>
    /// <returns>True when a property with the same name and source location already exists on the record.</returns>
    private static bool IsDuplicateRecordPropertyParameter(IMethodSymbol method, IParameterSymbol parameter)
    {
        if (method.MethodKind != MethodKind.Constructor || method.ContainingType?.IsRecord != true)
        {
            return false;
        }

        if (parameter.Locations.Length == 0 || !parameter.Locations[0].IsInSource)
        {
            return false;
        }

        var paramLocation = parameter.Locations[0];
        foreach (var member in method.ContainingType.GetMembers(parameter.Name))
        {
            if (member is IPropertySymbol prop
                && !prop.IsImplicitlyDeclared
                && prop.Locations.Length > 0
                && prop.Locations[0] == paramLocation)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the member implements a member from an interface declared in another assembly.</summary>
    /// <param name="member">The property or method symbol under inspection.</param>
    /// <returns>True when an external interface requires this member name.</returns>
    private static bool ImplementsExternalInterface(ISymbol member)
    {
        var containing = member.ContainingType;
        if (containing is null)
        {
            return false;
        }

        foreach (var iface in containing.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(iface.ContainingAssembly, containing.ContainingAssembly))
            {
                continue;
            }

            foreach (var ifaceMember in iface.GetMembers(member.Name))
            {
                var impl = containing.FindImplementationForInterfaceMember(ifaceMember);
                if (SymbolEqualityComparer.Default.Equals(impl, member))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns the first hand-written source location of the symbol, or null when every part is generated.</summary>
    /// <param name="symbol">The symbol under inspection.</param>
    /// <returns>The source location, or null when none is hand-written.</returns>
    private static Location? HandWrittenLocationOf(ISymbol symbol)
    {
        foreach (var location in symbol.Locations)
        {
            if (!location.IsInSource)
            {
                continue;
            }

            var file = location.SourceTree?.FilePath ?? string.Empty;
            if (file.Contains(".generated.", StringComparison.Ordinal))
            {
                continue;
            }

            return location;
        }

        return null;
    }

    /// <summary>Returns true when the type is <see cref="DateTimeOffset" /> or nullable <see cref="DateTimeOffset" />; otherwise false.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>True when the underlying type is System.DateTimeOffset; otherwise false.</returns>
    private static bool IsDateTimeOffset(ITypeSymbol? type)
    {
        if (type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && named.TypeArguments.Length == 1)
        {
            type = named.TypeArguments[0];
        }

        return type is INamedTypeSymbol dt
            && dt.Name.Equals("DateTimeOffset", StringComparison.Ordinal)
            && string.Equals(dt.ContainingNamespace?.ToDisplayString(), "System", StringComparison.Ordinal);
    }

    /// <summary>Returns true when any word token of the identifier equals Utc, ignoring case.</summary>
    /// <param name="value">The identifier name under inspection.</param>
    /// <returns>True when a token equals Utc; otherwise false.</returns>
    private static bool HasUtcToken(string value)
    {
        var tokens = TokensOf(value);
        foreach (var token in tokens)
        {
            if (token.Equals("Utc", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Splits a name into PascalCase word tokens across underscore, dash, and dot separators.</summary>
    /// <param name="value">The identifier name under inspection.</param>
    /// <returns>The word tokens the name holds, in order.</returns>
    private static List<string> TokensOf(string value)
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
                if (IsWordBoundary(part, index))
                {
                    tokens.Add(part.Substring(start, index - start));
                    start = index;
                }
            }

            tokens.Add(part.Substring(start));
        }

        return tokens;
    }

    /// <summary>Returns true when a word boundary sits before the character at the index; otherwise false.</summary>
    /// <param name="part">The separator-free name part under inspection.</param>
    /// <param name="index">The character index that may start a new word.</param>
    /// <returns>True when the character starts a new word; otherwise false.</returns>
    private static bool IsWordBoundary(string part, int index)
    {
        var current = part[index];
        var previous = part[index - 1];
        if (!char.IsUpper(current))
        {
            return false;
        }

        if (char.IsLower(previous) || char.IsDigit(previous))
        {
            return true;
        }

        // An acronym run ends before its last uppercase letter when a lowercase letter follows.
        return char.IsUpper(previous)
            && index + 1 < part.Length
            && char.IsLower(part[index + 1]);
    }
}
