using Microsoft.CodeAnalysis;

namespace LiteSpec.Analyzers.Rules;

/// <summary>
///     Every diagnostic the package reports. LS1xxx check Domain, LS2xxx the outer layers,
///     LS3xxx code style in every production layer, LS4xxx test projects. Each one
///     names the provision it enforces, and its help link opens that provision.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
internal static class Descriptors
{
    /// <summary>The diagnostic category name for domain diagnostics.</summary>
    private const string DomainCategory = "LiteSpec.Domain";
    /// <summary>The diagnostic category name for layers diagnostics.</summary>
    private const string LayersCategory = "LiteSpec.Layers";
    /// <summary>The diagnostic category name for style diagnostics.</summary>
    private const string StyleCategory = "LiteSpec.Style";
    /// <summary>The diagnostic category name for tests diagnostics.</summary>
    private const string TestsCategory = "LiteSpec.Tests";
    /// <summary>The diagnostic category name for traceability diagnostics.</summary>
    private const string TraceabilityCategory = "LiteSpec.Traceability";

    /// <summary>The provision the related descriptors enforce: keep domain free of outer layer concerns (litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns).</summary>
    private static readonly Provision DomainOuterLayers = Provision.Of("packs/dotnet/domain", "keep-domain-free-of-outer-layer-concerns");
    /// <summary>The provision the related descriptors enforce: model every closed set of domain values without enums (litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums).</summary>
    private static readonly Provision ClosedSets = Provision.Of("packs/dotnet/domain", "model-every-closed-set-of-domain-values-without-enums");
    /// <summary>The provision the related descriptors enforce: model every aggregate lifecycle with state records (litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records).</summary>
    private static readonly Provision StateRecords = Provision.Of("packs/dotnet/domain", "model-every-aggregate-lifecycle-with-state-records");
    /// <summary>The provision the related descriptors enforce: reject business violations with domain exceptions (litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions).</summary>
    private static readonly Provision DomainExceptions = Provision.Of("packs/dotnet/domain", "reject-business-violations-with-domain-exceptions");
    /// <summary>The provision the related descriptors enforce: raise immutable domain facts (litespec/packs/dotnet/domain#raise-immutable-domain-facts).</summary>
    private static readonly Provision DomainEvents = Provision.Of("packs/dotnet/domain", "raise-immutable-domain-facts");
    /// <summary>The provision the related descriptors enforce: keep binary floating point out of exact quantities (litespec/core/backend-domain#keep-binary-floating-point-out-of-exact-quantities).</summary>
    private static readonly Provision ExactQuantities = Provision.Of("core/backend-domain", "keep-binary-floating-point-out-of-exact-quantities");
    /// <summary>The provision the related descriptors enforce: pass nondeterministic values into domain (litespec/core/backend-domain#pass-nondeterministic-values-into-domain).</summary>
    private static readonly Provision Nondeterminism = Provision.Of("core/backend-domain", "pass-nondeterministic-values-into-domain");
    /// <summary>The provision the related descriptors enforce: keep repository interfaces in domain (litespec/packs/dotnet/domain#keep-repository-interfaces-in-domain).</summary>
    private static readonly Provision Repositories = Provision.Of("packs/dotnet/domain", "keep-repository-interfaces-in-domain");
    /// <summary>The provision the related descriptors enforce: document every public domain contract (litespec/core/backend-domain#document-every-public-domain-contract).</summary>
    private static readonly Provision DomainDocumentation = Provision.Of("core/backend-domain", "document-every-public-domain-contract");
    /// <summary>The provision the related descriptors enforce: use strongly typed version 7 identifiers (litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers).</summary>
    private static readonly Provision TypedIdentifiers = Provision.Of("packs/dotnet/domain", "use-strongly-typed-version-7-identifiers");
    /// <summary>The provision the related descriptors enforce: offer a non-throwing parse on validated value types (litespec/packs/dotnet/domain#offer-a-non-throwing-parse-on-validated-value-types).</summary>
    private static readonly Provision NonThrowingParse = Provision.Of("packs/dotnet/domain", "offer-a-non-throwing-parse-on-validated-value-types");
    /// <summary>The provision the related descriptors enforce: keep static helper classes out of domain (litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain).</summary>
    private static readonly Provision StaticHelpers = Provision.Of("packs/dotnet/domain", "keep-static-helper-classes-out-of-domain");
    /// <summary>The provision the related descriptors enforce: split a large root into one file per action (litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action).</summary>
    private static readonly Provision AggregateCohesion = Provision.Of("packs/dotnet/domain", "split-a-large-root-into-one-file-per-action");
    /// <summary>The provision the related descriptors enforce: bound handlers to thin orchestration budgets (litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets).</summary>
    private static readonly Provision OuterLayerSrp = Provision.Of("core/backend-application", "bound-handlers-to-thin-orchestration-budgets");
    /// <summary>The provision the related descriptors enforce: name every folder and type for its reason (litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason).</summary>
    private static readonly Provision BannedProductionNames = Provision.Of("packs/dotnet/naming", "name-every-folder-and-type-for-its-reason");
    /// <summary>The provision the related descriptors enforce: keep asynchronous reads out of domain (litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain).</summary>
    private static readonly Provision AsynchronousReads = Provision.Of("packs/dotnet/domain", "keep-asynchronous-reads-out-of-domain");
    /// <summary>The provision the related descriptors enforce: name every result after its use case and message kind (litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind).</summary>
    private static readonly Provision ResultNames = Provision.Of("workspace/naming", "name-every-result-after-its-use-case-and-message-kind");
    /// <summary>The provision the development shortcut descriptor enforces: keep development shortcuts out of release builds (litespec/quality/development#keep-development-shortcuts-out-of-release-builds).</summary>
    private static readonly Provision DevelopmentShortcuts = Provision.Of("quality/development", "keep-development-shortcuts-out-of-release-builds");
    /// <summary>The provision the related descriptors enforce: keep implementation types internal (litespec/packs/dotnet/architecture#keep-implementation-types-internal).</summary>
    private static readonly Provision InternalImplementations = Provision.Of("packs/dotnet/architecture", "keep-implementation-types-internal");
    /// <summary>The provision the related descriptors enforce: follow layer direction in every file (litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file).</summary>
    private static readonly Provision RespectLayerDirection = Provision.Of("packs/dotnet/architecture", "follow-layer-direction-in-every-file");
    /// <summary>The provision the related descriptors enforce: keep use case folders isolated (litespec/packs/dotnet/architecture#keep-use-case-folders-isolated).</summary>
    private static readonly Provision UseCaseIsolation = Provision.Of("packs/dotnet/architecture", "keep-use-case-folders-isolated");
    /// <summary>The provision the related descriptors enforce: reach another module only through contracts (litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts).</summary>
    private static readonly Provision ModuleContracts = Provision.Of("packs/dotnet/architecture", "reach-another-module-only-through-contracts");
    /// <summary>The provision the related descriptors enforce: publish only data from each contracts project (litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project).</summary>
    private static readonly Provision ContractsData = Provision.Of("packs/dotnet/architecture", "publish-only-data-from-each-contracts-project");
    /// <summary>The provision the related descriptors enforce: exclude mvc controllers from the stack (litespec/packs/dotnet/api#exclude-mvc-controllers-from-the-stack).</summary>
    private static readonly Provision NoControllers = Provision.Of("packs/dotnet/api", "exclude-mvc-controllers-from-the-stack");
    /// <summary>The provision the related descriptors enforce: stage aggregate writes through repositories (litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories).</summary>
    private static readonly Provision RepositoryWrites = Provision.Of("packs/dotnet/persistence", "stage-aggregate-writes-through-repositories");
    /// <summary>The provision the related descriptors enforce: commit each command pipeline once (litespec/core/backend-persistence#commit-each-command-pipeline-once).</summary>
    private static readonly Provision SingleCommit = Provision.Of("core/backend-persistence", "commit-each-command-pipeline-once");
    /// <summary>The provision the related descriptors enforce: scope tenant-owned records (litespec/core/tenancy#scope-tenant-owned-records).</summary>
    private static readonly Provision TenantScopedRecords = Provision.Of("core/tenancy", "scope-tenant-owned-records");
    /// <summary>The provision the related descriptors enforce: name asynchronous operations completely (litespec/workspace/naming#reveal-asynchrony-and-cancellation-in-operation-names).</summary>
    private static readonly Provision AsyncNames = Provision.Of("workspace/naming", "reveal-asynchrony-and-cancellation-in-operation-names");
    /// <summary>The provision the related descriptors enforce: keep implementation style consistent (litespec/packs/dotnet/naming#keep-implementation-style-consistent).</summary>
    private static readonly Provision ImplementationStyle = Provision.Of("packs/dotnet/naming", "keep-implementation-style-consistent");
    /// <summary>The provision the related descriptors enforce: put the cancellation token last (litespec/packs/dotnet/naming#put-the-cancellation-token-last).</summary>
    private static readonly Provision CancellationTokenLast = Provision.Of("packs/dotnet/naming", "put-the-cancellation-token-last");
    /// <summary>The provision the related descriptors enforce: match C# files and primary types (litespec/packs/dotnet/naming#match-c-files-and-primary-types).</summary>
    private static readonly Provision FileTypeNames = Provision.Of("packs/dotnet/naming", "match-c-files-and-primary-types");
    /// <summary>The provision the related descriptors enforce: use architectural suffixes (litespec/workspace/naming#use-architectural-suffixes).</summary>
    private static readonly Provision RoleSuffixes = Provision.Of("workspace/naming", "use-architectural-suffixes");
    /// <summary>The provision the related descriptors enforce: name every event type by its kind (litespec/packs/dotnet/naming#name-every-event-type-by-its-kind).</summary>
    private static readonly Provision EventKindSuffixes = Provision.Of("packs/dotnet/naming", "name-every-event-type-by-its-kind");
    /// <summary>The provision the related descriptors enforce: name result parts after their result (litespec/workspace/naming#name-result-parts-after-their-result).</summary>
    private static readonly Provision ResultParts = Provision.Of("workspace/naming", "name-result-parts-after-their-result");
    /// <summary>The provision the related descriptors enforce: name repository variables after their interface (litespec/workspace/naming#name-repository-variables-after-their-interface).</summary>
    private static readonly Provision RepositoryVariables = Provision.Of("workspace/naming", "name-repository-variables-after-their-interface");
    /// <summary>The provision the related descriptors enforce: project queries directly (litespec/core/backend-application#project-queries-directly).</summary>
    private static readonly Provision QueryProjection = Provision.Of("core/backend-application", "project-queries-directly");
    /// <summary>The provision the related descriptors enforce: enforce target authorization in the pipeline (litespec/core/backend-application#enforce-target-authorization-in-the-pipeline).</summary>
    private static readonly Provision TargetAuthorization = Provision.Of("core/backend-application", "enforce-target-authorization-in-the-pipeline");
    /// <summary>The provision the related descriptors enforce: declare audit values beside the message (litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message).</summary>
    private static readonly Provision AuditValues = Provision.Of("core/backend-application", "declare-the-audit-target-and-reason-beside-the-message");
    /// <summary>The provision the related descriptors enforce: implement one outcome path per command (litespec/core/backend-application#implement-one-outcome-path-per-command).</summary>
    private static readonly Provision OutcomePath = Provision.Of("core/backend-application", "implement-one-outcome-path-per-command");
    /// <summary>The provision the related descriptors enforce: issue per record work from a job (litespec/core/backend-application#issue-per-record-work-from-a-job).</summary>
    private static readonly Provision PerRecordWork = Provision.Of("core/backend-application", "issue-per-record-work-from-a-job");
    /// <summary>The provision the related descriptors enforce: keep uniqueness out of handlers (litespec/core/backend-persistence#keep-uniqueness-out-of-handlers).</summary>
    private static readonly Provision UniquenessOutOfHandlers = Provision.Of("core/backend-persistence", "keep-uniqueness-out-of-handlers");
    /// <summary>The provision the related descriptors enforce: compare typed identifiers by their underlying values in queries (litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries).</summary>
    private static readonly Provision TypedIdentifierQueryValues = Provision.Of("packs/dotnet/persistence", "compare-typed-identifiers-by-their-underlying-values-in-queries");
    /// <summary>The provision the related descriptors enforce: compare typed identifiers by their underlying values in queries (litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries).</summary>
    private static readonly Provision TypedIdentifierUnderlyingValues = Provision.Of("packs/dotnet/persistence", "compare-typed-identifiers-by-their-underlying-values-in-queries");
    /// <summary>The provision the related descriptors enforce: read rules through the rulebook model (litespec/core/rulebooks#read-each-rulebook-through-its-model).</summary>
    private static readonly Provision RulebookThroughModel = Provision.Of("core/rulebooks", "read-each-rulebook-through-its-model");
    /// <summary>The provision the related descriptors enforce: keep variant sets free of logic (litespec/core/rulebooks#keep-variant-sets-free-of-logic).</summary>
    private static readonly Provision VariantSetData = Provision.Of("core/rulebooks", "keep-variant-sets-free-of-logic");
    /// <summary>The provision the related descriptors enforce: read rules by role and date (litespec/core/rulebooks#read-rules-by-role-and-date).</summary>
    private static readonly Provision RulebookByRole = Provision.Of("core/rulebooks", "read-rules-by-role-and-date");
    /// <summary>The provision the related descriptors enforce: load documents keyed by typed identifiers one at a time (litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time).</summary>
    private static readonly Provision TypedIdentifierDocumentLoads = Provision.Of("packs/dotnet/persistence", "load-documents-keyed-by-typed-identifiers-one-at-a-time");
    /// <summary>The provision the related descriptors enforce: mark the test that proves each scenario (litespec/quality/testing#prove-each-scenario-through-the-public-boundary).</summary>
    private static readonly Provision ScenarioProof = Provision.Of("quality/testing", "prove-each-scenario-through-the-public-boundary");
    /// <summary>The provision the related descriptors enforce: keep support folders free of tests (litespec/packs/dotnet/testing#keep-support-folders-free-of-tests).</summary>
    private static readonly Provision TestSupportNoTests = Provision.Of("packs/dotnet/testing", "keep-support-folders-free-of-tests");
    /// <summary>The provision the related descriptors enforce: use test and support role suffixes (litespec/packs/dotnet/testing#use-test-and-support-role-suffixes).</summary>
    private static readonly Provision TestNamingConventions = Provision.Of("packs/dotnet/testing", "use-test-and-support-role-suffixes");
    /// <summary>The provision the related descriptors enforce: mark arrange act assert in every test (litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test).</summary>
    private static readonly Provision TestArrangeActAssert = Provision.Of("packs/dotnet/testing", "mark-arrange-act-assert-in-every-test");
    /// <summary>The provision the related descriptors enforce: keep command handlers to load, call and stage (litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage).</summary>
    private static readonly Provision CommandHandlerStages = Provision.Of("core/backend-application", "keep-command-handlers-to-load-call-and-stage");
    /// <summary>The provision the related descriptors enforce: emit declared integration events after commit (litespec/core/backend-application#stage-declared-module-and-integration-events-in-the-commit).</summary>
    private static readonly Provision EmitAfterCommit = Provision.Of("core/backend-application", "stage-declared-module-and-integration-events-in-the-commit");
    /// <summary>The provision the related descriptors enforce: pass explicit mediation settings to nested use cases (litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases).</summary>
    private static readonly Provision HandlerMediationSettings = Provision.Of("packs/dotnet/application", "pass-explicit-mediation-settings-to-nested-use-cases");
    /// <summary>The provision the related descriptors enforce: map failures to statuses in the global exception handler (litespec/packs/dotnet/api#map-failures-to-statuses-in-the-global-exception-handler).</summary>
    private static readonly Provision UnknownRecordRefusals = Provision.Of("packs/dotnet/api", "map-failures-to-statuses-in-the-global-exception-handler");
    /// <summary>The provision the related descriptors enforce: read time from the scoped clock (litespec/core/backend-application#read-time-from-the-scoped-clock).</summary>
    private static readonly Provision ProductionClockReads = Provision.Of("core/backend-application", "read-time-from-the-scoped-clock");

