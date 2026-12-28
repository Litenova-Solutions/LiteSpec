using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the module roots: the single modules project, each module project, each Contracts project, and the module level inside each one.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Reports every folder under the single modules root that breaks its level's closed set.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="modulesRoot">The single modules project holding every module.</param>
    /// <param name="modules">The declared module names.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="useCases">The declared use cases by module, aggregate and name.</param>
    /// <param name="publicUseCases">The public use cases by module, aggregate, name, identifier and kind.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="facts">The declared facts by module, aggregate, name, identifier and kind.</param>
    /// <param name="portMarks">The external-system marks each port interface carries, by file.</param>
    /// <param name="externalNames">The record name of each declared external system, by identifier.</param>
    /// <param name="aggregateMarked">The expected aggregate folder per file whose marks name an aggregate-homed aggregate, event or rule.</param>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSingleModulesRoot(ConsumerConfig config, string modulesRoot, List<string> modules, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> useCases, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> publicUseCases, IReadOnlyList<(string Module, string Container, string Folder)> homes, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> facts, IReadOnlyList<(string File, string RecordId)> portMarks, IReadOnlyDictionary<string, string> externalNames, IReadOnlyDictionary<string, string> aggregateMarked, ProjectModel model, List<Finding> findings)
    {
        void CheckModule(string module, List<Finding> moduleFindings)
        {
            var name = Path.GetFileName(module);

            if (modules.Count > 0 && !modules.Any(declared => SameName(name, declared)))
            {
                if (IsCoveredByStructureExtension(config, module))
                {
                    CheckStructureExtensionFiles(config, module, moduleFindings);
                    return;
                }

                moduleFindings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, module)}' names no declared module.", module, 1, null));
                return;
            }

            CheckModuleLevel(config, module, name, modules, aggregates, useCases, publicUseCases, homes, facts, portMarks, externalNames, aggregateMarked, model, nestedContracts: true, moduleFindings);
        }

        var moduleFolders = ChildFolders(modulesRoot, findings);

        if (moduleFolders.Count < ParallelThreshold)
        {
            foreach (var module in moduleFolders)
            {
                CheckModule(module, findings);
            }

            return;
        }

        // Each module is checked into its own list in parallel, and the lists join in
        // folder order, so the findings match the sequential walk exactly.
        var slots = new List<Finding>[moduleFolders.Count];

        Parallel.ForEach(
            Enumerable.Range(0, moduleFolders.Count),
            index =>
            {
                var local = new List<Finding>();
                CheckModule(moduleFolders[index], local);
                slots[index] = local;
            });

        foreach (var slot in slots)
        {
            findings.AddRange(slot);
        }
    }

    /// <summary>Reports the module project that names no declared module, and every folder under it that breaks the module level's closed set.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="modulesRoot">The module project holding one module.</param>
    /// <param name="modules">The declared module names.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="useCases">The declared use cases by module, aggregate and name.</param>
    /// <param name="publicUseCases">The public use cases by module, aggregate, name, identifier and kind.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="facts">The declared facts by module, aggregate, name, identifier and kind.</param>
    /// <param name="portMarks">The external-system marks each port interface carries, by file.</param>
    /// <param name="externalNames">The record name of each declared external system, by identifier.</param>
    /// <param name="aggregateMarked">The expected aggregate folder per file whose marks name an aggregate-homed aggregate, event or rule.</param>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModuleProject(ConsumerConfig config, string modulesRoot, List<string> modules, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> useCases, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> publicUseCases, IReadOnlyList<(string Module, string Container, string Folder)> homes, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> facts, IReadOnlyList<(string File, string RecordId)> portMarks, IReadOnlyDictionary<string, string> externalNames, IReadOnlyDictionary<string, string> aggregateMarked, ProjectModel model, List<Finding> findings)
    {
        if (SourceRoots.IsContractsProject(modulesRoot))
        {
            CheckContractsProject(config, modulesRoot, modules, aggregates, useCases, publicUseCases, homes, facts, findings, model);
            return;
        }

        var name = SourceRoots.ModuleNameOf(modulesRoot) ?? Path.GetFileName(modulesRoot);

        if (modules.Count > 0 && !modules.Any(declared => SameName(name, declared)))
        {
            if (IsCoveredByStructureExtension(config, modulesRoot))
            {
                CheckStructureExtensionFiles(config, modulesRoot, findings);
                return;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, modulesRoot)}' names no declared module.", modulesRoot, 1, null));
            return;
        }

        CheckModuleLevel(config, modulesRoot, name, modules, aggregates, useCases, publicUseCases, homes, facts, portMarks, externalNames, aggregateMarked, model, nestedContracts: false, findings);
    }

    /// <summary>Reports the Contracts project whose owner names no declared module, and every folder under it that breaks the Contracts closed set.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="contracts">The Contracts project holding one module's contracts.</param>
    /// <param name="modules">The declared module names.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="useCases">The declared use cases by module, aggregate and name.</param>
    /// <param name="publicUseCases">The public use cases by module, aggregate, name, identifier and kind.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="facts">The declared facts by module, aggregate, name, identifier and kind.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    private static void CheckContractsProject(ConsumerConfig config, string contracts, List<string> modules, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> useCases, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> publicUseCases, IReadOnlyList<(string Module, string Container, string Folder)> homes, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> facts, List<Finding> findings, ProjectModel model)
    {
        var owner = SourceRoots.ModuleNameOf(contracts) ?? Path.GetFileName(contracts);

        if (modules.Count > 0 && !modules.Any(declared => SameName(owner, declared)))
        {
            if (IsCoveredByStructureExtension(config, contracts))
            {
                CheckStructureExtensionFiles(config, contracts, findings);
                return;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, contracts)}' names no declared module.", contracts, 1, null));
            return;
        }

        CheckContractsLevel(config, contracts, owner, aggregates, useCases, publicUseCases, homes, facts, findings, model);
        CheckContractsPlatformReferences(config, contracts, findings);
    }

    /// <summary>Reports every folder under one module that breaks the module level's closed set.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="module">The absolute module folder.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="modules">The declared module names.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="useCases">The declared use cases by module, aggregate and name.</param>
    /// <param name="publicUseCases">The public use cases by module, aggregate, name, identifier and kind.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="facts">The declared facts by module, aggregate, name, identifier and kind.</param>
    /// <param name="portMarks">The external-system marks each port interface carries, by file.</param>
    /// <param name="externalNames">The record name of each declared external system, by identifier.</param>
    /// <param name="aggregateMarked">The expected aggregate folder per file whose marks name an aggregate-homed aggregate, event or rule.</param>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    /// <param name="nestedContracts">Whether a nested Contracts folder is allowed: only in the one-modules-project deviation.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModuleLevel(ConsumerConfig config, string module, string moduleName, List<string> modules, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> useCases, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> publicUseCases, IReadOnlyList<(string Module, string Container, string Folder)> homes, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> facts, IReadOnlyList<(string File, string RecordId)> portMarks, IReadOnlyDictionary<string, string> externalNames, IReadOnlyDictionary<string, string> aggregateMarked, ProjectModel model, bool nestedContracts, List<Finding> findings)
    {
        // Each port pairs with one adapter folder of the same name, so both folder
        // names are read before either level is checked.
        string? ports = null;
        string? infrastructure = null;

        var moduleChildren = ChildFolders(module, findings);

        foreach (var child in moduleChildren)
        {
            if (string.Equals(Path.GetFileName(child), "Ports", StringComparison.OrdinalIgnoreCase))
            {
                ports = child;
            }
            else if (string.Equals(Path.GetFileName(child), "Infrastructure", StringComparison.OrdinalIgnoreCase))
            {
                infrastructure = child;
            }
        }

        var portNames = ports is null
            ? []
            : ChildFolders(ports, findings).Select(child => Path.GetFileName(child)).ToList();
        var adapterNames = infrastructure is null
            ? []
            : ChildFolders(infrastructure, findings).Select(child => Path.GetFileName(child)).Where(name => !InfrastructureFolders.Contains(name)).ToList();

        foreach (var child in moduleChildren)
        {
            var name = Path.GetFileName(child);

            if (ModuleFolders.Contains(name))
            {
                if (string.Equals(name, "Domain", StringComparison.OrdinalIgnoreCase))
                {
                    CheckDomainLevel(config, child, moduleName, aggregates, useCases, model, aggregateMarked, findings);
                }
                else if (string.Equals(name, "Application", StringComparison.OrdinalIgnoreCase))
                {
                    CheckApplicationLevel(config, child, moduleName, aggregates, useCases, homes, findings, model);
                }
                else if (string.Equals(name, "Ports", StringComparison.OrdinalIgnoreCase))
                {
                    CheckPortsLevel(config, child, adapterNames, modules, portMarks, externalNames, findings, model);
                }
                else if (string.Equals(name, "Infrastructure", StringComparison.OrdinalIgnoreCase))
                {
                    CheckInfrastructureLevel(config, child, moduleName, aggregates, portNames, modules, homes, findings, model);
                }
                else if (string.Equals(name, "Options", StringComparison.OrdinalIgnoreCase))
                {
                    CheckModuleOptionsLevel(config, child, findings);
                }
                else if (string.Equals(name, "WebApi", StringComparison.OrdinalIgnoreCase))
                {
                    CheckWebApiLevel(config, child, moduleName, aggregates, useCases, findings, model);
                }
                else if (string.Equals(name, "ModuleApi", StringComparison.OrdinalIgnoreCase))
                {
                    CheckModuleApiLevel(config, child, moduleName, aggregates, useCases, findings, model);
                }
                else if (string.Equals(name, "Mcp", StringComparison.OrdinalIgnoreCase))
                {
                    CheckMcpLevel(config, child, moduleName, aggregates, useCases, findings, model);
                }

                continue;
            }

            if (nestedContracts && string.Equals(name, "Contracts", StringComparison.OrdinalIgnoreCase))
            {
                CheckContractsLevel(config, child, moduleName, aggregates, useCases, publicUseCases, homes, facts, findings, model);
                continue;
            }

            if (IsCoveredByStructureExtension(config, child))
            {
                CheckStructureExtensionFiles(config, child, findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no module folder.", child, 1, null));
        }

        CheckModuleRootFiles(config, module, moduleName, findings);
    }

    /// <summary>Reports an extension folder whose covering <c>structure.extensions</c> entries declare no files, and every file directly in the extension folder or one concept subfolder under it that matches no declared file glob of a covering entry: the extension admits its folder and its declared files, nothing beside them.</summary>
    /// <param name="config">The project configuration holding the declared structure extensions.</param>
    /// <param name="folder">The absolute extension folder.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStructureExtensionFiles(ConsumerConfig config, string folder, List<Finding> findings)
    {
        var relative = PathText.Relative(config.Root, folder);
        var covering = config.StructureExtensions.Where(extension => extension.CoversFolder(relative)).ToList();

        if (covering.Count == 0)
        {
            return;
        }

        if (covering.All(extension => extension.Files.Count == 0))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{relative}/' is covered by a structure extension that declares no files; declare the files it holds under 'structure.extensions'.", folder, 1, null));
            return;
        }

        var globs = string.Join(", ", covering.SelectMany(extension => extension.Files).Distinct(StringComparer.OrdinalIgnoreCase).Select(glob => "'" + glob + "'"));

        CheckStructureExtensionFolderFiles(config, folder, covering, globs, findings);

        foreach (var child in ChildFolders(folder, findings))
        {
            CheckStructureExtensionFolderFiles(config, child, covering, globs, findings);
        }
    }

    /// <summary>Reports every file directly in one extension folder or concept subfolder that matches no declared file glob of a covering <c>structure.extensions</c> entry.</summary>
    /// <param name="config">The project configuration holding the consumer root for relative paths.</param>
    /// <param name="folder">The absolute extension folder or concept subfolder under it.</param>
    /// <param name="covering">The declared structure extensions covering the extension folder.</param>
    /// <param name="globs">The declared file globs joined for the finding message.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStructureExtensionFolderFiles(ConsumerConfig config, string folder, IReadOnlyList<StructureExtensionConfig> covering, string globs, List<Finding> findings)
    {
        var relative = PathText.Relative(config.Root, folder);

        foreach (var file in ChildFiles(folder, findings))
        {
            var fileName = Path.GetFileName(file);

            if (IsProjectBuildFile(fileName) || covering.Any(extension => extension.MatchesFileName(fileName)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in extension folder '{relative}/', which holds only files matching {globs}.", file, 1, null));
        }
    }


    /// <summary>Whether a folder under a modules root is covered by a declared <c>structure.extensions</c> entry.</summary>
    /// <param name="config">The project configuration holding the declared structure extensions.</param>
    /// <param name="folder">The absolute folder path.</param>
    /// <returns>True when at least one declared extension covers the folder; otherwise false.</returns>
    private static bool IsCoveredByStructureExtension(ConsumerConfig config, string folder)
    {
        if (config.StructureExtensions.Count == 0)
        {
            return false;
        }

        var relative = PathText.Relative(config.Root, folder);

        return config.StructureExtensions.Any(extension => extension.CoversFolder(relative));
    }
}
