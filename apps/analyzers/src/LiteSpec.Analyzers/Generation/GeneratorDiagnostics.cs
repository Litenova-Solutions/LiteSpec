using LiteSpec.Analyzers.Rules;
using Microsoft.CodeAnalysis;

namespace LiteSpec.Analyzers.Generation;

/// <summary>Every diagnostic the source generator reports.</summary>
internal static class GeneratorDiagnostics
{
    /// <summary>The guide page that documents source-generated constants and roles.</summary>
    private static readonly RuleGuide AnalyzersGuide = RuleGuide.Of("architecture/analyzers");

    /// <summary>LS5009: two permission records produce one constant name.</summary>
    public static readonly DiagnosticDescriptor PermissionCollision = new(
        "LS5009",
        "Permission constant collision",
        "Permission constant '{0}' is produced by both '{1}' and '{2}'",
        "LiteSpec.Traceability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "One constant per permission record names the record by PascalCasing each kebab word of the permission name.",
        helpLinkUri: RuleGuide.RuleLink("LS5009"),
        customTags: [AnalyzersGuide.DocPage]);

    /// <summary>LS5009: two role records produce one constant name.</summary>
    public static readonly DiagnosticDescriptor RoleCollision = new(
        "LS5009",
        "Role constant collision",
        "Role constant '{0}' is produced by both '{1}' and '{2}'",
        "LiteSpec.Traceability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "One constant per role record names the record by PascalCasing each kebab word of the role name.",
        helpLinkUri: RuleGuide.RuleLink("LS5009"),
        customTags: [AnalyzersGuide.DocPage]);

    /// <summary>LS5012: a permission grants a role no role record declares.</summary>
    public static readonly DiagnosticDescriptor PermissionGrantsUndeclaredRole = new(
        "LS5012",
        "Permission grants an undeclared role",
        "Permission '{0}' grants '{1}', which no role record declares",
        "LiteSpec.Traceability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A permission grants only roles the role records declare.",
        helpLinkUri: RuleGuide.RuleLink("LS5012"),
        customTags: [AnalyzersGuide.DocPage]);
}
