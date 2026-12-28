using System.Runtime.CompilerServices;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check: the Kernel, the Platform, each module project, each Contracts project, each aggregate and use case folder, each port folder with its adapter folder, and each frontend modules root hold only their fixed folders and the folders a declared record names; each kind of place groups past 12 files into its closed grouping folders.</summary>
/// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
/// <follows>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</follows>
/// <follows>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</follows>
/// <follows>litespec/core/backend-application#use-this-use-case-layout</follows>
/// <follows>litespec/workspace/naming#place-each-trigger-with-what-it-runs</follows>
internal static partial class ClosedFolderChecks
{
    /// <summary>Fixed folders at the Platform root: one folder per technical capability.</summary>
    static readonly HashSet<string> PlatformFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Persistence", "Messaging", "Access", "Http", "Mcp", "Rulebooks", "Modules",
    };

    /// <summary>Grouping folders at the Kernel root: the aggregate base and domain vocabulary, the shared values, and the audit vocabulary.</summary>
    static readonly HashSet<string> KernelFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Domain", "Values", "Auditing",
    };

    /// <summary>Grouping folders under the shared UI package components folder: one folder per component role.</summary>
    static readonly HashSet<string> UiComponentGroups = new(StringComparer.OrdinalIgnoreCase)
    {
        "fields", "overlays", "layout", "data", "values", "feedback",
    };

    /// <summary>The generated files that sit directly in a web app shared app folder beside its groupings: the records file from model render, and the capabilities, navigation and screen contracts files from sync.</summary>
    static readonly HashSet<string> GeneratedFrameFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "capabilities.ts", "capabilities.generated.ts", "litespec-records.ts", "navigation.generated.ts", "screen-contracts.generated.ts",
    };

    /// <summary>Grouping folders under a web app shared app folder: one folder per shared area.</summary>
    static readonly HashSet<string> AppGroups = new(StringComparer.OrdinalIgnoreCase)
    {
        "session", "i18n", "api", "ui",
    };

    /// <summary>The subfolders of an Application use case folder: its command and query sub-types, its result sub-types, and its pipeline definitions.</summary>
    static readonly HashSet<string> ApplicationUseCaseSubFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Inputs", "Outputs", "Definitions",
    };

    /// <summary>The subfolders of a WebApi use case folder: its request sub-types and its response sub-types.</summary>
    static readonly HashSet<string> WebApiUseCaseSubFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Requests", "Responses",
    };

    /// <summary>The subfolders of an Mcp use case folder: its tool input sub-types and its tool output sub-types.</summary>
    static readonly HashSet<string> McpUseCaseSubFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Inputs", "Outputs",
    };

    /// <summary>File name suffixes of the invented flat helpers an Application use case folder never holds: each helper moves into Inputs/ or Outputs/ under its use case name.</summary>
    static readonly string[] HelperSuffixes = ["Enrichment.cs", "Figures.cs", "Loads.cs", "Writes.cs", "Maintenance.cs", "Mapper.cs"];

    /// <summary>File name suffixes of the pure files an Application use case folder holds at its root: its message, its result, its handler, its validator, its parser, its mappings, and its use-case-local context and context loader.</summary>
    static readonly string[] ApplicationUseCaseRootSuffixes = ["CommandResult.cs", "QueryResult.cs", "Command.cs", "Query.cs", "Handler.cs", "Validator.cs", "Parser.cs", "Mappings.cs", "Context.cs", "ContextLoader.cs"];

    /// <summary>The file count past which a folder groups into its allowed grouping folders.</summary>
    const int UngroupedFileLimit = 12;

    /// <summary>The file count past which a use case part folder groups into concept subfolders.</summary>
    const int ConceptSubfolderThreshold = 10;

    /// <summary>The module root count at which the per-root checks run in parallel; below it they run in order on one thread.</summary>
    const int ParallelThreshold = 2;

    /// <summary>The sorted C# source files of each model, built once per model so a folder lookup slices the sorted files instead of scanning every file.</summary>
    static readonly ConditionalWeakTable<ProjectModel, SourceFileIndex> SourceFileIndexes = new();

    /// <summary>Fixed folders at a module project root: the layers, module-root Options/, optional ReadModels/, and Mcp/.</summary>
    static readonly HashSet<string> ModuleFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Domain", "Application", "Ports", "ReadModels", "Infrastructure", "Options", "WebApi", "Mcp",
    };

    /// <summary>Fixed grouping folders under one aggregate in Domain: its states, typed identifiers, events, refusals, policies, and optional UseCases; concept subfolders hold multi-file value objects and entities.</summary>
    static readonly HashSet<string> AggregateSubFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "States", "Identifiers", "Events", "Exceptions", "Policies", "UseCases",
    };

    /// <summary>Retired technical-bucket folder names forbidden under Domain.</summary>
    static readonly HashSet<string> RetiredDomainBucketFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "ValueObjects", "Values", "Entities",
    };

    /// <summary>Fixed folders under a module Application folder besides flat aggregate folders.</summary>
    static readonly HashSet<string> ApplicationFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "UseCases", "Module", "Reactions", "Jobs", "Processes", "Notifications", "Startup", "Telemetry", "Security", "Refusals",
    };

    /// <summary>Fixed folders under a module Infrastructure folder besides its adapter folders: its persistence, its message pipeline pieces and its HTTP pipeline pieces.</summary>
    static readonly HashSet<string> InfrastructureFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Persistence", "Messaging", "Pipeline",
    };

    /// <summary>Fixed folders under a layer folder that name no use case: the use case homes, the trigger homes, persistence and startup.</summary>
    static readonly HashSet<string> FixedLayerFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "UseCases", "Reactions", "Jobs", "Persistence", "Startup",
    };

    /// <summary>The file name suffixes of transport models: a request, a response, or an Mcp tool input or output, which sit in their use case part folder.</summary>
    static readonly string[] TransportSuffixes = ["Request.cs", "Response.cs", "McpToolInput.cs", "McpToolOutput.cs"];

    /// <summary>The file name suffixes of a use case command message and result, which sit in the use case folder of their Contracts aggregate only for a public command.</summary>
    static readonly string[] CommandSuffixes = ["CommandResult.cs", "Command.cs"];

    /// <summary>The file name suffixes of a use case query message and result, which sit in the use case folder of their Contracts aggregate.</summary>
    static readonly string[] QuerySuffixes = ["QueryResult.cs", "Query.cs"];

    /// <summary>The file name suffixes of a fact: a module event or an integration event, which sit in the On fact folder of their Contracts aggregate.</summary>
    static readonly string[] FactSuffixes = ["ModuleEvent.cs", "IntegrationEvent.cs"];

    /// <summary>The file name suffixes of an adapter: an adapter class or client, which sit in their Infrastructure port folder and never in Persistence.</summary>
    static readonly string[] AdapterSuffixes = ["Adapter.cs", "Client.cs"];

    /// <summary>
    ///     Reports every backend and frontend folder outside the closed folder sets, and every module and
    ///     aggregate folder that names no declared record. A host root holds only its program, configuration
    ///     and declared host folders, so a stray folder or file there reports drift without a deeper folder
    ///     rule, and a project with no declared modules, aggregates or use cases states no names, so those
    ///     folders are left out.
    /// </summary>
    /// <param name="model">The loaded project model that holds every declared module, aggregate and use case.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var modules = DeclaredModules(model);
        var aggregates = DeclaredAggregates(model);
        var domainTypes = DeclaredDomainTypeNames(model);
        var useCases = DeclaredUseCases(model);
        var homes = DeclaredTriggerHomes(model);
        var publicUseCases = DeclaredPublicUseCases(model);
        var facts = DeclaredFacts(model);
        var portMarks = DeclaredPortMarks(model);
        var externalNames = DeclaredExternalNames(model);
        var aggregateMarked = AggregateMarkedFiles(model);

        if (model.SourceTrees.Count > 0)
        {
            SortedSourceFilesOf(model);
        }

        // Build independent work items in exact deterministic output order so
        // large module roots (for example a module with hundreds of use-case
        // files) run their folder, message, and public-use-case walks on
        // separate threads alongside Kernel, Platform, Rulebook, and frontends.
        var tasks = new List<Action<List<Finding>>>();

        var onlyModule = model.OnlyModule;
        var scopedModules = ModelBuilder.ScopedModulesOf(model);
        var isModuleScoped = onlyModule is { Length: > 0 } || scopedModules is { Count: > 0 };

        foreach (var modulesRoot in model.Config.ModulesRoots)
        {
            if (modulesRoot.Length == 0 || !Directory.Exists(modulesRoot))
            {
                continue;
            }

            if (isModuleScoped && !SourceRoots.IsSingleModulesProject(modulesRoot))
            {
                var owner = SourceRoots.ModuleNameOf(modulesRoot);
                var matched = owner is { Length: > 0 }
                    && ((onlyModule is { Length: > 0 } && ModelOptions.ModuleMatches(owner, onlyModule))
                        || (scopedModules is not null && scopedModules.Any(m => ModelOptions.ModuleMatches(owner, m))));
                if (!matched)
                {
                    continue;
                }
            }

            var root = modulesRoot;

            if (SourceRoots.IsSingleModulesProject(root))
            {
                tasks.Add(local => CheckSingleModulesRoot(model.Config, root, modules, aggregates, useCases, publicUseCases, homes, facts, portMarks, externalNames, aggregateMarked, model, local));
            }
            else
            {
                tasks.Add(local => CheckModuleProject(model.Config, root, modules, aggregates, useCases, publicUseCases, homes, facts, portMarks, externalNames, aggregateMarked, model, local));
            }

            tasks.Add(local => CheckMessageFiles(model.Config, root, aggregates, domainTypes, useCases, local, model));
            tasks.Add(local => CheckPublicUseCaseFiles(model.Config, root, model.Config.ModulesRoots, aggregates, publicUseCases, local, model));
        }

        if (!isModuleScoped)
        {
            if (model.Config.KernelRoot.Length > 0 && Directory.Exists(model.Config.KernelRoot))
            {
                tasks.Add(local => CheckKernelRoot(model.Config, local));
            }

            if (model.Config.PlatformRoot.Length > 0 && Directory.Exists(model.Config.PlatformRoot))
            {
                tasks.Add(local => CheckPlatformRoot(model.Config, local));
            }

            if (SourceRoots.RulebookRoot(model.Config) is { Length: > 0 } rulebooks)
            {
                var capturedRulebooks = rulebooks;
                tasks.Add(local => CheckRulebookRoot(model.Config, capturedRulebooks, local));
            }

            foreach (var frontend in model.Config.Frontends)
            {
                var capturedFrontend = frontend;
                tasks.Add(local => CheckFrontendRoot(model.Config, capturedFrontend, modules, model, local));
            }

            foreach (var host in model.Config.WebApiRoots)
            {
                if (host.Length == 0 || !Directory.Exists(host))
                {
                    continue;
                }

                var capturedHost = host;
                tasks.Add(local => CheckHostRoot(model.Config, capturedHost, isWebApi: true, local));
            }

            foreach (var host in model.Config.WorkerRoots)
            {
                if (host.Length == 0 || !Directory.Exists(host))
                {
                    continue;
                }

                var capturedHost = host;
                tasks.Add(local => CheckHostRoot(model.Config, capturedHost, isWebApi: false, local));
            }

            tasks.Add(local => CheckSharedComponents(model.Config, local));

            tasks.Add(local => CheckSolutionProjects(model, local));
        }

        if (tasks.Count < ParallelThreshold)
        {
            foreach (var task in tasks)
            {
                task(findings);
            }
        }
        else
        {
            var slots = new List<Finding>[tasks.Count];

            Parallel.For(0, tasks.Count, index =>
            {
                var local = new List<Finding>();
                tasks[index](local);
                slots[index] = local;
            });

            foreach (var slot in slots)
            {
                findings.AddRange(slot);
            }
        }
    }

    /// <summary>The syntax tree of one C# file: the tree the backend read parsed into the model when the model holds one for the file, else the tree already parsed in this process, else the file text parsed on demand.</summary>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <param name="file">The absolute C# file to read.</param>
    /// <param name="text">The file text already read, or null when the caller holds none.</param>
    /// <returns>The syntax tree of the file.</returns>
    internal static SyntaxTree TreeOf(ProjectModel? model, string file, string? text = null)
    {
        if (model is not null && model.SourceTrees.TryGetValue(file, out var tree))
        {
            return tree;
        }

        return SyntaxTreeCache.GetOrParse(file) ?? CSharpSyntaxTree.ParseText(text ?? File.ReadAllText(file));
    }

    /// <summary>The C# files under one folder: the files the backend read parsed into the model when the model holds trees, else every C# file under the folder skipping build output and tool folders.</summary>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <param name="folder">The absolute folder to read.</param>
    /// <returns>The C# files under the folder in ordinal path order.</returns>
    internal static List<string> CsFilesUnder(ProjectModel? model, string folder)
    {
        if (folder.Length == 0)
        {
            return [];
        }

        if (model is not null && model.SourceTrees.Count > 0)
        {
            var sorted = SortedSourceFilesOf(model);
            var prefix = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var start = Array.BinarySearch(sorted, prefix, StringComparer.OrdinalIgnoreCase);

            if (start < 0)
            {
                start = ~start;
            }
            else
            {
                while (start > 0 && sorted[start - 1].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    start--;
                }
            }

            var files = new List<string>();

            for (var index = start; index < sorted.Length && sorted[index].StartsWith(prefix, StringComparison.OrdinalIgnoreCase); index++)
            {
                files.Add(sorted[index]);
            }

            files.Sort(StringComparer.Ordinal);

            return files;
        }

        return [.. SourceTree.Files(folder, ".cs")];
    }

    /// <summary>The C# source files of one model in ordinal-ignore-case path order: every key of the model's source trees that names a C# file, built once per model and rebuilt only when the model takes a new source-tree set.</summary>
    /// <param name="model">The loaded project model holding the parsed backend trees.</param>
    /// <returns>The model's C# source files in path order, shared by every folder lookup of the model.</returns>
    private static string[] SortedSourceFilesOf(ProjectModel model)
    {
        var index = SourceFileIndexes.GetValue(
            model,
            static candidate => new SourceFileIndex(
                candidate.SourceTrees,
                candidate.SourceTrees.Count,
                BuildSortedSourceFiles(candidate)));

        if (ReferenceEquals(index.SourceTrees, model.SourceTrees) && index.SourceCount == model.SourceTrees.Count)
        {
            return index.Files;
        }

        var rebuilt = new SourceFileIndex(model.SourceTrees, model.SourceTrees.Count, BuildSortedSourceFiles(model));
        SourceFileIndexes.Remove(model);
        SourceFileIndexes.TryAdd(model, rebuilt);

        return rebuilt.Files;
    }

    /// <summary>Every C# source file key of one model in ordinal-ignore-case path order.</summary>
    /// <param name="model">The loaded project model holding the parsed backend trees.</param>
    /// <returns>The model's C# source files in path order.</returns>
    private static string[] BuildSortedSourceFiles(ProjectModel model)
    {
        var files = new List<string>(model.SourceTrees.Count);

        foreach (var file in model.SourceTrees.Keys)
        {
            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                files.Add(file);
            }
        }

        files.Sort(StringComparer.OrdinalIgnoreCase);

        return files.ToArray();
    }

    /// <summary>The text of one C# file: the text of the tree the backend read parsed into the model when the model holds one for the file, else the file text read from disk.</summary>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <param name="file">The absolute C# file to read.</param>
    /// <returns>The file text.</returns>
    internal static string TextOf(ProjectModel? model, string file)
    {
        if (model is not null && model.SourceTrees.TryGetValue(file, out var tree))
        {
            return tree.GetText().ToString();
        }

        return File.ReadAllText(file);
    }

    /// <summary>Folders directly under a host root that hold host plumbing beside the program: composition, security, endpoints and the other declared host concerns. Each one holds files only, with no subfolder below it.</summary>
    static readonly HashSet<string> HostFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Properties", "Composition", "Security", "Middleware", "Endpoints", "Startup", "Extensions", "Observability", "Auth", "Authentication", "OpenApi", "Protocol", "Development", "Http", "Mcp",
    };

    /// <summary>Reports every subfolder under a folder that holds files only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute folder that holds files only.</param>
    /// <param name="kind">The folder kind as printed, such as use case, grouping, concept, subject or read model.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUseCaseFilesOnly(ConsumerConfig config, string folder, string kind, List<Finding> findings)
    {
        foreach (var child in ChildFolders(folder, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in {kind} '{Path.GetFileName(folder)}', which holds files only.", child, 1, null));
        }
    }

    /// <summary>Reports folder-ungrouped when the folder holds more than 12 files directly, counting loose files beside its grouping folders.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute folder to judge.</param>
    /// <param name="children">The child folders of the folder.</param>
    /// <param name="remedy">How the message tells the reader to group the files.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="extensions">The file extensions counted, or null for every file.</param>
    private static void CheckUngrouped(ConsumerConfig config, string folder, List<string> children, string remedy, List<Finding> findings, string[]? extensions = null)
    {
        CheckUngrouped(config, folder, children, remedy, findings, extensions, ChildFiles(folder, findings));
    }

    /// <summary>Reports every file directly in one folder that is not a C# source file: the folder holds code only, so a stray data, text or config file there is drift.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute folder to judge.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="allowProjectBuildFiles">Whether a project file or dependency lock file at this folder root is admitted: true only at a project root.</param>
    private static void CheckCodeFilesOnly(ConsumerConfig config, string folder, List<Finding> findings, bool allowProjectBuildFiles = false)
    {
        foreach (var file in ChildFiles(folder, findings))
        {
            var fileName = Path.GetFileName(file);

            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (allowProjectBuildFiles && IsProjectBuildFile(fileName))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in folder '{PathText.Relative(config.Root, folder)}', which holds only '.cs' files.", file, 1, null));
        }
    }

    /// <summary>Reports every folder and file directly in one host root outside its admitted set: the project file and lock file, 'Program.cs', 'appsettings*.json', the declared host plumbing folders and, for a WebApi host, 'wwwroot/', plus any folder or file a declared structure extension covers. Each declared host folder holds files only, so a subfolder inside one reports drift; 'wwwroot/' holds static assets and carries no folder rule below the root.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="host">The absolute WebApi or Worker host root.</param>
    /// <param name="isWebApi">Whether the host is a WebApi host, which additionally admits 'wwwroot/'.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckHostRoot(ConsumerConfig config, string host, bool isWebApi, List<Finding> findings)
    {
        var hostName = Path.GetFileName(host);

        foreach (var child in ChildFolders(host, findings))
        {
            var name = Path.GetFileName(child);

            if (IsCoveredByStructureExtension(config, child))
            {
                continue;
            }

            if (HostFolders.Contains(name))
            {
                CheckUseCaseFilesOnly(config, child, "host folder", findings);
                continue;
            }

            if (isWebApi && string.Equals(name, "wwwroot", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits directly in host '{hostName}', which holds only 'Program.cs', project files, configuration and declared host folders.", child, 1, null));
        }

        var relative = PathText.Relative(config.Root, host);
        var covering = config.StructureExtensions.Where(extension => extension.CoversFolder(relative)).ToList();

        foreach (var file in ChildFiles(host, findings))
        {
            var fileName = Path.GetFileName(file);

            if (IsProjectBuildFile(fileName)
                || string.Equals(fileName, "Program.cs", StringComparison.OrdinalIgnoreCase)
                || (fileName.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase) && fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                || covering.Any(extension => extension.MatchesFileName(fileName)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in host '{hostName}', which holds only 'Program.cs', project files and 'appsettings*.json'.", file, 1, null));
        }
    }

    /// <summary>Reports folder-ungrouped when the folder holds more than 12 files directly, counting loose files beside its grouping folders, from files the caller already read.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute folder to judge.</param>
    /// <param name="children">The child folders of the folder.</param>
    /// <param name="remedy">How the message tells the reader to group the files.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="extensions">The file extensions counted, or null for every file.</param>
    /// <param name="files">The files directly in the folder.</param>
    private static void CheckUngrouped(ConsumerConfig config, string folder, List<string> children, string remedy, List<Finding> findings, string[]? extensions, List<string> files)
    {
        var count = files
            .Count(file => !file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                && (extensions is null || extensions.Any(extension => file.EndsWith(extension, StringComparison.OrdinalIgnoreCase))));

        if (count > UngroupedFileLimit)
        {
            findings.Add(new Finding("folder-ungrouped", $"Folder '{PathText.Relative(config.Root, folder)}' holds {count} files and none of its grouping folders; {remedy}.", folder, 1, null));
        }
    }

    /// <summary>The nested type names one C# file declares inside another type: each record or class a message, result or transport model nests instead of placing in its part folder.</summary>
    /// <param name="file">The absolute C# file to read.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>Each nested type name in file order; a file that cannot be read reads as empty.</returns>
    private static List<string> NestedTypesOf(string file, ProjectModel? model = null)
    {
        var nested = new List<string>();

        if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
        {
            return nested;
        }

        SyntaxTree tree;

        try
        {
            tree = TreeOf(model, file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return nested;
        }

        foreach (var declared in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declared.Parent is TypeDeclarationSyntax
                && !declared.Identifier.IsMissing
                && declared.Identifier.Span.Length > 0)
            {
                nested.Add(declared.Identifier.ValueText);
            }
        }

        return nested;
    }

    /// <summary>The child folders of one folder in ordinal order, or an empty list when the folder cannot be read.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <returns>The child folders in ordinal order, without build output and tool folders.</returns>
    private static List<string> ChildFolders(string folder) => ChildFoldersCore(folder, null);

    /// <summary>The child folders of one folder in ordinal order, reporting a folder that exists but cannot be read as <c>folder-unreachable</c>.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <param name="findings">The list that receives the unreachable-folder finding, when the folder cannot be read.</param>
    /// <returns>The child folders in ordinal order, without build output and tool folders.</returns>
    private static List<string> ChildFolders(string folder, List<Finding> findings) => ChildFoldersCore(folder, findings);

    /// <summary>The child folders of one folder in ordinal order, reporting to the given findings when the caller holds a list.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <param name="findings">The list that receives the unreachable-folder finding, or null when the caller holds none.</param>
    /// <returns>The child folders in ordinal order, without build output and tool folders.</returns>
    private static List<string> ChildFoldersCore(string folder, List<Finding>? findings)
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
            ReportUnreadableFolder(folder, findings);
            return [];
        }
    }

    /// <summary>Reports one existing folder that cannot be read, once per folder in the findings list.</summary>
    /// <param name="folder">The absolute folder that could not be read.</param>
    /// <param name="findings">The list that receives the finding, or null when the caller holds none.</param>
    private static void ReportUnreadableFolder(string folder, List<Finding>? findings)
    {
        if (findings is null || !Directory.Exists(folder))
        {
            return;
        }

        if (findings.Any(finding => string.Equals(finding.Code, "folder-unreachable", StringComparison.Ordinal)
            && string.Equals(finding.Path, folder, StringComparison.Ordinal)))
        {
            return;
        }

        findings.Add(new Finding("folder-unreachable", "Folder cannot be read; its closed folder set cannot be checked.", folder, 1, null));
    }

    /// <summary>Whether the file name at a project root is a project build or dependency lock file rather than application code.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <returns>True for a project file or NuGet lock file; otherwise false.</returns>
    private static bool IsProjectBuildFile(string fileName) =>
        fileName.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, "packages.lock.json", StringComparison.OrdinalIgnoreCase);

    /// <summary>The files directly in one folder in ordinal order, or an empty list when the folder cannot be read.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <returns>The files directly in the folder in ordinal order.</returns>
    private static List<string> ChildFiles(string folder) => ChildFilesCore(folder, null);

    /// <summary>The files directly in one folder in ordinal order, reporting a folder that exists but cannot be read as <c>folder-unreachable</c>.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <param name="findings">The list that receives the unreachable-folder finding, when the folder cannot be read.</param>
    /// <returns>The files directly in the folder in ordinal order.</returns>
    private static List<string> ChildFiles(string folder, List<Finding> findings) => ChildFilesCore(folder, findings);

    /// <summary>The files directly in one folder in ordinal order, reporting to the given findings when the caller holds a list.</summary>
    /// <param name="folder">The absolute folder to read.</param>
    /// <param name="findings">The list that receives the unreachable-folder finding, or null when the caller holds none.</param>
    /// <returns>The files directly in the folder in ordinal order.</returns>
    private static List<string> ChildFilesCore(string folder, List<Finding>? findings)
    {
        try
        {
            return Directory.EnumerateFiles(folder)
                .OrderBy(child => child, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ReportUnreadableFolder(folder, findings);
            return [];
        }
    }

    /// <summary>One model's sorted C# source files and the source-tree set they were built from.</summary>
    private sealed class SourceFileIndex
    {
        /// <summary>Initializes a new instance of the <see cref="SourceFileIndex"/> class.</summary>
        /// <param name="sourceTrees">The source-tree set the files were built from.</param>
        /// <param name="sourceCount">The count of that set when the files were built.</param>
        /// <param name="files">The C# source files in ordinal-ignore-case path order.</param>
        internal SourceFileIndex(IReadOnlyDictionary<string, SyntaxTree> sourceTrees, int sourceCount, string[] files)
        {
            SourceTrees = sourceTrees;
            SourceCount = sourceCount;
            Files = files;
        }

        /// <summary>Gets the source-tree set the files were built from.</summary>
        internal IReadOnlyDictionary<string, SyntaxTree> SourceTrees { get; }

        /// <summary>Gets the count of the source-tree set when the files were built.</summary>
        internal int SourceCount { get; }

        /// <summary>Gets the C# source files in ordinal-ignore-case path order.</summary>
        internal string[] Files { get; }
    }
}