    /// <summary>The provision the related descriptors enforce: inject the execution context instead of reading ambient state (litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state).</summary>
    private static readonly Provision InjectedExecutionContext = Provision.Of("packs/dotnet/application", "inject-the-execution-context-instead-of-reading-ambient-state");

    /// <summary>The provision the related descriptors enforce: build collaborators through the container (litespec/core/backend-application#build-collaborators-through-the-container).</summary>
    private static readonly Provision ContainerBuiltCollaborators = Provision.Of("core/backend-application", "build-collaborators-through-the-container");
    /// <summary>The provision the related descriptors enforce: point code and tests up to records (litespec/core/system#point-code-and-tests-up-to-records).</summary>
    private static readonly Provision PointToRecords = Provision.Of("core/system", "point-code-and-tests-up-to-records");
    /// <summary>The provision the related descriptors enforce: construct aggregate parts only inside the root (litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root).</summary>
    private static readonly Provision AggregateConstruction = Provision.Of("packs/dotnet/domain", "construct-aggregate-parts-only-inside-the-root");
    /// <summary>The provision the related descriptors enforce: model child entities as sealed classes (litespec/packs/dotnet/domain#model-child-entities-as-sealed-classes).</summary>
    private static readonly Provision ChildEntities = Provision.Of("packs/dotnet/domain", "model-child-entities-as-sealed-classes");
    /// <summary>The provision the related descriptors enforce: reference other aggregates by typed identifier (litespec/packs/dotnet/domain#reference-other-aggregates-by-typed-identifier).</summary>
    private static readonly Provision TypedAggregateRefs = Provision.Of("packs/dotnet/domain", "reference-other-aggregates-by-typed-identifier");
    /// <summary>The provision the related descriptors enforce: declare each pipeline concern in its own class (litespec/workspace/design#declare-each-pipeline-concern-in-its-own-class).</summary>
    private static readonly Provision PipelineConcern = Provision.Of("workspace/design", "declare-each-pipeline-concern-in-its-own-class");
    /// <summary>The provision the related descriptors enforce: plug modules into the platform through contributions (litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions).</summary>
    private static readonly Provision PlatformContributions = Provision.Of("packs/dotnet/architecture", "plug-modules-into-the-platform-through-contributions");
    /// <summary>The provision the related descriptors enforce: expose only contracts and the entry point (litespec/packs/dotnet/architecture#expose-only-contracts-and-the-entry-point).</summary>
    private static readonly Provision ModuleSurface = Provision.Of("packs/dotnet/architecture", "expose-only-contracts-and-the-entry-point");
    /// <summary>The provision the related descriptors enforce: produce file formats in infrastructure (litespec/core/backend-architecture#produce-file-formats-in-infrastructure).</summary>
    private static readonly Provision FileFormats = Provision.Of("core/backend-architecture", "produce-file-formats-in-infrastructure");
    /// <summary>The provision the read-model write descriptor enforces: place each read model in its top-level read models folder (litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder).</summary>
    private static readonly Provision ReadModelHome = Provision.Of("packs/dotnet/architecture", "place-each-read-model-in-its-top-level-read-models-folder");
    /// <summary>The provision the platform leak descriptor enforces: name no business identifier in the platform (litespec/packs/dotnet/architecture#name-no-business-identifier-in-the-platform).</summary>
    private static readonly Provision PlatformNamesNoModule = Provision.Of("packs/dotnet/architecture", "name-no-business-identifier-in-the-platform");
    /// <summary>The provision the MCP placement descriptor enforces: place MCP tool adapters in the Mcp folder (litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder).</summary>
    private static readonly Provision McpToolHome = Provision.Of("packs/dotnet/api", "place-mcp-tool-adapters-in-the-mcp-folder");
    /// <summary>The provision the typed route identifier descriptor enforces: bind typed identifiers with parsable routes (litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes).</summary>
    private static readonly Provision ParsableRouteIdentifiers = Provision.Of("packs/dotnet/api", "bind-typed-identifiers-with-parsable-routes");
    /// <summary>The provision the session binding descriptor enforces: bind session and workspace with a shared parameter binder (litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder).</summary>
    private static readonly Provision SessionBinder = Provision.Of("packs/dotnet/api", "bind-session-and-workspace-with-a-shared-parameter-binder");
    /// <summary>The provision the typed result descriptor enforces: return typed results from each endpoint (litespec/packs/dotnet/api#return-typed-results-from-each-endpoint).</summary>
    private static readonly Provision TypedEndpointResults = Provision.Of("packs/dotnet/api", "return-typed-results-from-each-endpoint");
    /// <summary>The provision the related descriptors enforce: avoid primary constructors on classes and structs (litespec/workspace/naming#avoid-primary-constructors-on-classes-and-structs).</summary>
    private static readonly Provision NoPrimaryConstructors = Provision.Of("workspace/naming", "avoid-primary-constructors-on-classes-and-structs");
    /// <summary>The provision the related descriptors enforce: read .NET code through the stack reader (litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader).</summary>
    private static readonly Provision DeclaredStyle = Provision.Of("packs/dotnet/stack", "read-net-code-through-the-stack-reader");
    /// <summary>The provision the related descriptors enforce: generate runtime values from the records (litespec/packs/dotnet/stack#generate-runtime-values-from-the-records).</summary>
    private static readonly Provision RuntimeValues = Provision.Of("packs/dotnet/stack", "generate-runtime-values-from-the-records");
    /// <summary>The provision the related descriptors enforce: name aggregate parts after their root (litespec/packs/dotnet/domain#name-aggregate-parts-after-their-root).</summary>
    private static readonly Provision AggregateRootPrefixes = Provision.Of("packs/dotnet/domain", "name-aggregate-parts-after-their-root");
    /// <summary>The provision the related descriptors enforce: declare shared domain contracts once in the kernel (litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel).</summary>
    private static readonly Provision KernelContractOwnership = Provision.Of("packs/dotnet/domain", "declare-shared-domain-contracts-once-in-the-kernel");
    /// <summary>The provision the related descriptors enforce: separate input validation from invariants (litespec/core/backend-application#separate-input-validation-from-invariants).</summary>
    private static readonly Provision SeparateInputValidation = Provision.Of("core/backend-application", "separate-input-validation-from-invariants");
    /// <summary>The provision the related descriptors enforce: version every stored aggregate (litespec/core/backend-persistence#version-every-stored-aggregate).</summary>
    private static readonly Provision VersionedAggregates = Provision.Of("core/backend-persistence", "version-every-stored-aggregate");
    /// <summary>The provision the related descriptors enforce: enforce every claimed layer to equal depth (litespec/core/principles#enforce-every-claimed-layer-to-equal-depth).</summary>
    private static readonly Provision EqualLayerDepth = Provision.Of("core/principles", "enforce-every-claimed-layer-to-equal-depth");
    /// <summary>The provision the related descriptors enforce: check resolved semantics and fail loudly on unknown shapes (litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes).</summary>
    private static readonly Provision FailLoudClassification = Provision.Of("core/designing", "check-resolved-semantics-and-fail-loudly-on-unknown-shapes");
    /// <summary>The LS1001 descriptor: Domain references an outer-layer concern.</summary>
    public static readonly DiagnosticDescriptor LS1001 = Create("LS1001", DomainCategory, DomainOuterLayers,
        "Domain references an outer-layer concern",
        "Domain uses '{0}' from '{1}', an outer-layer concern",
        "Domain references only the .NET base class library and project-owned Domain types: no persistence, web, messaging, mediator, logging, configuration, dependency injection, serialization, or Application, Ports, Infrastructure or WebApi type.");

    /// <summary>The LS1002 descriptor: Domain declares an enum.</summary>
    public static readonly DiagnosticDescriptor LS1002 = Create("LS1002", DomainCategory, ClosedSets,
        "Domain declares an enum",
        "Enum '{0}' models a closed set; use an abstract record with sealed cases and a stable Code",
        "A closed set of domain values is an abstract record base with one sealed record per case, exposing a stable Code and converting labels through FromCode.");

    /// <summary>The LS1003 descriptor: Aggregate has no State record.</summary>
    public static readonly DiagnosticDescriptor LS1003 = Create("LS1003", DomainCategory, StateRecords,
        "Aggregate has no State record",
        "Aggregate '{0}' exposes no State property typed as an abstract record",
        "An aggregate exposes its lifecycle only through one State property backed by an abstract {Aggregate}State record.",
        compilationEnd: true);

    /// <summary>The LS1004 descriptor: State case is not sealed.</summary>
    public static readonly DiagnosticDescriptor LS1004 = Create("LS1004", DomainCategory, StateRecords,
        "State case is not sealed",
        "State case '{0}' derives from '{1}' but is not sealed",
        "Each per-state record is sealed, so the set of states is closed; a switch over the states keeps a discard arm because the compiler does not check that it covers every sealed case.",
        compilationEnd: true);

    /// <summary>The LS1005 descriptor: Domain throws a non-Domain exception.</summary>
    public static readonly DiagnosticDescriptor LS1005 = Create("LS1005", DomainCategory, DomainExceptions,
        "Domain throws a non-Domain exception",
        "Domain throws '{0}'; reject a business violation with a DomainException subclass",
        "A rejected business rule throws a DomainException subclass named {DomainType}{Reason}Exception with a stable code. Argument guards may throw ArgumentException and its subclasses.");

