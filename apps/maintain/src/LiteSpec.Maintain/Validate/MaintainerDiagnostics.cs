namespace LiteSpec.Maintain.Validate;

/// <summary>
///     The stable diagnostic codes the maintainer emits, held once.
/// </summary>
internal static class MaintainerDiagnostics
{
    /// <summary>Gets every diagnostic code in declaration order.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Codes.AnchorBroken,
        Codes.BootstrapContractDrift,
        Codes.CommandSurfaceDrift,
        Codes.ExtensionLocation,
        Codes.ExtensionUnlisted,
        Codes.GeneratedStale,
        Codes.LayerUnlisted,
        Codes.LayerUnreachable,
        Codes.LinkBroken,
        Codes.ManifestAnalyzerPin,
        Codes.ManifestAnalyzerRule,
        Codes.ManifestAnchor,
        Codes.ManifestDuplicatePath,
        Codes.ManifestPath,
        Codes.ManifestYaml,
        Codes.ProseBannedPhrase,
        Codes.ProseNonAscii,
        Codes.ProseParagraphLength,
        Codes.RegistryExtensionDependency,
        Codes.RegistryExtensionListing,
        Codes.RegistryExtensionUnknown,
        Codes.ResidueDetected,
        Codes.SchemaId,
        Codes.SchemaInvalid,
        Codes.SchemaUnsupportedKeyword,
        Codes.SchemaYaml,
        Codes.ShapePage,
        Codes.SkillSurfaceDrift,
        Codes.StackFolder,
        Codes.StackReference,
    ];

    /// <summary>Gets the diagnostic codes reported as warnings.</summary>
    public static IReadOnlyList<string> Warnings { get; } = [];

    /// <summary>Reports whether a diagnostic code is a warning rather than an error.</summary>
    /// <param name="code">The diagnostic code.</param>
    /// <returns>True when the code is a warning.</returns>
    public static bool IsWarning(string code) => Warnings.Contains(code);

    /// <summary>The diagnostic code constants.</summary>
    internal static class Codes
    {
        /// <summary>A broken Markdown anchor.</summary>
        public const string AnchorBroken = "ANCHOR_BROKEN";

        /// <summary>A bootstrap template contract mismatch.</summary>
        public const string BootstrapContractDrift = "BOOTSTRAP_CONTRACT_DRIFT";

        /// <summary>A CLI command surface mismatch between source and docs or skills.</summary>
        public const string CommandSurfaceDrift = "COMMAND_SURFACE_DRIFT";

        /// <summary>An extension path outside its allowed location.</summary>
        public const string ExtensionLocation = "EXTENSION_LOCATION";

        /// <summary>An extension page under an ext/ folder not listed in the manifest.</summary>
        public const string ExtensionUnlisted = "EXTENSION_UNLISTED";

        /// <summary>A generated Rule-as-Code or page index artifact that differs from source.</summary>
        public const string GeneratedStale = "GENERATED_STALE";

        /// <summary>A documentation page outside the known docs areas.</summary>
        public const string LayerUnlisted = "LAYER_UNLISTED";

        /// <summary>A pack page reached by no stack selection.</summary>
        public const string LayerUnreachable = "LAYER_UNREACHABLE";

        /// <summary>A broken Markdown link.</summary>
        public const string LinkBroken = "LINK_BROKEN";

        /// <summary>An analyzer package pin that differs from the analyzer project version.</summary>
        public const string ManifestAnalyzerPin = "MANIFEST_ANALYZER_PIN";

        /// <summary>A Roslyn rule ID cited in docs that does not exist in RuleCatalog.</summary>
        public const string ManifestAnalyzerRule = "MANIFEST_ANALYZER_RULE";

        /// <summary>A manifest anchor that does not exist in the target file.</summary>
        public const string ManifestAnchor = "MANIFEST_ANCHOR";

        /// <summary>A duplicate path in the manifest.</summary>
        public const string ManifestDuplicatePath = "MANIFEST_DUPLICATE_PATH";

        /// <summary>A manifest path that does not exist.</summary>
        public const string ManifestPath = "MANIFEST_PATH";

        /// <summary>A manifest that cannot be parsed as YAML.</summary>
        public const string ManifestYaml = "MANIFEST_YAML";

        /// <summary>A banned filler phrase in prose.</summary>
        public const string ProseBannedPhrase = "PROSE_BANNED_PHRASE";

        /// <summary>A non-ASCII character in prose.</summary>
        public const string ProseNonAscii = "PROSE_NON_ASCII";

        /// <summary>A prose paragraph over the word limit.</summary>
        public const string ProseParagraphLength = "PROSE_PARAGRAPH_LENGTH";

        /// <summary>A UI Registry item that depends on an item from another extension.</summary>
        public const string RegistryExtensionDependency = "REGISTRY_EXTENSION_DEPENDENCY";

        /// <summary>An extension whose registryItems disagree with registry item meta.extension.</summary>
        public const string RegistryExtensionListing = "REGISTRY_EXTENSION_LISTING";

        /// <summary>A UI Registry item whose meta.extension names an undeclared extension.</summary>
        public const string RegistryExtensionUnknown = "REGISTRY_EXTENSION_UNKNOWN";

        /// <summary>A banned legacy term, proprietary consumer name, or provision boilerplate detected.</summary>
        public const string ResidueDetected = "RESIDUE_DETECTED";

        /// <summary>A schema $id that does not match its published location.</summary>
        public const string SchemaId = "SCHEMA_ID";

        /// <summary>A value that does not satisfy its schema.</summary>
        public const string SchemaInvalid = "SCHEMA_INVALID";

        /// <summary>A JSON Schema keyword the evaluator does not implement.</summary>
        public const string SchemaUnsupportedKeyword = "SCHEMA_UNSUPPORTED_KEYWORD";

        /// <summary>A schema that cannot be parsed as YAML.</summary>
        public const string SchemaYaml = "SCHEMA_YAML";

        /// <summary>A shape backend page outside docs/architecture/.</summary>
        public const string ShapePage = "SHAPE_PAGE";

        /// <summary>An MCP tool name, tool count, or packet cap that differs between ServeTools and docs/skills.</summary>
        public const string SkillSurfaceDrift = "SKILL_SURFACE_DRIFT";

        /// <summary>A stack folder declaration that is invalid or missing.</summary>
        public const string StackFolder = "STACK_FOLDER";

        /// <summary>A stack requires or pairsWith reference naming an unknown or incompatible stack.</summary>
        public const string StackReference = "STACK_REFERENCE";
    }
}
