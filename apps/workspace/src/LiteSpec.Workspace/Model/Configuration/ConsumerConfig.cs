using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Proof;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     What the model builder reads from the consumer's declaration.
/// </summary>
/// <follows>litespec/core/model#declare-size-and-stacks</follows>
sealed class ConsumerConfig
{
    /// <summary>Initializes a new instance of the <see cref="ConsumerConfig" /> class for one consumer root.</summary>
    /// <param name="root">The absolute consumer root the declaration is read from.</param>
    private ConsumerConfig(string root) => Root = root;

    /// <summary>Gets the consumer root.</summary>
    public string Root { get; }

    /// <summary>Gets the declared project name from <c>project.name</c>, or empty when omitted.</summary>
    public string ProjectName { get; private set; } = "";

    /// <summary>Gets configuration problems found while loading, such as a declared stack root with no folder.</summary>
    public IReadOnlyList<Finding> Problems { get; private set; } = [];

    /// <summary>Gets where written records live.</summary>
    public IReadOnlyList<string> RecordRoots { get; private set; } = [];

    /// <summary>Gets the glossary.</summary>
    public string GlossaryPath { get; private set; } = "";

    /// <summary>Gets where behavior records live.</summary>
    public string BehaviorDocs { get; private set; } = "";

    /// <summary>Gets the absolute screenshot gallery folders, from <c>screenshots.galleries</c>.</summary>
    public IReadOnlyList<string> ScreenshotGalleries { get; private set; } = [];

    /// <summary>Gets the screenshot file-name pattern, from <c>screenshots.pattern</c>.</summary>
    public string ScreenshotPattern { get; private set; } = "{route}--{theme}--{width}.png";

    /// <summary>Gets the refusal code the derived forbidden result carries.</summary>
    public string ForbiddenCode { get; private set; } = "authorization.forbidden";

    /// <summary>Gets the refusal code the derived invalid-input result carries.</summary>
    public string InvalidInputCode { get; private set; } = "request.validation-failed";

    /// <summary>Gets the refusal code the derived not-found result carries, from <c>refusals.notFound</c>; null when the declaration names none.</summary>
    public string? RefusalsNotFound { get; private set; }

    /// <summary>Gets the HTTP status each refusal code answers with, by refusal code.</summary>
    public IReadOnlyDictionary<string, int> RefusalStatuses { get; private set; } =
        new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the refusal codes the project composes at run time from a key, each a template with one <c>{key}</c>
    ///     placeholder, such as the conflict a commit answers for a lost uniqueness key.
    /// </summary>
    public IReadOnlyList<string> RefusalComposed { get; private set; } = [];

