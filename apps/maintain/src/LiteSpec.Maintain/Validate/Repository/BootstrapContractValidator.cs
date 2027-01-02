using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     Validates the single official bootstrap starter (<c>templates/bootstrap/dotnet-svelte/</c>):
///     <c>schemaVersion: 2</c> with <c>postgresql</c> and <c>litepersist</c>, modular
///     <c>Modules/Ordering/</c> layout with startup-validated <c>Options/</c> and a co-located
///     LiteVerify verification project, an <c>AGENTS.md</c> under 60 lines with no duplicate agent
///     stubs, zero banned legacy packages, exact PascalCase OpenAPI <c>operationId</c> parity with
///     endpoint <c>WithName</c> calls, filled placeholders only, and package versions satisfying
///     <c>litespec.manifest.yaml</c>.
/// </summary>
internal sealed class BootstrapContractValidator
{
    /// <summary>The single official bootstrap template and its persistence pairing.</summary>
    private static readonly (string Relative, string Provider, string Orm)[] Templates =
    [
        ("templates/bootstrap/dotnet-svelte", "postgresql", "litepersist"),
    ];

    /// <summary>Legacy packages forbidden anywhere in the bootstrap starter (split to avoid self-triggers).</summary>
    private static readonly string[] BannedPackages =
    [
        "Light" + "BDD",
        "N" + "Substitute",
        "xunit." + "v3",
        "Awesome" + "Assertions",
        "Fs" + "Check",
        "Mar" + "ten",
        "EntityFramework" + "Core",
    ];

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

    /// <summary>The file extensions the placeholder and package scans read.</summary>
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

    /// <summary>Forbidden technical bucket folder names under module projects.</summary>
    private static readonly string[] ForbiddenFolders =
    [
        "UseCases",
        "ValueObjects",
        "ReadModels",
        "Generated",
    ];

    /// <summary>Pattern capturing the declared schema version in project.bootstrap.yaml.</summary>
    private static readonly Regex SchemaVersionPattern = new(@"^schemaVersion:\s*(\S+)", RegexOptions.Compiled);

    /// <summary>Pattern capturing obsolete top-level keys in project.bootstrap.yaml.</summary>
    private static readonly Regex ObsoleteKeyPattern = new(@"^(sync|marks|sharedKernel):", RegexOptions.Compiled);

    /// <summary>Pattern capturing the persistence provider value.</summary>
    private static readonly Regex ProviderPattern = new(@"^\s*provider:\s*(\S+)", RegexOptions.Compiled);

    /// <summary>Pattern capturing the persistence ORM value.</summary>
    private static readonly Regex OrmPattern = new(@"^\s*orm:\s*(\S+)", RegexOptions.Compiled);

    /// <summary>Pattern matching XML comments to strip before package scans.</summary>
    private static readonly Regex XmlCommentPattern = new(@"<!--.*?-->", RegexOptions.Compiled | RegexOptions.Singleline);

    /// <summary>Pattern capturing Minimal API endpoint names.</summary>
    private static readonly Regex WithNamePattern = new(@"\.WithName\(""([^""]+)""\)", RegexOptions.Compiled);

    /// <summary>Pattern capturing OpenAPI operationId entries.</summary>
    private static readonly Regex OperationIdPattern = new(@"""operationId""\s*:\s*""([^""]+)""", RegexOptions.Compiled);

    /// <summary>Pattern matching placeholder tokens.</summary>
    private static readonly Regex PlaceholderPattern = new(@"__[A-Z][A-Z0-9_]*?__", RegexOptions.Compiled);

    /// <summary>Pattern verifying PascalCase operation names.</summary>
    private static readonly Regex PascalCasePattern = new(@"^[A-Z][A-Za-z0-9]*$", RegexOptions.Compiled);

    /// <summary>Pattern capturing MSBuild PackageReference or PackageVersion Include values.</summary>
    private static readonly Regex PackageIncludePattern = new(@"Include\s*=\s*""([^""]+)""", RegexOptions.Compiled);

    /// <summary>Pattern capturing MSBuild PackageVersion Version values.</summary>
    private static readonly Regex PackageVersionPattern = new(@"Version\s*=\s*""([^""]+)""", RegexOptions.Compiled);

    /// <summary>Initializes a new instance of the <see cref="BootstrapContractValidator"/> class.</summary>
    /// <param name="context">The shared validation context.</param>
    public BootstrapContractValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    /// <summary>Checks whether a resolved version satisfies a manifest pin.</summary>
    /// <param name="pin">The manifest pin specification.</param>
    /// <param name="version">The resolved package version text.</param>
    /// <returns>True when the version satisfies the pin; otherwise false.</returns>
    internal static bool SatisfiesPin(string pin, string version) => ManifestValidator.SatisfiesPin(pin, version);

