using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed test folder check: test project folders stay inside the closed explicit-plane list, every classified test project folder holds its project file directly inside it and no stray files at its root, every module with a Domain folder holds its per-module UnitTests project, each .NET test project kind holds only its listed top-level folders, each module folder holds only its listed subfolders, each trigger, seam, flow and adapter folder holds only its declared folders, and the withheld proof folder holds only its module, platform and withheld-tests folders with only proof files in a module or platform folder.</summary>
/// <follows>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</follows>
internal static class ClosedTestFolderChecks
{
    /// <summary>Grouping folders a Support folder holds: one folder per support role.</summary>
    static readonly HashSet<string> SupportGroups = new(StringComparer.OrdinalIgnoreCase)
    {
        "Host", "Outbox", "Ports", "Drivers", "World",
    };

    /// <summary>Container folders under a module folder that hold one folder per declared trigger, process or external system, in the layers that allow them.</summary>
    static readonly HashSet<string> TriggerContainers = new(StringComparer.OrdinalIgnoreCase)
    {
        "Reactions", "Jobs", "Processes", "Adapters",
    };

    /// <summary>The file count past which a Support folder groups into its grouping folders.</summary>
    const int UngroupedFileLimit = 12;

    /// <summary>The layer a test project kind proves, which decides the module subfolders it allows.</summary>
    private enum TestLayer
    {
        /// <summary>Domain tests: aggregates, module use cases, rules, generated suites and support.</summary>
        Domain,

        /// <summary>Application tests: aggregates, module use cases, triggers, processes, adapters, generated suites and support.</summary>
        Application,

        /// <summary>Acceptance tests: aggregates, module use cases and support.</summary>
        Acceptance,
    }

    /// <summary>Reports every folder or file outside the closed test folder sets, in each test project under the configured test roots and under the withheld proof folder.</summary>
    /// <param name="model">The loaded project model that holds every declared module, aggregate, use case, trigger, process, external system and flow.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var context = new Context(model, findings);

        foreach (var root in model.Config.TestRoots)
        {
            if (root.Length == 0 || !Directory.Exists(root))
            {
                continue;
            }

            foreach (var project in ChildFolders(root))
            {
                CheckProject(context, project);
            }
        }

