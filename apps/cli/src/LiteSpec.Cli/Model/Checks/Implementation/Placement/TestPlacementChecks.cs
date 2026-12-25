using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.NamespacePlacement;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The test placement check: every test outside Infrastructure mirrors the folder and namespace of the record its scenario proves, trigger, process and flow scenarios take their trigger or flow homes, per-module UnitTests and IntegrationTests projects take their module from the project name, and every test or support file in every test project carries a closed role suffix with no banned name fragment.</summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
/// <follows>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</follows>
/// <follows>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</follows>
internal static class TestPlacementChecks
{
    /// <summary>Folder names that state a shared test home with no single use case folder: plumbing, security, surface, kernel, rulebooks and adapters.</summary>
    private static readonly HashSet<string> SharedHomes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Plumbing", "Security", "Surface", "Kernel", "Rulebooks", "Adapters",
    };

    /// <summary>The closed role suffixes a test file outside Support carries in every test project.</summary>
    private static readonly string[] TestSuffixes =
    [
        "DomainTests", "TransitionsTests", "CalculationExamplesTests", "RuleTests", "ScenarioTests",
        "PipelineTests", "ReactionTests", "JobTests", "ProcessTests", "SeamContractTests", "HttpTests",
        "AdapterTests", "PlumbingTests", "ParityTests", "ConcurrencyTests", "WithheldTests",
        "FlowFeatureTests", "ArchitectureTests",
    ];

    /// <summary>The closed role suffixes a support file carries in every test project.</summary>
    private static readonly string[] SupportSuffixes =
    [
        "AssemblyFixture", "Fixture", "TemplateDatabase", "WebAppFactory", "Collection",
        "OutboxTestHarness", "Scenario", "Extensions", "PortStub", "Faults",
        "WorldBuilder", "TestData", "HttpDriver", "Loader", "Spec", "Case", "FlowSteps", "Gate",
    ];

    /// <summary>The banned batch fragments a test or support file name never carries.</summary>
    private static readonly Regex[] BannedFragments =
    [
        new(@"Part\d+", RegexOptions.CultureInvariant),
        new(@"CoreScenario", RegexOptions.CultureInvariant),
        new(@"Entries[A-Z](?=[A-Z]|$)", RegexOptions.CultureInvariant),
        new(@"Batch\d+", RegexOptions.CultureInvariant),
        new(@"Slice\d+", RegexOptions.CultureInvariant),
        new(@"Wave\d+", RegexOptions.CultureInvariant),
    ];

    /// <summary>The literal every banned fragment pattern needs before its regex can match, in pattern order.</summary>
    private static readonly string[] BannedFragmentHints =
    [
        "Part", "CoreScenario", "Entries", "Batch", "Slice", "Wave",
    ];

    /// <summary>The banned vague PascalCase words a test or support file name never carries as a whole word.</summary>
    private static readonly HashSet<string> BannedWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "Helpers", "Helper", "Utils", "Utility", "Common", "Shared", "Misc", "Other", "General", "Base", "Manager", "Stuff",
    };

    /// <summary>Where a test file sits under its test project: the segments under the project folder, and the placement segments with a per-module project module restored first.</summary>
    /// <param name="RawSegments">The path segments under the project folder, file name last.</param>
    /// <param name="Segments">The placement segments: for a per-module UnitTests or IntegrationTests project the module the project name states first, then the raw segments.</param>
    private readonly record struct TestPlacement(string[] RawSegments, string[] Segments);

    /// <summary>How a test folder check ended: reported, passed so the namespace is checked, passed with the namespace left unchecked, or passed directly in its aggregate folder.</summary>
    private enum FolderOutcome
    {
        /// <summary>The folder was reported, so the namespace stays silent for the same mark.</summary>
        Reported,

        /// <summary>The folder passes and the namespace is checked.</summary>
        Pass,

        /// <summary>The folder passes in an exempt subfolder and the namespace is not checked.</summary>
        PassNoNamespace,

        /// <summary>The file sits directly in its aggregate folder, so the namespace ends at the aggregate.</summary>
        AggregateDirect,
    }

    /// <summary>The declared aggregates and use cases of one module, indexed by folder name for the test tree check.</summary>
    private sealed class ModuleTestData
    {
        /// <summary>Initializes a new instance of the <see cref="ModuleTestData"/> class.</summary>
        /// <param name="aggregates">The declared aggregates of the module.</param>
        /// <param name="useCases">The declared use cases of the module.</param>
        internal ModuleTestData(
            List<(string Module, string Aggregate, string Expected)> aggregates,
            List<(string Module, string? Aggregate, string Name)> useCases)
        {
            Aggregates = aggregates;
            UseCases = useCases;
            AggregateByExpectedKebab = new Dictionary<string, (string Module, string Aggregate, string Expected)>(StringComparer.Ordinal);

            foreach (var aggregate in aggregates)
            {
                AggregateByExpectedKebab.TryAdd(Naming.Kebab(aggregate.Expected), aggregate);
            }

            ModuleLevelUseCaseKebabs = new HashSet<string>(StringComparer.Ordinal);
            AggregateUseCaseKeys = new HashSet<(string Aggregate, string Name)>();
            foreach (var useCase in useCases)
            {
                if (useCase.Aggregate is null)
                {
                    ModuleLevelUseCaseKebabs.Add(Naming.Kebab(useCase.Name));
                }
                else
                {
                    AggregateUseCaseKeys.Add((Naming.Kebab(SingularOf(useCase.Aggregate)), Naming.Kebab(useCase.Name)));
                }
            }
        }

        /// <summary>Gets the declared aggregates of the module.</summary>
        internal List<(string Module, string Aggregate, string Expected)> Aggregates { get; }

        /// <summary>Gets the declared use cases of the module.</summary>
        internal List<(string Module, string? Aggregate, string Name)> UseCases { get; }

        /// <summary>Gets the first declared aggregate by the kebab-case form of its expected folder.</summary>
        internal Dictionary<string, (string Module, string Aggregate, string Expected)> AggregateByExpectedKebab { get; }

        /// <summary>Gets the kebab-case forms of the module-level use case names.</summary>
        internal HashSet<string> ModuleLevelUseCaseKebabs { get; }

        /// <summary>Gets the declared aggregate use cases by the singular kebab-case form of their aggregate and the kebab-case form of their name.</summary>
        internal HashSet<(string Aggregate, string Name)> AggregateUseCaseKeys { get; }
    }

    /// <summary>Precomputed lookups for one run: the declared module names, aggregates and use cases by module, the scenario owners, flows and steps by the names folders state, and the memo tables for per-file and per-record lookups, so no mark or file rescans every record.</summary>
    private sealed class TestPlacementIndex
    {
        /// <summary>Initializes a new instance of the <see cref="TestPlacementIndex"/> class.</summary>
        /// <param name="model">The loaded project model that holds every record.</param>
        internal TestPlacementIndex(ProjectModel model)
        {
            Aggregates = ClosedFolderChecks.DeclaredAggregates(model);
            UseCases = ClosedFolderChecks.DeclaredUseCases(model);

            var moduleNames = new List<string>(ClosedFolderChecks.DeclaredModules(model));
            moduleNames.AddRange(Aggregates.Select(aggregate => aggregate.Module));
            moduleNames.AddRange(UseCases.Select(useCase => useCase.Module));
            DeclaredModuleNames = moduleNames.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            DeclaredModuleKebabs = new HashSet<string>(StringComparer.Ordinal);

            foreach (var name in DeclaredModuleNames)
            {
                DeclaredModuleKebabs.Add(Naming.Kebab(name));
            }

            var aggregatesByModule = new Dictionary<string, List<(string Module, string Aggregate, string Expected)>>(StringComparer.Ordinal);

            foreach (var aggregate in Aggregates)
            {
                AddTo(aggregatesByModule, Naming.Kebab(aggregate.Module), aggregate);
            }

            var useCasesByModule = new Dictionary<string, List<(string Module, string? Aggregate, string Name)>>(StringComparer.Ordinal);

            foreach (var useCase in UseCases)
            {
                AddTo(useCasesByModule, Naming.Kebab(useCase.Module), useCase);
            }

            ModuleDataByKebab = new Dictionary<string, ModuleTestData>(StringComparer.Ordinal);

            foreach (var (kebab, moduleAggregates) in aggregatesByModule)
            {
                ModuleDataByKebab[kebab] = new ModuleTestData(moduleAggregates, []);
            }

            foreach (var (kebab, moduleUseCases) in useCasesByModule)
            {
                ModuleDataByKebab[kebab] = ModuleDataByKebab.TryGetValue(kebab, out var held)
                    ? new ModuleTestData(held.Aggregates, moduleUseCases)
                    : new ModuleTestData([], moduleUseCases);
            }

            FlowsByNameKebab = new Dictionary<string, Record>(StringComparer.Ordinal);

            foreach (var flow in model.RecordsOfType(RecordTypes.Flow))
            {
                FlowsByNameKebab.TryAdd(Naming.Kebab(NameOf(flow)), flow);
            }

            StepIdsByPageId = new Dictionary<string, List<string>>(StringComparer.Ordinal);

            foreach (var step in model.RecordsOfType(RecordTypes.Step))
            {
                if (step.PageId is { } pageId)
                {
                    AddTo(StepIdsByPageId, pageId, step.Id);
                }
            }

            OwnersByFile = new Dictionary<string, List<Record>>(StringComparer.Ordinal);
            OwnerByListedScenario = new Dictionary<string, Record>(StringComparer.Ordinal);
            OwnersByNameKebab = new Dictionary<string, List<Record>>(StringComparer.Ordinal);

            foreach (var record in model.Records)
            {
                if (!IsScenarioOwner(record.Type))
                {
                    continue;
                }

                AddTo(OwnersByFile, record.File, record);
                AddTo(OwnersByNameKebab, Naming.Kebab(NameOf(record)), record);

                foreach (var entry in record.Objects(RecordFields.Scenarios))
                {
                    if (entry.TryGetProperty(RecordFields.Id, out var id)
                        && id.ValueKind == JsonValueKind.String
                        && id.GetString() is { } listed)
                    {
                        OwnerByListedScenario.TryAdd(listed, record);
                    }
                }
            }

            ProductName = SourceRoots.ProductName(model.Config);
            PerModuleByProject = new Dictionary<string, string?>(StringComparer.Ordinal);
            PlacementByFile = new Dictionary<string, TestPlacement?>(StringComparer.Ordinal);
            OwnerByScenarioId = new Dictionary<string, Record?>(StringComparer.Ordinal);
            ExpectedAggregateByKey = new Dictionary<(string Module, string Aggregate), string>();
            TriggerHomesByOwnerId = new Dictionary<string, List<(string Container, string Name, string? Aggregate)>>(StringComparer.Ordinal);
            ServesFlowByPair = new Dictionary<(string UseCaseId, string FlowId), bool>();
            PortStubFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            PortStubAncestors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Gets the declared aggregates by module, aggregate folder and expected plural folder.</summary>
        internal List<(string Module, string Aggregate, string Expected)> Aggregates { get; }

        /// <summary>Gets the declared use cases by module, aggregate and name.</summary>
        internal List<(string Module, string? Aggregate, string Name)> UseCases { get; }

        /// <summary>Gets the distinct declared module names: every module record, and every module an aggregate or use case sits under.</summary>
        internal List<string> DeclaredModuleNames { get; }

        /// <summary>Gets the kebab-case forms of the declared module names, for module lookups by folder name.</summary>
        internal HashSet<string> DeclaredModuleKebabs { get; }

        /// <summary>Gets the indexed declared aggregates and use cases by the kebab-case form of their module.</summary>
        internal Dictionary<string, ModuleTestData> ModuleDataByKebab { get; }

        /// <summary>Gets the first declared flow by the kebab-case form of its name.</summary>
        internal Dictionary<string, Record> FlowsByNameKebab { get; }

        /// <summary>Gets the step identifiers each page carries, by page identifier.</summary>
        internal Dictionary<string, List<string>> StepIdsByPageId { get; }

        /// <summary>Gets the scenario-owner records by the file they sit in, in record order.</summary>
        internal Dictionary<string, List<Record>> OwnersByFile { get; }

        /// <summary>Gets the first scenario owner whose scenarios list names each scenario, by scenario identifier.</summary>
        internal Dictionary<string, Record> OwnerByListedScenario { get; }

        /// <summary>Gets the scenario-owner records by the kebab-case form of their name, in record order.</summary>
        internal Dictionary<string, List<Record>> OwnersByNameKebab { get; }

        /// <summary>Gets the product name the test namespaces start with.</summary>
        internal string ProductName { get; }

        /// <summary>Gets the per-module project memo: the declared module a test project name states, by project name.</summary>
        internal Dictionary<string, string?> PerModuleByProject { get; }

        /// <summary>Gets the placement memo: where one test file sits under its test project, by file.</summary>
        internal Dictionary<string, TestPlacement?> PlacementByFile { get; }

        /// <summary>Gets the scenario owner memo, by scenario identifier.</summary>
        internal Dictionary<string, Record?> OwnerByScenarioId { get; }

        /// <summary>Gets the expected aggregate folder memo, by module and aggregate folder.</summary>
        internal Dictionary<(string Module, string Aggregate), string> ExpectedAggregateByKey { get; }

        /// <summary>Gets the trigger homes memo, by trigger record identifier.</summary>
        internal Dictionary<string, List<(string Container, string Name, string? Aggregate)>> TriggerHomesByOwnerId { get; }

        /// <summary>Gets the use-case-serves-flow memo, by use case and flow identifier.</summary>
        internal Dictionary<(string UseCaseId, string FlowId), bool> ServesFlowByPair { get; }

        /// <summary>Gets or sets the absolute folders the portStubPath sync option names.</summary>
        internal HashSet<string> PortStubFolders { get; set; }

        /// <summary>Gets the port stub folders and every folder holding one under them.</summary>
        internal HashSet<string> PortStubAncestors { get; }

        /// <summary>Adds one value to the list a key holds, creating the list on first use.</summary>
        /// <typeparam name="TValue">The list element type.</typeparam>
        /// <param name="map">The key to list map.</param>
        /// <param name="key">The key to add under.</param>
        /// <param name="value">The value to add.</param>
        private static void AddTo<TValue>(Dictionary<string, List<TValue>> map, string key, TValue value)
        {
            if (!map.TryGetValue(key, out var list))
            {
                list = [];
                map[key] = list;
            }

            list.Add(value);
        }
    }

    /// <summary>
    ///     Reports every test whose folder or namespace misses the home of the record its scenario proves,
    ///     every test folder under a module that names no declared aggregate or use case, and every test or
    ///     support file with a banned or non-closed name. A mark naming no scenario is <c>mark-unknown</c>, not drift.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and each marked test.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var index = new TestPlacementIndex(model);
        var placed = model.Code.Elements.Where(element => HasTestPlacement(element)).ToList();
        var namespaces = NamespacesOf(placed.Where(element => element.Marks.Count > 0).Select(element => element.File));

        foreach (var element in placed)
        {
            foreach (var mark in element.Marks)
            {
                if (mark.Verb != MarkVerb.Proves)
                {
                    continue;
                }

                if (!model.ById.TryGetValue(mark.RecordId, out var scenario)
                    || scenario.Type != RecordTypes.Scenario)
                {
                    continue;
                }

                CheckMark(model, element, mark, scenario, namespaces, findings, index);
            }
        }

        CheckTestTree(model, findings, index);
        CheckTestFileNames(model, findings, index);
    }

    /// <summary>Checks one proves mark against the home its scenario owner states: a seam or shared home, a flow folder, a trigger or process home, or the use case folder.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="element">The marked test carrying the mark.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="scenario">The scenario record the mark proves.</param>
    /// <param name="namespaces">The parsed namespace per file, filled as files are read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckMark(ProjectModel model, MarkedElement element, CodeMark mark, Record scenario, Dictionary<string, string> namespaces, List<Finding> findings, TestPlacementIndex index)
    {
        var placement = PlacementOf(model, element.File, index);
        var owner = OwnerOf(model, scenario, index);

        if (owner is not null && (owner.Type is RecordTypes.Reaction or RecordTypes.Job))
        {
            CheckTriggerFolder(model, element, mark, owner, placement, namespaces, findings, index);
            return;
        }

        if (owner is not null && owner.Type == RecordTypes.Process)
        {
            CheckProcessFolder(element, mark, owner, placement, namespaces, findings, index);
            return;
        }

        if (placement is { } shared
            && (IsSharedHome(shared.RawSegments) || IsSharedHome(shared.Segments)))
        {
            return;
        }

        if (placement is { } flowPlaced
            && flowPlaced.RawSegments.Length > 0
            && SameName(flowPlaced.RawSegments[0], "Flows")
            && owner?.Type is not (RecordTypes.Reaction or RecordTypes.Job or RecordTypes.Process))
        {
            CheckFlowFolder(model, element, mark, scenario, owner, flowPlaced, namespaces, findings, index);
            return;
        }

        switch (owner?.Type)
        {
            case RecordTypes.Flow:
                CheckFlowOwnerFolder(element, mark, owner, placement, namespaces, findings, index);
                break;
            default:
                CheckUseCaseFolder(model, element, mark, scenario, owner, placement, namespaces, findings, index);
                break;
        }
    }

    /// <summary>Reports a test under Flows whose folder names no declared flow, whose flow is not the flow its scenario belongs to, or whose use case serves no step of the flow; a placed flow test takes the flow namespace.</summary>
    /// <param name="model">The loaded project model that holds every declared flow and use case.</param>
    /// <param name="element">The marked test under the flow folder.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="scenario">The scenario record the mark proves.</param>
    /// <param name="owner">The record the scenario belongs to, or null when none resolves.</param>
    /// <param name="placement">Where the test file sits under its test project.</param>
    /// <param name="namespaces">The parsed namespace per file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckFlowFolder(ProjectModel model, MarkedElement element, CodeMark mark, Record scenario, Record? owner, TestPlacement placement, Dictionary<string, string> namespaces, List<Finding> findings, TestPlacementIndex index)
    {
        var raw = placement.RawSegments;
        var folder = raw.Length >= 3 ? raw[1] : null;
        var flow = folder is null ? null : DeclaredFlow(folder, index);

        if (flow is null)
        {
            findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in flow folder '{folder ?? raw[0]}', but marks '{mark.RecordId}', and no declared flow names that folder.", mark.File, mark.Line, mark.RecordId));
            return;
        }

        if (owner?.Type == RecordTypes.Flow && owner.Id != flow.Id)
        {
            findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in flow folder '{folder}', but marks '{mark.RecordId}', so it belongs in 'Flows/{Naming.Pascal(NameOf(owner))}/'.", mark.File, mark.Line, mark.RecordId));
            return;
        }

        if (owner?.Type == RecordTypes.UseCase
            && !UseCaseServesFlow(owner, flow, index))
        {
            var belongs = UseCaseHomeOf(model, scenario, owner, index);
            findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in flow folder '{folder}', but marks '{mark.RecordId}'" + (belongs is null ? ", and its use case serves no step of that flow." : $", so it belongs in '{belongs}'."), mark.File, mark.Line, mark.RecordId));
            return;
        }

        CheckNamespace(element, mark, ["Flows", Naming.Pascal(NameOf(flow))], namespaces, findings, index);
    }

    /// <summary>The use case folder a scenario's use case takes, for a flow folder finding, or null when its path states no module home.</summary>
    /// <param name="model">The loaded project model that resolves the plural aggregate folder.</param>
    /// <param name="scenario">The scenario record whose path is read.</param>
    /// <param name="owner">The use case record the scenario belongs to.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>The module, aggregate and use case folder path, or null.</returns>
    private static string? UseCaseHomeOf(ProjectModel model, Record scenario, Record owner, TestPlacementIndex index)
    {
        var path = UseCasePathOf(scenario);

        if (path.Module is null || path.Name is null)
        {
            path = PathOf(owner);
        }

        if (path.Module is null || path.Name is null)
        {
            return null;
        }

        return path.Aggregate is null
            ? $"{Naming.Pascal(path.Module)}/{Naming.Pascal(path.Name)}/"
            : $"{Naming.Pascal(path.Module)}/{ExpectedAggregateFolderCached(model, path.Module, path.Aggregate, index)}/{Naming.Pascal(path.Name)}/";
    }

    /// <summary>Reports a reaction or job test outside its trigger home under the module Reactions or Jobs folder, with the trigger namespace.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="element">The marked test proving the trigger scenario.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="owner">The reaction or job record the scenario belongs to.</param>
    /// <param name="placement">Where the test file sits under its test project, or null outside every test root.</param>
    /// <param name="namespaces">The parsed namespace per file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckTriggerFolder(ProjectModel model, MarkedElement element, CodeMark mark, Record owner, TestPlacement? placement, Dictionary<string, string> namespaces, List<Finding> findings, TestPlacementIndex index)
    {
        var homes = TriggerHomesFor(model, owner, index);

        if (homes.Count == 0 || PathOf(owner).Module is not { } module)
        {
            return;
        }

        if (placement is { } placed)
        {
            var matched = homes.FirstOrDefault(home =>
            {
                var segments = placed.Segments;

                return segments.Length >= 3
                    && SameName(segments[0], module)
                    && SameName(segments[1], home.Container)
                    && SameName(segments[2], home.Name);
            });

            if (matched != default)
            {
                CheckHomePlacement(element, mark, placement, namespaces, findings, module, matched.Container, matched.Name, index);
                return;
            }
        }

        var first = homes[0];
        CheckHomePlacement(element, mark, placement, namespaces, findings, module, first.Container, first.Name, index);
    }

    /// <summary>Reports a process test outside its Processes folder under the module, with the process namespace.</summary>
    /// <param name="element">The marked test proving the process scenario.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="owner">The process record the scenario belongs to.</param>
    /// <param name="placement">Where the test file sits under its test project, or null outside every test root.</param>
    /// <param name="namespaces">The parsed namespace per file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckProcessFolder(MarkedElement element, CodeMark mark, Record owner, TestPlacement? placement, Dictionary<string, string> namespaces, List<Finding> findings, TestPlacementIndex index)
    {
        if (PathOf(owner).Module is not { } module)
        {
            return;
        }

        CheckHomePlacement(element, mark, placement, namespaces, findings, module, "Processes", Naming.Pascal(NameOf(owner)), index);
    }

    /// <summary>Reports a flow scenario test outside its Flows folder, with the flow namespace.</summary>
    /// <param name="element">The marked test proving the flow scenario.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="owner">The flow record the scenario belongs to.</param>
    /// <param name="placement">Where the test file sits under its test project, or null outside every test root.</param>
    /// <param name="namespaces">The parsed namespace per file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckFlowOwnerFolder(MarkedElement element, CodeMark mark, Record owner, TestPlacement? placement, Dictionary<string, string> namespaces, List<Finding> findings, TestPlacementIndex index)
    {
        var folder = Naming.Pascal(NameOf(owner));

        if (placement is { } placed)
        {
            var raw = placed.RawSegments;

            if (raw.Length < 3 || !SameName(raw[0], "Flows") || !SameName(raw[1], folder))
            {
                var actual = raw[0];
                findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in folder '{actual}', but marks '{mark.RecordId}', so it belongs in 'Flows/{folder}/'.", mark.File, mark.Line, mark.RecordId));
                return;
            }
        }

        CheckNamespace(element, mark, ["Flows", folder], namespaces, findings, index);
    }

    /// <summary>Checks a test against one module home folder and namespace: the module, its container folder, and the record folder under it.</summary>
    /// <param name="element">The marked test checked against the home.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="placement">Where the test file sits under its test project, or null outside every test root.</param>
    /// <param name="namespaces">The parsed namespace per file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="module">The module the home sits under.</param>
    /// <param name="container">The container folder under the module, such as Reactions, Jobs or Processes.</param>
    /// <param name="name">The record folder under the container, in PascalCase.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckHomePlacement(MarkedElement element, CodeMark mark, TestPlacement? placement, Dictionary<string, string> namespaces, List<Finding> findings, string module, string container, string name, TestPlacementIndex index)
    {
        if (placement is { } placed
            && CheckHomeFolder(element, mark, placed.Segments, module, container, name, findings) == FolderOutcome.Reported)
        {
            return;
        }

        CheckNamespace(element, mark, [Naming.Pascal(module), container, name], namespaces, findings, index);
    }

    /// <summary>Reports the test folder that misses one module home: its module folder, its container folder, or its record folder under the container.</summary>
    /// <param name="element">The marked test whose folder is checked.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="segments">The placement segments of the test file, module first and file name last.</param>
    /// <param name="module">The module the home sits under.</param>
    /// <param name="container">The container folder under the module.</param>
    /// <param name="name">The record folder under the container, in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <returns>Reported when the folder was reported; otherwise Pass.</returns>
    private static FolderOutcome CheckHomeFolder(MarkedElement element, CodeMark mark, string[] segments, string module, string container, string name, List<Finding> findings)
    {
        if (!SameName(segments[0], module))
        {
            findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in module folder '{segments[0]}', but marks '{mark.RecordId}'.", mark.File, mark.Line, mark.RecordId));
            return FolderOutcome.Reported;
        }

        if (segments.Length < 3 || !SameName(segments[1], container) || !SameName(segments[2], name))
        {
            var actual = segments.Length > 1 ? segments[1] : segments[0];
            findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in folder '{actual}', but marks '{mark.RecordId}', so it belongs in '{Naming.Pascal(module)}/{container}/{name}/'.", mark.File, mark.Line, mark.RecordId));
            return FolderOutcome.Reported;
        }

        return FolderOutcome.Pass;
    }

    /// <summary>Reports a use case scenario test outside its use case folder or namespace, with an aggregate folder test taking the aggregate namespace.</summary>
    /// <param name="model">The loaded project model that resolves the plural aggregate folder.</param>
    /// <param name="element">The marked test proving the use case scenario.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="scenario">The scenario record the mark proves.</param>
    /// <param name="owner">The use case record the scenario belongs to, or null when none resolves.</param>
    /// <param name="placement">Where the test file sits under its test project, or null outside every test root.</param>
    /// <param name="namespaces">The parsed namespace per file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckUseCaseFolder(ProjectModel model, MarkedElement element, CodeMark mark, Record scenario, Record? owner, TestPlacement? placement, Dictionary<string, string> namespaces, List<Finding> findings, TestPlacementIndex index)
    {
        var path = UseCasePathOf(scenario);

        if ((path.Module is null || path.Name is null) && owner is not null)
        {
            path = PathOf(owner);
        }

        if (path.Module is null || path.Name is null)
        {
            return;
        }

        var outcome = FolderOutcome.Pass;

        if (placement is { } placed)
        {
            outcome = CheckTestFolder(model, element, mark, path, placed.Segments, findings, index);

            if (outcome is FolderOutcome.Reported or FolderOutcome.PassNoNamespace || InExemptPlacement(placed))
            {
                return;
            }
        }

        var expected = new List<string> { Naming.Pascal(path.Module!) };

        if (path.Aggregate is not null)
        {
            expected.Add(ExpectedAggregateFolderCached(model, path.Module!, path.Aggregate, index));
        }

        if (outcome != FolderOutcome.AggregateDirect)
        {
            expected.Add(Naming.Pascal(path.Name!));
        }

        CheckNamespace(element, mark, expected, namespaces, findings, index);
    }

    /// <summary>Reports the test folder that misses the code folder of the scenario's use case, or passes a file that sits directly in its aggregate folder.</summary>
    /// <param name="model">The loaded project model that resolves the plural aggregate folder.</param>
    /// <param name="element">The marked test whose folder is checked.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="path">The module, aggregate and use case the scenario's folder path states.</param>
    /// <param name="segments">The placement segments of the test file, module first and file name last.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>How the folder check ended.</returns>
    private static FolderOutcome CheckTestFolder(ProjectModel model, MarkedElement element, CodeMark mark, PlacementPath path, string[] segments, List<Finding> findings, TestPlacementIndex index)
    {
        if (!SameName(segments[0], path.Module!))
        {
            findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in module folder '{segments[0]}', but marks '{mark.RecordId}'.", mark.File, mark.Line, mark.RecordId));
            return FolderOutcome.Reported;
        }

        if (segments.Length == 2 || ExemptTestFolder(segments[1]))
        {
            return segments.Length > 2 && ExemptTestFolder(segments[1]) ? FolderOutcome.PassNoNamespace : FolderOutcome.Pass;
        }

        if (path.Aggregate is null)
        {
            if (segments.Length >= 4 && SameName(segments[2], path.Name!))
            {
                findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in folder '{segments[1]}', but marks '{mark.RecordId}'.", mark.File, mark.Line, mark.RecordId));
                return FolderOutcome.Reported;
            }

            if (!SameName(segments[1], path.Name!))
            {
                findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in folder '{segments[1]}', but marks '{mark.RecordId}'.", mark.File, mark.Line, mark.RecordId));
                return FolderOutcome.Reported;
            }

            return FolderOutcome.Pass;
        }

        var expected = ExpectedAggregateFolderCached(model, path.Module!, path.Aggregate, index);
        var useCase = Naming.Pascal(path.Name!);

        if (segments.Length == 3 && SameName(segments[1], expected))
        {
            return FolderOutcome.AggregateDirect;
        }

        if (segments.Length >= 4 && SameName(segments[2], path.Name!))
        {
            if (SameName(segments[1], expected))
            {
                return FolderOutcome.Pass;
            }

            findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in folder '{segments[1]}', but marks '{mark.RecordId}', so it belongs in '{segments[0]}/{expected}/{useCase}/'.", mark.File, mark.Line, mark.RecordId));
            return FolderOutcome.Reported;
        }

        findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in folder '{segments[1]}', but marks '{mark.RecordId}', so it belongs in '{segments[0]}/{expected}/{useCase}/'.", mark.File, mark.Line, mark.RecordId));
        return FolderOutcome.Reported;
    }

    /// <summary>Reports the test namespace that names another path than the expected placement segments.</summary>
    /// <param name="element">The marked test whose namespace is checked.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="expected">The expected namespace segments after the product, in placement order.</param>
    /// <param name="namespaces">The parsed namespace per file, filled as files are read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckNamespace(MarkedElement element, CodeMark mark, List<string> expected, Dictionary<string, string> namespaces, List<Finding> findings, TestPlacementIndex index)
    {
        var product = index.ProductName;

        if (product.Length == 0)
        {
            return;
        }

        if (NamespaceOf(element.File, namespaces) is not { Length: > 0 } actual)
        {
            return;
        }

        if (PlacedSegments(product, actual) is not { } placed
            || !NamespaceMatches(placed, expected))
        {
            findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' declares namespace '{actual}', but '{mark.RecordId}' places it under '{product}.{string.Join(".", expected)}'.", mark.File, mark.Line, mark.RecordId));
        }
    }

    /// <summary>Reports every test folder under a module folder that names no declared aggregate or use case of that module. A Support folder, an adapter test path under Infrastructure, and a module with no declared aggregates or use cases state no mirror, so they are left out.</summary>
    /// <param name="model">The loaded project model that holds every declared aggregate and use case.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckTestTree(ProjectModel model, List<Finding> findings, TestPlacementIndex index)
    {
        var portStubFolders = ClosedTestFolderChecks.ConfiguredPortStubFolders(model, index.DeclaredModuleNames);
        index.PortStubFolders = portStubFolders;

        foreach (var stub in portStubFolders)
        {
            for (var at = stub; !string.IsNullOrEmpty(at); at = Path.GetDirectoryName(at) ?? "")
            {
                index.PortStubAncestors.Add(at);
            }
        }

        if (index.Aggregates.Count == 0 && index.UseCases.Count == 0)
        {
            return;
        }

        foreach (var root in model.Config.TestRoots)
        {
            if (root.Length == 0 || !Directory.Exists(root))
            {
                continue;
            }

            foreach (var project in ChildFolders(root))
            {
                CheckTestProject(model, project, findings, index);
            }
        }
    }

    /// <summary>Reports every aggregate and use case folder under each module folder of one test project that names no declared record. A per-module UnitTests or IntegrationTests project states its module in its name, so its aggregates and use cases sit directly under the project folder.</summary>
    /// <param name="model">The loaded project model that holds the consumer root for relative paths.</param>
    /// <param name="project">The absolute test project folder.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckTestProject(ProjectModel model, string project, List<Finding> findings, TestPlacementIndex index)
    {
        if (PerModuleModule(Path.GetFileName(project), index) is { } moduleName)
        {
            if (!index.ModuleDataByKebab.TryGetValue(Naming.Kebab(moduleName), out var moduleData))
            {
                return;
            }

            foreach (var child in ChildFolders(project))
            {
                CheckTestModuleChild(model, moduleName, child, moduleData, findings, index);
            }

            return;
        }

        foreach (var module in ChildFolders(project))
        {
            var name = Path.GetFileName(module);

            if (ExemptTestFolder(name))
            {
                continue;
            }

            if (!index.ModuleDataByKebab.TryGetValue(Naming.Kebab(name), out var moduleData))
            {
                continue;
            }

            foreach (var child in ChildFolders(module))
            {
                CheckTestModuleChild(model, name, child, moduleData, findings, index);
            }
        }
    }

    /// <summary>Reports one folder under a test module folder that names no declared aggregate or module-level use case of the module, and descends into an aggregate folder.</summary>
    /// <param name="model">The loaded project model that holds the consumer root for relative paths.</param>
    /// <param name="moduleName">The test module folder name as written on disk.</param>
    /// <param name="child">The absolute child folder under the test module folder.</param>
    /// <param name="moduleData">The declared aggregates and use cases of the module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckTestModuleChild(ProjectModel model, string moduleName, string child, ModuleTestData moduleData, List<Finding> findings, TestPlacementIndex index)
    {
        var name = Path.GetFileName(child);

        if (ExemptTestFolder(name))
        {
            return;
        }

        if (IsPortStubFolder(child, index))
        {
            return;
        }

        if (moduleData.AggregateByExpectedKebab.TryGetValue(Naming.Kebab(name), out var aggregate))
        {
            var home = Naming.Kebab(SingularOf(aggregate.Aggregate));

            foreach (var useCase in ChildFolders(child))
            {
                var useCaseName = Path.GetFileName(useCase);

                if (ExemptTestFolder(useCaseName))
                {
                    continue;
                }

                if (!moduleData.AggregateUseCaseKeys.Contains((home, Naming.Kebab(useCaseName))))
                {
                    findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(model.Config.Root, useCase)}' names no use case of aggregate '{name}'.", useCase, 1, null));
                }
            }

            return;
        }

        if (moduleData.ModuleLevelUseCaseKebabs.Contains(Naming.Kebab(name)))
        {
            return;
        }

        findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(model.Config.Root, child)}' names no declared aggregate or module-level use case of module '{moduleName}'.", child, 1, null));
    }

    /// <summary>Whether a folder is a configured port stub folder, sits inside one, or holds one under it.</summary>
    /// <param name="folder">The absolute folder to judge.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>True when the folder is part of a configured port stub folder path; otherwise false.</returns>
    private static bool IsPortStubFolder(string folder, TestPlacementIndex index)
    {
        var full = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (index.PortStubAncestors.Contains(full))
        {
            return true;
        }

        for (var at = full; at.Length > 0; at = Path.GetDirectoryName(at) ?? "")
        {
            if (index.PortStubFolders.Contains(at))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a test folder is exempt from the aggregate/use-case mirror: shared support, adapter tests under Infrastructure, synced Generated suites, trigger suites under Reactions, Jobs, and Processes, rule suites, and the seam, flow, plumbing, security, surface, kernel, rulebook and adapter homes.</summary>
    /// <param name="name">The folder name as written on disk.</param>
    /// <returns>True for an exempt test folder; otherwise false.</returns>
    private static bool ExemptTestFolder(string name) =>
        string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Infrastructure", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Generated", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Scenarios", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Calculations", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Reactions", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Jobs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Processes", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Rules", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Flows", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Seams", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Plumbing", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Security", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Surface", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Kernel", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Rulebooks", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Adapters", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the placement segments state a seam or shared home with no single use case folder: a Seams folder, or a plumbing, security, surface, kernel, rulebook or adapter folder at the project or module level.</summary>
    /// <param name="segments">The placement segments, first folder first and file name last.</param>
    /// <returns>True when the segments state a seam or shared home; otherwise false.</returns>
    private static bool IsSharedHome(string[] segments) =>
        segments.Length > 0
        && (SameName(segments[0], "Seams")
            || SharedHomes.Contains(segments[0])
            || (segments.Length > 1 && SharedHomes.Contains(segments[1])));

    /// <summary>Whether any of the first two placement folders, raw or effective, is exempt from the use case mirror.</summary>
    /// <param name="placement">Where the test file sits under its test project.</param>
    /// <returns>True when an exempt folder states the placement; otherwise false.</returns>
    private static bool InExemptPlacement(TestPlacement placement) =>
        (placement.RawSegments.Length > 0 && ExemptTestFolder(placement.RawSegments[0]))
        || (placement.RawSegments.Length > 1 && ExemptTestFolder(placement.RawSegments[1]))
        || (placement.Segments.Length > 0 && ExemptTestFolder(placement.Segments[0]))
        || (placement.Segments.Length > 1 && ExemptTestFolder(placement.Segments[1]));

    /// <summary>The child folders of one folder in ordinal order, or an empty list when the folder cannot be read.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <returns>The child folders in ordinal order, without build output and tool folders.</returns>
    private static List<string> ChildFolders(string folder)
    {
        try
        {
            return Directory.EnumerateDirectories(folder)
                .Where(child => !SourceTree.SkippedFolders.Contains(Path.GetFileName(child)))
                .OrderBy(child => child, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>The expected aggregate folder for one module and aggregate folder, read once per pair and kept in the memo table.</summary>
    /// <param name="model">The loaded project model that holds the declared aggregates.</param>
    /// <param name="module">The module the aggregate sits in.</param>
    /// <param name="aggregate">The aggregate folder the record sits under.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>The plural aggregate folder, such as Expenses.</returns>
    private static string ExpectedAggregateFolderCached(ProjectModel model, string module, string aggregate, TestPlacementIndex index)
    {
        var key = (module, aggregate);

        if (index.ExpectedAggregateByKey.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var folder = ExpectedAggregateFolder(model, module, aggregate);
        index.ExpectedAggregateByKey[key] = folder;

        return folder;
    }

    /// <summary>Every container folder a reaction or job trigger's code lives in, read once per trigger record and kept in the memo table.</summary>
    /// <param name="model">The loaded project model, kept so trigger homes read the same shape everywhere.</param>
    /// <param name="owner">The reaction or job record whose triggers are read.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>Each container folder, the PascalCase folder name under it, and null for the aggregate, or none when the trigger names no home.</returns>
    private static List<(string Container, string Name, string? Aggregate)> TriggerHomesFor(ProjectModel model, Record owner, TestPlacementIndex index)
    {
        if (index.TriggerHomesByOwnerId.TryGetValue(owner.Id, out var cached))
        {
            return cached;
        }

        var homes = TriggerHomesOf(model, owner).ToList();
        index.TriggerHomesByOwnerId[owner.Id] = homes;

        return homes;
    }

    /// <summary>The record a scenario belongs to: the page that carries it when it is an entry, the one owner in its file, the owner whose scenarios list names it, or the owner its identifier home names.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="scenario">The scenario record whose owner is wanted.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>The owning use case, reaction, job, process or flow record, or null when none resolves.</returns>
    private static Record? OwnerOf(ProjectModel model, Record scenario, TestPlacementIndex index)
    {
        if (index.OwnerByScenarioId.TryGetValue(scenario.Id, out var cached))
        {
            return cached;
        }

        var owner = OwnerOfUncached(model, scenario, index);
        index.OwnerByScenarioId[scenario.Id] = owner;

        return owner;
    }

    /// <summary>Resolves the record a scenario belongs to without the memo, by page, file, scenarios list, then identifier home.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="scenario">The scenario record whose owner is wanted.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>The owning use case, reaction, job, process or flow record, or null when none resolves.</returns>
    private static Record? OwnerOfUncached(ProjectModel model, Record scenario, TestPlacementIndex index)
    {
        if (scenario.PageId is { Length: > 0 } pageId
            && model.ById.TryGetValue(pageId, out var paged)
            && IsScenarioOwner(paged.Type))
        {
            return paged;
        }

        if (index.OwnersByFile.TryGetValue(scenario.File, out var filedAll))
        {
            Record? filed = null;
            var filedCount = 0;

            foreach (var candidate in filedAll)
            {
                if (candidate.Id == scenario.Id)
                {
                    continue;
                }

                filed = candidate;
                filedCount++;

                if (filedCount > 1)
                {
                    break;
                }
            }

            if (filedCount == 1)
            {
                return filed;
            }
        }

        if (index.OwnerByListedScenario.TryGetValue(scenario.Id, out var listed))
        {
            return listed;
        }

        if (!Identifiers.TrySplit(scenario.Id, out _, out var home, out _) || home is not { Length: > 0 })
        {
            return null;
        }

        var candidates = index.OwnersByNameKebab.TryGetValue(Naming.Kebab(home), out var byHome)
            ? byHome
            : [];

        if (candidates.Count == 0)
        {
            return null;
        }

        if (candidates.Count == 1)
        {
            return candidates[0];
        }

        var inModule = scenario.Module is null
            ? []
            : candidates.Where(candidate => SameName(candidate.Module ?? "", scenario.Module)).ToList();
        var pool = inModule.Count > 0 ? inModule : candidates;

        foreach (var type in new[] { RecordTypes.UseCase, RecordTypes.Reaction, RecordTypes.Job, RecordTypes.Process, RecordTypes.Flow })
        {
            var typed = pool.FirstOrDefault(candidate => candidate.Type == type);

            if (typed is not null)
            {
                return typed;
            }
        }

        return pool[0];
    }

    /// <summary>Whether a record type owns scenarios: a use case, reaction, job, process or flow.</summary>
    /// <param name="type">The record type name.</param>
    /// <returns>True when a record of this type owns scenarios; otherwise false.</returns>
    private static bool IsScenarioOwner(string type) =>
        type is RecordTypes.UseCase or RecordTypes.Reaction or RecordTypes.Job or RecordTypes.Process or RecordTypes.Flow;

    /// <summary>The declared flow whose name the folder states, or null when no declared flow names it.</summary>
    /// <param name="folder">The flow folder name as written on disk.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>The declared flow record, or null.</returns>
    private static Record? DeclaredFlow(string folder, TestPlacementIndex index) =>
        index.FlowsByNameKebab.TryGetValue(Naming.Kebab(folder), out var flow) ? flow : null;

    /// <summary>Whether a use case serves a step of a flow, by the step identifiers the flow declares and the step records its page carries.</summary>
    /// <param name="useCase">The use case that may serve a step.</param>
    /// <param name="flow">The flow whose steps are read.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>True when the use case serves a step of the flow; otherwise false.</returns>
    private static bool UseCaseServesFlow(Record useCase, Record flow, TestPlacementIndex index)
    {
        var key = (useCase.Id, flow.Id);

        if (index.ServesFlowByPair.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var steps = new HashSet<string>(flow.StepIds(), StringComparer.Ordinal);

        if (index.StepIdsByPageId.TryGetValue(flow.Id, out var pageSteps))
        {
            steps.UnionWith(pageSteps);
        }

        var serves = steps.Count > 0
            && useCase.Ids(RecordFields.Serves).Any(id => steps.Contains(Identifiers.BaseId(id)));
        index.ServesFlowByPair[key] = serves;

        return serves;
    }

    /// <summary>Where a test file sits under its test project, with a per-module UnitTests or IntegrationTests project module restored first, or null when the file sits outside every test root or in a project root.</summary>
    /// <param name="model">The loaded project model that holds the test roots and declared modules.</param>
    /// <param name="file">The full path of the test file.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>The placement with the module first and the file name last, or null outside the test mirror.</returns>
    private static TestPlacement? PlacementOf(ProjectModel model, string file, TestPlacementIndex index)
    {
        if (index.PlacementByFile.TryGetValue(file, out var cached))
        {
            return cached;
        }

        var placement = PlacementOfUncached(model, file, index);
        index.PlacementByFile[file] = placement;

        return placement;
    }

    /// <summary>Resolves where a test file sits under its test project without the memo.</summary>
    /// <param name="model">The loaded project model that holds the test roots and declared modules.</param>
    /// <param name="file">The full path of the test file.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>The placement with the module first and the file name last, or null outside the test mirror.</returns>
    private static TestPlacement? PlacementOfUncached(ProjectModel model, string file, TestPlacementIndex index)
    {
        foreach (var root in model.Config.TestRoots)
        {
            if (!SourceRoots.IsUnder(root, file))
            {
                continue;
            }

            var segments = PathText.Relative(root, file).Split('/');

            if (segments.Length < 3)
            {
                return null;
            }

            var raw = segments.Skip(1).ToArray();
            var effective = PerModuleModule(segments[0], index) is { } module
                ? new[] { module }.Concat(raw).ToArray()
                : raw;

            return new TestPlacement(raw, effective);
        }

        return null;
    }

    /// <summary>The declared module a per-module UnitTests or IntegrationTests project name states, as the segment the project name carries, or null when the project is no per-module test project of a declared module. The Kernel UnitTests and CrossModule IntegrationTests names state shared planes, not a module.</summary>
    /// <param name="project">The test project folder name, such as a product and module UnitTests test project.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>The module segment of the project name, or null.</returns>
    private static string? PerModuleModule(string project, TestPlacementIndex index)
    {
        if (index.PerModuleByProject.TryGetValue(project, out var cached))
        {
            return cached;
        }

        var module = PerModuleModuleUncached(project, index);
        index.PerModuleByProject[project] = module;

        return module;
    }

    /// <summary>Resolves the declared module a per-module project name states without the memo.</summary>
    /// <param name="project">The test project folder name, such as a product and module UnitTests test project.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    /// <returns>The module segment of the project name, or null.</returns>
    private static string? PerModuleModuleUncached(string project, TestPlacementIndex index)
    {
        var parts = project.Split('.');

        if (parts.Length < 3
            || parts.Any(part => part.Length == 0)
            || (!string.Equals(parts[^1], "UnitTests", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(parts[^1], "IntegrationTests", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(parts[^1], "AcceptanceTests", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var candidate = parts[^2];

        if (string.Equals(candidate, "Kernel", StringComparison.OrdinalIgnoreCase)
            || string.Equals(candidate, "CrossModule", StringComparison.OrdinalIgnoreCase)
            || string.Equals(candidate, "Flows", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return index.DeclaredModuleKebabs.Contains(Naming.Kebab(candidate)) ? candidate : null;
    }

    /// <summary>Whether the element is a test outside the Infrastructure layer, whose folder and namespace follow its scenario.</summary>
    /// <param name="element">The marked code element.</param>
    /// <returns>True when the element is a test whose placement is checked.</returns>
    private static bool HasTestPlacement(MarkedElement element) =>
        element.Kind == CodeKind.Test
        && ArchitectureLayerResolver.FolderLayer(element.File) != ArchitectureLayer.Infrastructure;

    /// <summary>Reports every test or support file under a test root or the withheld proof folder whose stem carries a banned fragment, every file in every test project whose stem carries no closed role suffix for its home, so no bare Tests file stands anywhere, and every adapter or seam contract test file outside its adapter or seam folder.</summary>
    /// <param name="model">The loaded project model that holds the consumer root and test roots.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="index">The precomputed lookups for this run.</param>
    private static void CheckTestFileNames(ProjectModel model, List<Finding> findings, TestPlacementIndex index)
    {
        var roots = new List<string>(model.Config.TestRoots);
        var withheld = Path.Combine(model.Config.Root, ".litespec", "proof", "withheld");

        if (!roots.Contains(withheld, StringComparer.OrdinalIgnoreCase))
        {
            roots.Add(withheld);
        }

        var files = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var root in roots)
        {
            if (root.Length == 0 || !Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in CsFilesUnder(root))
            {
                files.Add(file);
            }
        }

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);

            if (IsExcludedFileName(fileName))
            {
                continue;
            }

            var stem = fileName[..^3];
            var relative = PathText.Relative(model.Config.Root, file);

            if (BannedFragmentOf(stem) is { } banned)
            {
                findings.Add(new Finding("code-placement-drift", $"File '{relative}' carries the banned name fragment '{banned}' in '{stem}'; rename it for the record it proves.", file, 1, null));
                continue;
            }

            var segments = SegmentsOf(roots, file);
            var project = segments.Length > 1 ? segments[0] : "";
            var folders = segments.Length > 1 ? segments.Skip(1).ToArray() : [];
            var effective = PerModuleModule(project, index) is { } module
                ? new[] { module }.Concat(folders).ToArray()
                : folders;

            if (fileName.EndsWith("AdapterTests.cs", StringComparison.OrdinalIgnoreCase)
                && !IsAdapterTestHome(folders)
                && !IsAdapterTestHome(effective))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{relative}' ends in 'AdapterTests.cs' but sits outside a module Adapters folder; adapter tests sit in '{{Module}}/Adapters/{{ExternalSystem}}/'.", file, 1, null));
                continue;
            }

            if (fileName.EndsWith("SeamContractTests.cs", StringComparison.OrdinalIgnoreCase)
                && !IsSeamContractTestHome(folders)
                && !IsSeamContractTestHome(effective))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{relative}' ends in 'SeamContractTests.cs' but sits outside a seam folder; seam contract tests sit in 'Seams/{{Producer}}To{{Consumer}}/'.", file, 1, null));
                continue;
            }

            // FlowSteps carry a support suffix in LS4009, so a steps file in its Flows/{Flow}/ home is a support file here too; elsewhere it carries no closed test suffix.
            var inSupport = segments.Any(segment => SameName(segment, "Support"))
                || IsTestKitProject(project)
                || (fileName.EndsWith("FlowSteps.cs", StringComparison.Ordinal)
                    && folders.Length >= 2
                    && SameName(folders[0], "Flows"));
            var closed = inSupport
                ? SupportSuffixes.Any(suffix => stem.EndsWith(suffix, StringComparison.Ordinal))
                : TestSuffixes.Any(suffix => stem.EndsWith(suffix, StringComparison.Ordinal));

            if (!closed)
            {
                findings.Add(new Finding("code-placement-drift", $"File '{relative}' carries no closed {(inSupport ? "support" : "test")} suffix in '{stem}'; rename it with a closed {(inSupport ? "support" : "test")} role suffix.", file, 1, null));
            }
        }
    }

    /// <summary>Whether the folders under a test project state an adapter test home: a module folder, its Adapters folder and one external system folder, or, in a per-module project, the Adapters and external system folders at its root.</summary>
    /// <param name="folders">The path segments under the test project folder, file name last.</param>
    /// <returns>True when the folders state an adapter test home; otherwise false.</returns>
    private static bool IsAdapterTestHome(string[] folders) =>
        (folders.Length == 4 && SameName(folders[1], "Adapters") && folders[2].Length > 0)
        || (folders.Length == 3 && SameName(folders[0], "Adapters") && folders[1].Length > 0);

    /// <summary>Whether the folders under a test project state a seam contract test home: a Seams folder and one producer to consumer folder under it.</summary>
    /// <param name="folders">The path segments under the test project folder, file name last.</param>
    /// <returns>True when the folders state a seam contract test home; otherwise false.</returns>
    private static bool IsSeamContractTestHome(string[] folders) =>
        folders.Length == 3
        && SameName(folders[0], "Seams")
        && IsProducerToConsumerFolder(folders[1]);

    /// <summary>Whether a folder name spells one producer to one consumer: a To between two names that each start with a capital letter.</summary>
    /// <param name="name">The folder name as written on disk.</param>
    /// <returns>True when the name spells a producer to consumer pair; otherwise false.</returns>
    private static bool IsProducerToConsumerFolder(string name)
    {
        for (var at = name.IndexOf("To", StringComparison.Ordinal); at >= 0; at = name.IndexOf("To", at + 1, StringComparison.Ordinal))
        {
            if (at > 0 && at + 2 < name.Length && char.IsUpper(name[0]) && char.IsUpper(name[at + 2]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Every C# file under one folder in path order, without build output and tool folders, or the files read before the folder could not be read further.</summary>
    /// <param name="root">The absolute folder to walk.</param>
    /// <returns>The C# files under the folder.</returns>
    private static List<string> CsFilesUnder(string root)
    {
        var files = new List<string>();

        try
        {
            foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var relative = Path.GetRelativePath(root, file);
                var skipped = false;
                var start = 0;

                while (start < relative.Length)
                {
                    var separator = relative.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], start);
                    var end = separator < 0 ? relative.Length : separator;

                    if (SourceTree.SkippedFolders.Contains(relative[start..end]))
                    {
                        skipped = true;
                        break;
                    }

                    if (separator < 0)
                    {
                        break;
                    }

                    start = separator + 1;
                }

                if (skipped)
                {
                    continue;
                }

                files.Add(file);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return files;
        }

        return files;
    }

    /// <summary>Whether a file name is generated or framework-owned and carries no test or support role name: a generated or source-generator file, GlobalUsings, or AssemblyInfo.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <returns>True for an excluded file name; otherwise false.</returns>
    private static bool IsExcludedFileName(string fileName) =>
        fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
        || fileName.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, "GlobalUsings.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, "AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase);

    /// <summary>The path segments of a file under the most specific walk root that holds it, walk root excluded.</summary>
    /// <param name="roots">The walk roots: the test roots and the withheld proof folder.</param>
    /// <param name="file">The full path of the file.</param>
    /// <returns>The segments under its walk root, or an empty list when no walk root holds it.</returns>
    private static string[] SegmentsOf(List<string> roots, string file)
    {
        string? home = null;

        foreach (var root in roots)
        {
            if (root.Length > 0
                && SourceRoots.IsUnder(root, file)
                && (home is null || root.Length > home.Length))
            {
                home = root;
            }
        }

        return home is null ? [] : PathText.Relative(home, file).Split('/');
    }

    /// <summary>Whether a test project name is the shared IntegrationTests test kit project, whose files all carry support suffixes.</summary>
    /// <param name="project">The test project folder name.</param>
    /// <returns>True for an IntegrationTests test kit project; otherwise false.</returns>
    private static bool IsTestKitProject(string project) =>
        project.EndsWith(".IntegrationTests.TestKit", StringComparison.OrdinalIgnoreCase)
        || project.EndsWith(".AcceptanceTests.TestKit", StringComparison.OrdinalIgnoreCase);

    /// <summary>The banned fragment a file stem carries: a batch fragment such as a numbered part or wave, or a vague PascalCase word stated as a whole word, or null when the stem carries none.</summary>
    /// <param name="stem">The file name without its extension.</param>
    /// <returns>The banned fragment as written, or null.</returns>
    private static string? BannedFragmentOf(string stem)
    {
        for (var at = 0; at < BannedFragments.Length; at++)
        {
            if (!stem.Contains(BannedFragmentHints[at], StringComparison.Ordinal))
            {
                continue;
            }

            var match = BannedFragments[at].Match(stem);

            if (match.Success)
            {
                return match.Value;
            }
        }

        var words = PascalWords(stem);

        foreach (var word in words)
        {
            if (BannedWords.Contains(word))
            {
                return word;
            }
        }

        return null;
    }

    /// <summary>The PascalCase words of a file stem, split at each capital that opens a word, so an acronym stays whole and a word inside a longer word never splits out.</summary>
    /// <param name="stem">The file name without its extension.</param>
    /// <returns>The words of the stem in order.</returns>
    private static List<string> PascalWords(string stem)
    {
        var words = new List<string>();
        var start = 0;

        for (var index = 1; index < stem.Length; index++)
        {
            if (!char.IsUpper(stem[index]))
            {
                continue;
            }

            var previous = stem[index - 1];
            var nextIsLower = index + 1 < stem.Length && char.IsLower(stem[index + 1]);

            if (char.IsLower(previous) || char.IsDigit(previous) || (char.IsUpper(previous) && nextIsLower))
            {
                words.Add(stem[start..index]);
                start = index;
            }
        }

        if (stem.Length > start)
        {
            words.Add(stem[start..]);
        }

        return words;
    }
}
