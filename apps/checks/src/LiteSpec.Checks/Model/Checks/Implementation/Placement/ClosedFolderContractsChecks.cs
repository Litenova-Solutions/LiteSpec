using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the Contracts projects: each module Contracts folder with one folder per declared aggregate and a Module folder for public module-level use cases, and each use case folder with its Inputs and Outputs.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Reports every folder under the module contracts that names no declared aggregate and no Module folder for public module-level use cases, every file directly beside them, every interface, every fact outside its Events folder, and every command of no public use case.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="contracts">The absolute Contracts project or Contracts folder of one module.</param>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="useCases">The declared use cases by module, aggregate and name.</param>
    /// <param name="publicUseCases">The public use cases by module, aggregate, name, identifier and kind.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="facts">The declared facts by module, aggregate, name, identifier and kind.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</follows>
    private static void CheckContractsLevel(ConsumerConfig config, string contracts, string owner, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> useCases, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> publicUseCases, IReadOnlyList<(string Module, string Container, string Folder)> homes, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> facts, List<Finding> findings, ProjectModel? model = null)
    {
        foreach (var child in ChildFolders(contracts))
        {
            var name = Path.GetFileName(child);

            if (aggregates.Any(aggregate => SameName(owner, aggregate.Module) && SameName(name, aggregate.Expected)))
            {
                CheckContractsAggregate(config, child, owner, name, aggregates, useCases, publicUseCases, facts, findings, model);
                continue;
            }

            if (string.Equals(name, "Module", StringComparison.OrdinalIgnoreCase))
            {
                CheckContractsModule(config, child, owner, publicUseCases, findings, model);
                continue;
            }

            if (string.Equals(name, "Events", StringComparison.OrdinalIgnoreCase))
            {
                CheckContractsModuleEvents(config, child, owner, findings, model);
                continue;
            }

            if (IsDeclaredReadModelFolder(owner, name, homes))
            {
                CheckContractsReadModel(config, child, name, findings);
                continue;
            }

            if (IsConceptFolder(name) && ChildFiles(child).All(file =>
                !file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                || CommandSuffixes.Any(suffix => Path.GetFileName(file).EndsWith(suffix, StringComparison.Ordinal))
                || QuerySuffixes.Any(suffix => Path.GetFileName(file).EndsWith(suffix, StringComparison.Ordinal))))
            {
                continue;
            }

            if (publicUseCases.Any(useCase => SameName(owner, useCase.Module) && useCase.Aggregate is null && SameName(name, useCase.Name)))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names the module-level use case '{name}', which sits in 'Module/{Naming.Pascal(name)}/'.", child, 1, null));
                continue;
            }

            var singular = aggregates.FirstOrDefault(aggregate => SameName(owner, aggregate.Module) && SameAggregate(name, aggregate.Aggregate));

            if (singular.Module is not null)
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no declared aggregate; the aggregate folder is '{singular.Expected}/'.", child, 1, null));
                continue;
            }

            var flat = useCases.FirstOrDefault(useCase => SameName(owner, useCase.Module) && SameName(name, useCase.Name));

            if (flat.Module is not null)
            {
                if (flat.Aggregate is not null
                    && publicUseCases.Any(useCase => SameName(owner, useCase.Module) && SameName(name, useCase.Name)))
                {
                    var expected = ExpectedOf(aggregates, owner, flat.Aggregate);
                    findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names the public use case '{flat.Name}', which sits in its aggregate folder '{expected}/'.", child, 1, null));
                    continue;
                }

                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names '{flat.Name}', which is no public use case; only public use cases sit in Contracts.", child, 1, null));
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no declared aggregate and no Module/ folder of module '{owner}'.", child, 1, null));
        }

        foreach (var file in ChildFiles(contracts))
        {
            var fileName = Path.GetFileName(file);
            var checkedName = CheckedFileName(fileName);

            // The Contracts project file and module constant tables live at the project root.
            if (IsProjectBuildFile(fileName)
                || string.Equals(checkedName, owner + "Permissions.cs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(checkedName, owner + "RefusalCodes.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Contracts/, which holds only project files, '{owner}Permissions.cs', '{owner}RefusalCodes.cs', 'Events/' and one folder per aggregate.", file, 1, null));
        }

        CheckContractsTypes(config, contracts, owner, aggregates, publicUseCases, homes, findings, model);
    }

    /// <summary>Whether a folder directly under Contracts names a declared read model of the module.</summary>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="name">The folder name directly under Contracts.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <returns>True when the folder names a declared read model of the module; otherwise false.</returns>
    private static bool IsDeclaredReadModelFolder(string owner, string name, IReadOnlyList<(string Module, string Container, string Folder)> homes) =>
        homes.Any(home => SameName(owner, home.Module)
            && string.Equals(home.Container, "ReadModels", StringComparison.OrdinalIgnoreCase)
            && SameName(name, home.Folder));

    /// <summary>Reports subfolders and unexpected files under one Contracts read-model folder, which holds the read-model document and its cross-module reader interface only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="readModel">The absolute plural read-model folder under Contracts.</param>
    /// <param name="plural">The plural read-model folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckContractsReadModel(ConsumerConfig config, string readModel, string plural, List<Finding> findings)
    {
        foreach (var child in ChildFolders(readModel))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in read model '{plural}', which holds files only.", child, 1, null));
        }

        var singular = SingularOf(plural);

        foreach (var file in ChildFiles(readModel))
        {
            var fileName = Path.GetFileName(file);

            if (IsContractsReadModelFile(fileName, singular))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in read model '{plural}', which holds only '{singular}.generated.cs' and 'I{singular}Reader.generated.cs'.", file, 1, null));
        }
    }

    /// <summary>Whether a file name is an admitted read-model document, key, or reader interface file in a Contracts read-model folder.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="singular">The singular PascalCase read-model name.</param>
    /// <returns>True when the file name is allowed in the Contracts read-model folder; otherwise false.</returns>
    private static bool IsContractsReadModelFile(string fileName, string singular) =>
        string.Equals(fileName, singular + ".cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, singular + ".generated.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, singular + "ReadModel.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, singular + "ReadModel.generated.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, singular + "Key.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, singular + "Key.generated.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, singular + "ReadModelKey.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, singular + "ReadModelKey.generated.cs", StringComparison.OrdinalIgnoreCase)
        || IsContractsReadModelReaderFile(fileName, singular);

    /// <summary>Whether a file name is the cross-module reader interface of one Contracts read-model folder.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="singular">The singular PascalCase read-model name.</param>
    /// <returns>True when the file name is the read-model reader interface; otherwise false.</returns>
    private static bool IsContractsReadModelReaderFile(string fileName, string singular) =>
        string.Equals(fileName, "I" + singular + "Reader.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, "I" + singular + "Reader.generated.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, "I" + singular + "ReadModelReader.cs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, "I" + singular + "ReadModelReader.generated.cs", StringComparison.OrdinalIgnoreCase);

    /// <summary>Reports every folder under one Contracts aggregate folder that names no public use case of that aggregate and no Events folder, every fact or message directly beside them, and every declared fact with no event file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="aggregate">The absolute aggregate folder under Contracts.</param>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="name">The aggregate folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="useCases">The declared use cases by module, aggregate and name.</param>
    /// <param name="publicUseCases">The public use cases by module, aggregate, name, identifier and kind.</param>
    /// <param name="facts">The declared facts by module, aggregate, name, identifier and kind.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</follows>
    private static void CheckContractsAggregate(ConsumerConfig config, string aggregate, string owner, string name, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> useCases, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> publicUseCases, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> facts, List<Finding> findings, ProjectModel? model = null)
    {
        var owned = publicUseCases
            .Where(useCase => SameName(owner, useCase.Module)
                && useCase.Aggregate is not null
                && SameName(name, ExpectedOf(aggregates, owner, useCase.Aggregate)))
            .ToList();
        var children = ChildFolders(aggregate);

        foreach (var child in children)
        {
            var childName = Path.GetFileName(child);

            if (string.Equals(childName, "Events", StringComparison.OrdinalIgnoreCase))
            {
                CheckContractsEvents(config, child, owner, name, aggregates, facts, findings, model);
                continue;
            }

            if (string.Equals(childName, "Identifiers", StringComparison.OrdinalIgnoreCase))
            {
                CheckContractsIdentifiers(config, child, name, findings);
                continue;
            }

            if (string.Equals(childName, "States", StringComparison.OrdinalIgnoreCase))
            {
                CheckContractsStates(config, child, name, findings);
                continue;
            }

            if (childName.StartsWith("On", StringComparison.Ordinal) && childName.Length > 2 && char.IsUpper(childName[2]))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' uses the retired 'On<Event>/' shape; published module events sit in '{name}/Events/'.", child, 1, null));
                continue;
            }

            var elsewhere = facts.FirstOrDefault(candidate =>
                SameName(owner, candidate.Module)
                && candidate.Aggregate is not null
                && !SameAggregate(name, candidate.Aggregate)
                && string.Equals(childName, OnFolderOf(candidate.Name), StringComparison.OrdinalIgnoreCase));

            if (elsewhere.Id is not null)
            {
                var home = ExpectedOf(aggregates, owner, elsewhere.Aggregate!);
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' holds the fact '{elsewhere.Id}'; it belongs in '{home}/Events/'.", child, 1, elsewhere.Id));
                continue;
            }

            if (owned.Any(useCase => SameName(childName, useCase.Name)))
            {
                CheckContractsUseCaseFolder(config, child, findings, model);
                continue;
            }

            var level = publicUseCases.FirstOrDefault(useCase =>
                SameName(owner, useCase.Module) && useCase.Aggregate is null && SameName(childName, useCase.Name));

            if (level.Id is not null)
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names the module-level use case '{level.Name}', which sits in 'Module/{Naming.Pascal(level.Name)}/'.", child, 1, null));
                continue;
            }

            var flat = useCases.FirstOrDefault(useCase =>
                SameName(owner, useCase.Module)
                && useCase.Aggregate is not null
                && SameName(name, ExpectedOf(aggregates, owner, useCase.Aggregate))
                && SameName(childName, useCase.Name));

            if (flat.Module is not null)
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names '{flat.Name}', which is no public use case; only public use cases sit in Contracts.", child, 1, null));
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no public use case, Events/ or Identifiers/ folder of aggregate '{name}'.", child, 1, null));
        }

        foreach (var file in ChildFiles(aggregate))
        {
            var fileName = Path.GetFileName(file);
            var factSuffix = FactSuffixes.FirstOrDefault(candidate => fileName.EndsWith(candidate, StringComparison.Ordinal));

            if (factSuffix is not null)
            {
                var factKind = factSuffix.StartsWith("Module", StringComparison.Ordinal) ? "module" : "integration";
                var factPrefix = fileName[..^factSuffix.Length];
                var factMatch = facts.FirstOrDefault(fact =>
                    SameName(owner, fact.Module)
                    && fact.Kind == factKind
                    && SameName(factPrefix, fact.Name));
                var expected = factMatch.Id is not null && factMatch.Aggregate is not null
                    ? ExpectedOf(aggregates, owner, factMatch.Aggregate)
                    : name;

                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds a fact outside its Events folder; it belongs in '{expected}/Events/'.", file, 1, null));
                continue;
            }

            if (fileName.EndsWith("Id.cs", StringComparison.Ordinal)
                || IsContractsAggregateTypedIdFile(fileName, name))
            {
                continue;
            }

            var querySuffix = QuerySuffixes.FirstOrDefault(candidate => fileName.EndsWith(candidate, StringComparison.Ordinal));
            var commandSuffix = querySuffix is null
                ? CommandSuffixes.FirstOrDefault(candidate => fileName.EndsWith(candidate, StringComparison.Ordinal))
                : null;

            if (querySuffix is null && commandSuffix is null)
            {
                if (fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in '{name}/', which holds only '{SingularOf(name)}Id.cs' typed identifier files beside its use case, 'Events/', 'Identifiers/' and 'States/' folders.", file, 1, null));
                }

                continue;
            }

            var kind = querySuffix is not null ? "query" : "command";
            var prefix = fileName[..^(querySuffix ?? commandSuffix!).Length];
            var match = owned.FirstOrDefault(useCase => useCase.Kind == kind && SameName(prefix, useCase.Name));

            if (match.Id is not null)
            {
                continue;
            }

            var shape = kind == "query" ? "a query message" : "a command message";
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds {shape} of no declared public use case.", file, 1, null));
        }

        CheckContractsMissingEvents(config, aggregate, owner, name, aggregates, facts, findings);
    }

    /// <summary>Reports subfolders and non-event files under module-level <c>Contracts/Events/</c>.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="events">The absolute Events folder directly under Contracts.</param>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckContractsModuleEvents(ConsumerConfig config, string events, string owner, List<Finding> findings, ProjectModel? model = null)
    {
        foreach (var child in ChildFolders(events))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Events/', which holds flat module and integration event files only.", child, 1, null));
        }

        foreach (var file in ChildFiles(events))
        {
            var fileName = CheckedFileName(Path.GetFileName(file));
            if (!fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!FactSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{owner}.Contracts/Events/', which holds only '*ModuleEvent.cs' and '*IntegrationEvent.cs' files.", file, 1, null));
            }
        }
    }

    /// <summary>Whether a file directly in one Contracts aggregate folder is the typed identifier file of that aggregate: the singular root with Id, generated or hand-written.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="aggregateFolder">The aggregate folder name as written on disk.</param>
    /// <returns>True when the file is the aggregate typed identifier file; otherwise false.</returns>
    private static bool IsContractsAggregateTypedIdFile(string fileName, string aggregateFolder)
    {
        var root = SingularOf(aggregateFolder);
        return string.Equals(fileName, root + "Id.cs", StringComparison.OrdinalIgnoreCase)
            || string.Equals(fileName, root + "Id.generated.cs", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The retired On fact folder a declared fact took under its Contracts aggregate folder: On with the PascalCase record name, kept only to name the Events home that replaces it.</summary>
    /// <param name="name">The fact name segment of its identifier, such as session-ended.</param>
    /// <returns>The folder name, such as OnSessionEnded.</returns>
    private static string OnFolderOf(string name) => "On" + Naming.Pascal(name);

    /// <summary>Allowed subfolders of one Contracts use case folder: its message sub-types and its result sub-types.</summary>
    static readonly HashSet<string> ContractsUseCaseParts = new(StringComparer.OrdinalIgnoreCase)
    {
        "Inputs", "Outputs",
    };

    /// <summary>Reports every folder under one Contracts Module folder that names no public module-level use case, and every file directly beside them.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="module">The absolute Module folder under Contracts.</param>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="publicUseCases">The public use cases by module, aggregate, name, identifier and kind.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</follows>
    private static void CheckContractsModule(ConsumerConfig config, string module, string owner, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> publicUseCases, List<Finding> findings, ProjectModel? model = null)
    {
        foreach (var child in ChildFolders(module))
        {
            var name = Path.GetFileName(child);

            if (publicUseCases.Any(useCase => SameName(owner, useCase.Module) && useCase.Aggregate is null && SameName(name, useCase.Name)))
            {
                CheckContractsUseCaseFolder(config, child, findings, model);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no public module-level use case of module '{owner}'; module-level contracts sit in 'Module/<UseCase>/' with 'Inputs/' and 'Outputs/'.", child, 1, null));
        }

        foreach (var file in ChildFiles(module))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in 'Module/', which holds only one folder per module-level use case.", file, 1, null));
        }
    }

    /// <summary>Reports every event file under one Contracts Events folder that names no declared fact, every subfolder under it, every message file under it, and every nested type in an event or payload file. The Events folder holds flat module and integration event files and their standalone payload files only, each payload record as its own top-level file beside its event.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute Events folder under a Contracts aggregate.</param>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="aggregate">The aggregate folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="facts">The declared facts by module, aggregate, name, identifier and kind.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</follows>
    private static void CheckContractsEvents(ConsumerConfig config, string folder, string owner, string aggregate, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> facts, List<Finding> findings, ProjectModel? model = null)
    {
        foreach (var child in ChildFolders(folder))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in '{aggregate}/Events/', which holds flat '<Root><Fact>ModuleEvent.cs' files and their standalone payload files only.", child, 1, null));
        }

        foreach (var file in ChildFiles(folder))
        {
            foreach (var nested in ContractsNestedTypesOf(file, model))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into a standalone top-level file in '{aggregate}/Events/' under its event name.", file, 1, null));
            }

            var rawName = Path.GetFileName(file);
            var fileName = rawName.EndsWith(".generated.cs", StringComparison.Ordinal)
                ? rawName[..^".generated.cs".Length] + ".cs"
                : rawName;
            var suffix = FactSuffixes.FirstOrDefault(candidate => fileName.EndsWith(candidate, StringComparison.Ordinal));

            if (suffix is null)
            {
                if (IsContractsEventPayloadFile(fileName, rawName, owner, aggregate, aggregates, facts, config, file, findings))
                {
                    continue;
                }

                if (CommandSuffixes.Any(candidate => fileName.EndsWith(candidate, StringComparison.Ordinal))
                    || QuerySuffixes.Any(candidate => fileName.EndsWith(candidate, StringComparison.Ordinal)))
                {
                    findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds a command of no public use case; only public use cases sit in Contracts.", file, 1, null));
                    continue;
                }

                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{aggregate}/Events/', which holds only '<Root><Fact>ModuleEvent.cs' and '<Root><Fact>IntegrationEvent.cs' files and their standalone payload files '<Event><Part>.generated.cs' and '<Event><Part>.cs'.", file, 1, null));
                continue;
            }

            var kind = suffix.StartsWith("Module", StringComparison.Ordinal) ? "module" : "integration";
            var prefix = fileName[..^suffix.Length];
            var match = facts.FirstOrDefault(candidate =>
                SameName(owner, candidate.Module)
                && candidate.Kind == kind
                && SameName(prefix, candidate.Name));

            if (match.Id is null)
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds a {kind} event naming no declared {kind} event of module '{owner}'.", file, 1, null));
                continue;
            }

            if (match.Aggregate is not null && !SameAggregate(aggregate, match.Aggregate))
            {
                var home = ExpectedOf(aggregates, owner, match.Aggregate);
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds the fact '{match.Id}'; it belongs in '{home}/Events/'.", file, 1, match.Id));
            }
        }
    }

    /// <summary>Whether a file in one Contracts Events folder is a standalone payload file of a declared event of the folder aggregate: a generated or hand-written file whose stem names a declared event and a part beyond the event name. A payload of a fact of another aggregate reports from its own home.</summary>
    /// <param name="fileName">The checked file name, with any generated segment removed.</param>
    /// <param name="rawName">The file name as written on disk.</param>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="aggregate">The aggregate folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="facts">The declared facts by module, aggregate, name, identifier and kind.</param>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="file">The absolute file under the Events folder.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <returns>True when the file is a standalone payload file of a declared event; otherwise false.</returns>
    private static bool IsContractsEventPayloadFile(string fileName, string rawName, string owner, string aggregate, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> facts, ConsumerConfig config, string file, List<Finding> findings)
    {
        if (!rawName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            || !fileName.EndsWith(".cs", StringComparison.Ordinal))
        {
            return false;
        }

        var stem = fileName[..^".cs".Length];

        foreach (var factSuffix in FactSuffixes)
        {
            var stemSuffix = factSuffix[..^".cs".Length];
            var index = stem.IndexOf(stemSuffix, StringComparison.Ordinal);

            if (index <= 0 || index + stemSuffix.Length >= stem.Length)
            {
                continue;
            }

            var kind = factSuffix.StartsWith("Module", StringComparison.Ordinal) ? "module" : "integration";
            var prefix = stem[..index];
            var match = facts.FirstOrDefault(candidate =>
                SameName(owner, candidate.Module)
                && candidate.Kind == kind
                && SameName(prefix, candidate.Name));

            if (match.Id is null)
            {
                continue;
            }

            if (match.Aggregate is not null && !SameAggregate(aggregate, match.Aggregate))
            {
                var home = ExpectedOf(aggregates, owner, match.Aggregate);
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds a payload of the fact '{match.Id}'; it belongs in '{home}/Events/'.", file, 1, match.Id));
            }

            return true;
        }

        return false;
    }

    /// <summary>Reports every declared fact of one Contracts aggregate with no event file under its Events folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="aggregate">The absolute aggregate folder under Contracts.</param>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="name">The aggregate folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="facts">The declared facts by module, aggregate, name, identifier and kind.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckContractsMissingEvents(ConsumerConfig config, string aggregate, string owner, string name, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> facts, List<Finding> findings)
    {
        var events = Path.Combine(aggregate, "Events");
        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(events))
        {
            foreach (var file in ChildFiles(events))
            {
                var rawName = Path.GetFileName(file);
                var fileName = rawName.EndsWith(".generated.cs", StringComparison.Ordinal)
                    ? rawName[..^".generated.cs".Length] + ".cs"
                    : rawName;
                var suffix = FactSuffixes.FirstOrDefault(candidate => fileName.EndsWith(candidate, StringComparison.Ordinal));

                if (suffix is not null)
                {
                    present.Add(fileName[..^suffix.Length]);
                }
            }
        }

        foreach (var fact in facts
            .Where(fact => SameName(owner, fact.Module)
                && fact.Aggregate is not null
                && SameAggregate(name, fact.Aggregate))
            .OrderBy(fact => fact.Id, StringComparer.Ordinal))
        {
            if (!present.Any(prefix => SameName(prefix, fact.Name)))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, aggregate)}' holds no event file for declared {fact.Kind} event '{fact.Id}' in 'Events/'.", aggregate, 1, fact.Id));
            }
        }
    }

    /// <summary>Reports every subfolder and every non-identifier file under one Contracts aggregate Identifiers folder: Identifiers holds typed identifier files only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="identifiers">The absolute Identifiers folder under the aggregate in Contracts.</param>
    /// <param name="aggregateName">The aggregate folder name in Contracts.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</follows>
    private static void CheckContractsIdentifiers(ConsumerConfig config, string identifiers, string aggregateName, List<Finding> findings)
    {
        foreach (var child in ChildFolders(identifiers))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in '{aggregateName}/Identifiers/', which holds typed identifier files only.", child, 1, null));
        }

        foreach (var file in ChildFiles(identifiers))
        {
            var fileName = Path.GetFileName(file);
            if (fileName.EndsWith("Id.cs", StringComparison.Ordinal)
                || fileName.EndsWith("Id.generated.cs", StringComparison.Ordinal))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{aggregateName}/Identifiers/', which holds typed identifier files ('*Id.cs') only.", file, 1, null));
        }
    }

    /// <summary>Reports every subfolder and every non-state file under one Contracts aggregate States folder: States holds aggregate state files only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="states">The absolute States folder under the aggregate in Contracts.</param>
    /// <param name="aggregateName">The aggregate folder name in Contracts.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</follows>
    private static void CheckContractsStates(ConsumerConfig config, string states, string aggregateName, List<Finding> findings)
    {
        foreach (var child in ChildFolders(states))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in '{aggregateName}/States/', which holds aggregate state files only.", child, 1, null));
        }

        foreach (var file in ChildFiles(states))
        {
            var fileName = Path.GetFileName(file);
            if (fileName.EndsWith("State.cs", StringComparison.Ordinal)
                || fileName.EndsWith("State.generated.cs", StringComparison.Ordinal))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{aggregateName}/States/', which holds aggregate state files ('*State.cs') only.", file, 1, null));
        }
    }

    /// <summary>Reports every subfolder under one Contracts use case folder outside Inputs and Outputs, each message file directly beside them, each handler beside the published messages, and each nested record inside its messages and results. Inputs holds command and query messages, Outputs holds command and query results, and each exists only when it holds a part.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute use case folder under Contracts.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</follows>
    private static void CheckContractsUseCaseFolder(ConsumerConfig config, string folder, List<Finding> findings, ProjectModel? model = null)
    {
        var name = Path.GetFileName(folder);

        foreach (var child in ChildFolders(folder))
        {
            var part = Path.GetFileName(child);

            if (!ContractsUseCaseParts.Contains(part))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in use case '{name}', which holds only 'Inputs/' and 'Outputs/'.", child, 1, null));
                continue;
            }

            CheckContractsUseCasePart(config, child, name, findings);
        }

        foreach (var file in ChildFiles(folder))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith("Handler.cs", StringComparison.Ordinal)
                || fileName.EndsWith("Validator.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in Contracts, which publishes data only.", file, 1, null));
                continue;
            }

            if (CommandSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal))
                || QuerySuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds a message outside 'Inputs/' or 'Outputs/'; it belongs in '{name}/Inputs/' or '{name}/Outputs/'.", file, 1, null));
                continue;
            }

            if (fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in use case '{name}', which holds only 'Inputs/' and 'Outputs/'.", file, 1, null));
                continue;
            }

            foreach (var nested in ContractsNestedTypesOf(file, model))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every file under one Contracts use case part folder outside its message shape: Inputs holds command and query messages, Outputs holds command and query results.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute Inputs or Outputs folder under a Contracts use case.</param>
    /// <param name="useCase">The use case folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckContractsUseCasePart(ConsumerConfig config, string folder, string useCase, List<Finding> findings)
    {
        foreach (var child in ChildFolders(folder))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in use case part '{useCase}/{Path.GetFileName(folder)}/', which holds files only.", child, 1, null));
        }

        var isInputs = string.Equals(Path.GetFileName(folder), "Inputs", StringComparison.OrdinalIgnoreCase);

        foreach (var file in ChildFiles(folder))
        {
            var fileName = Path.GetFileName(file);

            if (isInputs)
            {
                var opensMessage = fileName.StartsWith(useCase + "Command", StringComparison.Ordinal)
                    || fileName.StartsWith(useCase + "Query", StringComparison.Ordinal);

                if (!opensMessage || fileName.EndsWith("Result.cs", StringComparison.Ordinal))
                {
                    findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{useCase}/Inputs/', which holds only '<UseCase>Command.cs' and '<UseCase>Query.cs' with their parts.", file, 1, null));
                }
            }
            else if (!fileName.StartsWith(useCase + "CommandResult", StringComparison.Ordinal)
                && !fileName.StartsWith(useCase + "QueryResult", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{useCase}/Outputs/', which holds only '<UseCase>CommandResult.cs' and '<UseCase>QueryResult.cs' with their parts.", file, 1, null));
            }
        }
    }

    /// <summary>The nested type names one C# file declares inside another type: each record a Contracts message or event file nests instead of placing in its part folder.</summary>
    /// <param name="file">The absolute C# file to read.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>Each nested type name in file order; a file that cannot be read reads as empty.</returns>
    private static List<string> ContractsNestedTypesOf(string file, ProjectModel? model = null)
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

    /// <summary>Reports every interface and every command file under the module contracts that is no public command's message in its use case folder, which publish data only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="contracts">The absolute Contracts project or Contracts folder of one module.</param>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="publicUseCases">The public use cases by module, aggregate, name, identifier and kind.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <follows>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</follows>
    private static void CheckContractsTypes(ConsumerConfig config, string contracts, string owner, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> publicUseCases, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings, ProjectModel? model = null)
    {
        List<string> files;

        try
        {
            if (!Directory.Exists(contracts))
            {
                return;
            }

            files = CsFilesUnder(model, contracts)
                .Where(file => !PathText.Relative(contracts, file).Split('/').Any(segment => SourceTree.SkippedFolders.Contains(segment)))
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);

            if (CommandSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal))
                && ContractsCommandFinding(config, contracts, file, fileName, owner, aggregates, publicUseCases) is { } message)
            {
                findings.Add(new Finding("code-placement-drift", message, file, 1, null));
            }

            if (ContractsAssemblyAttributeOf(file, model) is { } attribute)
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' carries an assembly attribute; it is declared once as '<AssemblyAttribute>' in the Contracts project file.", attribute.File, attribute.Line, null));
            }

            var segments = PathText.Relative(contracts, file).Split('/');
            var isReadModelReader = segments.Length == 2
                && IsDeclaredReadModelFolder(owner, segments[0], homes)
                && IsContractsReadModelReaderFile(fileName, SingularOf(segments[0]));

            if (!isReadModelReader)
            {
                foreach (var face in InterfacesOf(file, model))
                {
                    findings.Add(new Finding("code-placement-drift", $"Interface '{face.Name}' sits in Contracts, which publishes data only.", face.File, face.Line, null));
                }
            }
        }
    }

    /// <summary>One assembly attribute a Contracts C# file smuggles: its file and line, when the file states an assembly-level attribute instead of the project file.</summary>
    /// <param name="File">The file carrying the assembly attribute.</param>
    /// <param name="Line">The 1-based line of the assembly attribute.</param>
    sealed record ContractsAssemblyAttribute(string File, int Line);

    /// <summary>The first assembly attribute one C# file states, or null when it states none: Contracts keep no .cs file at their root and no assembly attribute in an identifier or query file.</summary>
    /// <param name="file">The absolute C# file to read.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>The assembly attribute location, or null.</returns>
    private static ContractsAssemblyAttribute? ContractsAssemblyAttributeOf(string file, ProjectModel? model = null)
    {
        SyntaxTree tree;

        try
        {
            if (!File.Exists(file))
            {
                return null;
            }

            tree = TreeOf(model, file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        foreach (var attribute in tree.GetRoot().DescendantNodes().OfType<AttributeListSyntax>())
        {
            if (attribute.Target?.Identifier.ValueText == "assembly")
            {
                var line = tree.GetLineSpan(attribute.Span).StartLinePosition.Line + 1;
                return new ContractsAssemblyAttribute(file, line);
            }
        }

        return null;
    }

    /// <summary>The finding message for a command file under the module contracts, or null when the file is its public command's message in its use case folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="contracts">The absolute Contracts project or Contracts folder of one module.</param>
    /// <param name="file">The absolute command file under Contracts.</param>
    /// <param name="fileName">The file name.</param>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="publicUseCases">The public use cases by module, aggregate, name, identifier and kind.</param>
    /// <returns>The finding message, or null when the file is allowed or the folder checks own it.</returns>
    private static string? ContractsCommandFinding(ConsumerConfig config, string contracts, string file, string fileName, string owner, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> publicUseCases)
    {
        var segments = PathText.Relative(contracts, file).Split('/');
        var suffix = CommandSuffixes.FirstOrDefault(candidate => fileName.EndsWith(candidate, StringComparison.Ordinal));

        if (suffix is null)
        {
            return null;
        }

        var prefix = fileName[..^suffix.Length];
        var relative = PathText.Relative(config.Root, file);

        // The folder checks own a file directly in Contracts/, a file directly in an
        // aggregate folder, a file at a use case root, a file in Events/, and a file
        // nested past Inputs/ or Outputs/, so those stay silent here.
        if (segments.Length == 1)
        {
            return null;
        }

        if (segments.Length == 2
            && (aggregates.Any(aggregate => SameName(owner, aggregate.Module) && SameName(segments[0], aggregate.Expected))
                || string.Equals(segments[0], "Module", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        if (segments.Length == 3)
        {
            return null;
        }

        if (segments.Length > 4)
        {
            return null;
        }

        var isModule = string.Equals(segments[0], "Module", StringComparison.OrdinalIgnoreCase);
        var home = isModule
            ? PublicCommandHome(publicUseCases, owner, aggregate: null, segments[1])
            : PublicCommandHome(publicUseCases, owner, segments[0], segments[1], aggregates);

        if (home is not null && SameName(prefix, home.Value.Name))
        {
            return null;
        }

        var named = publicUseCases.FirstOrDefault(useCase =>
            useCase.Kind == "command"
            && SameName(owner, useCase.Module)
            && SameName(prefix, useCase.Name));

        if (named.Id is not null)
        {
            var part = suffix.Equals("CommandResult.cs", StringComparison.Ordinal) ? "Outputs" : "Inputs";
            var expected = named.Aggregate is null
                ? $"{PathText.Relative(config.Root, contracts)}/Module/{Naming.Pascal(named.Name)}/{part}"
                : $"{PathText.Relative(config.Root, contracts)}/{ExpectedOf(aggregates, owner, named.Aggregate)}/{Naming.Pascal(named.Name)}/{part}";

            return $"File '{relative}' holds the message of public command '{named.Id}'; it belongs in '{expected}/'.";
        }

        return $"File '{relative}' holds a command of no public use case; only public use cases sit in Contracts.";
    }

    /// <summary>The public command whose use case folder the segments name, or null when they name none.</summary>
    /// <param name="publicUseCases">The public use cases by module, aggregate, name, identifier and kind.</param>
    /// <param name="owner">The owner module folder name as written on disk.</param>
    /// <param name="aggregate">The aggregate folder holding the use case folder, or null for a module-level folder.</param>
    /// <param name="folder">The use case folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder; read only for an aggregate folder.</param>
    /// <returns>The public command the folders name, or null.</returns>
    private static (string Module, string? Aggregate, string Name, string Id, string Kind)? PublicCommandHome(
        IReadOnlyList<(string Module, string? Aggregate, string Name, string Id, string Kind)> publicUseCases,
        string owner,
        string? aggregate,
        string folder,
        IReadOnlyList<(string Module, string Aggregate, string Expected)>? aggregates = null)
    {
        foreach (var useCase in publicUseCases)
        {
            if (useCase.Kind != "command"
                || !SameName(owner, useCase.Module)
                || !SameName(folder, useCase.Name))
            {
                continue;
            }

            if (aggregate is null && useCase.Aggregate is null)
            {
                return useCase;
            }

            if (aggregate is not null
                && useCase.Aggregate is not null
                && aggregates is not null
                && SameName(aggregate, ExpectedOf(aggregates, owner, useCase.Aggregate)))
            {
                return useCase;
            }
        }

        return null;
    }

    /// <summary>One interface a C# file declares: its name, file and line.</summary>
    /// <param name="Name">The simple interface name as declared.</param>
    /// <param name="File">The file declaring the interface.</param>
    /// <param name="Line">The 1-based line of the interface name.</param>
    sealed record ContractsInterface(string Name, string File, int Line);

    /// <summary>The interfaces one C# file declares, in file order.</summary>
    /// <param name="file">The absolute C# file to read.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>Each declared interface in file order; a file that cannot be read reads as empty.</returns>
    private static List<ContractsInterface> InterfacesOf(string file, ProjectModel? model = null)
    {
        var faces = new List<ContractsInterface>();
        SyntaxTree tree;

        try
        {
            if (!File.Exists(file))
            {
                return faces;
            }

            tree = TreeOf(model, file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return faces;
        }

        foreach (var declared in tree.GetRoot().DescendantNodes().OfType<InterfaceDeclarationSyntax>())
        {
            // A C# 14 extension block is a type declaration with no name, so it names no type.
            if (declared.Identifier.IsMissing || declared.Identifier.Span.Length == 0)
            {
                continue;
            }

            var line = tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
            faces.Add(new ContractsInterface(declared.Identifier.ValueText, file, line));
        }

        return faces;
    }
}