    /// <summary>The LS1006 descriptor: Domain exception is open, lacks Code, is nested, or is outside the flat Exceptions folder.</summary>
    public static readonly DiagnosticDescriptor LS1006 = Create("LS1006", DomainCategory, DomainExceptions,
        "Domain exception is open, lacks Code, is nested, or is outside the flat Exceptions folder",
        "Domain exception '{0}' must be sealed, inherit DomainException, carry a stable Code property, be top-level (not nested), and sit directly in a flat Domain/{{Aggregate}}/Exceptions/ folder",
        "A DomainException subclass is sealed, inherits DomainException, exposes its stable refusal Code property, is declared top-level, and sits directly in a flat Domain/{Aggregate}/Exceptions/ folder with no nested subfolder (or Domain/Exceptions/ in a Kernel project). LS1024 owns the DomainException suffix.");

    /// <summary>The LS1007 descriptor: Domain event is not an immutable sealed class.</summary>
    public static readonly DiagnosticDescriptor LS1007 = Create("LS1007", DomainCategory, DomainEvents,
        "Domain event is not an immutable sealed class",
        "Domain event '{0}' must be a sealed immutable class implementing IDomainEvent with an explicit constructor and no settable members",
        "A domain event is a sealed immutable class with an explicit constructor (no primary constructor), init-only or get-only properties, no settable members, implementing IDomainEvent and carrying business data only. LS2031 owns the event name suffix.");

    /// <summary>The LS1008 descriptor: Domain uses binary floating point.</summary>
    public static readonly DiagnosticDescriptor LS1008 = Create("LS1008", DomainCategory, ExactQuantities,
        "Domain uses binary floating point",
        "'{0}' is typed '{1}'; use decimal or a value object for exact quantities",
        "A Domain type keeps double and float out of monetary amounts, rates applied to them, and quantities compared for exact equality.");

    /// <summary>The LS1009 descriptor: Domain reads a nondeterministic value.</summary>
    public static readonly DiagnosticDescriptor LS1009 = Create("LS1009", DomainCategory, Nondeterminism,
        "Domain reads a nondeterministic value",
        "Domain reads '{0}'; pass time, randomness and new identifiers in as arguments",
        "Domain behavior receives time, randomness and new identifiers as arguments and reads no clock.");

    /// <summary>The LS1010 descriptor: Repository exposes a query surface.</summary>
    public static readonly DiagnosticDescriptor LS1010 = Create("LS1010", DomainCategory, Repositories,
        "Repository exposes a query surface",
        "Repository '{0}' exposes '{1}'; return aggregates and Domain types only",
        "A repository interface exposes only aggregate and Domain types for one aggregate root, without IQueryable, a session, or a generic CRUD surface.");

    /// <summary>The LS1011 descriptor: Public Domain contract is undocumented.</summary>
    public static readonly DiagnosticDescriptor LS1011 = Create("LS1011", DomainCategory, DomainDocumentation,
        "Public Domain contract is undocumented",
        "Public Domain member '{0}' has no XML documentation",
        "Every public Domain type and member carries XML documentation stating the business constraint, result, or failure it represents.");

    /// <summary>The LS1012 descriptor: Identifier is not a strongly typed value.</summary>
    public static readonly DiagnosticDescriptor LS1012 = Create("LS1012", DomainCategory, TypedIdentifiers,
        "Identifier is not a strongly typed value",
        "Identifier '{0}' must be a readonly record struct wrapping one Guid, implementing ITypedId and IParsable, with only a private constructor, a Guid.Empty guard, and no implicit conversion",
        "An aggregate identity is a readonly record struct wrapping one version 7 Guid, implementing ITypedId and IParsable<TId>, with only a private constructor, a Guid.Empty guard, and no implicit conversion, primitive alias, or public parameterless creation path.");

    /// <summary>The LS1013 descriptor: Switch leaves a sealed case to its discard arm.</summary>
    public static readonly DiagnosticDescriptor LS1013 = Create("LS1013", DomainCategory, StateRecords,
        "Switch leaves a sealed case to its discard arm",
        "Switch on '{0}' leaves '{1}' to its discard arm; handle every sealed case explicitly",
        "A switch over an abstract state or closed-set record gives every sealed case its own arm and keeps the discard arm for values outside the sealed set. The compiler does not check the switch, so a case left to the discard arm reaches it at run time.");

    /// <summary>The LS1014 descriptor: Aggregate part constructed outside its Domain folder.</summary>
    public static readonly DiagnosticDescriptor LS1014 = Create("LS1014", DomainCategory, AggregateConstruction,
        "Aggregate part constructed outside its Domain folder",
        "'{0}' belongs to the '{1}' aggregate; construct it through the root instead of here",
        "Outside the aggregate's Domain folder, callers reach the aggregate only through the root's named factories and methods with plain inputs and never construct its AggregateRoot or Entity types. A same-module Application handler, validator, or context loader may construct and throw a declared DomainException type from the aggregate's Exceptions folder, and the aggregate's own repository may throw its not-found refusal. No Domain/Services/Models folder supplies an allowed input type.");

    /// <summary>The LS1015 descriptor: Aggregate type exposes public mutation.</summary>
    public static readonly DiagnosticDescriptor LS1015 = Create("LS1015", DomainCategory, ChildEntities,
        "Aggregate type exposes public mutation",
        "'{0}' belongs to the '{1}' aggregate; {2}",
        "Aggregate roots, child entities, and value objects expose no public or internal setters, no public constructors, and no mutable collections.");

    /// <summary>The LS1016 descriptor: Aggregate references another aggregate by object.</summary>
    public static readonly DiagnosticDescriptor LS1016 = Create("LS1016", DomainCategory, TypedAggregateRefs,
        "Aggregate references another aggregate by object",
        "'{0}' is typed as '{1}' of the '{2}' aggregate; reference it by its typed id",
        "An aggregate references another aggregate by its typed id only, never by object reference.");

    /// <summary>The LS1017 descriptor: Validated value type offers no non-throwing parse.</summary>
    public static readonly DiagnosticDescriptor LS1017 = Create("LS1017", DomainCategory, NonThrowingParse,
        "Validated value type offers no non-throwing parse",
        "'{0}' validates in its constructor and offers no non-throwing parse; add a TryParse the serializer and the API boundary can call",
        "A typed identifier or value type whose constructor throws on invalid input offers a non-throwing parse, so the serializer and the API boundary read invalid input without throwing.");

    /// <summary>The LS1018 descriptor: Static helper class in Domain.</summary>
    public static readonly DiagnosticDescriptor LS1018 = Create("LS1018", DomainCategory, StaticHelpers,
        "Static helper class in Domain",
        "'{0}' holds only static members in Domain; make it a value object method, a closed set, a method on the aggregate root, an injected Domain service, or move it out of Domain",
        "Domain holds no procedural static class. A single-value check or calculation is a method or factory of a value object, a set of named constants is a closed set, a rule over one aggregate is a method on its root, a rule over several aggregates is an injected Domain service, and a report shaper or cross-aggregate read moves to Application. A class that declares only static members counts as a static helper too. A class whose members are all extension methods is allowed.");

    /// <summary>The LS1019 descriptor: Asynchronous method in Domain.</summary>
    public static readonly DiagnosticDescriptor LS1019 = Create("LS1019", DomainCategory, AsynchronousReads,
        "Asynchronous method in Domain",
        "'{0}' returns a task in Domain; only repository interfaces declare asynchronous members",
        "Domain decides from values already loaded, so no Domain method returns Task, ValueTask or IAsyncEnumerable or is marked async. Only a repository interface named I*Repository declares asynchronous members; Application loads what Domain needs before it calls the root.");

    /// <summary>The LS1020 descriptor: Stateless class instantiated to call a procedure.</summary>
    public static readonly DiagnosticDescriptor LS1020 = Create("LS1020", DomainCategory, StaticHelpers,
        "Stateless class instantiated to call a procedure",
        "'{0}' creates '{1}', a class with no state, only to call it; put the rule on the aggregate root, its value objects, or an injected Domain service",
        "A Domain or Application file never creates a stateless class to call a procedure on it. The rule lives on the aggregate root or its value objects, or in a Domain service the container injects.");

    /// <summary>The LS1021 descriptor: Static pass-through method on an aggregate root.</summary>
    public static readonly DiagnosticDescriptor LS1021 = Create("LS1021", DomainCategory, StaticHelpers,
        "Static pass-through method on an aggregate root",
        "Aggregate root '{0}' declares static method '{1}', which {2}; move the check into the root's use-case act or inject the Domain service",
        "An aggregate root declares no public static method that returns or throws a Domain exception or delegates to a Domain service. Factories that return the root stay allowed.");

    /// <summary>The LS1022 descriptor: Domain aggregate type lacks its aggregate root prefix.</summary>
    public static readonly DiagnosticDescriptor LS1022 = Create("LS1022", DomainCategory, AggregateRootPrefixes,
        "Domain aggregate type lacks its aggregate root prefix",
        "Type '{0}' sits under aggregate '{1}' and must start with '{2}'",
        "Every type declared under Domain/{Plural}/ starts with the aggregate root name (or I{AggregateRoot} for its repository interface), so every aggregate-owned type is globally unambiguous.");

    /// <summary>The LS1023 descriptor: Domain service name or placement is wrong.</summary>
    public static readonly DiagnosticDescriptor LS1023 = Create("LS1023", DomainCategory, RoleSuffixes,
        "Domain service name or placement is wrong",
        "'{0}' {1}",
        "Every domain service class in Domain/Services/ ends in DomainService with no stacked ServiceDomainService suffix, is sealed and not static, holds no mutable instance state, injects no I*Repository interface and no Ports interface and no other outer-layer dependency, takes at most 3 Domain-only constructor dependencies, declares at most 3 public methods, and holds at most 150 executable lines; no type outside Domain/Services/ ends in DomainService.");

    /// <summary>The LS1024 descriptor: Domain exception lacks DomainException suffix.</summary>
    public static readonly DiagnosticDescriptor LS1024 = Create("LS1024", DomainCategory, DomainExceptions,
        "Domain exception lacks DomainException suffix",
        "Domain exception '{0}' must inherit DomainException and end in 'DomainException'",
        "Every exception in Domain/{Plural}/Exceptions/ inherits DomainException and is named {AggregateRoot}{Refusal}DomainException.");

    /// <summary>The LS1025 descriptor: Closed-set record lacks Code property or FromCode factory.</summary>
    public static readonly DiagnosticDescriptor LS1025 = Create("LS1025", DomainCategory, ClosedSets,
        "Closed-set record lacks Code or FromCode contract",
        "Closed-set record '{0}' must expose a string Code property and a static FromCode or TryFromCode factory",
        "Every abstract closed-set record in Domain exposes a string Code property and a static FromCode or TryFromCode factory returning the closed-set type.");

    /// <summary>The LS1026 descriptor: Shared Kernel contract redeclared outside the Kernel assembly.</summary>
    public static readonly DiagnosticDescriptor LS1026 = Create("LS1026", DomainCategory, KernelContractOwnership,
        "Shared Domain contract declared outside Kernel",
        "Type '{0}' redeclares a shared Kernel contract outside the Kernel assembly",
        "AggregateRoot<T>, Entity<T>, IDomainEvent, DomainException, and Money are declared once in the Kernel assembly and referenced by modules.");

    /// <summary>The LS1027 descriptor: Aggregate declares a dummy overload.</summary>
    public static readonly DiagnosticDescriptor LS1027 = Create("LS1027", DomainCategory, StaticHelpers,
        "Aggregate declares a dummy overload",
        "'{0}' declares dummy overload '{1}': {2}",
        "An aggregate root declares no public pass-through overload that only forwards to another overload by casting or wrapping an argument, and no public method that takes a type from an Application namespace. Callers use the underlying overload with plain Domain inputs.");

    /// <summary>The LS1028 descriptor: Aggregate root exceeds cohesion budget.</summary>
    public static readonly DiagnosticDescriptor LS1028 = Create("LS1028", DomainCategory, AggregateCohesion,
        "Aggregate root exceeds cohesion budget",
        "Aggregate root '{0}' {1}",
        "An aggregate root stays within 500 executable lines and 25 public members summed across all partial declarations. Extract domain policies, value objects, or a separate aggregate boundary when a root outgrows its cohesion budget.",
        compilationEnd: true);

    /// <summary>The LS2001 descriptor: Implementation type is not internal sealed.</summary>
    public static readonly DiagnosticDescriptor LS2001 = Create("LS2001", LayersCategory, InternalImplementations,
        "Implementation type is not internal sealed",
        "'{0}' is an implementation type and must be declared internal sealed",
        "A handler, validator, definition, persistence implementation, or endpoint implementation is declared internal sealed.");