    /// <summary>Checks every bootstrap template the repository holds.</summary>
    internal void CheckBootstrapContracts()
    {
        var bootstrapRoot = JoinRoot(Context.Root, "templates/bootstrap");
        if (Directory.Exists(bootstrapRoot))
        {
            var allowed = Templates.Select(t => Path.GetFileName(t.Relative)).ToHashSet(StringComparer.Ordinal);
            foreach (var dir in Directory.GetDirectories(bootstrapRoot))
            {
                var name = Path.GetFileName(dir);
                if (!allowed.Contains(name))
                {
                    Context.Add($"templates/bootstrap/{name}", 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"unexpected bootstrap template folder '{name}'; only 'dotnet-svelte' is supported");
                }
            }
        }

        foreach (var (relative, provider, orm) in Templates)
        {
            var folder = JoinRoot(Context.Root, relative);
            if (!Directory.Exists(folder))
            {
                if (Directory.Exists(bootstrapRoot))
                {
                    Context.Add(relative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the bootstrap template folder is missing");
                }

                continue;
            }

            CheckProjectShape(relative, provider, orm);
            CheckModuleLayout(relative, folder);
            CheckAgentContext(relative, folder);
            CheckVerificationProject(relative, folder);
            CheckOperationIds(relative, folder);
            CheckPlaceholderTokens(relative, folder);
            CheckBannedPackages(folder);
        }

        CheckBootstrapPackageVersions();
    }

    /// <summary>Checks that the starter declares schemaVersion 2 and postgresql + litepersist persistence.</summary>
    /// <param name="relative">Template path relative to repository root.</param>
    /// <param name="expectedProvider">Expected persistence provider.</param>
    /// <param name="expectedOrm">Expected persistence ORM.</param>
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
        var versionLine = -1;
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
                versionLine = index + 1;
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
            add(yamlRelative, versionLine < 0 ? 1 : versionLine, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"bootstrap project declares schemaVersion '{declaredVersion ?? "none"}'; expected 2");
        }

