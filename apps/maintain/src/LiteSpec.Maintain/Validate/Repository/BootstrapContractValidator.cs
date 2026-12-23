using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     The bootstrap contract checks, with zero exemptions for either template:
///     each template declares the trimmed <c>schemaVersion: 2</c> project shape
///     for its persistence binding and no obsolete sync knob, its generated
///     health-module files sit sealed under <c>Generated/</c> with module-prefixed stems, its agent context
///     stays under 60 lines with <c>.agents/rules/</c> only, its test projects
///     hold the closed layout on <c>xunit.v3</c> and <c>AwesomeAssertions</c> with
///     no banned test package, its OpenAPI operation IDs are PascalCase and match
///     the endpoint <c>WithName</c> calls exactly, no file carries a placeholder
///     token the init command does not fill, and no typed identifier is
///     duplicated under a <c>Values</c> folder.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal sealed class BootstrapContractValidator
{
    /// <summary>The bootstrap templates and the closed persistence pairing (provider, orm) each one ships.</summary>
    private static readonly (string Relative, string Provider, string Orm)[] Templates =
    [
        ("templates/bootstrap/dotnet-svelte", "postgresql", "marten"),
        ("templates/bootstrap/dotnet-svelte-efcore", "sqlite", "efcore"),
        ("templates/bootstrap/dotnet-svelte-efcore-postgresql", "postgresql", "efcore"),
    ];

    /// <summary>The test-project suffixes every bootstrap template ships.</summary>
    private static readonly string[] TestProjectSuffixes =
    [
        ".Health.UnitTests",
        ".IntegrationTests",
        ".AcceptanceTests",
        ".ArchitectureTests",
    ];

    /// <summary>The closed role suffixes a hand-written test file name ends with.</summary>
    private static readonly string[] TestRoleSuffixes =
    [
        "DomainTests", "TransitionsTests", "CalculationExamplesTests", "RuleTests", "ScenarioTests",
        "PipelineTests", "ReactionTests", "JobTests", "ProcessTests", "SeamContractTests",
        "HttpTests", "AdapterTests", "PlumbingTests", "ParityTests", "ConcurrencyTests",
        "WithheldTests", "FlowFeatureTests", "ArchitectureTests",
    ];

    /// <summary>The test packages the v7 stack forbids.</summary>
    private static readonly string[] BannedTestPackages = ["LightBDD", "NSubstitute"];

    /// <summary>The placeholder tokens the init command fills in starter text and paths.</summary>
    private static readonly HashSet<string> FilledTokens = new(StringComparer.Ordinal)
    {
        "__PROJECT__",
        "__NAMESPACE__",
        "__SCOPE__",
        "__LITESPEC_VERSION__",
        "__GAP_CREATED__",
        "__GAP_EXPIRES_ON__",
    };

    /// <summary>The file extensions the placeholder scan reads.</summary>
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs",
        ".ts",
        ".svelte",
        ".yaml",
        ".yml",
        ".json",
        ".md",
        ".csproj",
        ".props",
        ".xml",
        ".mjs",
        ".js",
        ".css",
        ".html",
        ".txt",
        ".template",
        ".slnx",
        ".toml",
        ".sh",
        ".sql",
    };

    /// <summary>The pattern that captures the schema version a bootstrap project declares.</summary>
    private static readonly Regex SchemaVersionPattern = new(@"^schemaVersion:\s*(\S+)", RegexOptions.Compiled);

    /// <summary>The pattern that captures an obsolete top-level project knob.</summary>
    private static readonly Regex ObsoleteKeyPattern = new(@"^(sync|marks|sharedKernel):", RegexOptions.Compiled);

    /// <summary>The pattern that captures a persistence provider value.</summary>
    private static readonly Regex ProviderPattern = new(@"^\s*provider:\s*(\S+)", RegexOptions.Compiled);

    /// <summary>The pattern that captures a persistence ORM value.</summary>
    private static readonly Regex OrmPattern = new(@"^\s*orm:\s*(\S+)", RegexOptions.Compiled);

    /// <summary>The pattern that captures a generated type declaration, its modifiers, its kind, and its name.</summary>
    private static readonly Regex TypeDeclarationPattern = new(@"^\s*(?:public|internal)\s+((?:(?:sealed|static|abstract|partial|readonly|ref)\s+)*)(class|record\s+(?:struct|class)|record|struct|interface)\s+(\w+)", RegexOptions.Compiled);

    /// <summary>The pattern that matches one XML comment.</summary>
    private static readonly Regex XmlCommentPattern = new(@"<!--.*?-->", RegexOptions.Compiled | RegexOptions.Singleline);

    /// <summary>The pattern that captures an endpoint name.</summary>
    private static readonly Regex WithNamePattern = new(@"\.WithName\(""([^""]+)""\)", RegexOptions.Compiled);

    /// <summary>The pattern that captures an OpenAPI operation ID.</summary>
    private static readonly Regex OperationIdPattern = new(@"""operationId""\s*:\s*""([^""]+)""", RegexOptions.Compiled);

    /// <summary>The pattern that finds a placeholder token.</summary>
    private static readonly Regex PlaceholderPattern = new(@"__[A-Z][A-Z0-9_]*?__", RegexOptions.Compiled);

    /// <summary>The pattern that accepts a PascalCase operation name.</summary>
    private static readonly Regex PascalCasePattern = new(@"^[A-Z][A-Za-z0-9]*$", RegexOptions.Compiled);

    /// <summary>The pattern that captures a package include identifier.</summary>
    private static readonly Regex PackageIncludePattern = new(@"Include\s*=\s*""([^""]+)""", RegexOptions.Compiled);

    /// <summary>The pattern that captures a package version.</summary>
    private static readonly Regex PackageVersionPattern = new(@"Version\s*=\s*""([^""]+)""", RegexOptions.Compiled);

    /// <summary>Initializes a new instance of the <see cref="BootstrapContractValidator"/> class.</summary>
    /// <param name="context">The shared validation context.</param>
    public BootstrapContractValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    /// <summary>
    ///     Whether a resolved version satisfies a manifest pin, using the same
    ///     major, minor-floor, and minor-wildcard rules as the manifest.
    /// </summary>
    /// <param name="pin">The manifest pin.</param>
    /// <param name="version">The resolved package version text.</param>
    /// <returns>True when the version is inside the pin; otherwise false.</returns>
    internal static bool SatisfiesPin(string pin, string version) => ManifestValidator.SatisfiesPin(pin, version);

    /// <summary>Checks every bootstrap template the repository holds.</summary>
    internal void CheckBootstrapContracts()
    {
        foreach (var (relative, provider, orm) in Templates)
        {
            var folder = JoinRoot(Context.Root, relative);
            if (!Directory.Exists(folder))
            {
                // A repository that holds bootstrap templates and loses one fails loud;
                // a repository with no bootstrap templates stands aside.
                if (Directory.Exists(JoinRoot(Context.Root, "templates/bootstrap")))
                {
                    Context.Add(relative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the bootstrap template folder is missing");
                }

                continue;
            }

            CheckProjectShape(relative, provider, orm);
            CheckGeneratedLayout(relative, folder);
            CheckAgentContext(relative, folder);
            CheckTestProjects(relative, folder);
            CheckOperationIds(relative, folder);
            CheckPlaceholderTokens(relative, folder);
            CheckDuplicateIdentifiers(relative, folder);
            CheckBannedTestPackages(folder);
        }

        CheckBootstrapPackageVersions();
    }

    /// <summary>Checks that one template declares the trimmed v7 project shape for its persistence binding and no obsolete knob.</summary>
    /// <param name="relative">The template path, relative to the repository root.</param>
    /// <param name="expectedProvider">The persistence database provider the template ships.</param>
    /// <param name="expectedOrm">The persistence ORM the template ships.</param>
    private void CheckProjectShape(string relative, string expectedProvider, string expectedOrm)
    {
        var add = Context.Add;
        var yamlRelative = relative + "/.litespec/project.bootstrap.yaml";
        var yamlFile = JoinRoot(Context.Root, yamlRelative);
        if (!File.Exists(yamlFile))
        {
            add(yamlRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the bootstrap project file is missing");
            return;
        }

        var lines = PageText.SplitLines(FileText.ReadText(yamlFile));
        var version = -1;
        string? declaredVersion = null;
        string? declaredProvider = null;
        string? declaredOrm = null;
        for (var index = 0; index < lines.Length; index++)
        {
            var obsolete = ObsoleteKeyPattern.Match(lines[index]);
            if (obsolete.Success)
            {
                add(yamlRelative, index + 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"obsolete project knob '{obsolete.Groups[1].Value}' is declared; sync targets are derived from the records");
            }

            var foundVersion = SchemaVersionPattern.Match(lines[index]);
            if (foundVersion.Success && declaredVersion is null)
            {
                declaredVersion = foundVersion.Groups[1].Value;
                version = index + 1;
            }

            var foundProvider = ProviderPattern.Match(lines[index]);
            if (foundProvider.Success && declaredProvider is null)
            {
                declaredProvider = foundProvider.Groups[1].Value;
            }

            var foundOrm = OrmPattern.Match(lines[index]);
            if (foundOrm.Success && declaredOrm is null)
            {
                declaredOrm = foundOrm.Groups[1].Value;
            }
        }

        if (!string.Equals(declaredVersion, "2", StringComparison.Ordinal))
        {
            add(yamlRelative, version < 0 ? 1 : version, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"bootstrap project declares schemaVersion '{declaredVersion ?? "none"}'; the trimmed shape declares 2");
        }

        if (!string.Equals(declaredProvider, expectedProvider, StringComparison.Ordinal) || !string.Equals(declaredOrm, expectedOrm, StringComparison.Ordinal))
        {
            add(yamlRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"bootstrap project declares persistence '{declaredProvider ?? "none"}' with '{declaredOrm ?? "none"}'; this template ships '{expectedProvider}' with '{expectedOrm}'");
        }
    }

    /// <summary>Checks that generated health-module files sit sealed under Generated/ with module-prefixed stems, and that no other file sits there.</summary>
    /// <param name="relative">The template path, relative to the repository root.</param>
    /// <param name="folder">The template folder.</param>
    private void CheckGeneratedLayout(string relative, string folder)
    {
        var add = Context.Add;
        var modulesFolder = Path.Combine(folder, "apps", "api", "src", "Modules");
        if (!Directory.Exists(modulesFolder))
        {
            add(relative + "/apps/api/src/Modules", 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the template holds no Modules folder");
            return;
        }

        foreach (var moduleFolder in Directory.GetDirectories(modulesFolder))
        {
            var moduleName = Path.GetFileName(moduleFolder);
            if (!moduleName.EndsWith(".Health", StringComparison.Ordinal))
            {
                continue;
            }

            var generatedFolder = Path.Combine(moduleFolder, "Generated");
            var moduleRelative = FileText.Slash(PathText.Relative(Context.Root, moduleFolder));
            if (Directory.Exists(generatedFolder))
            {
                add(moduleRelative + "/Generated", 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "module Generated/ catch-all folder is retired; place generated files in their architectural homes");
                continue;
            }

            // The four module files carry the module name as their stem, so a bare
            // file name drifts. Split wiring files beside them pass this check.
            var moduleStem = moduleName[(moduleName.LastIndexOf('.') + 1)..];
            foreach (var (home, bare, prefixed) in new (string Home, string Bare, string Prefixed)[]
            {
                ("Application/Refusals", "RefusalCodes.generated.cs", $"{moduleStem}RefusalCodes.generated.cs"),
                ("Application/Security", "Permissions.generated.cs", $"{moduleStem}Permissions.generated.cs"),
                ("Application/Telemetry", "TelemetryWiring.generated.cs", $"{moduleStem}TelemetryWiring.generated.cs"),
                ("Infrastructure/Messaging", "EventDecisions.generated.cs", $"{moduleStem}EventDecisions.generated.cs"),
            })
            {
                var bareFile = Path.Combine(moduleFolder, home.Replace('/', Path.DirectorySeparatorChar), bare);
                if (File.Exists(bareFile))
                {
                    add(moduleRelative + "/" + home + "/" + bare, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"module file '{bare}' is retired; place '{prefixed}' in its architectural home");
                }
            }

            var generatedFiles = Directory.GetFiles(moduleFolder, "*.generated.cs", SearchOption.AllDirectories);
            if (generatedFiles.Length == 0)
            {
                add(moduleRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "health module holds no generated files in its architectural homes");
                continue;
            }

            foreach (var file in generatedFiles)
            {
                var fileRelative = FileText.Slash(PathText.Relative(Context.Root, file));
                var name = Path.GetFileName(file);
                var stem = name[..^".generated.cs".Length];
                var lines = PageText.SplitLines(FileText.ReadText(file));
                for (var index = 0; index < lines.Length; index++)
                {
                    var declaration = TypeDeclarationPattern.Match(lines[index]);
                    if (!declaration.Success)
                    {
                        continue;
                    }

                    var modifiers = declaration.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    bool Has(string word) => modifiers.Contains(word, StringComparer.Ordinal);
                    var kind = declaration.Groups[2].Value;
                    var typeName = declaration.Groups[3].Value;

                    // The module hook file declares the partial module type its file
                    // names. Any other partial declaration is a non-hook type that
                    // must seal, whatever its file stem ends with.
                    var isHook = stem.EndsWith("Module", StringComparison.Ordinal)
                        && string.Equals(typeName, stem, StringComparison.Ordinal)
                        && Has("partial");
                    if (isHook)
                    {
                        continue;
                    }

                    // A struct is sealed by its kind, and an interface cannot be sealed.
                    // A class or record must state sealed, static, or abstract beside any partial modifier.
                    var implicitlySealed = kind.Contains("struct", StringComparison.Ordinal)
                        || kind.Contains("interface", StringComparison.Ordinal);
                    if (!implicitlySealed && !Has("sealed") && !Has("static") && !Has("abstract"))
                    {
                        add(fileRelative, index + 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"non-hook generated type '{typeName}' is not sealed");
                    }
                }
            }
        }
    }

    /// <summary>Checks that the agent context stays under 60 lines with .agents/rules/ only and no duplicate rule tree.</summary>
    /// <param name="relative">The template path, relative to the repository root.</param>
    /// <param name="folder">The template folder.</param>
    private void CheckAgentContext(string relative, string folder)
    {
        var add = Context.Add;
        var agentsRelative = relative + "/AGENTS.md";
        var agentsFile = Path.Combine(folder, "AGENTS.md");
        if (!File.Exists(agentsFile))
        {
            add(agentsRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the template holds no AGENTS.md");
            return;
        }

        var lineCount = PageText.SplitLines(FileText.ReadText(agentsFile)).Length;
        if (lineCount >= 60)
        {
            add(agentsRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"AGENTS.md holds {lineCount} lines; fewer than 60 lines are required");
        }

        var rulesFolder = Path.Combine(folder, ".agents", "rules");
        if (!Directory.Exists(rulesFolder) || Directory.GetFiles(rulesFolder, "*.md").Length == 0)
        {
            add(agentsRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the template holds no .agents/rules/ folder");
        }

        foreach (var forbidden in new[] { ".claude/rules", ".cursor/rules", ".github/instructions" })
        {
            if (Directory.Exists(Path.Combine(folder, forbidden.Replace('/', Path.DirectorySeparatorChar))))
            {
                add(agentsRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"duplicate rule tree '{forbidden}/' is declared; .agents/rules/ is the only rule tree");
            }
        }

        foreach (var forbidden in new[] { "CLAUDE.md", "GEMINI.md", ".windsurfrules" })
        {
            if (File.Exists(Path.Combine(folder, forbidden)))
            {
                add(agentsRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"duplicate agent stub '{forbidden}' is declared");
            }
        }
    }

    /// <summary>Checks that the test projects hold the closed layout on xunit.v3 and AwesomeAssertions, with closed role suffixes.</summary>
    /// <param name="relative">The template path, relative to the repository root.</param>
    /// <param name="folder">The template folder.</param>
    private void CheckTestProjects(string relative, string folder)
    {
        var add = Context.Add;
        var testsFolder = Path.Combine(folder, "apps", "api", "tests");
        var testsRelative = relative + "/apps/api/tests";
        if (!Directory.Exists(testsFolder))
        {
            add(testsRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the template holds no tests folder");
            return;
        }
        var projectNames = Directory.GetDirectories(testsFolder).Select(Path.GetFileName).ToList();
        foreach (var suffix in TestProjectSuffixes)
        {
            if (!projectNames.Any(name => name is not null && name.EndsWith(suffix, StringComparison.Ordinal)))
            {
                add(testsRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"test project ending '{suffix}' is missing");
            }
        }

        foreach (var file in Walk(testsFolder, entry => entry.EndsWith(".csproj.template", StringComparison.OrdinalIgnoreCase) || entry.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)))
        {
            var fileRelative = FileText.Slash(PathText.Relative(Context.Root, file));

            // A package named only inside an XML comment is not a package reference.
            var text = StripXmlComments(FileText.ReadText(file));
            var includes = PackageIncludePattern.Matches(text).Select(match => match.Groups[1].Value).ToList();
            if (!includes.Any(include => string.Equals(include, "xunit.v3", StringComparison.OrdinalIgnoreCase)))
            {
                add(fileRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "test project does not use xunit.v3");
            }

            if (!includes.Any(include => string.Equals(include, "AwesomeAssertions", StringComparison.OrdinalIgnoreCase)))
            {
                add(fileRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "test project does not use AwesomeAssertions");
            }
        }

        foreach (var file in Walk(testsFolder, entry => entry.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            var name = Path.GetFileName(file);
            if (name.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var stem = name[..^3];
            if (stem.EndsWith("Tests", StringComparison.Ordinal) && !TestRoleSuffixes.Any(suffix => stem.EndsWith(suffix, StringComparison.Ordinal)))
            {
                add(FileText.Slash(PathText.Relative(Context.Root, file)), 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"test file '{name}' ends in no closed role suffix");
            }
        }
    }

    /// <summary>Checks that no template file names a banned test package.</summary>
    /// <param name="folder">The template folder.</param>
    private void CheckBannedTestPackages(string folder)
    {
        var add = Context.Add;
        foreach (var file in Walk(folder, entry => TextExtensions.Contains(Path.GetExtension(entry))))
        {
            var fileRelative = FileText.Slash(PathText.Relative(Context.Root, file));

            // An XML comment in a project file names no package the project carries.
            var text = file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".csproj.template", StringComparison.OrdinalIgnoreCase)
                ? StripXmlComments(FileText.ReadText(file))
                : FileText.ReadText(file);
            var lines = PageText.SplitLines(text);
            for (var index = 0; index < lines.Length; index++)
            {
                foreach (var package in BannedTestPackages)
                {
                    if (lines[index].Contains(package, StringComparison.Ordinal))
                    {
                        add(fileRelative, index + 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"banned test package '{package}' is declared");
                    }
                }
            }
        }
    }

    /// <summary>Checks that endpoint names and OpenAPI operation IDs are PascalCase and match exactly.</summary>
    /// <param name="relative">The template path, relative to the repository root.</param>
    /// <param name="folder">The template folder.</param>
    private void CheckOperationIds(string relative, string folder)
    {
        var endpoints = new Dictionary<string, (string File, int Line)>(StringComparer.Ordinal);
        foreach (var file in Walk(folder, entry => entry.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            var fileRelative = FileText.Slash(PathText.Relative(Context.Root, file));
            if (!fileRelative.Contains("/Modules/", StringComparison.Ordinal) || !fileRelative.Contains("/WebApi/", StringComparison.Ordinal))
            {
                continue;
            }

            var lines = PageText.SplitLines(FileText.ReadText(file));
            for (var index = 0; index < lines.Length; index++)
            {
                foreach (Match match in WithNamePattern.Matches(lines[index]))
                {
                    var name = match.Groups[1].Value;
                    endpoints.TryAdd(name, (fileRelative, index + 1));
                    if (!PascalCasePattern.IsMatch(name))
                    {
                        Context.Add(fileRelative, index + 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"endpoint name '{name}' is not PascalCase");
                    }
                }
            }
        }

        var openApiRelative = relative + "/packages/api/openapi/openapi.json";
        var openApiFile = JoinRoot(Context.Root, openApiRelative);
        var operations = new Dictionary<string, int>(StringComparer.Ordinal);
        if (!File.Exists(openApiFile))
        {
            if (endpoints.Count > 0)
            {
                Context.Add(openApiRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the OpenAPI document is missing");
            }
        }
        else
        {
            var lines = PageText.SplitLines(FileText.ReadText(openApiFile));
            for (var index = 0; index < lines.Length; index++)
            {
                foreach (Match match in OperationIdPattern.Matches(lines[index]))
                {
                    var name = match.Groups[1].Value;
                    operations.TryAdd(name, index + 1);
                    if (!PascalCasePattern.IsMatch(name))
                    {
                        Context.Add(openApiRelative, index + 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"operationId '{name}' is not PascalCase");
                    }

                    if (!endpoints.ContainsKey(name))
                    {
                        Context.Add(openApiRelative, index + 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"operationId '{name}' matches no endpoint WithName call");
                    }
                }
            }
        }

        foreach (var (name, endpoint) in endpoints)
        {
            if (!operations.ContainsKey(name))
            {
                Context.Add(endpoint.File, endpoint.Line, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"endpoint name '{name}' has no matching OpenAPI operationId");
            }
        }
    }

    /// <summary>Checks that no template file carries a placeholder token the init command does not fill.</summary>
    /// <param name="relative">The template path, relative to the repository root.</param>
    /// <param name="folder">The template folder.</param>
    private void CheckPlaceholderTokens(string relative, string folder)
    {
        foreach (var file in Walk(folder, entry => TextExtensions.Contains(Path.GetExtension(entry))))
        {
            var name = Path.GetFileName(file);
            if (name.EndsWith("lock.yaml", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileRelative = FileText.Slash(PathText.Relative(Context.Root, file));
            var lines = PageText.SplitLines(FileText.ReadText(file));
            for (var index = 0; index < lines.Length; index++)
            {
                var reported = new HashSet<string>(StringComparer.Ordinal);
                foreach (Match token in PlaceholderPattern.Matches(lines[index]))
                {
                    if (!FilledTokens.Contains(token.Value) && reported.Add(token.Value))
                    {
                        Context.Add(fileRelative, index + 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"placeholder token '{token.Value}' is not filled by the init command");
                    }
                }
            }
        }
    }

    /// <summary>Checks that no typed identifier file under a Values folder duplicates an Identifiers file.</summary>
    /// <param name="relative">The template path, relative to the repository root.</param>
    /// <param name="folder">The template folder.</param>
    private void CheckDuplicateIdentifiers(string relative, string folder)
    {
        var files = Walk(folder, entry => entry.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Select(file => FileText.Slash(PathText.Relative(Context.Root, file)))
            .ToList();
        foreach (var file in files)
        {
            if (!file.Contains("/Values/", StringComparison.Ordinal) || !file.EndsWith("Id.cs", StringComparison.Ordinal))
            {
                continue;
            }

            var stem = IdentifierStemOf(file);
            if (string.Equals(stem, "ITyped", StringComparison.Ordinal))
            {
                continue;
            }

            var duplicate = files.Any(candidate =>
                candidate.Contains("/Identifiers/", StringComparison.Ordinal)
                && string.Equals(IdentifierStemOf(candidate), stem, StringComparison.Ordinal));
            if (duplicate)
            {
                Context.Add(file, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"typed identifier '{Path.GetFileName(file)}' duplicates the identifier under Identifiers/");
            }
        }
    }

    /// <summary>Checks that every bootstrap template package version satisfies the manifest pin.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "CheckBootstrapPackageVersions skips the package-version check when the manifest cannot be read or parsed instead of crashing the validation run on malformed repository input.")]
    internal void CheckBootstrapPackageVersions()
    {
        var root = Context.Root;
        var add = Context.Add;

        JsonObject manifest;
        try
        {
            manifest = LiteSpecHome.ReadManifest(root);
        }
        catch (Exception)
        {
            return;
        }

        var packages = (manifest["packages"] as JsonObject)?["nuget"] as JsonObject;
        if (packages is null)
        {
            return;
        }

        var pins = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (id, node) in packages)
        {
            if (node is JsonValue value && value.TryGetValue<string>(out var pin) && pin is not null)
            {
                pins[id] = pin;
            }
        }

        foreach (var (relative, _, _) in Templates)
        {
            var propsRelative = relative + "/apps/api/Directory.Packages.props";
            var propsFile = JoinRoot(root, propsRelative);
            if (!File.Exists(propsFile))
            {
                continue;
            }

            var lines = PageText.SplitLines(FileText.ReadText(propsFile));
            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index];
                var includeMatch = PackageIncludePattern.Match(line);
                var versionMatch = PackageVersionPattern.Match(line);
                if (!includeMatch.Success || !versionMatch.Success)
                {
                    continue;
                }

                var packageId = includeMatch.Groups[1].Value;
                var version = versionMatch.Groups[1].Value;
                if (!pins.TryGetValue(packageId, out var pin))
                {
                    continue;
                }

                if (version.Contains("__", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!SatisfiesPin(pin, version))
                {
                    add(propsRelative, index + 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"package '{packageId}' version '{version}' does not satisfy manifest pin '{pin}'");
                }
            }
        }
    }

    /// <summary>Removes every XML comment from one project file text.</summary>
    /// <param name="text">The project file text.</param>
    /// <returns>The text with its XML comments removed.</returns>
    private static string StripXmlComments(string text) => XmlCommentPattern.Replace(text, "");

    /// <summary>Reads the identifier stem of one source file, without a generated suffix.</summary>
    /// <param name="file">The slash-separated file path.</param>
    /// <returns>The identifier stem.</returns>
    private static string IdentifierStemOf(string file)
    {
        var name = Path.GetFileName(file.Replace('/', Path.DirectorySeparatorChar));
        var stem = name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? name[..^3] : name;
        return stem.EndsWith(".generated", StringComparison.OrdinalIgnoreCase) ? stem[..^".generated".Length] : stem;
    }
}