    /// <summary>The LS2003 descriptor: WebApi uses an MVC controller.</summary>
    public static readonly DiagnosticDescriptor LS2003 = Create("LS2003", LayersCategory, NoControllers,
        "WebApi uses an MVC controller",
        "'{0}' derives from '{1}'; map one IEndpoint per operation instead",
        "A WebApi project never routes requests through MVC controllers or ControllerBase.");

    /// <summary>The LS2004 descriptor: Command handler writes through a document session or database context.</summary>
    public static readonly DiagnosticDescriptor LS2004 = Create("LS2004", LayersCategory, RepositoryWrites,
        "Command handler writes through a document session or database context",
        "Command handler '{0}' uses '{1}'; stage aggregate writes through a Domain repository",
        "A command handler reaches persistence only through a Domain repository, never through IDocumentSession or DbContext.");

    /// <summary>The LS2005 descriptor: Handler name lacks its command or query suffix.</summary>
    public static readonly DiagnosticDescriptor LS2005 = Create("LS2005", LayersCategory, RoleSuffixes,
        "Handler name lacks its command or query suffix",
        "'{0}' implements '{1}' and must end in '{2}'",
        "A command handler is named {UseCase}CommandHandler and a query handler {UseCase}QueryHandler, so the model builder discovers each handler from its file name.");

    /// <summary>The LS2006 descriptor: Endpoint name lacks its suffix.</summary>
    public static readonly DiagnosticDescriptor LS2006 = Create("LS2006", LayersCategory, RoleSuffixes,
        "Endpoint name lacks its suffix",
        "'{0}' implements 'IEndpoint' and must end in 'Endpoint'",
        "An endpoint is named {UseCase}Endpoint, so the model builder discovers each endpoint from its file name.");

    /// <summary>The LS2007 descriptor: Reaction or job name hides its kind.</summary>
    public static readonly DiagnosticDescriptor LS2007 = Create("LS2007", LayersCategory, RoleSuffixes,
        "Reaction or job name hides its kind",
        "'{0}' is a {1} and must be named '{2}'",
        "A reaction is named {Action}On{Fact}EventHandler and a job is named {Job}Job, so the model builder discovers each reaction or job by name.");

    /// <summary>The LS2009 descriptor: Result part not named after its result.</summary>
    public static readonly DiagnosticDescriptor LS2009 = Create("LS2009", LayersCategory, ResultParts,
        "Message part not named after its owner",
        "'{0}' belongs to '{1}' and must start with '{1}'",
        "A type declared in the namespace of a message, read model or transport model, or in its Inputs, Outputs, Requests, Responses or Models child namespace, is named after that owner, as {Owner}{Part}. The owners are the Command, CommandResult, Query, QueryResult, DomainEvent, ModuleEvent, IntegrationEvent, read model, Request, Response, McpToolInput and McpToolOutput types. The handler, validator and definition types keep their own names.");

    /// <summary>The LS2010 descriptor: Repository variable not named after its interface.</summary>
    public static readonly DiagnosticDescriptor LS2010 = Create("LS2010", LayersCategory, RepositoryVariables,
        "Repository variable not named after its interface",
        "'{0}' is typed '{1}' and must be named '{2}'",
        "A repository parameter, field, or local is named after its interface without the I prefix, ending in Repository, such as loanRepository for ILoanRepository. A field may carry a leading underscore.");

    /// <summary>The LS2011 descriptor: Query handler takes a repository.</summary>
    public static readonly DiagnosticDescriptor LS2011 = Create("LS2011", LayersCategory, QueryProjection,
        "Query handler takes a repository",
        "Query handler '{0}' takes repository '{1}'; project through the read session instead",
        "A query handler projects directly through the read session and takes no domain repository.");

    /// <summary>The LS2012 descriptor: Handler authorizes itself.</summary>
    public static readonly DiagnosticDescriptor LS2012 = Create("LS2012", LayersCategory, TargetAuthorization,
        "Handler authorizes itself",
        "Handler '{0}' authorizes itself with '{1}'; the authorization guard authorizes every message",
        "A command or query handler never throws the forbidden refusal itself and never takes the authorization guard; the authorization guard authorizes every message from the access its record declares.");

    /// <summary>The LS2013 descriptor: Audit value read from the message in the handler.</summary>
    public static readonly DiagnosticDescriptor LS2013 = Create("LS2013", LayersCategory, AuditValues,
        "Audit value read from the message in the handler",
        "'{0}' reads only the message; declare the audit value beside the message",
        "A command handler adds only the audit values it learns while running; a value read from the message is declared beside the message, so the pipeline records it on every outcome.");

    /// <summary>The LS2014 descriptor: Command handler finds or creates.</summary>
    public static readonly DiagnosticDescriptor LS2014 = Create("LS2014", LayersCategory, OutcomePath,
        "Command handler finds or creates",
        "Command handler '{0}' finds and creates '{1}'; run a query, then send the command that fits",
        "Each command implements one use case with one success path; a flow that either finds or creates a record is two use cases that the boundary owning the flow chooses between.");

    /// <summary>The LS2015 descriptor: Command handler changes records in a loop.</summary>
    public static readonly DiagnosticDescriptor LS2015 = Create("LS2015", LayersCategory, PerRecordWork,
        "Command handler changes records in a loop",
        "Command handler '{0}' calls '{1}' in a loop; a job runs one command per record",
        "A command handler never changes records in a loop; work over many records is a job that runs one command per record, each in its own unit of work.");

    /// <summary>The LS2016 descriptor: Handler takes a pipeline-owned collaborator.</summary>
    public static readonly DiagnosticDescriptor LS2016 = Create("LS2016", LayersCategory, UniquenessOutOfHandlers,
        "Handler takes a pipeline-owned collaborator",
        "Handler '{0}' takes '{1}', which the pipeline owns",
        "A command or query handler takes no pipeline-owned collaborator through its constructor; the unit of work, idempotency store, outbox, and uniqueness claim service belong to the pipeline.");

    /// <summary>The LS2018 descriptor: Application, Ports or WebApi names a type outside its layer.</summary>
    public static readonly DiagnosticDescriptor LS2018 = Create("LS2018", LayersCategory, RespectLayerDirection,
        "File names a type outside its layer",
        "{0} uses '{1}', {2}",
        "An Application file names no Infrastructure or WebApi type, no ASP.NET Core type, and no HttpContext. A Ports file names no Application, Infrastructure or WebApi type, no ASP.NET Core type, and no HttpContext. A WebApi file names no Infrastructure or Ports type, no repository, and no Domain type other than typed identifiers and shared-kernel values.");

    /// <summary>The LS2019 descriptor: Use case names a type of another use case.</summary>
    public static readonly DiagnosticDescriptor LS2019 = Create("LS2019", LayersCategory, UseCaseIsolation,
        "Use case names a type of another use case",
        "'{0}' lives in use case folder '{1}', which this use case may not name",
        "A use case folder names no type declared in another use case folder, the message and result of another use case included. A reaction or job sits in the folder of the use case it runs, so it names no other use case's type either.");

    /// <summary>The LS2020 descriptor: Module names a type outside another module's Contracts.</summary>
    public static readonly DiagnosticDescriptor LS2020 = Create("LS2020", LayersCategory, ModuleContracts,
        "Module names a type outside another module's Contracts",
        "'{0}' lives in module '{1}' outside its Contracts folder",
        "A module names another module's types only through its Contracts folder, including through global using directives.");

    /// <summary>The LS2021 descriptor: A type holds a mediator its role may not hold.</summary>
    public static readonly DiagnosticDescriptor LS2021 = Create("LS2021", LayersCategory, CommandHandlerStages,
        "Message Sent Outside an Entry Point",
        "'{0}' holds '{1}', {2}",
        "A command or query handler holds the query mediator to send another module's public query. A reaction, a job, or a process orchestrator holds the command and query mediators. No module type holds the event mediator: only the pipeline publishes events. A use case handler loads, calls one act, and stages; follow-on work runs from a reaction, a job, or a process orchestrator after the commit.");

    /// <summary>The LS2022 descriptor: User code publishes an event.</summary>
    public static readonly DiagnosticDescriptor LS2022 = Create("LS2022", LayersCategory, EmitAfterCommit,
        "Event Published by User Code",
        "'{0}' publishes events from user code; the pipeline publishes the integration event a raised domain event translates",
        "Only the pipeline publishes an outbound integration event. A use case raises a domain event, and the pipeline stages each integration event that translates it in the same commit. User code holds no event mediator and no event publisher.");

    /// <summary>The LS2023 descriptor: Class implements two message definitions.</summary>
    public static readonly DiagnosticDescriptor LS2023 = Create("LS2023", LayersCategory, PipelineConcern,
        "Class implements two message definitions",
        "'{0}' implements {1} message definitions; {2}",
        "Each pipeline declaration sits in its own class: one class implements exactly one LiteBus message definition contract, never two concerns such as authorization and audit.");

    /// <summary>The LS2024 descriptor: Module holds platform-owned capability code.</summary>
    public static readonly DiagnosticDescriptor LS2024 = Create("LS2024", LayersCategory, PlatformContributions,
        "Module holds platform-owned capability code",
        "'{0}' {1}",
        "A module plugs into the platform by contributing data, never by copying platform code: store and serializer setup, guard evaluation and converters live in the platform.");

    /// <summary>The LS2025 descriptor: An adapter names a type outside its layer.</summary>
    public static readonly DiagnosticDescriptor LS2025 = Create("LS2025", LayersCategory, RespectLayerDirection,
        "Adapter names a type outside its layer",
        "Adapter uses '{0}', {1}",
        "An adapter in Infrastructure/{Port}/ implements its port from platform and library types. It names no Domain type outside typed identifiers, shared-kernel values and the types the interfaces of the ports it implements name in their member signatures, and no WebApi type.");

    /// <summary>The LS2026 descriptor: Model duplicated across two homes.</summary>
    public static readonly DiagnosticDescriptor LS2026 = Create("LS2026", LayersCategory, UseCaseIsolation,
        "Model duplicated across two homes",
        "'{0}' in '{1}' duplicates the model in '{2}'{3}",
        "A shape two use cases or value folders need is declared once beside the aggregate they share, or referenced from the Kernel when it is a shared value. Copying it into multiple folders breaks isolation.",
        compilationEnd: true);

    /// <summary>The LS2027 descriptor: Application does infrastructure work.</summary>
    public static readonly DiagnosticDescriptor LS2027 = Create("LS2027", LayersCategory, FileFormats,
        "Application does infrastructure work",
        "'{0}' from '{1}' does file, archive or document work in Application; move it behind a port into Infrastructure",
        "Producing a file format, rendering and parsing are Infrastructure behind an Application port, even when they use only the base class library.");

    /// <summary>The LS2028 descriptor: Module exposes a public type outside Contracts.</summary>
    public static readonly DiagnosticDescriptor LS2028 = Create("LS2028", LayersCategory, ModuleSurface,
        "Module exposes a public type outside Contracts",
        "'{0}' is public outside Contracts; keep module types internal behind the '{1}' entry type",
        "In one project per module only the Contracts project and the module entry type are public. Every other module type stays internal, so the compiler enforces the module boundary.");

    /// <summary>The LS2029 descriptor: File names a contract type outside its layer.</summary>
    public static readonly DiagnosticDescriptor LS2029 = Create("LS2029", LayersCategory, RespectLayerDirection,
        "File names a contract type outside its layer",
        "{0} uses '{1}', {2}",
        "A handler, a reaction, or a job names another module's public query or query result to send it through the query mediator, and only a reaction or a job names another module's public command or command result. Every other module file names no public query, public command or result of another module's Contracts project. A Platform file names no module identifier.");

    /// <summary>The LS2030 descriptor: Contracts project declares an interface.</summary>
    public static readonly DiagnosticDescriptor LS2030 = Create("LS2030", LayersCategory, ContractsData,
        "Contracts project declares an interface",
        "'{0}' is an interface in a Contracts project; a Contracts project publishes data only",
        "A Contracts project publishes data only: identifiers, facts, and public queries grouped by aggregate. It declares no interface.");

    /// <summary>The LS2031 descriptor: Event name lacks its kind suffix.</summary>
    public static readonly DiagnosticDescriptor LS2031 = Create("LS2031", LayersCategory, EventKindSuffixes,
        "Event name lacks its kind suffix",
        "'{0}' is a {1} and must end in '{2}'",
        "A domain event ends in DomainEvent, a module event in ModuleEvent, and an integration event in IntegrationEvent, so the name states which contract the type carries.");

    /// <summary>The LS2032 descriptor: Queryable Contains over typed identifiers.</summary>
    public static readonly DiagnosticDescriptor LS2032 = Create("LS2032", LayersCategory, TypedIdentifierQueryValues,
        "Queryable Contains over typed identifiers",
        "'{0}' is a collection of typed identifier '{1}'; compare the underlying value in the query instead",
        "A Contains inside a queryable expression compares the underlying value of each typed identifier, never the identifier itself, because the database driver cannot send a typed identifier collection as a parameter.");