        if (!string.Equals(declaredProvider, expectedProvider, StringComparison.Ordinal) || !string.Equals(declaredOrm, expectedOrm, StringComparison.Ordinal))
        {
            add(yamlRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"bootstrap project declares persistence '{declaredProvider ?? "none"}' with '{declaredOrm ?? "none"}'; expected '{expectedProvider}' with '{expectedOrm}'");
        }
    }

    /// <summary>Checks the Ordering module structure, Options/SectionName, and absence of forbidden technical buckets.</summary>
    /// <param name="relative">Template path relative to repository root.</param>
    /// <param name="folder">Absolute template folder path.</param>
    private void CheckModuleLayout(string relative, string folder)
    {
        var add = Context.Add;
        var modulesFolder = Path.Combine(folder, "apps", "api", "Modules");
        if (!Directory.Exists(modulesFolder))
        {
            add(relative + "/apps/api/Modules", 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the starter holds no apps/api/Modules folder");
            return;
        }

        var orderingFolder = Path.Combine(modulesFolder, "Ordering");
        if (!Directory.Exists(orderingFolder))
        {
            add(relative + "/apps/api/Modules/Ordering", 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the starter holds no Ordering reference module");
            return;
        }

        var optionsFile = Path.Combine(orderingFolder, "__NAMESPACE__.Ordering", "Options", "OrderingOptions.cs");
        if (!File.Exists(optionsFile))
        {
            add(relative + "/apps/api/Modules/Ordering/__NAMESPACE__.Ordering/Options/OrderingOptions.cs", 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "Ordering module is missing Options/OrderingOptions.cs");
        }
        else if (!FileText.ReadText(optionsFile).Contains("public const string SectionName", StringComparison.Ordinal))
        {
            add(FileText.Slash(PathText.Relative(Context.Root, optionsFile)), 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "OrderingOptions must declare public const string SectionName");
        }

        foreach (var dir in Directory.GetDirectories(modulesFolder, "*", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(dir);
            if (ForbiddenFolders.Contains(name, StringComparer.Ordinal))
            {
                add(FileText.Slash(PathText.Relative(Context.Root, dir)), 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"forbidden technical bucket folder '{name}/' found under Modules/");
            }
        }
    }

    /// <summary>Checks that AGENTS.md stays under 60 lines with no duplicate agent instruction trees or stubs.</summary>
    /// <param name="relative">Template path relative to repository root.</param>
    /// <param name="folder">Absolute template folder path.</param>
    private void CheckAgentContext(string relative, string folder)
    {
        var add = Context.Add;
        var agentsRelative = relative + "/AGENTS.md";
        var agentsFile = Path.Combine(folder, "AGENTS.md");
        if (!File.Exists(agentsFile))
        {
            add(agentsRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the starter holds no AGENTS.md");
            return;
        }

        var lineCount = PageText.SplitLines(FileText.ReadText(agentsFile)).Length;
        if (lineCount >= 60)
        {
            add(agentsRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"AGENTS.md holds {lineCount} lines; fewer than 60 lines are required");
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

    /// <summary>Checks that the co-located LiteVerify verification project exists and references LiteVerify and LiteVerify.Theorems.Z3.</summary>
    /// <param name="relative">Template path relative to repository root.</param>
    /// <param name="folder">Absolute template folder path.</param>
    private void CheckVerificationProject(string relative, string folder)
    {
        var add = Context.Add;
        var verificationProject = Path.Combine(
            folder,
            "apps",
            "api",
            "Modules",
            "Ordering",
            "__NAMESPACE__.Ordering.Verification",
            "__NAMESPACE__.Ordering.Verification.csproj.template");

        if (!File.Exists(verificationProject))
        {
            add(relative + "/apps/api/Modules/Ordering/__NAMESPACE__.Ordering.Verification", 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "co-located LiteVerify verification project is missing");
            return;
        }

        var fileRelative = FileText.Slash(PathText.Relative(Context.Root, verificationProject));
        var text = StripXmlComments(FileText.ReadText(verificationProject));
        var includes = PackageIncludePattern.Matches(text).Select(match => match.Groups[1].Value).ToList();

        if (!includes.Any(include => string.Equals(include, "LiteVerify", StringComparison.OrdinalIgnoreCase)))
        {
            add(fileRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "verification project does not reference LiteVerify");
        }

        if (!includes.Any(include => string.Equals(include, "LiteVerify.Theorems.Z3", StringComparison.OrdinalIgnoreCase)))
        {
            add(fileRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "verification project does not reference LiteVerify.Theorems.Z3");
        }

        var verificationRoot = Path.GetDirectoryName(verificationProject)!;
        var sourceText = string.Join("\n", Walk(verificationRoot, entry => entry.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Select(FileText.ReadText));

        foreach (var requiredToken in new[] { "[Theorem]", "[Property", "[Simulation", "StateMachine<", "Verify.RaceAsync" })
        {
            if (!sourceText.Contains(requiredToken, StringComparison.Ordinal))
            {
                add(fileRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"starter verification suite is missing required 4-primitive token '{requiredToken}'");
            }
        }
    }

    /// <summary>Checks that no starter file references banned legacy test or persistence packages.</summary>
    /// <param name="folder">Absolute template folder path.</param>
    private void CheckBannedPackages(string folder)
    {
        var add = Context.Add;
        foreach (var file in Walk(folder, entry => TextExtensions.Contains(Path.GetExtension(entry))))
        {
            var fileRelative = FileText.Slash(PathText.Relative(Context.Root, file));
            var text = file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".csproj.template", StringComparison.OrdinalIgnoreCase)
                ? StripXmlComments(FileText.ReadText(file))
                : FileText.ReadText(file);
            var lines = PageText.SplitLines(text);
            for (var index = 0; index < lines.Length; index++)
            {
                foreach (var package in BannedPackages)
                {
                    if (lines[index].Contains(package, StringComparison.OrdinalIgnoreCase))
                    {
                        add(fileRelative, index + 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"banned legacy package '{package}' is referenced");
                    }
                }
            }
        }
    }

    /// <summary>Checks that module endpoint WithName calls and OpenAPI operationId entries are PascalCase and match 1-to-1.</summary>
    /// <param name="relative">Template path relative to repository root.</param>
    /// <param name="folder">Absolute template folder path.</param>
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

    /// <summary>Checks that no starter file carries an unrecognized placeholder token.</summary>
    /// <param name="relative">Template path relative to repository root.</param>
    /// <param name="folder">Absolute template folder path.</param>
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

    /// <summary>Checks that every package version in Directory.Packages.props satisfies the manifest pin.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "CheckBootstrapPackageVersions skips the package-version check when the manifest cannot be read or parsed.")]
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

    /// <summary>Strips XML comments from project file text before scanning package references.</summary>
    /// <param name="text">The project file text.</param>
    /// <returns>The project file text without XML comments.</returns>
    private static string StripXmlComments(string text) => XmlCommentPattern.Replace(text, "");
}
