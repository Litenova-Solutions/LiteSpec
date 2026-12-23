using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS2095: a Domain declaration carries no serialization or persistence attribute. Json-prefixed, Bson-prefixed, Column, Table, Key, ForeignKey, Index, NotMapped, and Serializable attributes are refused on types, properties, fields, methods, and parameters inside Domain.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainSerializationAttributeAnalyzer : LayerAnalyzer
{
    /// <summary>The exact forbidden attribute base names, matched after the Attribute suffix is stripped.</summary>
    private static readonly ImmutableHashSet<string> ForbiddenExactNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Column",
        "Table",
        "Key",
        "ForeignKey",
        "Index",
        "NotMapped",
        "Serializable");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2095);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the domain serialization attribute analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(c => Analyze(c, scope), SyntaxKind.Attribute);
    }

    /// <summary>Analyzes the attribute.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var attribute = (AttributeSyntax)context.Node;
        if (!scope.AppliesTo(attribute.SyntaxTree))
        {
            return;
        }

        var nameSyntax = LastNameOf(attribute.Name);
        var written = nameSyntax.Identifier.ValueText;
        if (!IsForbidden(written))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2095, nameSyntax.GetLocation(), DeclaringNameOf(attribute), BaseNameOf(written)));
    }

    /// <summary>Returns true when the written attribute name is a serialization or persistence attribute; otherwise false.</summary>
    /// <param name="written">The attribute name as written, without any qualification.</param>
    /// <returns>True when the rule refuses the attribute.</returns>
    private static bool IsForbidden(string written)
    {
        var baseName = BaseNameOf(written);
        return baseName.StartsWith("Json", StringComparison.Ordinal)
            || baseName.StartsWith("Bson", StringComparison.Ordinal)
            || ForbiddenExactNames.Contains(baseName);
    }

    /// <summary>Returns the attribute base name with the Attribute suffix stripped.</summary>
    /// <param name="written">The attribute name as written.</param>
    /// <returns>The base name.</returns>
    private static string BaseNameOf(string written)
    {
        const string suffix = "Attribute";
        return written.Length > suffix.Length && written.EndsWith(suffix, StringComparison.Ordinal)
            ? written.Substring(0, written.Length - suffix.Length)
            : written;
    }

    /// <summary>Returns the rightmost simple name of a possibly qualified attribute name.</summary>
    /// <param name="name">The attribute name syntax.</param>
    /// <returns>The rightmost simple name.</returns>
    private static SimpleNameSyntax LastNameOf(NameSyntax name) => name switch
    {
        SimpleNameSyntax simple => simple,
        QualifiedNameSyntax qualified => LastNameOf(qualified.Right),
        AliasQualifiedNameSyntax alias => LastNameOf(alias.Name),
        _ => name as SimpleNameSyntax ?? throw new InvalidOperationException("Attribute name has no simple name."),
    };

    /// <summary>Returns the name of the declaration carrying the attribute.</summary>
    /// <param name="attribute">The attribute under inspection.</param>
    /// <returns>The carrying declaration name, or the empty string when none names it.</returns>
    private static string DeclaringNameOf(AttributeSyntax attribute)
    {
        for (var current = attribute.Parent; current is not null; current = current.Parent)
        {
            switch (current)
            {
                case TypeDeclarationSyntax type:
                    return type.Identifier.ValueText;
                case PropertyDeclarationSyntax property:
                    return property.Identifier.ValueText;
                case MethodDeclarationSyntax method:
                    return method.Identifier.ValueText;
                case ConstructorDeclarationSyntax constructor:
                    return constructor.Identifier.ValueText;
                case FieldDeclarationSyntax field:
                    return field.Declaration.Variables.Count > 0 ? field.Declaration.Variables[0].Identifier.ValueText : string.Empty;
                case EventDeclarationSyntax eventDeclaration:
                    return eventDeclaration.Identifier.ValueText;
                case EnumMemberDeclarationSyntax member:
                    return member.Identifier.ValueText;
                case ParameterSyntax parameter:
                    return parameter.Identifier.ValueText;
                case DelegateDeclarationSyntax delegateDeclaration:
                    return delegateDeclaration.Identifier.ValueText;
                case EnumDeclarationSyntax enumDeclaration:
                    return enumDeclaration.Identifier.ValueText;
            }
        }

        return string.Empty;
    }
}