    /// <summary>The LS2033 descriptor: LoadMany on a typed-identifier document.</summary>
    public static readonly DiagnosticDescriptor LS2033 = Create("LS2033", LayersCategory, TypedIdentifierDocumentLoads,
        "LoadMany on a typed-identifier document",
        "'{0}' cannot load many '{1}' documents identified by a typed identifier; load one at a time or query by the underlying value",
        "Marten refuses a multi-load of documents whose id member is a typed identifier, so the read loads one document at a time or queries by the underlying value.");

    /// <summary>The LS2034 descriptor: Mediator call without explicit mediation settings.</summary>
    public static readonly DiagnosticDescriptor LS2034 = Create("LS2034", LayersCategory, HandlerMediationSettings,
        "Mediator call without explicit mediation settings",
        "'{0}' calls '{1}' with no explicit mediation settings; the handler runs with no caller, so name the identity the nested use case runs under",
        "An event handler runs with no caller, so each command or query it dispatches names the mediation settings carrying the identity the nested use case runs under.");

    /// <summary>The LS2035 descriptor: Unknown record thrown as a generic exception.</summary>
    public static readonly DiagnosticDescriptor LS2035 = Create("LS2035", LayersCategory, UnknownRecordRefusals,
        "Unknown record thrown as a generic exception",
        "'{0}' returned no record; refuse the unknown record instead of throwing '{1}'",
        "A null check on a value returned by a load, find or lookup call on a repository or session refuses the unknown record with its not-found refusal, never with a generic exception.");

    /// <summary>The LS2036 descriptor: Production code reads the clock directly.</summary>
    public static readonly DiagnosticDescriptor LS2036 = Create("LS2036", LayersCategory, ProductionClockReads,
        "Production code reads the clock directly",
        "'{0}' reads the clock directly; read the pipeline timestamp instead",
        "Production code outside Domain reads time from the pipeline timestamp or an injected clock, never from the static clock, so one message answers to one time.");

    /// <summary>The LS2037 descriptor: Identity value read in a queryable expression.</summary>
    public static readonly DiagnosticDescriptor LS2037 = Create("LS2037", LayersCategory, TypedIdentifierUnderlyingValues,
        "Identity value read in a queryable expression",
        "'{0}' reads its identity '{1}' by value inside a queryable expression; compare the identifier itself or page in memory",
        "A queryable expression never reads the underlying value of the document's own typed identifier, because the document store cannot translate the member chain on its identity member.");

    /// <summary>The LS2038 descriptor: Module references a variant set.</summary>
    public static readonly DiagnosticDescriptor LS2038 = Create("LS2038", LayersCategory, RulebookThroughModel,
        "Module references a variant set",
        "'{0}' lives in variant set '{1}'; read rules through the rulebook model",
        "A module reads rules through the rulebook model, never by naming a type of a variant set project. Only hosts reference a set, to register it.");

    /// <summary>The LS2039 descriptor: Variant set declares logic.</summary>
    public static readonly DiagnosticDescriptor LS2039 = Create("LS2039", LayersCategory, VariantSetData,
        "Variant set declares logic",
        "'{0}' declares logic; a variant set holds only rows built through its model's constructors",
        "A variant set holds only rows built through its model's constructors: no branches, loops, switches, calls, or throws. A variant that needs behavior selects a strategy the model declares.");

    /// <summary>The LS2040 descriptor: Rulebook key built from a string literal.</summary>
    public static readonly DiagnosticDescriptor LS2040 = Create("LS2040", LayersCategory, RulebookByRole,
        "Rulebook key built from a string literal",
        "'{0}' builds a rulebook key from a string literal; read rules by role and date",
        "Code outside a variant set reads rules by role and date through the model; it never builds a rulebook key from a string literal.");

    /// <summary>The LS2041 descriptor: Closed-set Code compared or carried as a string literal.</summary>
    public static readonly DiagnosticDescriptor LS2041 = Create("LS2041", LayersCategory, ClosedSets,
        "Closed-set Code compared or carried as a string literal",
        "'{0}' writes the Code of '{1}' as a string literal; {2}",
        "Code outside a closed set names the typed case or a synced constant, never a string literal: a comparison against Code branches on the case type or compares a CodeValue constant, and a refusal carries its code from the synced refusal constant, so a renamed code fails the build instead of reaching production.");

    /// <summary>The LS2042 descriptor: Result not named after its use case and message kind.</summary>
    public static readonly DiagnosticDescriptor LS2042 = Create("LS2042", LayersCategory, ResultNames,
        "Result not named after its use case and message kind",
        "'{0}' is the result of '{1}' and must be named '{2}'",
        "The result of a command named {UseCase}Command is named {UseCase}CommandResult, and the result of a query named {UseCase}Query is named {UseCase}QueryResult, so the result type says which use case and which kind of message produced it.");

    /// <summary>The LS2043 descriptor: Handler exceeds constructor dependency budget.</summary>
    public static readonly DiagnosticDescriptor LS2043 = Create("LS2043", LayersCategory, CommandHandlerStages,
        "Handler exceeds constructor dependency budget",
        "Handler '{0}' injects {1} dependencies, exceeding the maximum of {2}",
        "Keep handlers focused by injecting at most the configured maximum number of business dependencies (excluding IExecutionContext, IParsedMessage<T> and IAuditScope plumbing).");

    /// <summary>The LS2044 descriptor: Ambient execution context read in Application or WebApi.</summary>
    public static readonly DiagnosticDescriptor LS2044 = Create("LS2044", LayersCategory, InjectedExecutionContext,
        "Ambient execution context read directly",
        "'{0}' reads AmbientExecutionContext.Current; inject IExecutionContext instead",
        "Application and WebApi code injects IExecutionContext through the constructor instead of reading AmbientExecutionContext.Current.");

    /// <summary>The LS2045 descriptor: Procedural static class in Application.</summary>
    public static readonly DiagnosticDescriptor LS2045 = Create("LS2045", LayersCategory, StaticHelpers,
        "Procedural static class in Application",
        "Static class '{0}' in Application is not an allowed role (*Mappings, *Cursor, *Schedule, or extensions); move pure business logic to Domain",
        "Pure business rules and calculations belong in stateless Domain policy or service classes, not static Application helper classes.");

    /// <summary>The LS2046 descriptor: Asynchronous read inside a loop.</summary>
    public static readonly DiagnosticDescriptor LS2046 = Create("LS2046", LayersCategory, CommandHandlerStages,
        "Asynchronous read inside a loop",
        "'{0}' performs an asynchronous read ('{1}') inside a loop; batch the read before the loop",
        "Load needed records in one batched query before iterating instead of executing queries or repository reads inside a loop.");

    /// <summary>The LS2047 descriptor: Batch sweep, polling loop, or broad catch inside a command handler.</summary>
    public static readonly DiagnosticDescriptor LS2047 = Create("LS2047", LayersCategory, PerRecordWork,
        "Batch sweep, polling loop, or broad catch in command handler",
        "Command handler '{0}' {1}; move batch sweeps to a Job and drain waits to event-driven signaling or holds",
        "A command handler executes one targeted business act per transaction; batch iteration belongs in a Job dispatching per-record commands.");

    /// <summary>The LS2048 descriptor: Direct instantiation of a Domain service or policy.</summary>
    public static readonly DiagnosticDescriptor LS2048 = Create("LS2048", LayersCategory, ContainerBuiltCollaborators,
        "Direct instantiation of Domain service or policy",
        "Handler '{0}' instantiates Domain collaborator '{1}' with new; inject it through the constructor",
        "Resolve stateless Domain policies and services through dependency injection instead of calling new inside Application handlers.");

    /// <summary>The LS2049 descriptor: Impure Application mapper.</summary>
    public static readonly DiagnosticDescriptor LS2049 = Create("LS2049", LayersCategory, QueryProjection,
        "Application mapper performs I/O or business decisions",
        "Mapper '{0}' {1}; Application mappers must stay synchronous and strictly pure",
        "An Application *Mappings class translates loaded data to results with zero I/O, repositories, sessions, mediators, rulebooks, or DomainException throws.");

    /// <summary>The LS2050 descriptor: Impure inbound message parser.</summary>
    public static readonly DiagnosticDescriptor LS2050 = Create("LS2050", LayersCategory, CommandHandlerStages,
        "Inbound message parser performs I/O or domain lookups",
        "Parser '{0}' depends on '{1}'; message parsers must stay structural and pure",
        "An IMessageParser implementation parses raw primitives into strongly-typed inputs without repositories, IReadDbContext, IQueryMediator, rulebooks, or external ports.");

    /// <summary>The LS2051 descriptor: Impure read-model projection handler.</summary>
    public static readonly DiagnosticDescriptor LS2051 = Create("LS2051", LayersCategory, RespectLayerDirection,
        "Read-model type performs I/O",
        "Read-model type '{0}' depends on '{1}'; types under ReadModels stay pure",
        "A class under ReadModels computes read-model writes purely from the event and current state: it implements no IEventHandler, holds no DbContext, session, repository, mediator or port, and is not static. A reader that queries the store lives in Infrastructure.");

    /// <summary>The LS2052 descriptor: Repository crosses aggregate root boundary.</summary>
    public static readonly DiagnosticDescriptor LS2052 = Create("LS2052", LayersCategory, RepositoryWrites,
        "Repository crosses its aggregate root boundary",
        "Repository '{0}' {1}; a repository touches only its own aggregate root",
        "Keep each aggregate repository focused on its own aggregate root and auxiliary persistence rows, without querying sibling aggregates or calling Domain services.");

    /// <summary>The LS2053 descriptor: Unfiltered full-table load.</summary>
    public static readonly DiagnosticDescriptor LS2053 = Create("LS2053", LayersCategory, QueryProjection,
        "Unfiltered full-table load",
        "'{0}' calls '{1}' directly on an unfiltered table query; add a .Where(...) predicate before loading",
        "Filter persisted sets with an indexed .Where(...) predicate before calling LoadListAsync or LoadListForWriteAsync to prevent multi-tenant full-table scans.");

    /// <summary>The LS2054 descriptor: Event handler writes a read model by hand.</summary>
    public static readonly DiagnosticDescriptor LS2054 = Create("LS2054", LayersCategory, ReadModelHome,
        "Event handler writes a read model by hand",
        "Handler '{0}' calls '{1}' on read model '{2}'; write read models through a projection in ReadModels/",
        "An Application event handler never adds, updates, removes or saves a read-model set. Read models change only through projections in the module's ReadModels/ folder, which the projection runtime applies.");

    /// <summary>The LS2055 descriptor: Platform names a module.</summary>
    public static readonly DiagnosticDescriptor LS2055 = Create("LS2055", LayersCategory, PlatformNamesNoModule,
        "Platform names a module",
        "Platform file '{0}' names module '{1}'; let the module contribute it through its entry point",
        "Platform code references no module namespace and hard-codes no declared module's name in a table, constraint or map; each module contributes its own entries through its entry point.");

    /// <summary>The LS2056 descriptor: MCP tool adapter in WebApi.</summary>
    public static readonly DiagnosticDescriptor LS2056 = Create("LS2056", LayersCategory, McpToolHome,
        "MCP tool adapter in WebApi",
        "'{0}' is an MCP tool adapter or MCP transport type under WebApi/; move it to the module's Mcp/ folder",
        "MCP tool adapters and their input and output types live in the module's Mcp/ folder, never under WebApi/.");

    /// <summary>The LS2057 descriptor: Endpoint binds a raw Guid identifier.</summary>
    public static readonly DiagnosticDescriptor LS2057 = Create("LS2057", LayersCategory, ParsableRouteIdentifiers,
        "Endpoint binds a raw Guid identifier",
        "Endpoint '{0}' binds parameter '{1}' as Guid; bind the typed identifier, which implements IParsable",
        "An endpoint binds each route or query identifier as its typed identifier through IParsable, never as a raw Guid.");

    /// <summary>The LS2058 descriptor: Endpoint reads the session by hand.</summary>
    public static readonly DiagnosticDescriptor LS2058 = Create("LS2058", LayersCategory, SessionBinder,
        "Endpoint reads the session by hand",
        "Endpoint '{0}' reads the session through '{1}'; bind the shared verified session or workspace parameter",
        "An endpoint receives the verified session or workspace through the shared parameter binder and never reads claims or session values itself.");

    /// <summary>The LS2059 descriptor: Endpoint returns an untyped result.</summary>
    public static readonly DiagnosticDescriptor LS2059 = Create("LS2059", LayersCategory, TypedEndpointResults,
        "Endpoint returns an untyped result",
        "Endpoint '{0}' returns '{1}'; return the TypedResults union of every response it sends",
        "An endpoint handler returns a compile-time TypedResults type or Results<...> union, never IResult or Task<IResult>.");