    /// <summary>Gets the client refusal codes translated to declared codes, by client code.</summary>
    public IReadOnlyDictionary<string, string> RefusalAliases { get; private set; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Gets the URI prefix of every problem type, from <c>problemTypeBase</c>; empty when the declaration names none.</summary>
    public string ProblemTypeBase { get; private set; } = "";

    /// <summary>Gets the module and Contracts projects, one of each per module, or the single modules project when the project keeps it.</summary>
    public IReadOnlyList<string> ModulesRoots { get; private set; } = [];

    /// <summary>Gets the first module project, for callers outside the model that still read a single root.</summary>
    public string ModulesRoot => ModulesRoots.Count > 0 ? ModulesRoots[0] : "";

    /// <summary>Gets the WebApi host projects, in declaration order.</summary>
    public IReadOnlyList<string> WebApiRoots { get; private set; } = [];

    /// <summary>Gets the background worker host projects, in declaration order.</summary>
    public IReadOnlyList<string> WorkerRoots { get; private set; } = [];

    /// <summary>Gets the Kernel project holding the business values every module speaks.</summary>
    public string KernelRoot { get; private set; } = "";

    /// <summary>Gets the Platform project holding the technical capabilities with no business words.</summary>
    public string PlatformRoot { get; private set; } = "";

    /// <summary>Gets the Kernel project, for callers outside the model that still read the shared kernel root.</summary>
    public string SharedKernelRoot => KernelRoot;

    /// <summary>Gets where tests live.</summary>
    public IReadOnlyList<string> TestRoots { get; private set; } = [];

    /// <summary>Gets additional source roots outside the application layers that hold development seeds or fixtures, from <c>paths.seeds</c>.</summary>
    public IReadOnlyList<string> SeedRoots { get; private set; } = [];

    /// <summary>Gets the alert rule files or folders, from <c>paths.alerts</c>.</summary>
    public IReadOnlyList<string> Alerts { get; private set; } = [];

    /// <summary>Gets the deployment, proxy, host and CI workflow files or folders, from <c>paths.operations</c>.</summary>
    public IReadOnlyList<string> Operations { get; private set; } = [];

    /// <summary>Gets where drill and harness check results live, from <c>paths.checkResults</c>.</summary>
    public string CheckResultsDir { get; private set; } = "";

    /// <summary>Gets the bill of materials files or folders, from <c>paths.sbom</c>.</summary>
    public IReadOnlyList<string> Sboms { get; private set; } = [];

    /// <summary>Gets the template store file, from <c>stackConfig.dotnet.templateStore</c>, or empty.</summary>
    public string TemplateStore { get; private set; } = "";

    /// <summary>Gets the .NET persistence provider, from <c>stackConfig.dotnet.persistence.provider</c>: <c>postgresql</c> or <c>sqlite</c>.</summary>
    public string DotnetPersistenceProvider { get; private set; } = "postgresql";

    /// <summary>Gets the .NET ORM selection, from <c>stackConfig.dotnet.persistence.orm</c>: defaults to <c>litepersist</c>.</summary>
    public string DotnetPersistenceOrm { get; private set; } = "litepersist";

    /// <summary>Gets the optional isolated-scope dispatcher port type for generated dispatch sweep handlers.</summary>
    public string? SweepDispatcherType { get; private set; }

    /// <summary>Gets the namespace of <see cref="SweepDispatcherType"/>.</summary>
    public string? SweepDispatcherNamespace { get; private set; }

    /// <summary>Gets the method invoked on <see cref="SweepDispatcherType"/> to dispatch one target command.</summary>
    public string? SweepDispatcherMethod { get; private set; }

    /// <summary>Gets the licenses the project accepts, as SPDX identifiers, from <c>dependencies.licenses</c>.</summary>
    public IReadOnlySet<string> AcceptedLicenses { get; private set; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Gets the declared frontends.</summary>
    public IReadOnlyList<FrontendConfig> Frontends { get; private set; } = [];

    /// <summary>Gets the file sets <c>litespec sync</c> writes from the records, from <c>sync</c>.</summary>
    public IReadOnlyList<SyncTarget> Sync { get; private set; } = [];

    /// <summary>Gets the additive project folder extensions declared under <c>structure.extensions</c>.</summary>
    public IReadOnlyList<StructureExtensionConfig> StructureExtensions { get; private set; } = [];

    /// <summary>Gets the explicit workspace entries declared under <c>workspace.entries</c>.</summary>
    public IReadOnlyList<WorkspaceEntryConfig> WorkspaceEntries { get; private set; } = [];

    /// <summary>Gets the declared solution file, from <c>stackConfig.dotnet.solution</c>, as an absolute path; empty when the declaration names none.</summary>
    public string DotnetSolution { get; private set; } = "";

    /// <summary>Gets the generated client's sources.</summary>
    public string ApiClientSrc { get; private set; } = "";

    /// <summary>Gets the declared workspace-level API client folder from <c>paths.apiClient</c>, or null when omitted.</summary>
    public string? DeclaredApiClientRoot { get; private set; }

    /// <summary>Gets the shared UI package root, from <c>ui.package.path</c>; empty when the project declares none.</summary>
    public string SharedUiPackageRoot { get; private set; } = "";

    /// <summary>Gets the shared UI package configuration from <c>ui.package</c>, or null when the project declares none.</summary>
    public UiPackageConfig? UiPackage { get; private set; }

    /// <summary>Gets the screen composition limits the checks read, from <c>ui.limits</c> or their defaults.</summary>
    public UiLimits UiLimits { get; private set; } = UiLimits.Defaults;

    /// <summary>Gets how screens show the path back to the start of their entry point, from <c>ui.breadcrumbs</c> or its defaults.</summary>
    public UiBreadcrumbsConfig UiBreadcrumbs { get; private set; } = UiBreadcrumbsConfig.Defaults;

    /// <summary>Gets the capitalization rules for interface labels across every screen, from <c>ui.copy</c> or its defaults.</summary>
    public UiCopyConfig UiCopy { get; private set; } = UiCopyConfig.Defaults;

    /// <summary>Gets the density profile and sensor levels the route checks read, from <c>ui.verification</c> or the standard profile.</summary>
    public UiVerificationConfig UiVerification { get; private set; } = UiVerificationConfig.Defaults;

    /// <summary>Gets the destructive vocabulary the checks read, from <c>ui.actions</c> or its defaults.</summary>
    public UiActionsConfig UiActions { get; private set; } = UiActionsConfig.Defaults;

    /// <summary>Gets where test result files live.</summary>
    public string TestResultsDir { get; private set; } = "";

    /// <summary>Gets the committed OpenAPI document, or null when the project names none.</summary>
    public string? ContractPath { get; private set; }

    /// <summary>Gets the record layers the project claims in <c>layers</c>; every layer with LiteSpec's practice when the project file names none.</summary>
    public LayerClaims Layers { get; private set; } = LayerClaims.All;

    /// <summary>Gets a value indicating whether the project claims Implementation or Proof, so the stack readers read code, screens, tests and test runs.</summary>
    public bool ReadsCode => Layers.Implementation is not null || Layers.Proof is not null;

    /// <summary>Gets the project size: small or large.</summary>
    public string Size { get; private set; } = "large";

    /// <summary>Gets the project shape: server or client-only.</summary>
    public string Shape { get; private set; } = "server";

    /// <summary>Gets the stacks the project names in <c>.litespec/project.yaml</c>.</summary>
    public IReadOnlyList<string> Stacks { get; private set; } = [];

    /// <summary>Gets the extension ids the project selects in <c>selectedExtensions</c>.</summary>
    public IReadOnlyList<string> Extensions { get; private set; } = [];

    /// <summary>Gets the tenant glossary term id the top-level <c>tenancy</c> block names in <c>tenant</c>; empty when the project declares no tenancy.</summary>
    public string TenancyTenantTerm { get; private set; } = "";

    /// <summary>Gets the top-level <c>verify</c> block: the API host, the sign-in requests, the probe values and the persistence and production settings.</summary>
    public VerifyConfig Verify { get; private set; } = VerifyConfig.Empty;

    /// <summary>Gets the mark style the project declares.</summary>
    public MarkStyle Marks { get; private set; } = MarkStyle.Xml;

    /// <summary>Gets a value indicating whether whether the CI environment variable is set, so reader-missing blocks.</summary>
    public bool IsContinuousIntegration { get; private set; }

    /// <summary>Gets the steps classes whose when steps run a job, such as one that moves a simulated clock.</summary>
    public IReadOnlyList<string> JobTriggerSteps { get; private set; } = [];

    /// <summary>Gets the steps classes whose then steps state only that a request succeeded or was refused.</summary>
    public IReadOnlyList<string> OutcomeOnlySteps { get; private set; } = [];

    /// <summary>
    ///     Reads the declaration, falling back to the documented defaults.
    /// </summary>
    /// <param name="root">The consumer root holding the declaration file.</param>
    /// <returns>The loaded configuration, with defaults for anything the declaration omits.</returns>
    public static ConsumerConfig Load(string root)
    {
        var config = new ConsumerConfig(Path.GetFullPath(root));
        var file = ConsumerRoot.ProjectFile(config.Root);
        var text = File.Exists(file) ? File.ReadAllText(file) : "{}";

        if (!ProjectPaths.TryRead(file, text, out var projectPaths, out var error) || projectPaths is null)
        {
            throw new InvalidOperationException(error!);
        }

        var document = RecordText.Parse(text, RecordText.IsYaml(file)) as JsonObject ?? new JsonObject();
        config.Marks = MarkStyle.Xml;

        // A project file that states layers keeps the claim it states, and the factory check below refuses an
        // own practice for a factory project. A project file that omits layers claims every layer as litespec.
        config.Layers = document["layers"] is JsonObject
            ? projectPaths.Settings.Layers
            : LayerClaims.All;
        if (ObjectAt(document, "project") is { } projectObj && StringAt(projectObj, "name") is { Length: > 0 } projectName)
        {
            config.ProjectName = projectName;
        }

        var paths = ObjectAt(document, "paths");
        var dotnet = ObjectAt(ObjectAt(document, "stackConfig"), "dotnet");
        var problems = new List<Finding>();
        var selectsDotnet = SelectsDotnet(document);

        void ReportMissing(string field, string pattern, string resolved, bool declared)
        {
            problems.Add(new Finding(
                "reader-missing",
                declared
                    ? $"Stack root '{field}' declared as '{pattern}' resolves to '{resolved}', which does not exist; source under that root was not read."
                    : $"Stack root '{field}' defaulted to '{pattern}' resolves to '{resolved}', which does not exist; source under that root was not read.",
                resolved,
                1,
                null)
            {
                Reader = Finding.RoslynReader,
                ReaderIsQualified = true,
            });
        }

        string DeclaredRoot(string field, string fallback, bool reportDefault)
        {
            if (StringAt(dotnet, field) is { } pattern)
            {
                var resolved = Resolve(config.Root, pattern);

                if (!Directory.Exists(resolved))
                {
                    ReportMissing(field, pattern, resolved, declared: true);
                }

                return resolved;
            }

            var fallbackResolved = Resolve(config.Root, fallback);

            if (reportDefault && selectsDotnet && !Directory.Exists(fallbackResolved))
            {
                ReportMissing(field, fallback, fallbackResolved, declared: false);
            }

            return fallbackResolved;
        }

        IReadOnlyList<string> DeclaredRoots(string field, params string[] fallbacks)
        {
            if (dotnet is not null && dotnet[field] is { } value)
            {
                if (StringAt(dotnet, field) is { } single)
                {
                    var roots = new List<string>();

                    foreach (var resolved in Expand(config.Root, single))
                    {
                        if (!Directory.Exists(resolved))
                        {
                            ReportMissing(field, single, resolved, declared: true);
                        }

                        roots.Add(resolved);
                    }

                    return roots;
                }

                if (value is JsonArray array)
                {
                    var roots = new List<string>();

                    foreach (var entry in array)
                    {
                        if (JsonValues.AsString(entry) is not { Length: > 0 } pattern)
                        {
                            continue;
                        }

                        foreach (var resolved in Expand(config.Root, pattern))
                        {
                            if (!Directory.Exists(resolved))
                            {
                                ReportMissing(field, pattern, resolved, declared: true);
                            }

                            if (!roots.Contains(resolved, StringComparer.OrdinalIgnoreCase))
                            {
                                roots.Add(resolved);
                            }
                        }
                    }

                    return roots;
                }
            }

            // A default pattern that matches no folder contributes nothing: a missing
            // default stays silent, so only folders on disk become roots.
            var found = new List<string>();

            foreach (var fallback in fallbacks)
            {
                foreach (var resolved in Expand(config.Root, fallback))
                {
                    if (Directory.Exists(resolved) && !found.Contains(resolved, StringComparer.OrdinalIgnoreCase))
                    {
                        found.Add(resolved);
                    }
                }
            }

            return found;
        }

        // Records live under the record roots that paths.docs names, which default
        // to the one LiteSpec folder at the repository root. The paths come from
        // the shared reader the analyzers use too.
        config.RecordRoots = [.. projectPaths.DocsRoots.Select(Native)];
        config.GlossaryPath = Native(projectPaths.GlossaryPath);
        config.BehaviorDocs = Native(projectPaths.BehaviorDocs);
        var modulesFallback = "apps/api/src/Modules/*";
        var rawModulesRoots = DeclaredRoots("modules", modulesFallback);
        var expandedModulesRoots = new List<string>();
        var colocatedVerificationRoots = new List<string>();

        foreach (var candidate in rawModulesRoots)
        {
            if (TryExpandNestedModuleFolder(candidate, expandedModulesRoots, colocatedVerificationRoots))
            {
                continue;
            }

            if (!expandedModulesRoots.Contains(candidate, StringComparer.OrdinalIgnoreCase))
            {
                expandedModulesRoots.Add(candidate);
            }
        }

        config.ModulesRoots = expandedModulesRoots;

        var modulesMissing = selectsDotnet
            && (dotnet is null || dotnet["modules"] is null)
            && !AnyExists(config.ModulesRoots);

        if (modulesMissing)
        {
            var resolved = config.ModulesRoots.Count > 0 ? config.ModulesRoots[0] : Resolve(config.Root, modulesFallback);
            ReportMissing("modules", modulesFallback, resolved, declared: false);
        }

        config.WebApiRoots = DeclaredRoots("webapi", "apps/api/src/*.WebApi", "apps/api/src/Hosts/*.WebApi");
        config.WorkerRoots = DeclaredRoots("worker", "apps/api/src/*.Worker", "apps/api/src/Hosts/*.Worker");
        config.KernelRoot = DeclaredRoot("kernel", "apps/api/src/*.Kernel", reportDefault: false);
        config.PlatformRoot = DeclaredRoot("platform", "apps/api/src/*.Platform", reportDefault: false);

        if (StringAt(dotnet, "templateStore") is { } storePath)
        {
            config.TemplateStore = Combine(config.Root, storePath);
        }

        if (StringAt(dotnet, "solution") is { } solutionPath)
        {
            config.DotnetSolution = Combine(config.Root, solutionPath);
        }

        if (ObjectAt(dotnet, "persistence") is { } persistence)
        {
            if (StringAt(persistence, "provider") is { Length: > 0 } providerName)
            {
                config.DotnetPersistenceProvider = providerName;
            }

            if (StringAt(persistence, "orm") is { Length: > 0 } ormName)
            {
                config.DotnetPersistenceOrm = ormName;
            }
        }

        if (ObjectAt(dotnet, "sweepDispatcher") is { } sweepDispatcher)
        {
            config.SweepDispatcherType = StringAt(sweepDispatcher, "type");
            config.SweepDispatcherNamespace = StringAt(sweepDispatcher, "namespace");
            config.SweepDispatcherMethod = StringAt(sweepDispatcher, "method");
        }

        config.Alerts = ReadRoots(config.Root, paths, "alerts", []);
        config.Operations = ReadRoots(config.Root, paths, "operations", []);
        config.CheckResultsDir = Combine(config.Root, ReadString(paths, "checkResults", ".litespec/proof/checks"));
        config.Sboms = ReadRoots(config.Root, paths, "sbom", []);

        if (ObjectAt(document, "dependencies") is { } dependencies
            && dependencies["licenses"] is JsonArray licenses)
        {
            config.AcceptedLicenses = licenses
                .Select(JsonValues.AsString)
                .OfType<string>()
                .ToHashSet(StringComparer.Ordinal);
        }

        if (paths is not null && paths["testRoots"] is not null)
        {
            config.TestRoots = ReadRoots(config.Root, paths, "testRoots", []);
        }

        if (colocatedVerificationRoots.Count > 0)
        {
            var mergedTests = new List<string>(config.TestRoots);
            foreach (var verificationRoot in colocatedVerificationRoots)
            {
                if (!mergedTests.Contains(verificationRoot, StringComparer.OrdinalIgnoreCase))
                {
                    mergedTests.Add(verificationRoot);
                }
            }

            config.TestRoots = mergedTests;
        }
        else if (selectsDotnet && Directory.Exists(Combine(config.Root, "apps/api/tests")))
        {
            config.TestRoots = [Combine(config.Root, "apps/api/tests")];
        }
        else
        {
            config.TestRoots = [];
        }
        config.SeedRoots = ReadRoots(config.Root, paths, "seeds", []);
        config.Frontends = ReadFrontends(config.Root, document);
        config.StructureExtensions = ReadStructureExtensions(document, file, problems);
        config.WorkspaceEntries = ReadWorkspaceEntries(document, file, problems);
        config.Verify = VerifyConfig.Read(ObjectAt(document, "verify"));
        config.DeclaredApiClientRoot = StringAt(paths, "apiClient") is { } declaredApiClient
            ? Combine(config.Root, declaredApiClient)
            : null;
        config.ApiClientSrc = Path.Combine(
            Combine(config.Root, ReadString(paths, "apiClient", "packages/api")), "src");

        if (ObjectAt(document, "ui") is { } ui
            && ObjectAt(ui, "package") is { } package)
        {
            var packageName = StringAt(package, "name") ?? "";
            var packagePath = StringAt(package, "path");
            var resolvedPath = packagePath is not null ? Combine(config.Root, packagePath) : "";
            var publicExports = ReadNames(package, "publicExports");

            if (packagePath is not null)
            {
                config.SharedUiPackageRoot = resolvedPath;
            }

            if (packageName.Length > 0)
            {
                config.UiPackage = new UiPackageConfig(packageName, resolvedPath, publicExports);
            }
        }

        config.UiLimits = UiLimits.Read(document);
        config.UiBreadcrumbs = UiBreadcrumbsConfig.Read(document);
        config.UiActions = UiActionsConfig.Read(document);
        config.UiCopy = UiCopyConfig.Read(document);
        config.UiVerification = UiVerificationConfig.Read(document);
        config.TestResultsDir = Combine(config.Root, ReadString(paths, "testResults", "TestResults"));
        config.ContractPath = ReadString(paths, "contract", "") is { Length: > 0 } contract ? Combine(config.Root, contract) : null;

        if (JsonValues.AsString(document["size"]) is { } size && size is "small" or "large")
        {
            config.Size = size;
        }

        if (JsonValues.AsString(document["shape"]) is { Length: > 0 } shapeName)
        {
            config.Shape = shapeName;
        }

        if (document["stacks"] is JsonArray stacks)
        {
            config.Stacks = [.. stacks.Select(JsonValues.AsString).OfType<string>()];
        }

        if (document["selectedExtensions"] is JsonArray extensions)
        {
            var ids = new List<string>();

            foreach (var entry in extensions)
            {
                if (JsonValues.AsString(entry) is { Length: > 0 } id)
                {
                    ids.Add(id);
                }
                else if (entry is JsonObject container && JsonValues.PropString(container, "id") is { Length: > 0 } objectId)
                {
                    ids.Add(objectId);
                }
            }

            config.Extensions = ids;
        }

        // Tenancy is part of Core: the top-level tenancy block names the glossary term of one tenant.
        if (ObjectAt(document, "tenancy") is { } tenancy && JsonValues.PropString(tenancy, "tenant") is { Length: > 0 } tenantTerm)
        {
            config.TenancyTenantTerm = tenantTerm;
        }

        if (ObjectAt(document, "proof") is { } proof)
        {
            config.JobTriggerSteps = ReadNames(proof, "jobTriggerSteps");
            config.OutcomeOnlySteps = ReadNames(proof, "outcomeOnlySteps");
        }

        if (ObjectAt(document, "refusals") is { } refusals)
        {
            if (StringAt(refusals, "forbidden") is { } forbiddenCode)
            {
                config.ForbiddenCode = forbiddenCode;
            }

            if (StringAt(refusals, "invalidInput") is { } invalidCode)
            {
                config.InvalidInputCode = invalidCode;
            }

            if (StringAt(refusals, "notFound") is { } notFoundCode)
            {
                config.RefusalsNotFound = notFoundCode;
            }

            config.RefusalStatuses = ReadStatuses(refusals);
            config.RefusalAliases = ReadAliases(refusals);
            config.RefusalComposed = [.. ReadNames(refusals, "composed").Where(RefusalTemplate.IsWellFormed)];
        }

        if (StringAt(document, "problemTypeBase") is { } problemTypeBase)
        {
            config.ProblemTypeBase = problemTypeBase;
        }

        if (ObjectAt(document, "screenshots") is { } screenshots)
        {
            if (screenshots["galleries"] is JsonArray galleries)
            {
                config.ScreenshotGalleries =
                [
                    .. galleries
                        .Select(JsonValues.AsString)
                        .OfType<string>()
                        .Where(gallery => gallery.Length > 0)
                        .Select(gallery => Combine(config.Root, gallery)),
                ];
            }

            if (StringAt(screenshots, "pattern") is { } named)
            {
                config.ScreenshotPattern = named;
            }
        }

        config.IsContinuousIntegration = CliHost.Variable("CI") is { Length: > 0 };

        if (string.Equals(config.Shape, "records-only", StringComparison.Ordinal))
        {
            var appsDir = Path.Combine(config.Root, "apps");
            if (Directory.Exists(appsDir))
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    "A records-only project must not contain an 'apps/' source directory.",
                    appsDir,
                    1,
                    null));
            }
        }
        else if (config.Layers.Implementation == LayerPractice.Own || config.Layers.Proof == LayerPractice.Own)
        {
            problems.Add(new Finding(
                "record-invalid",
                "Factory projects (server or client-only) require all four layers (intent, behavior, implementation, proof) to use 'litespec'; 'own' is not permitted.",
                file,
                1,
                null));
        }

