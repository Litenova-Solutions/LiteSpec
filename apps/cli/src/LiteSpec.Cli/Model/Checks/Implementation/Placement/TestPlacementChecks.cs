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

/// <summary>The test placement check: every test outside Infrastructure mirrors the folder and namespace of the record its scenario proves, trigger, process and flow scenarios take their trigger or flow homes, per-module Domain test projects take their module from the project name, and every test or support file carries a closed role suffix with no banned name fragment.</summary>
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

    /// <summary>The closed role suffixes a test file outside Support carries in a V7 test project.</summary>
    private static readonly string[] TestSuffixes =
    [
        "DomainTests", "TransitionsTests", "CalculationExamplesTests", "RuleTests", "ScenarioTests",
        "PipelineTests", "ReactionTests", "JobTests", "ProcessTests", "SeamContractTests", "HttpTests",
        "AdapterTests", "PlumbingTests", "ParityTests", "ConcurrencyTests", "WithheldTests",
        "FlowFeatureTests",
    ];

    /// <summary>The closed role suffixes a support file carries in a V7 test project.</summary>
    private static readonly string[] SupportSuffixes =
    [
        "AssemblyFixture", "Fixture", "TemplateDatabase", "WebAppFactory", "Collection",
        "OutboxTestHarness", "Scenario", "Extensions", "PortStub", "Faults",
        "WorldBuilder", "TestData", "HttpDriver", "Loader", "Spec", "Case", "FlowSteps",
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

    /// <summary>The banned vague PascalCase words a test or support file name never carries as a whole word.</summary>
    private static readonly HashSet<string> BannedWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "Helpers", "Helper", "Utils", "Utility", "Common", "Shared", "Misc", "Other", "General", "Manager", "Stuff",
    };

    /// <summary>Where a test file sits under its test project: the segments under the project folder, and the placement segments with a per-module Domain project module restored first.</summary>
    /// <param name="RawSegments">The path segments under the project folder, file name last.</param>
    /// <param name="Segments">The placement segments: for a per-module Domain test project the module the project name states first, then the raw segments.</param>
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

    /// <summary>
    ///     Reports every test whose folder or namespace misses the home of the record its scenario proves,
    ///     every test folder under a module that names no declared aggregate or use case, and every test or
    ///     support file with a banned or non-closed name. A mark naming no scenario is <c>mark-unknown</c>, not drift.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and each marked test.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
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

                CheckMark(model, element, mark, scenario, namespaces, findings);
            }
        }

        CheckTestTree(model, findings);
        CheckTestFileNames(model, findings);
    }

    /// <summary>Checks one proves mark against the home its scenario owner states: a seam or shared home, a flow folder, a trigger or process home, or the use case folder.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="element">The marked test carrying the mark.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="scenario">The scenario record the mark proves.</param>
    /// <param name="namespaces">The parsed namespace per file, filled as files are read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMark(ProjectModel model, MarkedElement element, CodeMark mark, Record scenario, Dictionary<string, string> namespaces, List<Finding> findings)
    {
        var placement = PlacementOf(model, element.File);
        var owner = OwnerOf(model, scenario);

        if (owner is not null && (owner.Type is RecordTypes.Reaction or RecordTypes.Job))
        {
            CheckTriggerFolder(model, element, mark, owner, placement, namespaces, findings);
            return;
        }

        if (owner is not null && owner.Type == RecordTypes.Process)
        {
            CheckProcessFolder(model, element, mark, owner, placement, namespaces, findings);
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
            CheckFlowFolder(model, element, mark, scenario, owner, flowPlaced, namespaces, findings);
            return;
        }

        switch (owner?.Type)
        {
            case RecordTypes.Flow:
                CheckFlowOwnerFolder(model, element, mark, owner, placement, namespaces, findings);
                break;
            default:
                CheckUseCaseFolder(model, element, mark, scenario, owner, placement, namespaces, findings);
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
    private static void CheckFlowFolder(ProjectModel model, MarkedElement element, CodeMark mark, Record scenario, Record? owner, TestPlacement placement, Dictionary<string, string> namespaces, List<Finding> findings)
    {
        var raw = placement.RawSegments;
        var folder = raw.Length >= 3 ? raw[1] : null;
        var flow = folder is null ? null : DeclaredFlow(model, folder);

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
            && !UseCaseServesFlow(model, owner, flow))
        {
            var belongs = UseCaseHomeOf(model, scenario, owner);
            findings.Add(new Finding("code-placement-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in flow folder '{folder}', but marks '{mark.RecordId}'" + (belongs is null ? ", and its use case serves no step of that flow." : $", so it belongs in '{belongs}'."), mark.File, mark.Line, mark.RecordId));
            return;
        }

        CheckNamespace(model, element, mark, ["Flows", Naming.Pascal(NameOf(flow))], namespaces, findings);
    }

    /// <summary>The use case folder a scenario's use case takes, for a flow folder finding, or null when its path states no module home.</summary>
    /// <param name="model">The loaded project model that resolves the plural aggregate folder.</param>
    /// <param name="scenario">The scenario record whose path is read.</param>
    /// <param name="owner">The use case record the scenario belongs to.</param>
    /// <returns>The module, aggregate and use case folder path, or null.</returns>
    private static string? UseCaseHomeOf(ProjectModel model, Record scenario, Record owner)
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
            : $"{Naming.Pascal(path.Module)}/{ExpectedAggregateFolder(model, path.Module, path.Aggregate)}/{Naming.Pascal(path.Name)}/";
    }

    /// <summary>Reports a reaction or job test outside its trigger home under the module Reactions or Jobs folder, with the trigger namespace.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="element">The marked test proving the trigger scenario.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="owner">The reaction or job record the scenario belongs to.</param>
    /// <param name="placement">Where the test file sits under its test project, or null outside every test root.</param>
    /// <param name="namespaces">The parsed namespace per file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckTriggerFolder(ProjectModel model, MarkedElement element, CodeMark mark, Record owner, TestPlacement? placement, Dictionary<string, string> namespaces, List<Finding> findings)
    {
        var homes = TriggerHomesOf(model, owner).ToList();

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
                CheckHomePlacement(model, element, mark, placement, namespaces, findings, module, matched.Container, matched.Name);
                return;
            }
        }

        var first = homes[0];
        CheckHomePlacement(model, element, mark, placement, namespaces, findings, module, first.Container, first.Name);
    }

    /// <summary>Reports a process test outside its Processes folder under the module, with the process namespace.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="element">The marked test proving the process scenario.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="owner">The process record the scenario belongs to.</param>
    /// <param name="placement">Where the test file sits under its test project, or null outside every test root.</param>
    /// <param name="namespaces">The parsed namespace per file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckProcessFolder(ProjectModel model, MarkedElement element, CodeMark mark, Record owner, TestPlacement? placement, Dictionary<string, string> namespaces, List<Finding> findings)
    {
        if (PathOf(owner).Module is not { } module)
        {
            return;
        }

        CheckHomePlacement(model, element, mark, placement, namespaces, findings, module, "Processes", Naming.Pascal(NameOf(owner)));
    }

    /// <summary>Reports a flow scenario test outside its Flows folder, with the flow namespace.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="element">The marked test proving the flow scenario.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="owner">The flow record the scenario belongs to.</param>
    /// <param name="placement">Where the test file sits under its test project, or null outside every test root.</param>
    /// <param name="namespaces">The parsed namespace per file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFlowOwnerFolder(ProjectModel model, MarkedElement element, CodeMark mark, Record owner, TestPlacement? placement, Dictionary<string, string> namespaces, List<Finding> findings)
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

        CheckNamespace(model, element, mark, ["Flows", folder], namespaces, findings);
    }

    /// <summary>Checks a test against one module home folder and namespace: the module, its container folder, and the record folder under it.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="element">The marked test checked against the home.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="placement">Where the test file sits under its test project, or null outside every test root.</param>
    /// <param name="namespaces">The parsed namespace per file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="module">The module the home sits under.</param>
    /// <param name="container">The container folder under the module, such as Reactions, Jobs or Processes.</param>
    /// <param name="name">The record folder under the container, in PascalCase.</param>
    private static void CheckHomePlacement(ProjectModel model, MarkedElement element, CodeMark mark, TestPlacement? placement, Dictionary<string, string> namespaces, List<Finding> findings, string module, string container, string name)
    {
        if (placement is { } placed
            && CheckHomeFolder(element, mark, placed.Segments, module, container, name, findings) == FolderOutcome.Reported)
        {
            return;
        }

        CheckNamespace(model, element, mark, [Naming.Pascal(module), container, name], namespaces, findings);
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
    private static void CheckUseCaseFolder(ProjectModel model, MarkedElement element, CodeMark mark, Record scenario, Record? owner, TestPlacement? placement, Dictionary<string, string> namespaces, List<Finding> findings)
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
            outcome = CheckTestFolder(model, element, mark, path, placed.Segments, findings);

            if (outcome is FolderOutcome.Reported or FolderOutcome.PassNoNamespace || InExemptPlacement(placed))
            {
                return;
            }
        }

        var expected = new List<string> { Naming.Pascal(path.Module!) };

        if (path.Aggregate is not null)
        {
            expected.Add(ExpectedAggregateFolder(model, path.Module!, path.Aggregate));
        }

        if (outcome != FolderOutcome.AggregateDirect)
        {
            expected.Add(Naming.Pascal(path.Name!));
        }

        CheckNamespace(model, element, mark, expected, namespaces, findings);
    }

    /// <summary>Reports the test folder that misses the code folder of the scenario's use case, or passes a file that sits directly in its aggregate folder.</summary>
    /// <param name="model">The loaded project model that resolves the plural aggregate folder.</param>
    /// <param name="element">The marked test whose folder is checked.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="path">The module, aggregate and use case the scenario's folder path states.</param>
    /// <param name="segments">The placement segments of the test file, module first and file name last.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <returns>How the folder check ended.</returns>
    private static FolderOutcome CheckTestFolder(ProjectModel model, MarkedElement element, CodeMark mark, PlacementPath path, string[] segments, List<Finding> findings)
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

        var expected = ExpectedAggregateFolder(model, path.Module!, path.Aggregate);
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
    /// <param name="model">The loaded project model that holds the product name.</param>
    /// <param name="element">The marked test whose namespace is checked.</param>
    /// <param name="mark">The proves mark naming the scenario.</param>
    /// <param name="expected">The expected namespace segments after the product, in placement order.</param>
    /// <param name="namespaces">The parsed namespace per file, filled as files are read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckNamespace(ProjectModel model, MarkedElement element, CodeMark mark, List<string> expected, Dictionary<string, string> namespaces, List<Finding> findings)
    {
        var product = SourceRoots.ProductName(model.Config);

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
    private static void CheckTestTree(ProjectModel model, List<Finding> findings)
    {
        var aggregates = ClosedFolderChecks.DeclaredAggregates(model);
        var useCases = ClosedFolderChecks.DeclaredUseCases(model);
        var portStubFolders = ClosedTestFolderChecks.ConfiguredPortStubFolders(model, DeclaredModuleNames(model));

        if (aggregates.Count == 0 && useCases.Count == 0)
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
                CheckTestProject(model, project, aggregates, useCases, findings, portStubFolders);
            }
        }
    }

    /// <summary>Reports every aggregate and use case folder under each module folder of one test project that names no declared record. A per-module Domain test project states its module in its name, so its aggregates and use cases sit directly under the project folder.</summary>
    /// <param name="model">The loaded project model that holds the consumer root for relative paths.</param>
    /// <param name="project">The absolute test project folder.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="useCases">The declared use cases by module, aggregate and name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="portStubFolders">The absolute folders the portStubPath sync option names.</param>
    private static void CheckTestProject(ProjectModel model, string project, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> useCases, List<Finding> findings, HashSet<string> portStubFolders)
    {
        if (PerModuleModule(model, Path.GetFileName(project)) is { } moduleName)
        {
            var ownedAggregates = aggregates
                .Where(aggregate => SameName(moduleName, aggregate.Module))
                .ToList();
            var ownedUseCases = useCases
                .Where(useCase => SameName(moduleName, useCase.Module))
                .ToList();

            if (ownedAggregates.Count == 0 && ownedUseCases.Count == 0)
            {
                return;
            }

            foreach (var child in ChildFolders(project))
            {
                CheckTestModuleChild(model, moduleName, child, ownedAggregates, ownedUseCases, findings, portStubFolders);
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

            var ownedAggregates = aggregates
                .Where(aggregate => SameName(name, aggregate.Module))
                .ToList();
            var ownedUseCases = useCases
                .Where(useCase => SameName(name, useCase.Module))
                .ToList();

            if (ownedAggregates.Count == 0 && ownedUseCases.Count == 0)
            {
                continue;
            }

            foreach (var child in ChildFolders(module))
            {
                CheckTestModuleChild(model, name, child, ownedAggregates, ownedUseCases, findings, portStubFolders);
            }
        }
    }

    /// <summary>Reports one folder under a test module folder that names no declared aggregate or module-level use case of the module, and descends into an aggregate folder.</summary>
    /// <param name="model">The loaded project model that holds the consumer root for relative paths.</param>
    /// <param name="moduleName">The test module folder name as written on disk.</param>
    /// <param name="child">The absolute child folder under the test module folder.</param>
    /// <param name="ownedAggregates">The declared aggregates of the module.</param>
    /// <param name="ownedUseCases">The declared use cases of the module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="portStubFolders">The absolute folders the portStubPath sync option names.</param>
    private static void CheckTestModuleChild(ProjectModel model, string moduleName, string child, IReadOnlyList<(string Module, string Aggregate, string Expected)> ownedAggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> ownedUseCases, List<Finding> findings, HashSet<string> portStubFolders)
    {
        var name = Path.GetFileName(child);

        if (ExemptTestFolder(name))
        {
            return;
        }

        if (IsPortStubFolder(portStubFolders, child))
        {
            return;
        }

        if (ownedAggregates.Any(aggregate => SameName(name, aggregate.Expected)))
        {
            foreach (var useCase in ChildFolders(child))
            {
                var useCaseName = Path.GetFileName(useCase);

                if (ExemptTestFolder(useCaseName))
                {
                    continue;
                }

                var home = ownedAggregates.First(aggregate => SameName(name, aggregate.Expected)).Aggregate;

                if (!ownedUseCases.Any(declared => declared.Aggregate is not null && SameAggregate(declared.Aggregate, home) && SameName(useCaseName, declared.Name)))
                {
                    findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(model.Config.Root, useCase)}' names no use case of aggregate '{name}'.", useCase, 1, null));
                }
            }

            return;
        }

        if (ownedUseCases.Any(declared => declared.Aggregate is null && SameName(name, declared.Name)))
        {
            return;
        }

        findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(model.Config.Root, child)}' names no declared aggregate or module-level use case of module '{moduleName}'.", child, 1, null));
    }

    /// <summary>Whether a folder is a configured port stub folder, sits inside one, or holds one under it.</summary>
    /// <param name="portStubFolders">The absolute folders the portStubPath sync option names.</param>
    /// <param name="folder">The absolute folder to judge.</param>
    /// <returns>True when the folder is part of a configured port stub folder path; otherwise false.</returns>
    private static bool IsPortStubFolder(HashSet<string> portStubFolders, string folder)
    {
        var full = Path.GetFullPath(folder);

        return portStubFolders.Any(stub =>
            string.Equals(full, stub, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(stub + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || stub.StartsWith(full + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a test folder is exempt from the aggregate/use-case mirror: shared support, adapter tests under Infrastructure, synced Generated suites, trigger suites under Reactions, Jobs, and Processes, rule suites, and the seam, flow, plumbing, security, surface, kernel, rulebook and adapter homes.</summary>
    /// <param name="name">The folder name as written on disk.</param>
    /// <returns>True for an exempt test folder; otherwise false.</returns>
    private static bool ExemptTestFolder(string name) =>
        string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Infrastructure", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Generated", StringComparison.OrdinalIgnoreCase)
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

    /// <summary>The record a scenario belongs to: the page that carries it when it is an entry, the one owner in its file, the owner whose scenarios list names it, or the owner its identifier home names.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="scenario">The scenario record whose owner is wanted.</param>
    /// <returns>The owning use case, reaction, job, process or flow record, or null when none resolves.</returns>
    private static Record? OwnerOf(ProjectModel model, Record scenario)
    {
        if (scenario.PageId is { Length: > 0 } pageId
            && model.ById.TryGetValue(pageId, out var paged)
            && IsScenarioOwner(paged.Type))
        {
            return paged;
        }

        var filed = model.Records
            .Where(record => record.Id != scenario.Id && IsScenarioOwner(record.Type))
            .Where(record => string.Equals(record.File, scenario.File, StringComparison.Ordinal))
            .ToList();

        if (filed.Count == 1)
        {
            return filed[0];
        }

        foreach (var owner in model.Records.Where(record => IsScenarioOwner(record.Type)))
        {
            if (owner.Objects(RecordFields.Scenarios).Any(entry =>
                    entry.TryGetProperty(RecordFields.Id, out var id)
                    && id.ValueKind == JsonValueKind.String
                    && string.Equals(id.GetString(), scenario.Id, StringComparison.Ordinal)))
            {
                return owner;
            }
        }

        if (!Identifiers.TrySplit(scenario.Id, out _, out var home, out _) || home is not { Length: > 0 })
        {
            return null;
        }

        var candidates = model.Records
            .Where(record => IsScenarioOwner(record.Type) && SameName(NameOf(record), home))
            .ToList();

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
    /// <param name="model">The loaded project model that holds every declared flow.</param>
    /// <param name="folder">The flow folder name as written on disk.</param>
    /// <returns>The declared flow record, or null.</returns>
    private static Record? DeclaredFlow(ProjectModel model, string folder) =>
        model.RecordsOfType(RecordTypes.Flow).FirstOrDefault(flow => SameName(NameOf(flow), folder));

    /// <summary>Whether a use case serves a step of a flow, by the step identifiers the flow declares and the step records its page carries.</summary>
    /// <param name="model">The loaded project model that holds every step record.</param>
    /// <param name="useCase">The use case that may serve a step.</param>
    /// <param name="flow">The flow whose steps are read.</param>
    /// <returns>True when the use case serves a step of the flow; otherwise false.</returns>
    private static bool UseCaseServesFlow(ProjectModel model, Record useCase, Record flow)
    {
        var steps = new HashSet<string>(flow.StepIds(), StringComparer.Ordinal);

        foreach (var step in model.RecordsOfType(RecordTypes.Step))
        {
            if (string.Equals(step.PageId, flow.Id, StringComparison.Ordinal))
            {
                steps.Add(step.Id);
            }
        }

        return steps.Count > 0
            && useCase.Ids(RecordFields.Serves).Any(id => steps.Contains(Identifiers.BaseId(id)));
    }

    /// <summary>Where a test file sits under its test project, with a per-module Domain test project module restored first, or null when the file sits outside every test root or in a project root.</summary>
    /// <param name="model">The loaded project model that holds the test roots and declared modules.</param>
    /// <param name="file">The full path of the test file.</param>
    /// <returns>The placement with the module first and the file name last, or null outside the test mirror.</returns>
    private static TestPlacement? PlacementOf(ProjectModel model, string file)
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
            var effective = PerModuleModule(model, segments[0]) is { } module
                ? new[] { module }.Concat(raw).ToArray()
                : raw;

            return new TestPlacement(raw, effective);
        }

        return null;
    }

    /// <summary>The declared module a per-module Domain test project name states, as the segment the project name carries, or null when the project is no per-module Domain test project of a declared module.</summary>
    /// <param name="model">The loaded project model that holds the declared modules.</param>
    /// <param name="project">The test project folder name, such as a product and module Domain test project.</param>
    /// <returns>The module segment of the project name, or null.</returns>
    private static string? PerModuleModule(ProjectModel model, string project)
    {
        var parts = project.Split('.');

        if (parts.Length < 4
            || !string.Equals(parts[^1], "Tests", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(parts[^2], "Domain", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var candidate = parts[^3];

        return DeclaredModuleNames(model).Any(name => SameName(name, candidate)) ? candidate : null;
    }

    /// <summary>The declared module names: every module record, and every module an aggregate or use case sits under.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>The distinct declared module names.</returns>
    private static List<string> DeclaredModuleNames(ProjectModel model)
    {
        var names = new List<string>(ClosedFolderChecks.DeclaredModules(model));

        names.AddRange(ClosedFolderChecks.DeclaredAggregates(model).Select(aggregate => aggregate.Module));
        names.AddRange(ClosedFolderChecks.DeclaredUseCases(model).Select(useCase => useCase.Module));

        return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Whether the element is a test outside the Infrastructure layer, whose folder and namespace follow its scenario.</summary>
    /// <param name="element">The marked code element.</param>
    /// <returns>True when the element is a test whose placement is checked.</returns>
    private static bool HasTestPlacement(MarkedElement element) =>
        element.Kind == CodeKind.Test
        && ArchitectureLayerResolver.FolderLayer(element.File) != ArchitectureLayer.Infrastructure;

    /// <summary>Reports every test or support file under a test root or the withheld proof folder whose stem carries a banned fragment, every file in a recognized V7 test project whose stem carries no closed role suffix for its home, and every adapter or seam contract test file outside its adapter or seam folder.</summary>
    /// <param name="model">The loaded project model that holds the consumer root and test roots.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckTestFileNames(ProjectModel model, List<Finding> findings)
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

            var project = ProjectOf(roots, file);

            if (!IsV7Project(project))
            {
                continue;
            }

            var segments = SegmentsOf(roots, file);
            var folders = segments.Length > 1 ? segments.Skip(1).ToArray() : [];
            var effective = PerModuleModule(model, project) is { } module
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

                if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Any(segment => SourceTree.SkippedFolders.Contains(segment)))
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

    /// <summary>The test project folder name a file sits under, or empty when it sits directly in its walk root.</summary>
    /// <param name="roots">The walk roots: the test roots and the withheld proof folder.</param>
    /// <param name="file">The full path of the file.</param>
    /// <returns>The first segment under the walk root, or empty.</returns>
    private static string ProjectOf(List<string> roots, string file)
    {
        var segments = SegmentsOf(roots, file);

        return segments.Length > 1 ? segments[0] : "";
    }

    /// <summary>Whether a test project name is a recognized V7 test project whose files carry closed role suffixes: a Domain, Application, Application TestKit, WebApi or Withheld test project.</summary>
    /// <param name="project">The test project folder name.</param>
    /// <returns>True for a recognized V7 test project; otherwise false.</returns>
    private static bool IsV7Project(string project) =>
        project.Length > 0
        && (project.EndsWith(".Domain.Tests", StringComparison.OrdinalIgnoreCase)
            || project.EndsWith(".Application.Tests", StringComparison.OrdinalIgnoreCase)
            || IsTestKitProject(project)
            || project.EndsWith(".WebApi.Tests", StringComparison.OrdinalIgnoreCase)
            || project.EndsWith(".Withheld.Tests", StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a test project name is a shared Application test kit project, whose files all carry support suffixes.</summary>
    /// <param name="project">The test project folder name.</param>
    /// <returns>True for an Application test kit project; otherwise false.</returns>
    private static bool IsTestKitProject(string project) =>
        project.EndsWith(".Application.TestKit", StringComparison.OrdinalIgnoreCase);

    /// <summary>The banned fragment a file stem carries: a batch fragment such as a numbered part or wave, or a vague PascalCase word stated as a whole word, or null when the stem carries none.</summary>
    /// <param name="stem">The file name without its extension.</param>
    /// <returns>The banned fragment as written, or null.</returns>
    private static string? BannedFragmentOf(string stem)
    {
        foreach (var fragment in BannedFragments)
        {
            var match = fragment.Match(stem);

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

        for (var index = 1; index < words.Count; index++)
        {
            if (SameName(words[index - 1], "Test") && SameName(words[index], "Base"))
            {
                return "TestBase";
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