    /// <summary>The LS2060 descriptor: WebApi QueryString or Route binding violates strict attribute rules.</summary>
    public static readonly DiagnosticDescriptor LS2060 = Create("LS2060", LayersCategory, ParsableRouteIdentifiers,
        "WebApi QueryString or Route binding is malformed",
        "'{0}' {1}",
        "A WebApi *QueryString record declares [FromQuery(Name = \"camelCase\")] on every property with no [FromRoute] properties; a *Route record declares [FromRoute] properties only; GET query bindings never use *Filter or *Request.");

    /// <summary>The LS2061 descriptor: Architectural suffix placed in the wrong layer folder.</summary>
    public static readonly DiagnosticDescriptor LS2061 = Create("LS2061", LayersCategory, RoleSuffixes,
        "Architectural suffix placed in the wrong folder",
        "'{0}' in layer '{1}' uses architectural suffix '{2}'; expected home '{3}' (allowed suffixes for {1}: {4})",
        "Every architectural suffix belongs to one fixed folder: a driven port interface I{Capability}{Role} in Ports/{Capability}{Role}/ with Role from the closed singular table Gateway, Client, Store, Reader, Writer, Sender, Parser, Renderer, Scanner, Registry, Provider, *Adapter in Infrastructure/{Port}/, *ReadModel in ReadModels/{Plural}/, *EventHandler in Application/Reactions/On{Event}/, *ProcessOrchestrator and *ProcessState in Application/Processes/{Process}/, and *Configuration, *ModelConfiguration or *StoreConfiguration in Infrastructure/Persistence/. A *Port name is rejected, the Ports folder name equals the interface stem, concrete classes in Ports belong only in the port Models folder, and no Ports type takes an AggregateRoot parameter.");

    /// <summary>The LS2062 descriptor: Handler or repository calls SaveChanges directly.</summary>
    public static readonly DiagnosticDescriptor LS2062 = Create("LS2062", LayersCategory, SingleCommit,
        "Handler or repository commits directly",
        "'{0}' calls '{1}'; leave persistence commits to the command pipeline post-handler",
        "Handlers and repositories stage changes only; the command pipeline post-handler commits once per command.");

    /// <summary>The LS2063 descriptor: Tenant-scoped query omits tenant filter.</summary>
    public static readonly DiagnosticDescriptor LS2063 = Create("LS2063", LayersCategory, TenantScopedRecords,
        "Tenant-scoped query omits tenant filter",
        "Query handler '{0}' queries '{1}' without filtering by tenant or calling ForTenant",
        "Every tenant-scoped query handler filters persistence queries to the verified tenant context.");

    /// <summary>The LS2064 descriptor: Input validator holds outer-layer dependencies or declares no rules.</summary>
    public static readonly DiagnosticDescriptor LS2064 = Create("LS2064", LayersCategory, SeparateInputValidation,
        "Input validator is impure or empty",
        "Validator '{0}' {1}",
        "An Application input validator checks message shape in memory with zero repository, session, mediator, rulebook, or port dependencies and declares at least one validation rule.");

    /// <summary>The LS2065 descriptor: Command handler invokes multiple mutating acts or duplicates state guards.</summary>
    public static readonly DiagnosticDescriptor LS2065 = Create("LS2065", LayersCategory, CommandHandlerStages,
        "Command handler violates single aggregate act discipline",
        "Command handler '{0}' {1}",
        "A command handler invokes at most one state-mutating domain act on its loaded aggregate root and keeps aggregate state-guard branching inside the aggregate.");

    /// <summary>The LS2066 descriptor: Aggregate persistence configuration omits optimistic concurrency.</summary>
    public static readonly DiagnosticDescriptor LS2066 = Create("LS2066", LayersCategory, VersionedAggregates,
        "Aggregate persistence configuration omits optimistic concurrency",
        "Persistence configuration '{0}' for aggregate '{1}' must configure optimistic concurrency",
        "Every stored aggregate configuration enables optimistic concurrency through Marten UseOptimisticConcurrency(true) or EF Core IsConcurrencyToken()/IsRowVersion().");

    /// <summary>The LS2067 descriptor: SaveChanges called outside the single Platform commit post-handler.</summary>
    public static readonly DiagnosticDescriptor LS2067 = Create("LS2067", LayersCategory, SingleCommit,
        "Commit called outside the single Platform commit post-handler",
        "'{0}' calls '{1}' outside the single Platform commit post-handler",
        "Only the single designated Platform commit post-handler commits the scoped persistence session once per command pipeline.");

    /// <summary>The LS2068 descriptor: Production code creates raw HttpClient or omits HTTP client resilience.</summary>
    public static readonly DiagnosticDescriptor LS2068 = Create("LS2068", LayersCategory, EqualLayerDepth,
        "HTTP client lacks explicit timeout and resilience policy",
        "'{0}' {1}",
        "Production code never constructs raw HttpClient instances directly; every AddHttpClient registration configures an explicit Timeout and resilience policy.");

    /// <summary>The LS2069 descriptor: Seed type compiles outside DEBUG.</summary>
    public static readonly DiagnosticDescriptor LS2069 = Create("LS2069", LayersCategory, EqualLayerDepth,
        "Development seed type compiled without DEBUG",
        "Seed type '{0}' must compile only inside #if DEBUG",
        "Every type carrying a seeds mark compiles only in DEBUG builds so development seed code cannot ship in release binaries.");

    /// <summary>The LS2070 descriptor: Document load keyed by the underlying value instead of the typed identifier.</summary>
    public static readonly DiagnosticDescriptor LS2070 = Create("LS2070", LayersCategory, TypedIdentifierDocumentLoads,
        "Document load passes the underlying value instead of the typed identifier",
        "'{0}' passes '{1}' as the identifier of '{2}', whose identifier is '{3}'; pass the typed identifier '{3}'",
        "A Marten load, delete, or exists check on a document whose id member is a typed identifier passes that typed identifier, never its underlying Guid, string, or integer value and never a different typed identifier, because Marten keys the document by the typed identifier.");

    /// <summary>The LS2070 descriptor under its semantic name: Document load keyed by the underlying value instead of the typed identifier.</summary>
    public static readonly DiagnosticDescriptor TypedIdentifierLoadMismatch = LS2070;

    /// <summary>The LS2071 descriptor: Tenantless system identity dispatches a tenant-required message.</summary>
    public static readonly DiagnosticDescriptor LS2071 = Create("LS2071", LayersCategory, HandlerMediationSettings,
        "System identity dispatches a tenant-required message without a tenant",
        "'{0}' dispatches '{1}' under a tenantless system identity, but the message requires a tenant; pass ExecutionIdentity.System with a TenantId so the nested use case runs in its tenant",
        "A mediator dispatch that names the tenantless system identity for a message whose tenancy requires a tenant runs the nested use case with no tenant, so its tenant-scoped reads and writes miss their tenant; the dispatch passes the system identity with a TenantId instead.");

    /// <summary>The LS2071 descriptor under its semantic name: Tenantless system identity dispatches a tenant-required message.</summary>
    public static readonly DiagnosticDescriptor SystemIdentityTenancy = LS2071;

    /// <summary>The LS2072 descriptor: Raw cross-module command constructed outside its owning module, generated files, and tests.</summary>
    public static readonly DiagnosticDescriptor LS2072 = Create("LS2072", LayersCategory, HandlerMediationSettings,
        "Raw cross-module command constructed outside dispatch factory",
        "'{0}' constructs cross-module command '{1}' of module '{2}' directly; call generated factory '{3}' in '{4}' instead",
        "Cross-module commands are constructed through generated static dispatch factory helpers that require explicit tenant and idempotency inputs and attach CommandMediationSettings; raw construction outside the owning module, generated files, and test projects is disallowed.");

    /// <summary>The LS2072 descriptor under its semantic name: Raw cross-module command constructed outside its owning module, generated files, and tests.</summary>
    public static readonly DiagnosticDescriptor RawCrossModuleCommandConstruction = LS2072;

    /// <summary>The LS2073 descriptor: Handler injects a dependency bag.</summary>
    public static readonly DiagnosticDescriptor LS2073 = Create("LS2073", LayersCategory, CommandHandlerStages,
        "Handler injects a dependency bag",
        "'{0}' injects dependency bag '{1}': {2}",
        "A handler or job constructor takes no dependency declared in an Application namespace and no bag type that bundles two or more repositories, read contexts, document sessions, or ports. Inject each collaborator directly, so the handler's dependencies stay visible at the constructor.");

    /// <summary>The LS2074 descriptor: Handler exceeds its size budget.</summary>
    public static readonly DiagnosticDescriptor LS2074 = Create("LS2074", LayersCategory, CommandHandlerStages,
        "Handler exceeds its size budget",
        "'{0}' {1}",
        "A command or query handler stays thin: HandleAsync holds at most the configured statements and cyclomatic complexity, and the class holds at most the configured executable lines and private helpers. Work past the budget moves to a Domain act, a mapping, or a follow-on use case.");

    /// <summary>The LS2075 descriptor: Handler builds a large inline mapping.</summary>
    public static readonly DiagnosticDescriptor LS2075 = Create("LS2075", LayersCategory, QueryProjection,
        "Handler builds a large inline mapping",
        "'{0}' {1}",
        "A handler builds no large object inline: an object creation that initializes ten or more members, or nests initializers three levels deep, moves to a *Mappings class. A one-line return of a result with eight or fewer fields stays in the handler.");

    /// <summary>The LS2076 descriptor: Imperative leak in Application.</summary>
    public static readonly DiagnosticDescriptor LS2076 = Create("LS2076", LayersCategory, ContainerBuiltCollaborators,
        "Imperative leak in Application",
        "'{0}' {1}",
        "Application code resolves no service through a service provider, parses no hard-coded identity literal, reads no random generator or system time zone directly, writes no permission literal outside a generated permissions class, and throws no InvalidOperationException from a handler or mapping. The container injects collaborators, records declare permissions and identities, and refusals use Domain exceptions.");

    /// <summary>The LS2077 descriptor: Command handler uses a read context, or a list query pages in memory.</summary>
    public static readonly DiagnosticDescriptor LS2077 = Create("LS2077", LayersCategory, RepositoryWrites,
        "Command handler uses a read context, or a list query pages in memory",
        "'{0}' {1}",
        "A command handler stages writes only through Domain repositories and takes no read context or query session. A list query handler pages in the store query with Skip and Take before loading, never after loading the full list into memory.");

    /// <summary>The LS2077 descriptor under its semantic name: Command handler uses a read context, or a list query pages in memory.</summary>
    public static readonly DiagnosticDescriptor CommandHandlerReadContext = LS2077;

    /// <summary>The LS2078 descriptor: Outer-layer type exceeds size budget.</summary>
    public static readonly DiagnosticDescriptor LS2078 = Create("LS2078", LayersCategory, OuterLayerSrp,
        "Outer-layer type exceeds size budget",
        "Outer-layer type '{0}' {1}",
        "Non-generated repositories, read-model readers, port adapters, and endpoints stay within 250 executable lines and 12 methods so business rules and complex orchestration do not leak into outer layers.");

    /// <summary>The LS2078 descriptor under its semantic name: Outer-layer type exceeds size budget.</summary>
    public static readonly DiagnosticDescriptor OuterLayerSrpBudget = LS2078;

    /// <summary>The LS2080 descriptor: Domain code references a clock port or reads system time directly.</summary>
    public static readonly DiagnosticDescriptor LS2080 = Create("LS2080", DomainCategory, Nondeterminism,
        "Domain code references a clock port or reads system time",
        "'{0}' references '{1}'; pass the instant into Domain from the handler instead",
        "Domain types receive instants as values from handlers and never depend on TimeProvider, IHandledClock, or DateTime/DateTimeOffset Now/UtcNow.");

    /// <summary>The LS2081 descriptor: Closed-set base lacks nested cases or has a top-level subtype.</summary>
    public static readonly DiagnosticDescriptor LS2081 = Create("LS2081", DomainCategory, ClosedSets,
        "Closed-set hierarchy is not closed by nesting",
        "Closed-set type '{0}' {1}",
        "Every closed-set base declares at least one nested case, and no top-level type derives from a closed-set base.");

    /// <summary>The LS2082 descriptor: Closed-set base lacks the private parameterless persistence constructor.</summary>
    public static readonly DiagnosticDescriptor LS2082 = Create("LS2082", DomainCategory, ClosedSets,
        "Closed-set base lacks a private parameterless constructor",
        "Closed-set base '{0}' declares nested sealed cases without a private parameterless constructor",
        "Document stores distinguish closed-set cases when the base declares a private parameterless constructor.");

