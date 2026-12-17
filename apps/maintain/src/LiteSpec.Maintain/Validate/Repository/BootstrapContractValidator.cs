using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     The bootstrap contract checks: each bootstrap template declares every
///     required sync target for its persistence provider, its OpenAPI operation
///     IDs are PascalCase and match the endpoint <c>WithName</c> calls exactly,
///     no file carries a placeholder token the init command does not fill, and
///     no typed identifier is duplicated under a <c>Values</c> folder.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal sealed class BootstrapContractValidator
{
    /// <summary>The bootstrap templates and the persistence provider each one ships.</summary>
    private static readonly (string Relative, string Provider)[] Templates =
    [
        ("templates/bootstrap/dotnet-svelte", "marten"),
        ("templates/bootstrap/dotnet-svelte-efcore", "efcore"),
    ];

    /// <summary>The sync target kinds every bootstrap template declares.</summary>
    private static readonly string[] CommonKinds =
    [
        "refusal-codes",
        "permissions",
        "event-decisions",
        "closed-sets",
        "module-wiring",
        "typed-ids",
        "aggregate-states",
        "domain-events",
        "domain-exceptions",
        "pipeline-definitions",
        "use-case-messages",
        "webapi-transport",
        "svelte-use-case-hooks",
        "calculation-examples",
        "aggregate-transitions",
        "scenario-harness",
        "read-models",
        "contract-events",
        "rule-tables",
    ];

    /// <summary>The placeholder tokens the init command fills in starter text and paths.</summary>
    private static readonly HashSet<string> FilledTokens = new(StringComparer.Ordinal)
    {
        "__PROJECT__",
        "__NAMESPACE__",
        "__SCOPE__",
        "__LITESPEC_VERSION__",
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

    /// <summary>The pattern that captures a declared sync target kind.</summary>
    private static readonly Regex KindPattern = new(@"^\s*-\s*kind:\s*(\S+)", RegexOptions.Compiled);

    /// <summary>The pattern that captures the stack of a sync target.</summary>
    private static readonly Regex StackPattern = new(@"^\s*stack:\s*(\S+)", RegexOptions.Compiled);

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
        foreach (var (relative, provider) in Templates)
        {
            var folder = JoinRoot(Context.Root, relative);
            if (!Directory.Exists(folder))
            {
                continue;
            }

            CheckSyncTargets(relative, folder, provider);
            CheckOperationIds(relative, folder);
            CheckPlaceholderTokens(relative, folder);
            CheckDuplicateIdentifiers(relative, folder);
        }

        CheckBootstrapPackageVersions();
    }

    /// <summary>Checks that one template declares every sync target its provider requires.</summary>
    /// <param name="relative">The template path, relative to the repository root.</param>
    /// <param name="folder">The template folder.</param>
    /// <param name="provider">The persistence provider the template ships.</param>
    private void CheckSyncTargets(string relative, string folder, string provider)
    {
        var yamlRelative = relative + "/.litespec/project.bootstrap.yaml";
        var yamlFile = JoinRoot(Context.Root, yamlRelative);
        if (!File.Exists(yamlFile))
        {
            Context.Add(yamlRelative, 1, MaintainerDiagnostics.Codes.BootstrapContractDrift, "the bootstrap project file is missing");
            return;
        }

        var lines = PageText.SplitLines(FileText.ReadText(yamlFile));
        var declared = new HashSet<(string Kind, string Stack)>();
        var syncLine = 1;
        for (var index = 0; index < lines.Length; index++)
        {
            if (lines[index].StartsWith("sync:", StringComparison.Ordinal))
            {
                syncLine = index + 1;
            }

            var kind = KindPattern.Match(lines[index]);
            if (!kind.Success)
            {
                continue;
            }

            var stack = "";
            for (var next = index + 1; next < lines.Length && !KindPattern.IsMatch(lines[next]); next++)
            {
                var found = StackPattern.Match(lines[next]);
                if (found.Success)
                {
                    stack = found.Groups[1].Value;
                    break;
                }
            }

            declared.Add((kind.Groups[1].Value, stack));
        }

        var required = new List<string>(CommonKinds);
        if (provider == "efcore")
        {
            required.Add("efcore-repositories");
            required.Add("efcore-configurations");
        }
        else
        {
            required.Add("marten-repositories");
            required.Add("marten-configurations");
        }

        foreach (var kind in required)
        {
            if (!declared.Any(candidate => candidate.Kind == kind))
            {
                Context.Add(yamlRelative, syncLine, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"sync target '{kind}' is not declared");
            }
        }

        foreach (var stack in new[] { "dotnet", "svelte" })
        {
            if (!declared.Contains(("cast", stack)))
            {
                Context.Add(yamlRelative, syncLine, MaintainerDiagnostics.Codes.BootstrapContractDrift, $"sync target 'cast' for stack '{stack}' is not declared");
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

        foreach (var (relative, _) in Templates)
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