        config.Sync = LiteSpec.Cli.Sync.SyncTargetDerivation.DeriveTargets(config);
        config.Problems = problems;

        return config;
    }

    /// <summary>The object a field holds, or null when the field is missing or not an object.</summary>
    /// <param name="node">The object holding the field, or null.</param>
    /// <param name="field">The field name.</param>
    /// <returns>The nested object, or null.</returns>
    private static JsonObject? ObjectAt(JsonNode? node, string field) =>
        node is JsonObject container && container[field] is JsonObject found ? found : null;

    /// <summary>The non-empty string a field holds, or null when the field is missing or not a string.</summary>
    /// <param name="node">The object holding the field, or null.</param>
    /// <param name="field">The field name.</param>
    /// <returns>The string, or null.</returns>
    private static string? StringAt(JsonNode? node, string field) =>
        node is JsonObject container && JsonValues.AsString(container[field]) is { Length: > 0 } text ? text : null;

    /// <summary>Whether the declaration selects a stack whose sources the .NET reader reads.</summary>
    /// <param name="root">The declaration root object.</param>
    /// <returns>True when the stacks array names dotnet.</returns>
    private static bool SelectsDotnet(JsonObject root) =>
        root["stacks"] is JsonArray stacks
        && stacks.Any(entry => JsonValues.AsString(entry) is "dotnet");

    /// <summary>Reads a string array field, keeping only its string entries.</summary>
    /// <param name="container">The JSON object holding the field.</param>
    /// <param name="field">The field name to read.</param>
    /// <returns>The string entries of the field, or an empty list when the field is missing or not an array.</returns>
    private static IReadOnlyList<string> ReadNames(JsonObject container, string field) =>
        container[field] is JsonArray names
            ? [.. names.Select(JsonValues.AsString).OfType<string>()]
            : [];

    /// <summary>The refusal statuses table: each declared code with the HTTP status it answers with.</summary>
    /// <param name="refusals">The refusals object holding the statuses table.</param>
    /// <returns>The HTTP status for each declared refusal code.</returns>
    private static Dictionary<string, int> ReadStatuses(JsonObject refusals)
    {
        var statuses = new Dictionary<string, int>(StringComparer.Ordinal);

        if (ObjectAt(refusals, "statuses") is { } table)
        {
            foreach (var entry in table)
            {
                if (entry.Key.Length > 0
                    && entry.Value is JsonValue value
                    && value.TryGetValue<int>(out var status)
                    && status is >= 100 and <= 599
                    && !statuses.ContainsKey(entry.Key))
                {
                    statuses.Add(entry.Key, status);
                }
            }
        }

        return statuses;
    }

    /// <summary>The refusal code map: each client code with the declared code it translates to.</summary>
    /// <param name="refusals">The refusals object holding the aliases table.</param>
    /// <returns>The declared code for each client code.</returns>
    private static Dictionary<string, string> ReadAliases(JsonObject refusals)
    {
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);

        if (ObjectAt(refusals, "aliases") is { } table)
        {
            foreach (var entry in table)
            {
                if (entry.Key.Length > 0
                    && JsonValues.AsString(entry.Value) is { Length: > 0 } code
                    && !aliases.ContainsKey(entry.Key))
                {
                    aliases.Add(entry.Key, code);
                }
            }
        }

        return aliases;
    }

    /// <summary>Reads one string field of the paths object, with a fallback.</summary>
    /// <param name="paths">The paths object, or null when the declaration names none.</param>
    /// <param name="field">The field name to read.</param>
    /// <param name="fallback">The value used when the field is missing or empty.</param>
    /// <returns>The field string, or the fallback.</returns>
    private static string ReadString(JsonObject? paths, string field, string fallback) =>
        StringAt(paths, field) ?? fallback;

    /// <summary>Reads a roots field: one path or an array of paths, resolved against the root.</summary>
    /// <param name="root">The consumer root the paths resolve against.</param>
    /// <param name="paths">The paths object, or null when the declaration names none.</param>
    /// <param name="field">The field name to read.</param>
    /// <param name="fallback">The relative suffixes used when the field is missing.</param>
    /// <returns>The resolved absolute roots, or the resolved fallback suffixes.</returns>
    private static IReadOnlyList<string> ReadRoots(
        string root, JsonObject? paths, string field, string[] fallback)
    {
        if (StringAt(paths, field) is { } single)
        {
            return [Combine(root, single)];
        }

        if (paths?[field] is JsonArray array)
        {
            return
            [
                .. array
                    .Select(JsonValues.AsString)
                    .OfType<string>()
                    .Where(entry => entry.Length > 0)
                    .Select(entry => Combine(root, entry)),
            ];
        }

        return [.. fallback.Select(suffix => Combine(root, suffix))];
    }

    /// <summary>
    ///     Unwraps a nested module container directory such as <c>apps/api/Modules/Billing/</c>
    ///     that holds <c>{Product}.{Module}/</c>, <c>{Product}.{Module}.Contracts/</c>, and
    ///     co-located <c>{Product}.{Module}.Verification/</c> project folders.
    /// </summary>
    /// <param name="candidate">The candidate module root directory.</param>
    /// <param name="moduleRoots">Receives the unwrapped module and Contracts project directories.</param>
    /// <param name="verificationRoots">Receives any co-located <c>.Verification</c> or test project directories.</param>
    /// <returns>True when <paramref name="candidate"/> was a nested module container and was unwrapped; otherwise false.</returns>
    private static bool TryExpandNestedModuleFolder(
        string candidate,
        List<string> moduleRoots,
        List<string> verificationRoots)
    {
        if (string.IsNullOrWhiteSpace(candidate) || !Directory.Exists(candidate))
        {
            return false;
        }

        try
        {
            if (Directory.EnumerateFiles(candidate, "*.csproj", SearchOption.TopDirectoryOnly).Any()
                || Directory.Exists(Path.Combine(candidate, "Domain"))
                || Directory.Exists(Path.Combine(candidate, "Application")))
            {
                return false;
            }

            var childProjects = new List<string>();
            foreach (var sub in Directory.EnumerateDirectories(candidate).OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Directory.EnumerateFiles(sub, "*.csproj", SearchOption.TopDirectoryOnly).Any())
                {
                    childProjects.Add(sub);
                }
            }

            if (childProjects.Count == 0)
            {
                return false;
            }

            foreach (var projectDir in childProjects)
            {
                var leaf = Path.GetFileName(projectDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (leaf.EndsWith(".Verification", StringComparison.OrdinalIgnoreCase)
                    || leaf.EndsWith(".UnitTests", StringComparison.OrdinalIgnoreCase)
                    || leaf.EndsWith(".IntegrationTests", StringComparison.OrdinalIgnoreCase)
                    || leaf.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase))
                {
                    if (!verificationRoots.Contains(projectDir, StringComparer.OrdinalIgnoreCase))
                    {
                        verificationRoots.Add(projectDir);
                    }
                }
                else if (!moduleRoots.Contains(projectDir, StringComparer.OrdinalIgnoreCase))
                {
                    moduleRoots.Add(projectDir);
                }
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Reads the declared frontends, the top-level frontends array.</summary>
    /// <param name="root">The consumer root the frontend paths resolve against.</param>
    /// <param name="document">The project file object.</param>
    /// <returns>The declared frontends in declaration order, or an empty list when none are declared.</returns>
    private static List<FrontendConfig> ReadFrontends(string root, JsonObject document)
    {
        if (document["frontends"] is not JsonArray frontends)
        {
            return [];
        }

        var found = new List<FrontendConfig>();

        foreach (var frontend in frontends.OfType<JsonObject>())
        {
            if (JsonValues.PropString(frontend, "name") is { } named
                && JsonValues.PropString(frontend, "path") is { } located)
            {
                var platform = JsonValues.PropString(frontend, "platform") ?? "";

                string? Optional(string field) =>
                    StringAt(frontend, field) is { } text ? Combine(root, text) : null;

                FrontendClientConfig? Client()
                {
                    if (ObjectAt(frontend, "client") is not { } client
                        || StringAt(client, "contract") is not { } contract
                        || StringAt(client, "generated") is not { } generated)
                    {
                        return null;
                    }

                    return new FrontendClientConfig(Combine(root, contract), Combine(root, generated));
                }

                found.Add(new FrontendConfig(
                    named, Combine(root, located), platform,
                    Optional("routeSuite"), Optional("visualGoldens"),
                    JsonValues.PropString(frontend, "entryPoint"), Client(),
                    StringAt(frontend, "audience")));
            }
        }

        return found;
    }

    /// <summary>Reads the additive folder extensions under <c>structure.extensions</c>, validating path, reason, files and subfolders.</summary>
    /// <param name="document">The project file object.</param>
    /// <param name="projectFile">The absolute path of the project file, for findings.</param>
    /// <param name="problems">The list that receives configuration findings for invalid extensions.</param>
    /// <returns>The valid declared structure extensions in declaration order.</returns>
    private static List<StructureExtensionConfig> ReadStructureExtensions(
        JsonObject document, string projectFile, List<Finding> problems)
    {
        if (ObjectAt(document, "structure") is not { } structure
            || structure["extensions"] is not JsonArray entries)
        {
            return [];
        }

        var found = new List<StructureExtensionConfig>();

        foreach (var entry in entries.OfType<JsonObject>())
        {
            var rawPath = JsonValues.PropString(entry, "path") ?? "";
            var path = StructureExtensionConfig.Normalize(rawPath);
            var reason = (JsonValues.PropString(entry, "reason") ?? "").Trim();
            var files = ReadNames(entry, "files")
                .Select(item => item.Trim())
                .Where(item => item.Length > 0)
                .ToList();
            var subfolders = (JsonValues.PropString(entry, "subfolders") ?? "none").Trim();

            if (path.Length == 0)
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    "A structure.extensions entry must declare a non-empty relative 'path'.",
                    projectFile, 1, null));
                continue;
            }

            if (IsForbiddenExtensionTarget(path))
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    $"Structure extension '{path}' cannot target 'src/Modules/' or 'src/Hosts/'; those roots are closed whitelists.",
                    projectFile, 1, null));
                continue;
            }

            if (reason.Length == 0)
            {
                problems.Add(new Finding(
                    "name-reason-missing",
                    $"Structure extension '{path}' must declare a non-empty 'reason'.",
                    projectFile, 1, null));
                continue;
            }

            if (subfolders is not ("none" or "concept"))
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    $"Structure extension '{path}' sets subfolders to '{subfolders}'; use 'none' or 'concept'.",
                    projectFile, 1, null));
                continue;
            }

            var candidate = new StructureExtensionConfig(path, reason, files, subfolders);

            if (candidate.HasVagueBucketSegment)
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    $"Structure extension '{path}' names a vague bucket folder (Parts, Helpers, Common, Shared, Misc or Utils); name the domain concept instead.",
                    projectFile, 1, null));
                continue;
            }

            if (files.Count == 0)
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    $"Structure extension '{path}' must declare at least one explicit file suffix pattern under 'files'.",
                    projectFile, 1, null));
                continue;
            }

            var invalidGlob = files.FirstOrDefault(glob =>
                glob == "*"
                || glob == "*.cs"
                || glob.EndsWith("/*.cs", StringComparison.OrdinalIgnoreCase)
                || !glob.StartsWith('*')
                || glob.Length <= 4);

            if (invalidGlob is not null)
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    $"Structure extension '{path}' uses wildcard file pattern '{invalidGlob}'; declare explicit non-wildcard role suffixes such as '*Upgrade.cs'.",
                    projectFile, 1, null));
                continue;
            }

            found.Add(candidate);
        }

        return found;
    }

    /// <summary>Whether an extension path targets the closed <c>src/Modules/</c> or <c>src/Hosts/</c> roots.</summary>
    /// <param name="normalizedPath">The normalized forward-slash relative path.</param>
    /// <returns>True when the path targets a closed Modules or Hosts root; otherwise false.</returns>
    private static bool IsForbiddenExtensionTarget(string normalizedPath)
    {
        var trimmed = normalizedPath.Trim('/');
        return trimmed.Equals("src/Modules", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("src/Modules/", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("apps/api/src/Modules", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("apps/api/src/Modules/", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("src/Hosts", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("src/Hosts/", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("apps/api/src/Hosts", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("apps/api/src/Hosts/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads the explicit workspace entries under <c>workspace.entries</c>, validating path, reason, kind, files and subfolders.</summary>
    /// <param name="document">The project file object.</param>
    /// <param name="projectFile">The absolute path of the project file, for findings.</param>
    /// <param name="problems">The list that receives configuration findings for invalid entries.</param>
    /// <returns>The valid declared workspace entries in declaration order.</returns>
    private static List<WorkspaceEntryConfig> ReadWorkspaceEntries(
        JsonObject document, string projectFile, List<Finding> problems)
    {
        if (ObjectAt(document, "workspace") is not { } workspace
            || workspace["entries"] is not JsonArray entries)
        {
            return [];
        }

        var found = new List<WorkspaceEntryConfig>();

        foreach (var entry in entries.OfType<JsonObject>())
        {
            var rawPath = JsonValues.PropString(entry, "path") ?? "";
            var path = StructureExtensionConfig.Normalize(rawPath);
            var reason = (JsonValues.PropString(entry, "reason") ?? "").Trim();
            var kind = (JsonValues.PropString(entry, "kind") ?? "").Trim();
            var files = ReadNames(entry, "files")
                .Select(item => item.Trim())
                .Where(item => item.Length > 0)
                .ToList();
            var subfolders = (JsonValues.PropString(entry, "subfolders") ?? "none").Trim();

            if (path.Length == 0
                || path.Contains('*')
                || path.Contains('?')
                || path.StartsWith('/')
                || path.Split('/').Any(segment => segment == ".."))
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    "A workspace.entries entry must declare a non-empty relative 'path' with no wildcards.",
                    projectFile, 1, null));
                continue;
            }

            if (kind is not ("file" or "folder" or "project"))
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    $"Workspace entry '{path}' states kind '{kind}'; use 'file', 'folder', or 'project'.",
                    projectFile, 1, null));
                continue;
            }

            if (reason.Length == 0)
            {
                problems.Add(new Finding(
                    "name-reason-missing",
                    $"Workspace entry '{path}' must declare a non-empty 'reason'.",
                    projectFile, 1, null));
                continue;
            }

            if (subfolders is not ("none" or "concept"))
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    $"Workspace entry '{path}' sets subfolders to '{subfolders}'; use 'none' or 'concept'.",
                    projectFile, 1, null));
                continue;
            }

            var candidate = new WorkspaceEntryConfig(path, reason, kind, files, subfolders);

            if (candidate.HasVagueBucketSegment)
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    $"Workspace entry '{path}' names a vague bucket folder (Parts, Helpers, Common, Shared, Misc or Utils); name the domain concept instead.",
                    projectFile, 1, null));
                continue;
            }

            var invalidGlob = files.FirstOrDefault(glob =>
                glob == "*"
                || string.Equals(glob, "*.cs", StringComparison.OrdinalIgnoreCase)
                || glob.EndsWith("/*.cs", StringComparison.OrdinalIgnoreCase));

            if (invalidGlob is not null)
            {
                problems.Add(new Finding(
                    "code-placement-drift",
                    $"Workspace entry '{path}' uses wildcard file pattern '{invalidGlob}'; declare explicit non-wildcard role suffixes such as '*Upgrade.cs'.",
                    projectFile, 1, null));
                continue;
            }

            found.Add(candidate);
        }

        return found;
    }

    /// <summary>Combines a root with a forward-slash relative path into an absolute path.</summary>
    /// <param name="root">The absolute root.</param>
    /// <param name="relative">The relative path, written with forward slashes.</param>
    /// <returns>The absolute combined path.</returns>
    private static string Combine(string root, string relative) =>
        Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>Converts a resolved path written with forward slashes to the operating system's form.</summary>
    /// <param name="path">The absolute path with forward slashes, as <see cref="ProjectPaths" /> resolves it.</param>
    /// <returns>The absolute path with the operating system's separators.</returns>
    private static string Native(string path) => Path.GetFullPath(path.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Whether any path in the list names a folder that exists.</summary>
    /// <param name="roots">The absolute paths to test.</param>
    /// <returns>True when any path names a folder that exists.</returns>
    private static bool AnyExists(IReadOnlyList<string> roots)
    {
        for (var index = 0; index < roots.Count; index++)
        {
            if (Directory.Exists(roots[index]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Resolves one path, expanding a single segment wildcard to the first match.
    /// </summary>
    /// <param name="root">The absolute root the pattern resolves against.</param>
    /// <param name="pattern">The path pattern, with at most one wildcard per segment.</param>
    /// <returns>The resolved absolute path, with an unmatched wildcard segment emptied.</returns>
    private static string Resolve(string root, string pattern)
    {
        if (!pattern.Contains('*'))
        {
            return Combine(root, pattern);
        }

        var parts = pattern.Replace('/', Path.DirectorySeparatorChar)
                           .Split(Path.DirectorySeparatorChar);
        var current = root;

        foreach (var part in parts)
        {
            if (!part.Contains('*'))
            {
                current = Path.Combine(current, part);
                continue;
            }

            if (!Directory.Exists(current))
            {
                return Path.Combine(current, part.Replace("*", ""));
            }

            var match = Directory.EnumerateDirectories(current, part)
                                 .Order(StringComparer.Ordinal)
                                 .FirstOrDefault();

            if (match is null)
            {
                return Path.Combine(current, part.Replace("*", ""));
            }

            current = match;
        }

        return current;
    }

    /// <summary>
    ///     Resolves one host pattern to every matching folder, in ordinal order.
    /// </summary>
    /// <param name="root">The absolute root the pattern resolves against.</param>
    /// <param name="pattern">The path pattern, with at most one wildcard per segment.</param>
    /// <returns>Every matching absolute path, or one path with an unmatched wildcard segment emptied when no folder matches.</returns>
    private static List<string> Expand(string root, string pattern)
    {
        if (!pattern.Contains('*'))
        {
            return [Combine(root, pattern)];
        }

        var parts = pattern.Replace('/', Path.DirectorySeparatorChar)
                           .Split(Path.DirectorySeparatorChar);
        var current = new List<string> { root };

        foreach (var part in parts)
        {
            var next = new List<string>();

            foreach (var folder in current)
            {
                if (!part.Contains('*'))
                {
                    next.Add(Path.Combine(folder, part));
                    continue;
                }

                if (!Directory.Exists(folder))
                {
                    next.Add(Path.Combine(folder, part.Replace("*", "")));
                    continue;
                }

                var matches = Directory.EnumerateDirectories(folder, part)
                                       .Order(StringComparer.Ordinal)
                                       .ToList();

                if (matches.Count == 0)
                {
                    next.Add(Path.Combine(folder, part.Replace("*", "")));
                }
                else
                {
                    next.AddRange(matches);
                }
            }

            current = next;
        }

        return current;
    }
}