    /// <summary>The LS2083 descriptor: Domain type models an append-only history or audit entry.</summary>
    public static readonly DiagnosticDescriptor LS2083 = Create("LS2083", DomainCategory, DomainOuterLayers,
        "Domain type models a history or audit entry",
        "Domain type '{0}' ends in HistoryEntry or AuditEntry; move history tracking to projections or audit logs",
        "Write-model aggregates never store append-only history or audit entry collections inside the Domain.");

    /// <summary>The LS2084 descriptor: Domain type leaks persistence revision or version conflicts.</summary>
    public static readonly DiagnosticDescriptor LS2084 = Create("LS2084", DomainCategory, DomainOuterLayers,
        "Domain type leaks persistence revision or version conflict",
        "Domain member '{0}' {1}",
        "Domain methods take no expectedVersion/expectedRevision parameter, aggregate bases own no Version/CreatedAt/UpdatedAt property, and Domain exceptions name no VersionConflict or ConcurrencyConflict.");

    /// <summary>The LS2085 descriptor: Anchored Domain name exceeds concept cap, repeats a word, or uses a redundant reference suffix.</summary>
    public static readonly DiagnosticDescriptor LS2085 = Create("LS2085", DomainCategory, RoleSuffixes,
        "Domain type name violates anchored naming rules",
        "Domain type '{0}' {1}",
        "Anchored public Domain names repeat no concept word and end in no redundant EvidenceReference, IdentityReference, BindingReference, or IdReference suffix.");

    /// <summary>The LS2086 descriptor: Handler injects pipeline-owned authorization or audit trail collaborator.</summary>
    public static readonly DiagnosticDescriptor LS2086 = Create("LS2086", LayersCategory, RespectLayerDirection,
        "Handler injects pipeline-owned authorization or audit collaborator",
        "Handler '{0}' injects '{1}'; keep authorization and audit trail writes in the pipeline stages",
        "Command and query handlers never inject IAccessAuthorizer or IAuditTrail directly.");

    /// <summary>The LS2087 descriptor: Multiple audit definitions target the same message type.</summary>
    public static readonly DiagnosticDescriptor LS2087 = Create("LS2087", LayersCategory, RespectLayerDirection,
        "Multiple audit definitions target the same message type",
        "Message type '{0}' has multiple IAuditDefinition implementations ({1})",
        "Each message declares its audit position and target selector in at most one IAuditDefinition implementation.");

    /// <summary>The LS2088 descriptor: Repository query method lacks tenant or parent scope parameter.</summary>
    public static readonly DiagnosticDescriptor LS2088 = Create("LS2088", LayersCategory, TenantScopedRecords,
        "Repository query method lacks tenant or parent scope parameter",
        "Repository method '{0}.{1}' returns a collection without a scope or tenant identifier parameter",
        "Repository collection query methods carry an explicit tenant or parent-scope parameter unless marked globally scoped.");

    /// <summary>The LS2089 descriptor: Integration event exposes a Domain type or personal data field.</summary>
    public static readonly DiagnosticDescriptor LS2089 = Create("LS2089", LayersCategory, ModuleContracts,
        "Integration event exposes a Domain type or personal data field",
        "Integration event '{0}.{1}' {2}",
        "Contracts integration events never expose Domain types or personal data fields (Email, PhoneNumber, Address, HolderName, BuyerName, AttendeeName).");

    /// <summary>The LS2090 descriptor: Raw storage table literal or raw SQL outside sanctioned Persistence slots.</summary>
    public static readonly DiagnosticDescriptor LS2090 = Create("LS2090", LayersCategory, RepositoryWrites,
        "Raw storage access outside sanctioned Persistence slot",
        "'{0}' accesses raw storage '{1}' outside a sanctioned Persistence slot",
        "Bans mt_doc_ literals and FromSql/ExecuteSql/NpgsqlCommand outside sanctioned Infrastructure/Persistence and Platform/Persistence slots.");

    /// <summary>The LS2091 descriptor: Consumer-side duplicate cross-module reader or duplicate Ports model type.</summary>
    public static readonly DiagnosticDescriptor LS2091 = Create("LS2091", LayersCategory, ModuleContracts,
        "Duplicate cross-module reader or Ports model type",
        "'{0}' duplicates owner-side contract reader or Ports model '{1}'",
        "Refuses consumer-side I*Reader ports when an owner-side Contracts reader exists in litespec-model.json and flags duplicate Ports model types across modules.");

    /// <summary>The LS2092 descriptor: Unreasoned or generatable custom handler.</summary>
    public static readonly DiagnosticDescriptor LS2092 = Create("LS2092", LayersCategory, CommandHandlerStages,
        "Hand-written handler lacks closed customHandlerReason or matches a generatable template",
        "Handler '{0}' {1}",
        "Requires customHandler: true with a closed customHandlerReason for every hand-written handler, and refuses custom handlers matching a generatable template.");

    /// <summary>The LS2093 descriptor: Hand-written BackgroundService or IHostedService polling loop in a module.</summary>
    public static readonly DiagnosticDescriptor LS2093 = Create("LS2093", LayersCategory, PerRecordWork,
        "Hand-written hosted background loop in module project",
        "Type '{0}' implements a hosted background loop in a module project; declare a recurring job instead",
        "Refuses hand-written BackgroundService or IHostedService timer and polling loops inside module projects.");

    /// <summary>The LS2094 descriptor: Undeclared HttpClient or duplicate named HttpClient registration.</summary>
    public static readonly DiagnosticDescriptor LS2094 = Create("LS2094", LayersCategory, ContainerBuiltCollaborators,
        "Undeclared or duplicate HttpClient usage",
        "'{0}' {1}",
        "Refuses HttpClient and IHttpClientFactory outside declared external-system adapters and refuses duplicate named HttpClient registrations.");

    /// <summary>The LS2095 descriptor: Serialization or persistence attribute in Domain.</summary>
    public static readonly DiagnosticDescriptor LS2095 = Create("LS2095", DomainCategory, DomainOuterLayers,
        "Serialization or persistence attribute in Domain",
        "Domain declaration '{0}' carries forbidden outer-layer attribute '{1}'",
        "Refuses Json*, Bson*, Column, Table, Key, and Serializable attributes inside Domain code.");

    /// <summary>The LS2096 descriptor: EF Core read query omits AsNoTracking.</summary>
    public static readonly DiagnosticDescriptor LS2096 = Create("LS2096", LayersCategory, QueryProjection,
        "EF Core read query omits AsNoTracking",
        "Read query in '{0}' omits AsNoTracking()",
        "Requires AsNoTracking() on EF Core query handlers and Infrastructure/Readers queries (projectors exempt).");

    /// <summary>The LS2097 descriptor: False-pattern discipline violation.</summary>
    public static readonly DiagnosticDescriptor LS2097 = Create("LS2097", LayersCategory, OuterLayerSrp,
        "False-pattern discipline violation",
        "'{0}' {1}",
        "Bans *Mappings and *Orchestrator suffixes in Application, no-op Add* IServiceCollection extensions, extension methods on ICommandMediator/repositories/aggregates outside Platform/Kernel, and non-IMessageGuard *Guard types outside documented boundaries.");

    /// <summary>The LS3001 descriptor: Asynchronous method name lacks Async.</summary>
    public static readonly DiagnosticDescriptor LS3001 = Create("LS3001", StyleCategory, AsyncNames,
        "Asynchronous method name lacks Async",
        "Method '{0}' returns '{1}' and must end in 'Async'",
        "A method returning Task or ValueTask ends in Async.");

    /// <summary>The LS3002 descriptor: CancellationToken is not the last parameter.</summary>
    public static readonly DiagnosticDescriptor LS3002 = Create("LS3002", StyleCategory, CancellationTokenLast,
        "CancellationToken is not the last parameter",
        "Method '{0}' must take 'CancellationToken cancellationToken' as its last parameter",
        "A CancellationToken parameter sits last, or second to last before a params array, named cancellationToken.");

    /// <summary>The LS3003 descriptor: File does not match its primary type.</summary>
    public static readonly DiagnosticDescriptor LS3003 = Create("LS3003", StyleCategory, FileTypeNames,
        "File does not match its primary type",
        "Type '{0}' is not the primary type of file '{1}'",
        "A C# file contains one primary top-level type and takes that type's exact name.");

    /// <summary>The LS3004 descriptor: Concrete class is not sealed.</summary>
    public static readonly DiagnosticDescriptor LS3004 = Create("LS3004", StyleCategory, ImplementationStyle,
        "Concrete class is not sealed",
        "Class '{0}' has no derived type and must be sealed",
        "Production C# seals every concrete class that nothing derives from.",
        compilationEnd: true);

    /// <summary>The LS3005 descriptor: Class or struct declares a primary constructor.</summary>
    public static readonly DiagnosticDescriptor LS3005 = Create("LS3005", StyleCategory, NoPrimaryConstructors,
        "Class or struct declares a primary constructor",
        "'{0}' declares a primary constructor; declare private readonly fields and an explicit constructor",
        "Classes and structs state their state with private readonly fields and an explicit constructor. Positional records stay allowed for immutable data.");

    /// <summary>The LS3006 descriptor: Member or record exceeds parameter budget.</summary>
    public static readonly DiagnosticDescriptor LS3006 = Create("LS3006", StyleCategory, ImplementationStyle,
        "Member or record exceeds parameter budget",
        "'{0}' declares {1} parameters, exceeding the maximum of {2}; group related values into cohesive sub-records or value objects",
        "Methods and non-DI constructors take at most 5 parameters (excluding CancellationToken) and positional records take at most 6 parameters.");

    /// <summary>The LS3007 descriptor: Member exceeds nullable parameter budget.</summary>
    public static readonly DiagnosticDescriptor LS3007 = Create("LS3007", StyleCategory, ImplementationStyle,
        "Member exceeds nullable parameter budget",
        "'{0}' declares {1} nullable parameters, exceeding the maximum of 2; group optional fields into a cohesive optional record or closed set",
        "Avoid flat bags of nullable parameters by grouping optional inputs into cohesive records or closed-set unions.");

    /// <summary>The LS3008 descriptor: Member declares boolean trap parameters.</summary>
    public static readonly DiagnosticDescriptor LS3008 = Create("LS3008", StyleCategory, ImplementationStyle,
        "Member declares boolean trap parameters",
        "'{0}' declares {1} boolean parameters; use a closed set, enum, or distinct named methods",
        "Avoid passing multiple boolean flags into one method or constructor; name the modes explicitly.");

    /// <summary>The LS3009 descriptor: Message part data type declares behavior or injected services.</summary>
    public static readonly DiagnosticDescriptor LS3009 = Create("LS3009", StyleCategory, ImplementationStyle,
        "Message part data type declares behavior or injected services",
        "'{0}' {1}",
        "A type under an Application Inputs or Outputs folder stays a pure data type: it declares no method with more than one statement, no loop, throw or async method, and injects no service. Behavior belongs on the Domain aggregate or in the handler, and services arrive through the handler constructor.");

    /// <summary>The LS3010 descriptor: Production type or folder uses a banned vague name.</summary>
    public static readonly DiagnosticDescriptor LS3010 = Create("LS3010", StyleCategory, BannedProductionNames,
        "Production type or folder uses a banned vague name",
        "'{0}' uses banned vague name '{1}'; name the type or folder for its domain or architectural role",
        "Production classes, interfaces, records, and folders outside the Kernel avoid vague names such as Helper, Manager, Util, Utility, Common, Shared, Misc, Coordinator, Engine, Facade, Wrapper, BaseService, DataService, and Factory suffixes.");

    /// <summary>The LS3011 descriptor: Non-generated C# file declares no types.</summary>
    public static readonly DiagnosticDescriptor LS3011 = Create("LS3011", StyleCategory, FileTypeNames,
        "Comment-only code file declares no types",
        "File '{0}' declares zero types and is not an assembly-attribute or global-using file; delete the husk file or restore its type declaration",
        "Non-generated C# source files in claimed layers declare at least one type, except AssemblyInfo.cs, GlobalUsings.cs, and files containing only assembly attributes or global using directives.");

    /// <summary>The LS4001 descriptor: Test contains no assertion.</summary>
    public static readonly DiagnosticDescriptor LS4001 = Create("LS4001", TestsCategory, ScenarioProof,
        "Test contains no assertion",
        "Test '{0}' contains no assertion",
        "A test calls the behavior it proves and asserts the result, so a passing test proves something.");

    /// <summary>The LS4002 descriptor: Scenario phase violates its role.</summary>
    public static readonly DiagnosticDescriptor LS4002 = Create("LS4002", TestsCategory, ScenarioProof,
        "Scenario phase violates its role",
        "Test '{0}' performs '{1}' inside the '{2}' phase",
        "Given sets up state without assertions, When executes one proved act without assertions, and Then observes state and events without sending commands.");

