using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Traceability;

/// <summary>LS5017: every top-level type in a claimed Application file plays a recognized Application role, is a hoisted payload or structural type, or lives in an exempt folder.</summary>
/// <follows>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</follows>
/// <follows>litespec/core/scope#claim-the-record-layers-the-project-uses</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnclassifiedApplicationRoleAnalyzer : LayerAnalyzer
{
    /// <summary>Folder segments whose types never need an Application role suffix.</summary>
    private static readonly ImmutableArray<string> ExemptSegments = ImmutableArray.Create(
        "Inputs", "Outputs", "Definitions", "Notifications", "Startup", "Settings", "Processes");

    /// <summary>Name endings that name a recognized Application role.</summary>
    private static readonly ImmutableArray<string> RoleEndings = ImmutableArray.Create(
        "Command", "Query", "Result", "Item", "Row", "Definition",
        "CommandHandler", "QueryHandler", "EventHandler", "Job", "Schedule", "Selection", "Validator",
        "Parser", "Projection", "State",
        "Options", "OptionsValidator", "StartupCheck");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS5017);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the unclassified application role analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
        if (assemblyName.EndsWith(".Contracts", StringComparison.OrdinalIgnoreCase)
            || assemblyName.EndsWith(".Platform", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Reports one top-level Application type whose name ends in no recognized role.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsImplicitlyDeclared
            || type.ContainingType is not null
            || type.TypeKind is not (TypeKind.Class or TypeKind.Struct)
            || IsGenerated(type)
            || InExemptFolder(type)
            || IsHoistedOrStructural(type)
            || HasRoleEnding(type.Name)
            || type.Locations.Length == 0)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS5017, type.Locations[0], type.Name));
    }

    /// <summary>Returns true when the name ends in a recognized Application role ending; otherwise false.</summary>
    /// <param name="name">The type name under inspection.</param>
    /// <returns>True when one role ending closes the name.</returns>
    private static bool HasRoleEnding(string name) =>
        RoleEndings.Any(ending => name.EndsWith(ending, StringComparison.Ordinal));

    /// <summary>Returns true when any declaring file sits under an exempt folder segment; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when one declaring path carries an exempt segment.</returns>
    private static bool InExemptFolder(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var segments = (reference.SyntaxTree.FilePath?.Replace('\\', '/') ?? string.Empty).Split('/');
            if (segments.Any(segment => ExemptSegments.Contains(segment)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is generated: its file ends in .generated.cs or it carries a GeneratedCode attribute; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when any declaring file is a generated file or any declaring syntax carries GeneratedCode.</returns>
    private static bool IsGenerated(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath?.Replace('\\', '/') ?? string.Empty;
            if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (reference.GetSyntax() is TypeDeclarationSyntax declaration
                && declaration.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => LastIdentifier(attribute.Name).Equals("GeneratedCode", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a hoisted payload or structural type; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a hoisted payload or structural type; otherwise false.</returns>
    private static bool IsHoistedOrStructural(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        var name = type.Name;
        if (name.EndsWith("Parsed", StringComparison.Ordinal)
            || name.EndsWith("EndpointContract", StringComparison.Ordinal)
            || name.EndsWith("RefusalFields", StringComparison.Ordinal)
            || name.EndsWith("Permissions", StringComparison.Ordinal)
            || name.EndsWith("RefusalCodes", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var segments = (reference.SyntaxTree.FilePath?.Replace('\\', '/') ?? string.Empty).Split('/');
            if (segments.Any(s => s.Equals("Events", StringComparison.OrdinalIgnoreCase))
                && !name.EndsWith("DomainEvent", StringComparison.Ordinal)
                && !name.EndsWith("ModuleEvent", StringComparison.Ordinal)
                && !name.EndsWith("IntegrationEvent", StringComparison.Ordinal))
            {
                return true;
            }

            if (segments.Any(s => s.Equals("States", StringComparison.OrdinalIgnoreCase))
                && !name.EndsWith("State", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the last identifier of a written name.</summary>
    /// <param name="name">The written name under inspection.</param>
    /// <returns>The last identifier text.</returns>
    private static string LastIdentifier(NameSyntax name) => name switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.Text,
        SimpleNameSyntax simple => simple.Identifier.Text,
        _ => name.ToString(),
    };
}
