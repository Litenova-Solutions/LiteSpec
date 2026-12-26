namespace LiteSpec.Cli.Model.Readers;

/// <summary>The strict TypeScript compiler flags extracted from a frontend <c>tsconfig.json</c>.</summary>
/// <param name="File">The tsconfig file path.</param>
/// <param name="Strict">Whether <c>strict</c> is enabled.</param>
/// <param name="NoUncheckedIndexedAccess">Whether <c>noUncheckedIndexedAccess</c> is enabled.</param>
/// <param name="NoImplicitOverride">Whether <c>noImplicitOverride</c> is enabled.</param>
/// <param name="NoFallthroughCasesInSwitch">Whether <c>noFallthroughCasesInSwitch</c> is enabled.</param>
/// <param name="VerbatimModuleSyntax">Whether <c>verbatimModuleSyntax</c> is enabled.</param>
/// <follows>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</follows>
sealed record TsConfigFlagsFact(
    string File,
    bool Strict,
    bool NoUncheckedIndexedAccess,
    bool NoImplicitOverride,
    bool NoFallthroughCasesInSwitch,
    bool VerbatimModuleSyntax);