    /// <summary>The LS4003 descriptor: Scenario When phase executes more than one proved act.</summary>
    public static readonly DiagnosticDescriptor LS4003 = Create("LS4003", TestsCategory, ScenarioProof,
        "Scenario When phase executes more than one proved act",
        "Test '{0}' executes {1} proved acts inside one When block",
        "A single-use-case scenario drives one act in When; move prerequisites to Given or split a second scenario.");

    /// <summary>The LS4004 descriptor: Test constructs or resolves a handler or repository directly.</summary>
    public static readonly DiagnosticDescriptor LS4004 = Create("LS4004", TestsCategory, ScenarioProof,
        "Test constructs or resolves a handler or repository directly",
        "Test '{0}' directly accesses '{1}' outside the test harness",
        "Drive behavior through the mediator, endpoint, or Domain entry point and observe state through public queries or the test harness; do not construct or resolve handlers, mediators, or repositories directly, access persistence contexts such as DbContext or DocumentSession directly, use outbox contracts directly, resolve own-module ports directly, or use Substitute.For mocks of handlers, mediators, repositories, outbox contracts, own-module ports, or persistence contexts.");

    /// <summary>The LS4005 descriptor: Scenario test accesses persistence context directly.</summary>
    public static readonly DiagnosticDescriptor LS4005 = Create("LS4005", TestsCategory, ScenarioProof,
        "Scenario test accesses persistence context directly",
        "Test '{0}' directly accesses persistence type or call '{1}' outside Support or plumbing tests",
        "Keep DbContext, document sessions, and raw SQL inside test harness Support types or dedicated persistence plumbing tests.");

    /// <summary>The LS4006 descriptor: Test uses polling or sleep wait instead of deterministic drain.</summary>
    public static readonly DiagnosticDescriptor LS4006 = Create("LS4006", TestsCategory, ScenarioProof,
        "Test uses polling or sleep wait instead of deterministic drain",
        "Test '{0}' calls '{1}'; use a deterministic outbox drain or manual clock instead",
        "Disable background processors in tests and advance time or drain the outbox synchronously instead of sleeping or polling.");

    /// <summary>The LS4007 descriptor: Test contains a tautological or negated refusal assertion.</summary>
    public static readonly DiagnosticDescriptor LS4007 = Create("LS4007", TestsCategory, ScenarioProof,
        "Test contains a tautological or negated refusal assertion",
        "Test '{0}' uses a tautological or negated refusal assertion '{1}'",
        "Assert real observable outputs and assert refusal codes positively rather than with constant tautologies or negated refusal comparisons.");

    /// <summary>The LS4008 descriptor: Test method declared inside a Support folder.</summary>
    public static readonly DiagnosticDescriptor LS4008 = Create("LS4008", TestsCategory, TestSupportNoTests,
        "Test method declared inside a Support folder",
        "Test '{0}' is declared inside a Support folder; move tests into their mirrored feature or plumbing folder",
        "Keep Support folders strictly for fixtures, harnesses, builders, drivers, and stubs with zero Fact, Theory, or Scenario test methods.");

    /// <summary>The LS4009 descriptor: Test or support type violates naming conventions.</summary>
    public static readonly DiagnosticDescriptor LS4009 = Create("LS4009", TestsCategory, TestNamingConventions,
        "Test or support type violates naming conventions",
        "Type '{0}' violates test naming conventions: {1}",
        "Every test and support type uses a closed role suffix, avoids banned batch or vague fragments, and matches its file name.");

    /// <summary>The LS4010 descriptor: Test method is missing Arrange, Act, or Assert phase comment.</summary>
    public static readonly DiagnosticDescriptor LS4010 = Create("LS4010", TestsCategory, TestArrangeActAssert,
        "Test method is missing Arrange, Act, or Assert phase comment",
        "Test '{0}' {1}",
        "Every non-generated Fact or Theory method marks its three phases with // Arrange, // Act, and // Assert comments in ascending order.");

    /// <summary>The LS4011 descriptor: Acceptance test sends an unjustified raw HTTP request outside Support.</summary>
    public static readonly DiagnosticDescriptor LS4011 = Create("LS4011", TestsCategory, ScenarioProof,
        "Acceptance test sends an unjustified raw HTTP request",
        "Call '{0}' bypasses the generated contract client without a justifying comment directly above it",
        "Acceptance tests outside Support/ call typed HTTP drivers or the generated OpenAPI client; deliberate raw requests carry a justifying comment on the line directly above.");

    /// <summary>The LS5003 descriptor: Code element carries the wrong number of marks.</summary>
    public static readonly DiagnosticDescriptor LS5003 = Create("LS5003", TraceabilityCategory, PointToRecords,
        "Code element carries the wrong number of marks",
        "'{0}' carries {1} marks but takes exactly one",
        "A code element carries exactly the marks its kind takes: one mark for most kinds, one or more for ports, adapters and tests. An aggregate root method carries at least one distinct <implements> mark for each use case act it performs; several use cases may share one act, but naming one record twice still reports.");

    /// <summary>The LS5004 descriptor: Mark uses the undeclared style.</summary>
    public static readonly DiagnosticDescriptor LS5004 = Create("LS5004", TraceabilityCategory, DeclaredStyle,
        "Mark uses the undeclared style",
        "Mark on '{0}' naming '{1}' uses the {2} style, but the project declares {3}",
        "Every mark is written in the one style the project declares: a documentation tag for xml, an attribute for attribute.");

    /// <summary>The LS5005 descriptor: Runtime value differs from its record.</summary>
    public static readonly DiagnosticDescriptor LS5005 = Create("LS5005", TraceabilityCategory, RuntimeValues,
        "Runtime value differs from its record",
        "'{0}' declares '{1}' as '{2}', but its record states '{3}'",
        "A domain event declares Classification only with its event identifier, and a rule exception declares Code only with its rule's refusal code.");

    /// <summary>The LS5011 descriptor: Message maps to two use cases.</summary>
    public static readonly DiagnosticDescriptor LS5011 = Create("LS5011", TraceabilityCategory, PointToRecords,
        "Message maps to two use cases",
        "Message '{0}' is handled by both '{1}' and '{2}' with different use cases",
        "One message maps to one use case, so the pipeline reads the permission and the audit identity from the message; a message two handlers serve with different use cases maps to neither.");

    /// <summary>The message fragment LS5014 uses for a development shortcut compiled into a build without DEBUG.</summary>
    public static readonly string DevelopmentShortcutWithoutDebug =
        "compiled into a build without DEBUG; reference its project only in Debug builds and register it behind #if DEBUG (" + DevelopmentShortcuts.HelpLink + ")";

    /// <summary>The message fragment LS5014 uses for a development shortcut whose tag states no reason.</summary>
    public static readonly string DevelopmentShortcutWithoutReason =
        "with no reason in its development-shortcut tag; state why the shortcut exists there (" + DevelopmentShortcuts.HelpLink + ")";

    /// <summary>The LS5014 descriptor: Development shortcut compiled without DEBUG, or with no reason.</summary>
    public static readonly DiagnosticDescriptor LS5014 = Create("LS5014", TraceabilityCategory, DevelopmentShortcuts,
        "Development shortcut compiled into a build without DEBUG",
        "'{0}' is a development shortcut {1}",
        "A type tagged as a development shortcut compiles only into builds that define DEBUG, and its development-shortcut tag states the reason it exists.");

    /// <summary>The LS5015 descriptor: Source file inside a claimed root could not be classified to an architecture layer.</summary>
    public static readonly DiagnosticDescriptor LS5015 = Create("LS5015", TraceabilityCategory, FailLoudClassification,
        "Source file could not be classified to an architecture layer",
        "File '{0}' in assembly '{1}' resolved to no architecture layer; place it under a declared layer folder, name the assembly by convention, or declare LiteSpecLayer",
        "Every non-generated C# file inside a claimed codebase root must resolve to a concrete architecture layer so analyzers never silently skip it. A non-empty LiteSpecLayer value that names no known layer reports as an error, the src folder, the Hosts folder, and module roots count as claimed roots, and no flat module-root sync file is exempt.");

    /// <summary>The LS5016 descriptor: Code element carries a mark whose facet the record does not declare.</summary>
    public static readonly DiagnosticDescriptor LS5016 = Create("LS5016", TraceabilityCategory, PointToRecords,
        "Mark facet is not declared for the record",
        "'{0}' carries a '{1}' mark facet that record '{2}' does not declare; declare the facet on the record or remove the mark",
        "Every mark facet a code element carries is a facet its record declares, so the mark points at a real part of the record instead of a facet the record does not hold.");

    /// <summary>The LS5016 descriptor under its semantic name: Code element carries a mark whose facet the record does not declare.</summary>
    public static readonly DiagnosticDescriptor MarkFacet = LS5016;

    /// <summary>The LS5017 descriptor: Application type has no recognized role.</summary>
    public static readonly DiagnosticDescriptor LS5017 = Create("LS5017", TraceabilityCategory, FailLoudClassification,
        "Application type has no recognized role",
        "'{0}' has no recognized Application role; name it with a role suffix or move it into an exempt folder",
        "Every top-level type in a claimed Application-classified file plays a recognized role: a command, query or event handler, a job, a schedule, a selection, a validator, a parser, a parsed type, a mappings class, a cursor, a context loader, a projection, an orchestrator, a state, options, an options validator, an endpoint contract, permissions, refusal codes, refusal fields, a payload row, or a startup check. The rule follows the classified layer, not an Application path segment, and Contexts is not an exempt folder. Message parts live in Inputs and Outputs, definitions in Definitions, notifications in Notifications, and host wiring in Startup.");

    /// <summary>The LS5018 descriptor: Code disagrees with the synced litespec-model.json AdditionalFile bridge.</summary>
    public static readonly DiagnosticDescriptor LS5018 = Create("LS5018", TraceabilityCategory, PointToRecords,
        "Code disagrees with synced model bridge",
        "'{0}' disagrees with litespec-model.json: {1}",
        "When litespec-model.json is supplied as a Roslyn AdditionalFile, handlers, reactions, audit definitions, and cross-module dispatches must match the synced records for marks, reaction event visibility, declared cross-module dispatches, and audit reason sources.");

    /// <summary>The LS5018 descriptor under its semantic name: Code disagrees with the synced litespec-model.json AdditionalFile bridge.</summary>
    public static readonly DiagnosticDescriptor SpecParity = LS5018;

    /// <summary>The LS5019 descriptor: Analyzer rule severity lowered below error without a live exact-path waiver.</summary>
    public static readonly DiagnosticDescriptor LS5019 = Create("LS5019", TraceabilityCategory, PointToRecords,
        "LiteSpec analyzer severity lowered below error",
        "Analyzer rule '{0}' is lowered to '{1}' without a live exact-path waiver",
        "Inspects effective dotnet_diagnostic.LS*.severity options and reports an error on any lowering below error lacking a live exact-path waiver.",
        compilationEnd: true);

    /// <summary>The LS5019 descriptor under its semantic name.</summary>
    public static readonly DiagnosticDescriptor SeverityLoweringMeta = LS5019;

    /// <summary>The LS5020 descriptor: Model bridge litespec-model.json is missing or stale relative to records.</summary>
    public static readonly DiagnosticDescriptor LS5020 = Create("LS5020", TraceabilityCategory, PointToRecords,
        "Synced model bridge is missing or stale",
        "Model bridge litespec-model.json {0}; run `litespec sync`",
        "Reports at compilation end when .litespec/project.yaml is present in the workspace but litespec-model.json is missing, unparseable, or has a stale recordsHash.",
        compilationEnd: true);

    /// <summary>The LS5020 descriptor under its semantic name.</summary>
    public static readonly DiagnosticDescriptor ModelBridgeFreshness = LS5020;

    /// <summary>Creates a diagnostic descriptor.</summary>
    /// <param name="id">The diagnostic identifier, such as LS1001.</param>
    /// <param name="category">The diagnostic category name.</param>
    /// <param name="provision">The provision the diagnostic enforces, which supplies the help link.</param>
    /// <param name="title">The short title shown in diagnostic listings.</param>
    /// <param name="message">The message format, with placeholders for the reported names.</param>
    /// <param name="description">The full description of the rule the diagnostic enforces.</param>
    /// <param name="compilationEnd">Whether the diagnostic reports at compilation end instead of per element.</param>
    /// <param name="severity">The severity the diagnostic reports with.</param>
    /// <returns>The diagnostic descriptor.</returns>
    private static DiagnosticDescriptor Create(
        string id, string category, Provision provision, string title, string message, string description, bool compilationEnd = false, DiagnosticSeverity severity = DiagnosticSeverity.Error) =>
        new(
            id,
            title,
            message,
            category,
            severity,
            isEnabledByDefault: true,
            description: $"{description} Provision: {provision.Id}",
            helpLinkUri: provision.HelpLink,
            customTags: compilationEnd ? [provision.Id, WellKnownDiagnosticTags.CompilationEnd] : [provision.Id]);
}