        CheckRequiredUnitProjects(context);
        CheckWithheld(context);
    }

    /// <summary>The declared records and findings one run reads, collected once so every project kind reads the same names.</summary>
    private sealed class Context
    {
        /// <summary>Initializes a new instance of the <see cref="Context"/> class.</summary>
        /// <param name="model">The loaded project model that holds every declared record.</param>
        /// <param name="findings">The list that receives each finding this check raises.</param>
        internal Context(ProjectModel model, List<Finding> findings)
        {
            Config = model.Config;
            Findings = findings;
            var product = SourceRoots.ProductName(model.Config);
            Product = product.IndexOfAny(['*', '?']) >= 0 ? "" : product;
            Modules = ClosedFolderChecks.DeclaredModules(model);
            Aggregates = ClosedFolderChecks.DeclaredAggregates(model);
            UseCases = ClosedFolderChecks.DeclaredUseCases(model);
            Homes = TriggerHomesOf(model);
            ExternalFolders = model.RecordsOfType(RecordTypes.ExternalSystem)
                .Select(record => Naming.Pascal(NameOf(record)))
                .Where(name => name.Length > 0)
                .ToList();
            FlowFolders = model.RecordsOfType(RecordTypes.Flow)
                .Select(record => Naming.Pascal(NameOf(record)))
                .Where(name => name.Length > 0)
                .ToList();
            PortStubFolders = ConfiguredPortStubFolders(model, Modules);
        }

        /// <summary>Gets the consumer configuration that holds the consumer root and the test roots.</summary>
        internal ConsumerConfig Config { get; }

        /// <summary>Gets the list that receives each finding this check raises.</summary>
        internal List<Finding> Findings { get; }

        /// <summary>Gets the product name the configured source roots state, or an empty string when no root names one without a wildcard.</summary>
        internal string Product { get; }

        /// <summary>Gets the declared module names.</summary>
        internal List<string> Modules { get; }

        /// <summary>Gets the declared aggregates by module, aggregate folder and expected plural folder.</summary>
        internal List<(string Module, string Aggregate, string Expected)> Aggregates { get; }

        /// <summary>Gets the declared use cases by module, aggregate and name.</summary>
        internal List<(string Module, string? Aggregate, string Name)> UseCases { get; }

        /// <summary>Gets the declared reaction, job and process folders by module, container and folder name.</summary>
        internal List<(string Module, string Container, string Folder)> Homes { get; }

        /// <summary>Gets the PascalCase folder name of each declared external system.</summary>
        internal List<string> ExternalFolders { get; }

        /// <summary>Gets the PascalCase folder name of each declared flow.</summary>
        internal List<string> FlowFolders { get; }

        /// <summary>Gets the absolute folders the external-systems sync targets name in their portStubPath option, with each declared module spelled in.</summary>
        internal HashSet<string> PortStubFolders { get; }

        /// <summary>The declared trigger and process folders by module, container and folder name: each reaction takes its On fact folder, each job and process its own folder.</summary>
        /// <param name="model">The loaded project model that holds every record.</param>
        /// <returns>The module, container and folder name of each trigger and process placed in a module folder.</returns>
        private static List<(string Module, string Container, string Folder)> TriggerHomesOf(ProjectModel model)
        {
            var homes = new List<(string Module, string Container, string Folder)>();

            foreach (var record in model.Records)
            {
                var path = PathOf(record);

                if (path.Module is null)
                {
                    continue;
                }

                if (record.Type is RecordTypes.Reaction or RecordTypes.Job)
                {
                    foreach (var home in PlacementPath.TriggerHomesOf(model, record))
                    {
                        homes.Add((path.Module, home.Container, home.Name));
                    }
                }
                else if (record.Type == RecordTypes.Process && path.Name is not null)
                {
                    homes.Add((path.Module, "Processes", Naming.Pascal(path.Name)));
                }
            }

            return homes;
        }
    }

    /// <summary>Reports every folder under one test project outside the closed set of its kind, classified from the project folder name. A project folder outside the closed explicit-plane list reports that list.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute test project folder.</param>
    private static void CheckProject(Context context, string project)
    {
        if (Classify(context, Path.GetFileName(project)) is not { } classified)
        {
            // Report directly: Drift would suppress the project folder as an ancestor of its own Support/Ports stub folder.
            context.Findings.Add(new Finding("code-placement-drift", UnknownProjectMessage(context, project), project, 1, null));
            return;
        }

        CheckProjectFile(context, project);
        CheckProjectRootFiles(context, project, classified.Kind);

        if (classified.Kind != "Withheld")
        {
            CheckAdapterAndSeamFiles(context, project);
            CheckPortStubFiles(context, project);
        }

        switch (classified.Kind)
        {
            case "KernelUnit":
                CheckKernelUnit(context, project);
                break;
            case "PerModuleUnit":
                CheckModuleContents(context, project, classified.Module!, TestLayer.Domain);
                break;
            case "RulebookUnit":
                CheckRulebookUnit(context, project, classified.Rulebook!);
                break;
            case "Integration":
                CheckIntegration(context, project);
                break;
            case "TestKit":
                CheckTestKit(context, project);
                break;
            case "PerModuleIntegration":
                CheckModuleContents(context, project, classified.Module!, TestLayer.Application);
                break;
            case "CrossModuleIntegration":
                CheckCrossModule(context, project);
                break;
            case "Acceptance":
                CheckAcceptance(context, project);
                break;
            case "AcceptanceTestKit":
                CheckAcceptanceTestKit(context, project);
                break;
            case "PerModuleAcceptance":
                CheckModuleContents(context, project, classified.Module!, TestLayer.Acceptance);
                break;
            case "FlowsAcceptance":
                CheckFlowsAcceptance(context, project);
                break;
            case "Architecture":
                CheckArchitecture(context, project);
                break;
            case "Withheld":
                CheckWithheldProject(context, project);
                break;
        }
    }

    /// <summary>Reports one classified test project folder that holds no project file directly inside it: a bare folder is no test project, whatever test files sit under it.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute test project folder.</param>
    private static void CheckProjectFile(Context context, string project)
    {
        if (HasProjectFile(project))
        {
            return;
        }

        // Report directly: Drift would suppress the project folder as an ancestor of its own Support/Ports stub folder.
        context.Findings.Add(new Finding("code-placement-drift", $"Folder '{Relative(context, project)}' is a test project with no project file; every test project folder holds its matching '.csproj' file directly inside it.", project, 1, null));
    }

    /// <summary>Whether a folder holds a project file directly inside it.</summary>
    /// <param name="folder">The absolute folder to judge.</param>
    /// <returns>True when a project file sits directly in the folder; otherwise false.</returns>
    private static bool HasProjectFile(string folder) =>
        ChildFiles(folder).Any(file => file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase));

    /// <summary>The finding message for one test project folder outside the closed explicit-plane list.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute test project folder.</param>
    /// <returns>The message naming the closed list with the product the run states.</returns>
    private static string UnknownProjectMessage(Context context, string project)
    {
        var product = context.Product.Length > 0 ? context.Product : Path.GetFileName(project).Split('.')[0];

        return $"Folder '{Relative(context, project)}' is a test project outside the closed test project list; test projects are '{product}.{{Module}}.UnitTests' one per declared module, '{product}.Kernel.UnitTests', '{product}.{{Rulebook}}.UnitTests', '{product}.IntegrationTests', '{product}.AcceptanceTests' and '{product}.ArchitectureTests', with withheld tests in '{product}.WithheldTests' under '.litespec/proof/withheld/', the integration split into '{product}.IntegrationTests.TestKit', '{product}.{{Module}}.IntegrationTests' and '{product}.CrossModule.IntegrationTests', and the acceptance split into '{product}.AcceptanceTests.TestKit', '{product}.{{Module}}.AcceptanceTests' and '{product}.Flows.AcceptanceTests'.";
    }

    /// <summary>The closed explicit-plane test project kind a project folder name states, with the declared module or rulebook segment it carries, or null when the name opens with another product or states no plane in the closed list: a per-module, kernel or rulebook UnitTests project, an IntegrationTests project or its TestKit, per-module or cross-module split, an AcceptanceTests project, an ArchitectureTests project, or the withheld tests project.</summary>
    /// <param name="context">The declared records of the run, which name the modules and rulebooks a per-module or rulebook project serves, and the product the project name opens with.</param>
    /// <param name="name">The test project folder name as written on disk.</param>
    /// <returns>The kind, the declared module of a per-module project, and the rulebook segment of a rulebook project.</returns>
    private static (string Kind, string? Module, string? Rulebook)? Classify(Context context, string name)
    {
        var parts = name.Split('.');

        if (parts.Length < 2 || parts.Any(part => part.Length == 0))
        {
            return null;
        }

        if (context.Product.Length > 0 && !SameName(parts[0], context.Product))
        {
            return null;
        }

        bool Segment(int at, string wanted) => string.Equals(parts[at], wanted, StringComparison.OrdinalIgnoreCase);

        if (parts.Length == 2)
        {
            if (Segment(1, "WithheldTests"))
            {
                return ("Withheld", null, null);
            }

            if (Segment(1, "IntegrationTests"))
            {
                return ("Integration", null, null);
            }

            if (Segment(1, "AcceptanceTests"))
            {
                return ("Acceptance", null, null);
            }

            if (Segment(1, "ArchitectureTests"))
            {
                return ("Architecture", null, null);
            }

            return null;
        }

        if (parts.Length != 3)
        {
            return null;
        }

        if (Segment(1, "Kernel") && Segment(2, "UnitTests"))
        {
            return ("KernelUnit", null, null);
        }

        if (Segment(1, "IntegrationTests") && Segment(2, "TestKit"))
        {
            return ("TestKit", null, null);
        }

        if (Segment(1, "AcceptanceTests") && Segment(2, "TestKit"))
        {
            return ("AcceptanceTestKit", null, null);
        }

        if (Segment(2, "UnitTests"))
        {
            if (DeclaredModuleOf(context, parts[1]) is { } module)
            {
                return ("PerModuleUnit", module, null);
            }

            if (IsRulebookSegment(context, parts[1]))
            {
                return ("RulebookUnit", null, parts[1]);
            }

            if (context.Modules.Count == 0)
            {
                return ("PerModuleUnit", parts[1], null);
            }

            return null;
        }

        if (Segment(2, "IntegrationTests"))
        {
            if (Segment(1, "CrossModule"))
            {
                return ("CrossModuleIntegration", null, null);
            }

            if (DeclaredModuleOf(context, parts[1]) is { } module)
            {
                return ("PerModuleIntegration", module, null);
            }

            if (context.Modules.Count == 0)
            {
                return ("PerModuleIntegration", parts[1], null);
            }

            return null;
        }

        if (Segment(2, "AcceptanceTests"))
        {
            if (Segment(1, "Flows"))
            {
                return ("FlowsAcceptance", null, null);
            }

            if (DeclaredModuleOf(context, parts[1]) is { } module)
            {
                return ("PerModuleAcceptance", module, null);
            }

            if (context.Modules.Count == 0)
            {
                return ("PerModuleAcceptance", parts[1], null);
            }

            return null;
        }

        return null;
    }

    /// <summary>The declared module a folder name spells, or null when no declared module matches it.</summary>
    /// <param name="context">The declared records of the run.</param>
    /// <param name="name">The folder name as written on disk.</param>
    /// <returns>The declared module name, or null when the folder names no declared module.</returns>
    private static string? DeclaredModuleOf(Context context, string name) =>
        context.Modules.FirstOrDefault(module => SameName(name, module));

    /// <summary>Whether the segment names a rulebook the Rulebooks root holds: a folder under that root whose second dot segment matches it.</summary>
    /// <param name="context">The declared records of the run.</param>
    /// <param name="rulebook">The candidate rulebook segment.</param>
    /// <returns>True when a rulebook folder matches the segment; otherwise false.</returns>
    private static bool IsRulebookSegment(Context context, string rulebook)
    {
        var root = SourceRoots.RulebookRoot(context.Config);

        if (root.Length == 0 || !Directory.Exists(root))
        {
            return false;
        }

        foreach (var child in ChildFolders(root))
        {
            var childParts = Path.GetFileName(child).Split('.');

            if (childParts.Length >= 2 && SameName(childParts[1], rulebook))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports every declared module that holds a Domain folder on disk but no per-module UnitTests project under any test root.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    private static void CheckRequiredUnitProjects(Context context)
    {
        if (context.Product.Length == 0 || context.Modules.Count == 0)
        {
            return;
        }

        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in context.Config.TestRoots)
        {
            if (root.Length == 0 || !Directory.Exists(root))
            {
                continue;
            }

            foreach (var project in ChildFolders(root))
            {
                if (HasProjectFile(project))
                {
                    existing.Add(Path.GetFileName(project));
                }
            }
        }

        foreach (var module in context.Modules.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (ModuleDomainFolder(context, module) is not { } domain)
            {
                continue;
            }

            var expected = $"{context.Product}.{Naming.Pascal(module)}.UnitTests";

            if (!existing.Contains(expected))
            {
                Drift(context, domain, $"Module '{Naming.Pascal(module)}' has a Domain folder but no '{expected}' test project; every module with a Domain folder has one '{expected}' project under the test roots.");
            }
        }
    }

    /// <summary>The Domain folder a declared module holds on disk: under its module project root, under a single modules root in a folder named for the module, or under the Modules folder in a product folder named for the module, whichever the configured roots state first.</summary>
    /// <param name="context">The declared records of the run.</param>
    /// <param name="module">The declared module name.</param>
    /// <returns>The first Domain folder that exists, or null when the module holds none on disk.</returns>
    private static string? ModuleDomainFolder(Context context, string module)
    {
        var pascal = Naming.Pascal(module);
        var candidates = new List<string>();

        foreach (var root in context.Config.ModulesRoots)
        {
            if (root.Length == 0)
            {
                continue;
            }

            if (SourceRoots.IsSingleModulesProject(root))
            {
                candidates.Add(Path.Combine(root, pascal, "Domain"));
            }
            else
            {
                if (!SourceRoots.IsContractsProject(root)
                    && SourceRoots.ModuleNameOf(root) is { } owner
                    && SameName(owner, module))
                {
                    candidates.Add(Path.Combine(root, "Domain"));
                }

                candidates.Add(Path.Combine(root, pascal, "Domain"));

                if (context.Product.Length > 0)
                {
                    candidates.Add(Path.Combine(root, context.Product + "." + pascal, "Domain"));
                }
            }
        }

        if (context.Product.Length > 0)
        {
            candidates.Add(Path.Combine(context.Config.Root, "apps", "api", "src", "Modules", context.Product + "." + pascal, "Domain"));
        }

        return candidates.FirstOrDefault(candidate => Directory.Exists(candidate));
    }

    /// <summary>Reports every hand-written C# file directly at one test project root, outside the framework files the project root may hold, and every stray non-C# file there outside the project file and runner settings. Architecture tests hold their flat test files at the root, and the withheld tests project reports its root C# files in its own check.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute test project folder.</param>
    /// <param name="kind">The classified kind of the test project.</param>
    private static void CheckProjectRootFiles(Context context, string project, string kind)
    {
        foreach (var file in ChildFiles(project))
        {
            var name = Path.GetFileName(file);

            if (name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(kind, "Architecture", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(kind, "Withheld", StringComparison.OrdinalIgnoreCase)
                    || IsExcludedProjectRootFile(name))
                {
                    continue;
                }

                Drift(context, file, $"File '{Relative(context, file)}' sits at the top of its test project, which holds no hand-written C# files at its root; move it into the module, trigger, seam, flow, adapter or support folder that states its home.");
                continue;
            }

            if (!IsAllowedProjectRootNonCsFile(name, kind))
            {
                Drift(context, file, $"File '{Relative(context, file)}' sits at the top of its test project, which holds only its project file, 'packages.lock.json', 'appsettings*.json' and 'xunit.runner.json'; move it into the folder that states its home.");
            }
        }
    }

    /// <summary>Whether a non-C# file name may sit directly at a test project root: a project file, the package lock file, application settings or the runner settings, plus a proof file in the withheld tests project.</summary>
    /// <param name="name">The file name as written on disk.</param>
    /// <param name="kind">The classified kind of the test project.</param>
    /// <returns>True when the file may sit at the root; otherwise false.</returns>
    private static bool IsAllowedProjectRootNonCsFile(string name, string kind) =>
        name.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "packages.lock.json", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "xunit.runner.json", StringComparison.OrdinalIgnoreCase)
        || (name.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        || (string.Equals(kind, "Withheld", StringComparison.OrdinalIgnoreCase)
            && (name.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".yml", StringComparison.OrdinalIgnoreCase)));

    /// <summary>Whether a file name at a test project root is framework-owned or generated and so carries no test home: GlobalUsings, AssemblyInfo, ModuleInitializer, an AssemblyAttributes file, or a generated file.</summary>
    /// <param name="name">The file name as written on disk.</param>
    /// <returns>True for an excluded project root file; otherwise false.</returns>
    private static bool IsExcludedProjectRootFile(string name) =>
        string.Equals(name, "GlobalUsings.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "ModuleInitializer.cs", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".AssemblyAttributes.cs", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase);

    /// <summary>Reports every adapter test file outside a module Adapters folder and every seam contract test file outside a seam folder in one test project. A file at the project root is reported by the project root check instead.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute test project folder.</param>
    private static void CheckAdapterAndSeamFiles(Context context, string project)
    {
        foreach (var file in CsFilesUnder(project))
        {
            var name = Path.GetFileName(file);
            var folders = Path.GetRelativePath(project, file).Replace('\\', '/').Split('/');

            if (folders.Length == 1)
            {
                continue;
            }

            if (name.EndsWith("AdapterTests.cs", StringComparison.OrdinalIgnoreCase) && !IsAdapterTestHome(folders))
            {
                Drift(context, file, $"File '{Relative(context, file)}' ends in 'AdapterTests.cs' but sits outside a module Adapters folder; adapter tests sit in '{{Module}}/Adapters/{{ExternalSystem}}/'.");
            }

            if (name.EndsWith("SeamContractTests.cs", StringComparison.OrdinalIgnoreCase) && !IsSeamContractTestHome(folders))
            {
                Drift(context, file, $"File '{Relative(context, file)}' ends in 'SeamContractTests.cs' but sits outside a seam folder; seam contract tests sit in 'Seams/{{Producer}}To{{Consumer}}/'.");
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

    /// <summary>The canonical port stub folders for declared modules under the closed test project layout.</summary>
    /// <param name="model">The loaded project model that holds the sync targets and declared modules.</param>
    /// <param name="modules">The declared module names.</param>
    /// <returns>The derived port stub folders, each trimmed of a trailing separator.</returns>
    internal static HashSet<string> ConfiguredPortStubFolders(ProjectModel model, IReadOnlyList<string> modules)
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in model.Config.TestRoots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var projectDir in Directory.EnumerateDirectories(root))
            {
                var supportPorts = Path.GetFullPath(Path.Combine(projectDir, "Support", "Ports"));
                folders.Add(supportPorts.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
        }

        return folders;
    }

    /// <summary>Reports every generated port stub file in one test project outside a port stub folder: the folder a sync target names in portStubPath, a Support Ports folder, the test kit Ports folder, or a Generated folder.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute test project folder.</param>
    private static void CheckPortStubFiles(Context context, string project)
    {
        foreach (var file in CsFilesUnder(project))
        {
            if (!IsPortStubFile(Path.GetFileName(file)) || IsPortStubHome(context, project, file))
            {
                continue;
            }

            Drift(context, file, $"File '{Relative(context, file)}' is a generated port stub; port stubs sit in the folder the 'portStubPath' sync option names, in 'Support/Ports/' or in the test kit 'Ports/' folder.");
        }
    }

    /// <summary>Whether a file name is a generated port stub: a PortStub.generated.cs file or a FaultInjecting Stub.generated.cs file.</summary>
    /// <param name="name">The file name as written on disk.</param>
    /// <returns>True for a generated port stub file; otherwise false.</returns>
    private static bool IsPortStubFile(string name) =>
        name.EndsWith("PortStub.generated.cs", StringComparison.OrdinalIgnoreCase)
        || (name.StartsWith("FaultInjecting", StringComparison.OrdinalIgnoreCase)
            && name.EndsWith("Stub.generated.cs", StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a file sits in a port stub folder: a configured portStubPath folder or inside one, a Support Ports folder at any depth, the Ports folder at a test kit root, or a Generated folder.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute test project folder the file sits under.</param>
    /// <param name="file">The absolute stub file.</param>
    /// <returns>True when the folder holding the file is a port stub home; otherwise false.</returns>
    private static bool IsPortStubHome(Context context, string project, string file)
    {
        var folder = Path.GetDirectoryName(file) ?? project;

        if (IsInsidePortStubFolders(context, folder))
        {
            return true;
        }

        var folders = Path.GetRelativePath(project, folder).Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (folders.Length > 0 && SameName(folders[0], "Ports"))
        {
            return true;
        }

        if (folders.Length > 0 && SameName(folders[^1], "Generated"))
        {
            return true;
        }

        for (var at = 0; at + 1 < folders.Length; at++)
        {
            if (SameName(folders[at], "Support") && SameName(folders[at + 1], "Ports"))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a folder is a configured port stub folder or sits inside one.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute folder to judge.</param>
    /// <returns>True when the folder is a configured port stub folder or inside one; otherwise false.</returns>
    private static bool IsInsidePortStubFolders(Context context, string folder)
    {
        var full = Path.GetFullPath(folder);

        return context.PortStubFolders.Any(stub =>
            string.Equals(full, stub, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(stub + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Every C# file under one folder in path order, without build output and tool folders, or the files read before the folder could not be read further.</summary>
    /// <param name="folder">The absolute folder to walk.</param>
    /// <returns>The C# files under the folder.</returns>
    private static List<string> CsFilesUnder(string folder)
    {
        var files = new List<string>();

        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var relative = Path.GetRelativePath(folder, file);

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

    /// <summary>Reports every top-level folder of the Kernel UnitTests test project outside its closed set: Domain, Values, Auditing and Support.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute Kernel UnitTests test project folder.</param>
    private static void CheckKernelUnit(Context context, string project)
    {
        foreach (var child in ChildFolders(project))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Domain", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Values", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Auditing", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            Drift(context, child, $"Folder '{Relative(context, child)}' sits at the top of the Kernel UnitTests test project, which holds Domain/, Values/, Auditing/ and Support/.");
        }
    }

    /// <summary>Reports every top-level folder of the rulebook UnitTests test project outside its closed set: one folder per jurisdiction of its rulebook, Generated and Support.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute rulebook UnitTests test project folder.</param>
    /// <param name="rulebook">The rulebook segment of the project folder name.</param>
    private static void CheckRulebookUnit(Context context, string project, string rulebook)
    {
        var jurisdictions = JurisdictionsOf(context, Path.GetFileName(project), rulebook);

        foreach (var child in ChildFolders(project))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            if (string.Equals(name, "Generated", StringComparison.OrdinalIgnoreCase))
            {
                CheckGenerated(context, child);
                continue;
            }

            if (jurisdictions.Count > 0 ? jurisdictions.Contains(name) : IsPascalCase(name))
            {
                continue;
            }

            Drift(context, child, $"Folder '{Relative(context, child)}' sits at the top of the rulebook UnitTests test project, which holds one folder per jurisdiction of '{rulebook}', Generated/ and Support/.");
        }
    }

    /// <summary>The jurisdiction folder names a rulebook UnitTests test project holds: the rulebook segment and each variant segment of the rulebook folders under the Rulebooks root, or an empty set when the root holds none of this rulebook.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="projectName">The test project folder name as written on disk.</param>
    /// <param name="rulebook">The rulebook segment of the project folder name.</param>
    /// <returns>The jurisdiction folder names, matched without regard to case.</returns>
    private static HashSet<string> JurisdictionsOf(Context context, string projectName, string rulebook)
    {
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var root = SourceRoots.RulebookRoot(context.Config);

        if (root.Length == 0 || !Directory.Exists(root))
        {
            return allowed;
        }

        var product = projectName.Split('.')[0];

        foreach (var child in ChildFolders(root))
        {
            var parts = Path.GetFileName(child).Split('.');

            if (parts.Length < 2 || !SameName(parts[0], product) || !SameName(parts[1], rulebook))
            {
                continue;
            }

            allowed.Add(parts[1]);
            allowed.Add(parts[^1]);
            allowed.Add(string.Concat(parts.Skip(1).Select(Naming.Pascal)));

            if (parts.Length > 2)
            {
                allowed.Add(string.Concat(parts.Skip(2).Select(Naming.Pascal)));
            }
        }

        return allowed;
    }

    /// <summary>Whether a folder name is the PascalCase name of one thing.</summary>
    /// <param name="name">The folder name as written on disk.</param>
    /// <returns>True when the name reads the same in PascalCase; otherwise false.</returns>
    private static bool IsPascalCase(string name) =>
        name.Length > 0 && string.Equals(name, Naming.Pascal(name), StringComparison.Ordinal);

    /// <summary>Reports every top-level folder of the Integration test project outside its closed set: one folder per declared module, Seams, Plumbing and Support.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute Integration test project folder.</param>
    private static void CheckIntegration(Context context, string project)
    {
        foreach (var child in ChildFolders(project))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Seams", StringComparison.OrdinalIgnoreCase))
            {
                CheckSeams(context, child);
                continue;
            }

            if (string.Equals(name, "Plumbing", StringComparison.OrdinalIgnoreCase))
            {
                CheckFilesOnly(context, child, "Plumbing folder");
                continue;
            }

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            if (DeclaredModuleOf(context, name) is { } module)
            {
                CheckModuleContents(context, child, module, TestLayer.Application);
                continue;
            }

            if (context.Modules.Count > 0)
            {
                Drift(context, child, $"Folder '{Relative(context, child)}' sits at the top of the Integration test project, which holds one folder per declared module, Seams/, Plumbing/ and Support/.");
            }
        }
    }

    /// <summary>Reports every top-level folder of the shared test kit project outside its closed set: Host, Outbox, Ports, World and Support.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute shared test kit project folder.</param>
    private static void CheckTestKit(Context context, string project)
    {
        foreach (var child in ChildFolders(project))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Host", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Outbox", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Ports", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "World", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            Drift(context, child, $"Folder '{Relative(context, child)}' sits at the top of the shared test kit project, which holds Host/, Outbox/, Ports/, World/ and Support/.");
        }
    }

    /// <summary>Reports every top-level folder of the cross-module Integration test project outside its closed set: Seams, Plumbing and Support.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute cross-module Integration test project folder.</param>
    private static void CheckCrossModule(Context context, string project)
    {
        foreach (var child in ChildFolders(project))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Seams", StringComparison.OrdinalIgnoreCase))
            {
                CheckSeams(context, child);
                continue;
            }

            if (string.Equals(name, "Plumbing", StringComparison.OrdinalIgnoreCase))
            {
                CheckFilesOnly(context, child, "Plumbing folder");
                continue;
            }

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            Drift(context, child, $"Folder '{Relative(context, child)}' sits at the top of the cross-module test project, which holds Seams/, Plumbing/ and Support/.");
        }
    }

    /// <summary>Reports every top-level folder of the Architecture test project outside its closed set: flat architecture test files at the root and one Support folder.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute Architecture test project folder.</param>
    private static void CheckArchitecture(Context context, string project)
    {
        foreach (var child in ChildFolders(project))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            Drift(context, child, $"Folder '{Relative(context, child)}' sits at the top of the Architecture test project, which holds flat '{{Topic}}ArchitectureTests.cs' files at its root and one Support/ folder.");
        }
    }

    /// <summary>Reports every top-level folder of the Acceptance test project outside its closed set: one folder per declared module, Flows, Security, Surface and Support.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute Acceptance test project folder.</param>
    private static void CheckAcceptance(Context context, string project)
    {
        foreach (var child in ChildFolders(project))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Flows", StringComparison.OrdinalIgnoreCase))
            {
                CheckFlows(context, child);
                continue;
            }

            if (string.Equals(name, "Security", StringComparison.OrdinalIgnoreCase))
            {
                CheckFilesOnly(context, child, "Security folder");
                continue;
            }

            if (string.Equals(name, "Surface", StringComparison.OrdinalIgnoreCase))
            {
                CheckFilesOnly(context, child, "Surface folder");
                continue;
            }

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            if (DeclaredModuleOf(context, name) is { } module)
            {
                CheckModuleContents(context, child, module, TestLayer.Acceptance);
                continue;
            }

            if (context.Modules.Count > 0)
            {
                Drift(context, child, $"Folder '{Relative(context, child)}' sits at the top of the Acceptance test project, which holds one folder per declared module, Flows/, Security/, Surface/ and Support/.");
            }
        }
    }

    /// <summary>Reports every top-level folder of the shared Acceptance test kit project outside its closed set: Drivers, Host, Ports, World and Support.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute shared Acceptance test kit project folder.</param>
    private static void CheckAcceptanceTestKit(Context context, string project)
    {
        foreach (var child in ChildFolders(project))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Drivers", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Host", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Ports", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "World", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            Drift(context, child, $"Folder '{Relative(context, child)}' sits at the top of the shared Acceptance test kit project, which holds Drivers/, Host/, Ports/, World/ and Support/.");
        }
    }

    /// <summary>Reports every top-level folder of the Flows Acceptance test project outside its closed set: Flows, Security, Surface and Support.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute Flows Acceptance test project folder.</param>
    private static void CheckFlowsAcceptance(Context context, string project)
    {
        foreach (var child in ChildFolders(project))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Flows", StringComparison.OrdinalIgnoreCase))
            {
                CheckFlows(context, child);
                continue;
            }

            if (string.Equals(name, "Security", StringComparison.OrdinalIgnoreCase))
            {
                CheckFilesOnly(context, child, "Security folder");
                continue;
            }

            if (string.Equals(name, "Surface", StringComparison.OrdinalIgnoreCase))
            {
                CheckFilesOnly(context, child, "Surface folder");
                continue;
            }

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            Drift(context, child, $"Folder '{Relative(context, child)}' sits at the top of the Flows Acceptance test project, which holds Flows/, Security/, Surface/ and Support/.");
        }
    }

    /// <summary>Reports every folder under one module folder, or under a per-module test project root, outside the closed set of its layer. A module with no declared aggregates or use cases states no names, so it is left out.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute module folder, or the per-module project root that holds the module folders directly.</param>
    /// <param name="module">The declared module name the folder serves.</param>
    /// <param name="layer">The layer the project proves.</param>
    private static void CheckModuleContents(Context context, string folder, string module, TestLayer layer)
    {
        var aggregates = context.Aggregates
            .Where(aggregate => SameName(module, aggregate.Module))
            .ToList();
        var useCases = context.UseCases
            .Where(useCase => SameName(module, useCase.Module))
            .ToList();

        if (aggregates.Count == 0 && useCases.Count == 0)
        {
            return;
        }

        foreach (var child in ChildFolders(folder))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            if (string.Equals(name, "Rules", StringComparison.OrdinalIgnoreCase))
            {
                if (layer == TestLayer.Domain)
                {
                    CheckFilesOnly(context, child, "Rules folder");
                }
                else
                {
                    Drift(context, child, $"Folder '{Relative(context, child)}' sits in module '{module}', which holds no Rules folder outside Domain tests.");
                }

                continue;
            }

            if (string.Equals(name, "Generated", StringComparison.OrdinalIgnoreCase))
            {
                if (layer is TestLayer.Domain or TestLayer.Application)
                {
                    CheckGenerated(context, child);
                }
                else
                {
                    Drift(context, child, $"Folder '{Relative(context, child)}' sits in module '{module}', which holds no Generated folder in Acceptance tests.");
                }

                continue;
            }

            if (string.Equals(name, "Scenarios", StringComparison.OrdinalIgnoreCase))
            {
                if (layer == TestLayer.Application)
                {
                    CheckScenarios(context, child);
                }
                else
                {
                    Drift(context, child, $"Folder '{Relative(context, child)}' sits in module '{module}', which holds no Scenarios folder outside Integration tests.");
                }

                continue;
            }

            if (string.Equals(name, "Calculations", StringComparison.OrdinalIgnoreCase))
            {
                if (layer == TestLayer.Domain)
                {
                    CheckCalculations(context, child);
                }
                else
                {
                    Drift(context, child, $"Folder '{Relative(context, child)}' sits in module '{module}', which holds no Calculations folder outside per-module UnitTests.");
                }

                continue;
            }

            if (TriggerContainers.Contains(name))
            {
                if (layer == TestLayer.Application)
                {
                    CheckTriggerContainer(context, child, module, name);
                }
                else
                {
                    Drift(context, child, $"Folder '{Relative(context, child)}' sits in module '{module}', which holds no {name} folder outside Application tests.");
                }

                continue;
            }

            var aggregate = aggregates.FirstOrDefault(candidate =>
                SameName(name, candidate.Expected) || SameAggregate(name, candidate.Aggregate));

            if (aggregate.Module is not null)
            {
                CheckAggregateContents(context, child, aggregate, layer, useCases);
                continue;
            }

            if (useCases.Any(useCase => useCase.Aggregate is null && SameName(name, useCase.Name)))
            {
                CheckFilesOnly(context, child, "use case folder");
                continue;
            }

            Drift(context, child, $"Folder '{Relative(context, child)}' names no declared aggregate or module-level use case of module '{module}'.");
        }
    }

    /// <summary>Reports every folder under one aggregate folder outside its closed set: one folder per declared use case of the aggregate, Rules in Domain tests, and Support.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute aggregate folder.</param>
    /// <param name="aggregate">The declared aggregate the folder serves, by module, aggregate folder and expected plural folder.</param>
    /// <param name="layer">The layer the project proves.</param>
    /// <param name="useCases">The declared use cases of the module.</param>
    private static void CheckAggregateContents(Context context, string folder, (string Module, string Aggregate, string Expected) aggregate, TestLayer layer, List<(string Module, string? Aggregate, string Name)> useCases)
    {
        var owned = useCases
            .Where(useCase => useCase.Aggregate is { } home && SameAggregate(home, aggregate.Aggregate))
            .ToList();

        foreach (var child in ChildFolders(folder))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                continue;
            }

            if (string.Equals(name, "Rules", StringComparison.OrdinalIgnoreCase))
            {
                if (layer == TestLayer.Domain)
                {
                    CheckFilesOnly(context, child, "Rules folder");
                }
                else
                {
                    Drift(context, child, $"Folder '{Relative(context, child)}' sits in aggregate '{aggregate.Expected}', which holds no Rules folder outside Domain tests.");
                }

                continue;
            }

            if (owned.Any(useCase => SameName(name, useCase.Name)))
            {
                CheckFilesOnly(context, child, "use case folder");
                continue;
            }

            Drift(context, child, $"Folder '{Relative(context, child)}' names no use case of aggregate '{name}'.");
        }
    }

    /// <summary>Reports every subfolder of one Support folder outside its grouping folders, and the folder itself when more than 12 hand-written C# files sit directly in it; synced <c>.generated.cs</c> files do not count toward the limit. The OutboxDelegates folder holds the standalone generated delegate files of the outbox test harness.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute Support folder.</param>
    private static void CheckSupport(Context context, string folder)
    {
        foreach (var child in ChildFolders(folder))
        {
            if (string.Equals(Path.GetFileName(child), "OutboxDelegates", StringComparison.OrdinalIgnoreCase))
            {
                CheckOutboxDelegates(context, child);
                continue;
            }

            if (!SupportGroups.Contains(Path.GetFileName(child)))
            {
                Drift(context, child, $"Folder '{Relative(context, child)}' sits in Support/, which holds only Host/, Outbox/, Ports/, Drivers/ and World/ grouping folders.");
            }
        }

        var count = ChildFiles(folder).Count(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            && !file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase));

        if (count > UngroupedFileLimit)
        {
            context.Findings.Add(new Finding("folder-ungrouped", $"Folder '{Relative(context, folder)}' holds {count} C# files directly; group them into Host/, Outbox/, Ports/, Drivers/ or World/.", folder, 1, null));
        }
    }

    /// <summary>Reports every subfolder under the Support OutboxDelegates folder, which holds files only, and every file in it outside the generated delegate files: each outbox harness delegate stands alone as one top-level type in its own generated file.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute OutboxDelegates folder under Support.</param>
    private static void CheckOutboxDelegates(Context context, string folder)
    {
        foreach (var child in ChildFolders(folder))
        {
            Drift(context, child, $"Folder '{Relative(context, child)}' sits in OutboxDelegates/, which holds only '*.generated.cs' files.");
        }

        foreach (var file in ChildFiles(folder))
        {
            if (!file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                Drift(context, file, $"File '{Relative(context, file)}' sits in OutboxDelegates/, which holds only '*.generated.cs' files.");
            }
        }
    }

    /// <summary>Reports every subfolder under a folder that holds files only.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute folder that holds files only.</param>
    /// <param name="kind">The folder kind as printed, such as use case folder or Rules folder.</param>
    private static void CheckFilesOnly(Context context, string folder, string kind)
    {
        foreach (var child in ChildFolders(folder))
        {
            Drift(context, child, $"Folder '{Relative(context, child)}' sits in {kind} '{Path.GetFileName(folder)}', which holds files only.");
        }
    }

    /// <summary>Reports every subfolder under a Generated folder and every hand-written C# file in it: the folder holds only synced files.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute Generated folder.</param>
    private static void CheckGenerated(Context context, string folder)
    {
        foreach (var child in ChildFolders(folder))
        {
            Drift(context, child, $"Folder '{Relative(context, child)}' sits in Generated/, which holds only synced '.generated.cs' files.");
        }

        foreach (var file in ChildFiles(folder))
        {
            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                && !file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                Drift(context, file, $"File '{Relative(context, file)}' sits in Generated/, which holds only synced '.generated.cs' files.");
            }
        }
    }

    /// <summary>Reports every subfolder under a Scenarios folder and every file in it outside the generated scenario test files, their standalone record files and the clonable scenario store file: the folder holds one generated file per scenario part.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute Scenarios folder.</param>
    private static void CheckScenarios(Context context, string folder)
    {
        foreach (var child in ChildFolders(folder))
        {
            Drift(context, child, $"Folder '{Relative(context, child)}' sits in Scenarios/, which holds files only.");
        }

        foreach (var file in ChildFiles(folder))
        {
            var fileName = Path.GetFileName(file);

            if ((fileName.EndsWith("ScenarioTests.generated.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "ScenarioTests.generated.cs".Length)
                || (fileName.EndsWith("ProbeOutcome.generated.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "ProbeOutcome.generated.cs".Length)
                || (fileName.EndsWith("ExpectedField.generated.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "ExpectedField.generated.cs".Length)
                || (fileName.EndsWith("ProbeStep.generated.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "ProbeStep.generated.cs".Length)
                || (fileName.EndsWith("ProbeRequest.generated.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "ProbeRequest.generated.cs".Length)
                || (fileName.EndsWith("ExampleRow.generated.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "ExampleRow.generated.cs".Length)
                || (fileName.EndsWith("RaceOutcome.generated.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "RaceOutcome.generated.cs".Length)
                || string.Equals(fileName, "IClonableScenarioStore.generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Drift(context, file, $"File '{Relative(context, file)}' sits in Scenarios/, which holds only '*ScenarioTests.generated.cs' files and 'IClonableScenarioStore.generated.cs'.");
        }
    }

    /// <summary>Reports every subfolder under a Calculations folder and every file in it outside the generated calculation example and row files: the folder holds the generated examples for the module unit tests.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute Calculations folder.</param>
    private static void CheckCalculations(Context context, string folder)
    {
        foreach (var child in ChildFolders(folder))
        {
            Drift(context, child, $"Folder '{Relative(context, child)}' sits in Calculations/, which holds files only.");
        }

        foreach (var file in ChildFiles(folder))
        {
            var fileName = Path.GetFileName(file);

            if ((fileName.EndsWith("Examples.generated.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "Examples.generated.cs".Length)
                || (fileName.EndsWith("Row.generated.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "Row.generated.cs".Length))
            {
                continue;
            }

            Drift(context, file, $"File '{Relative(context, file)}' sits in Calculations/, which holds only '*Examples.generated.cs' and '*Row.generated.cs' files.");
        }
    }

    /// <summary>Reports every folder under one trigger container that the module declares no home for, and every file directly in the container instead of in its home folder. Adapters read the declared external systems.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute Reactions, Jobs, Processes or Adapters folder under one module.</param>
    /// <param name="module">The declared module name the container serves.</param>
    /// <param name="container">The container folder name as written on disk.</param>
    private static void CheckTriggerContainer(Context context, string folder, string module, string container)
    {
        var wanted = string.Equals(container, "Adapters", StringComparison.OrdinalIgnoreCase)
            ? context.ExternalFolders
            : context.Homes
                .Where(home => SameName(module, home.Module) && string.Equals(home.Container, container, StringComparison.OrdinalIgnoreCase))
                .Select(home => home.Folder)
                .ToList();
        var wantedSet = new HashSet<string>(wanted, StringComparer.OrdinalIgnoreCase);

        foreach (var child in ChildFolders(folder))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(container, "Reactions", StringComparison.OrdinalIgnoreCase)
                && !(name.StartsWith("On", StringComparison.Ordinal) && name.Length > 2 && char.IsUpper(name[2])))
            {
                Drift(context, child, $"Folder '{Relative(context, child)}' sits in Reactions/, which holds only one 'On{{Fact}}/' folder per fact the module reacts to.");
                continue;
            }

            if (context.Modules.Count > 0 && !wantedSet.Contains(name))
            {
                Drift(context, child, $"Folder '{Relative(context, child)}' names no declared {container} folder of module '{module}'.");
                continue;
            }

            CheckFilesOnly(context, child, container + " folder");
        }

        foreach (var file in ChildFiles(folder))
        {
            Drift(context, file, $"File '{Relative(context, file)}' sits directly in {container}/, which holds only one folder per declared {container} home.");
        }
    }

    /// <summary>Reports every folder under Seams that names no declared producer and consumer pair, and every file directly in Seams.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute Seams folder.</param>
    private static void CheckSeams(Context context, string folder)
    {
        foreach (var child in ChildFolders(folder))
        {
            if (!IsSeamName(context, Path.GetFileName(child)))
            {
                Drift(context, child, $"Folder '{Relative(context, child)}' sits in Seams/, which holds only one '{{ProducerModule}}To{{ConsumerModule}}/' folder per declared producer and consumer pair.");
                continue;
            }

            CheckFilesOnly(context, child, "seam folder");
        }

        foreach (var file in ChildFiles(folder))
        {
            Drift(context, file, $"File '{Relative(context, file)}' sits directly in Seams/, which holds only one folder per producer and consumer pair.");
        }
    }

    /// <summary>Whether a folder name spells one producer module to one consumer module, both declared when the model declares modules.</summary>
    /// <param name="context">The declared records of the run.</param>
    /// <param name="name">The folder name as written on disk.</param>
    /// <returns>True when both sides of the name spell declared modules; otherwise false.</returns>
    private static bool IsSeamName(Context context, string name)
    {
        if (context.Modules.Count == 0)
        {
            var at = name.IndexOf("To", StringComparison.Ordinal);

            return at > 0 && at + 2 < name.Length && char.IsUpper(name[0]) && char.IsUpper(name[at + 2]);
        }

        foreach (var producer in context.Modules)
        {
            var head = Naming.Pascal(producer);

            if (!name.StartsWith(head + "To", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var consumer = name[(head.Length + 2)..];

            if (consumer.Length > 0 && context.Modules.Any(module => SameName(consumer, module)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports every folder under Flows that names no declared flow, and every file directly in Flows.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute Flows folder.</param>
    private static void CheckFlows(Context context, string folder)
    {
        var wanted = new HashSet<string>(context.FlowFolders, StringComparer.OrdinalIgnoreCase);

        foreach (var child in ChildFolders(folder))
        {
            if (context.Modules.Count > 0 && !wanted.Contains(Path.GetFileName(child)))
            {
                Drift(context, child, $"Folder '{Relative(context, child)}' sits in Flows/, which holds only one folder per declared flow.");
                continue;
            }

            CheckFilesOnly(context, child, "flow folder");
        }

        foreach (var file in ChildFiles(folder))
        {
            Drift(context, file, $"File '{Relative(context, file)}' sits directly in Flows/, which holds only one folder per declared flow.");
        }
    }

    /// <summary>Reports every file or folder under the withheld proof folder outside its closed set: no proof file at its root, one folder per declared module or platform, and the withheld tests project.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    private static void CheckWithheld(Context context)
    {
        if (context.Modules.Count == 0 && context.Aggregates.Count == 0)
        {
            return;
        }

        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var recordRoot in context.Config.RecordRoots)
        {
            if (recordRoot.Length > 0)
            {
                roots.Add(Path.GetFullPath(Path.Combine(recordRoot, "proof", "withheld")));
            }
        }

        roots.Add(Path.GetFullPath(Path.Combine(context.Config.Root, ".litespec", "proof", "withheld")));

        foreach (var withheld in roots)
        {
            if (!Directory.Exists(withheld))
            {
                continue;
            }

            foreach (var file in ChildFiles(withheld))
            {
                Drift(context, file, $"File '{Relative(context, file)}' sits directly in the withheld proof folder, which holds proof files only in a module folder, in platform/ or in the withheld tests project.");
            }

            foreach (var child in ChildFolders(withheld))
            {
                var name = Path.GetFileName(child);

                if (string.Equals(name, "platform", StringComparison.OrdinalIgnoreCase))
                {
                    CheckWithheldPlatform(context, child);
                    continue;
                }

                if (DeclaredModuleOf(context, name) is { } module)
                {
                    CheckWithheldModule(context, child, module);
                    continue;
                }

                if (IsWithheldTestsProject(context, child))
                {
                    CheckWithheldProject(context, child);
                    continue;
                }

                Drift(context, child, $"Folder '{Relative(context, child)}' sits in the withheld proof folder, which holds one folder per declared module, platform/ and the withheld tests project.");
            }
        }
    }

    /// <summary>Reports every withheld proof file in one module folder whose name is neither a declared aggregate of the module nor the module itself.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute withheld module folder.</param>
    /// <param name="module">The declared module name the folder serves.</param>
    private static void CheckWithheldModule(Context context, string folder, string module)
    {
        var aggregates = context.Aggregates
            .Where(aggregate => SameName(module, aggregate.Module))
            .ToList();

        foreach (var file in ChildFiles(folder))
        {
            if (!file.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase)
                && !file.EndsWith(".yml", StringComparison.OrdinalIgnoreCase))
            {
                Drift(context, file, $"File '{Relative(context, file)}' sits in withheld module '{module}', which holds only proof files for the module and its declared aggregates.");
                continue;
            }

            var stem = Path.GetFileNameWithoutExtension(file);

            if (SameName(stem, module)
                || aggregates.Any(aggregate => SameName(stem, aggregate.Expected) || SameAggregate(stem, aggregate.Aggregate)))
            {
                continue;
            }

            Drift(context, file, $"File '{Relative(context, file)}' sits in withheld module '{module}', which holds one proof file per declared aggregate of the module and one for the module itself.");
        }
    }

    /// <summary>Reports every withheld proof file in the platform folder that is not the platform proof file.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute withheld platform folder.</param>
    private static void CheckWithheldPlatform(Context context, string folder)
    {
        foreach (var file in ChildFiles(folder))
        {
            if (!file.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase)
                && !file.EndsWith(".yml", StringComparison.OrdinalIgnoreCase))
            {
                Drift(context, file, $"File '{Relative(context, file)}' sits in the withheld platform folder, which holds only the platform proof file.");
                continue;
            }

            if (!SameName(Path.GetFileNameWithoutExtension(file), "platform"))
            {
                Drift(context, file, $"File '{Relative(context, file)}' sits in the withheld platform folder, which holds only the platform proof file.");
            }
        }
    }

    /// <summary>Whether a folder is the withheld tests project: the product withheld tests folder holding its project file.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute folder to judge.</param>
    /// <returns>True when the folder names the withheld tests project and holds a project file; otherwise false.</returns>
    private static bool IsWithheldTestsProject(Context context, string folder)
    {
        var name = Path.GetFileName(folder);
        var product = SourceRoots.ProductName(context.Config);
        var nameMatch = product.Length > 0
            ? string.Equals(name, product + ".WithheldTests", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, product + ".Withheld.Tests", StringComparison.OrdinalIgnoreCase)
            : name.EndsWith(".WithheldTests", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".Withheld.Tests", StringComparison.OrdinalIgnoreCase);

        if (!nameMatch)
        {
            return false;
        }

        try
        {
            return Directory.EnumerateFiles(folder).Any(file => file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Reports every folder in the withheld tests project outside its closed set, every test file directly at its root, and every file or folder under it whose name carries a banned batch or vague fragment.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="project">The absolute withheld tests project folder.</param>
    private static void CheckWithheldProject(Context context, string project)
    {
        foreach (var child in ChildFolders(project))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
            {
                CheckSupport(context, child);
                ScanBannedNames(context, child);
                continue;
            }

            if (string.Equals(name, "Platform", StringComparison.OrdinalIgnoreCase)
                || DeclaredModuleOf(context, name) is not null)
            {
                CheckWithheldProjectFolderFiles(context, child);
                ScanBannedNames(context, child);
                continue;
            }

            Drift(context, child, $"Folder '{Relative(context, child)}' sits in the withheld tests project, which holds one folder per declared module, Platform/ and Support/.");
        }

        foreach (var file in ChildFiles(project))
        {
            if (string.Equals(Path.GetExtension(file), ".cs", StringComparison.OrdinalIgnoreCase))
            {
                Drift(context, file, $"File '{Relative(context, file)}' sits directly in the withheld tests project, which holds test files only in a module folder or in Platform/.");
            }
        }
    }

    /// <summary>Reports every stray non-C# file directly in one withheld tests module or Platform folder, outside the settings and proof files such a folder may hold.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute withheld tests module or Platform folder.</param>
    private static void CheckWithheldProjectFolderFiles(Context context, string folder)
    {
        foreach (var file in ChildFiles(folder))
        {
            var name = Path.GetFileName(file);

            if (name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || IsAllowedProjectRootNonCsFile(name, "Withheld"))
            {
                continue;
            }

            Drift(context, file, $"File '{Relative(context, file)}' sits in folder '{Path.GetFileName(folder)}' of the withheld tests project, which holds test files and settings or proof files only.");
        }
    }

    /// <summary>Reports every file and folder under one folder whose name carries a banned batch or vague fragment, such as a batch letter or a miscellaneous bucket name.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="folder">The absolute folder to scan.</param>
    private static void ScanBannedNames(Context context, string folder)
    {
        var pending = new Stack<string>();
        pending.Push(folder);

        while (pending.Count > 0)
        {
            var current = pending.Pop();

            foreach (var child in ChildFolders(current))
            {
                if (HasBannedFragment(Path.GetFileName(child)))
                {
                    Drift(context, child, $"Folder '{Relative(context, child)}' carries a banned batch or vague name fragment; name it for the aggregate, module or platform it proves.");
                }

                pending.Push(child);
            }

            foreach (var file in ChildFiles(current))
            {
                if (HasBannedFragment(Path.GetFileName(file)))
                {
                    Drift(context, file, $"File '{Relative(context, file)}' carries a banned batch or vague name fragment; name it for the aggregate, module or platform it proves.");
                }
            }
        }
    }

    /// <summary>Whether a name carries a banned batch or vague fragment: a lettered batch such as EntriesA, or the miscellaneous bucket word.</summary>
    /// <param name="name">The file or folder name as written on disk.</param>
    /// <returns>True when the name carries a banned fragment; otherwise false.</returns>
    private static bool HasBannedFragment(string name) =>
        name.Contains("EntriesA", StringComparison.Ordinal)
        || name.Contains("EntriesB", StringComparison.Ordinal)
        || name.Contains("Other", StringComparison.Ordinal);

    /// <summary>The path of a file or folder relative to the consumer root, as findings print it.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="path">The absolute file or folder path.</param>
    /// <returns>The relative path with forward slashes.</returns>
    private static string Relative(Context context, string path) => PathText.Relative(context.Config.Root, path);

    /// <summary>Reports one placement drift finding.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="path">The absolute path the finding names.</param>
    /// <param name="message">The finding message.</param>
    private static void Drift(Context context, string path, string message)
    {
        if (IsPortStubFolderPath(context, path))
        {
            return;
        }

        context.Findings.Add(new Finding("code-placement-drift", message, path, 1, null));
    }

    /// <summary>Whether a path is a configured port stub folder, sits inside one, or holds one under it, so the closed sets admit the folder the portStubPath option names.</summary>
    /// <param name="context">The declared records and findings of the run.</param>
    /// <param name="path">The absolute path the finding names.</param>
    /// <returns>True when the path is part of a configured port stub folder path; otherwise false.</returns>
    private static bool IsPortStubFolderPath(Context context, string path)
    {
        var full = Path.GetFullPath(path);

        return context.PortStubFolders.Any(stub =>
            string.Equals(full, stub, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(stub + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || stub.StartsWith(full + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
    }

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

    /// <summary>The files directly in one folder in ordinal order, or an empty list when the folder cannot be read.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <returns>The files directly in the folder in ordinal order.</returns>
    private static List<string> ChildFiles(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder)
                .OrderBy(child => child, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
