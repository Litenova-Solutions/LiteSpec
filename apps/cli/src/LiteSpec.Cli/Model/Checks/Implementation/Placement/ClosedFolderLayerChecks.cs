using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the layer folders: the fixed Application folder set with its use case, reaction and job homes, each WebApi and Mcp folder with its aggregate and use case folders, and each use case folder with its layer files.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Reports every folder directly under a module Application folder outside its fixed closed set, and every file directly beside them.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="application">The absolute Application folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="declared">The declared use cases by module, aggregate and name.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckApplicationLevel(ConsumerConfig config, string application, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> declared, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        foreach (var child in ChildFolders(application))
        {
            var name = Path.GetFileName(child);

            if (ApplicationFolders.Contains(name))
            {
                if (string.Equals(name, "UseCases", StringComparison.OrdinalIgnoreCase))
                {
                    CheckUseCasesLevel(config, child, moduleName, aggregates, declared, findings);
                }
                else if (string.Equals(name, "Reactions", StringComparison.OrdinalIgnoreCase))
                {
                    CheckReactionsLevel(config, child, moduleName, homes, findings);
                }
                else if (string.Equals(name, "Jobs", StringComparison.OrdinalIgnoreCase))
                {
                    CheckJobsLevel(config, child, moduleName, homes, findings);
                }
                else if (string.Equals(name, "Processes", StringComparison.OrdinalIgnoreCase))
                {
                    CheckProcessesLevel(config, child, moduleName, homes, findings);
                }
                else if (string.Equals(name, "Settings", StringComparison.OrdinalIgnoreCase))
                {
                    CheckSettingsLevel(config, child, moduleName, findings);
                }
                else if (string.Equals(name, "Startup", StringComparison.OrdinalIgnoreCase))
                {
                    CheckStartupLevel(config, child, findings);
                }

                continue;
            }

            if (aggregates.Any(aggregate => SameAggregate(name, aggregate.Aggregate)))
            {
                var foreign = aggregates.FirstOrDefault(aggregate => !SameName(moduleName, aggregate.Module) && SameAggregate(name, aggregate.Aggregate));

                if (foreign.Module is not null)
                {
                    findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names the aggregate '{foreign.Aggregate}' of module '{foreign.Module}'; Application/ holds only UseCases/, Reactions/, Jobs/, Processes/, Settings/ and Startup/.", child, 1, null));
                }
                else
                {
                    findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits directly in Application/, which holds only UseCases/, Reactions/, Jobs/, Processes/, Settings/ and Startup/; use cases sit in 'UseCases/'.", child, 1, null));
                }

                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits directly in Application/, which holds only UseCases/, Reactions/, Jobs/, Processes/, Settings/ and Startup/.", child, 1, null));
        }

        foreach (var file in ChildFiles(application))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Application/, which holds only UseCases/, Reactions/, Jobs/, Processes/, Settings/ and Startup/.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under a module Application UseCases folder that names no declared aggregate or module-level use case of the module, and every file directly beside them.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCases">The absolute UseCases folder under Application of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="declared">The declared use cases by module, aggregate and name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckUseCasesLevel(ConsumerConfig config, string useCases, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> declared, List<Finding> findings)
    {
        var owned = declared
            .Where(useCase => SameName(moduleName, useCase.Module))
            .ToList();

        foreach (var child in ChildFolders(useCases))
        {
            var name = Path.GetFileName(child);

            if (owned.Any(useCase => useCase.Aggregate is null && SameName(name, useCase.Name)))
            {
                CheckApplicationUseCaseFolder(config, child, findings);
                continue;
            }

            var under = owned
                .Where(useCase => useCase.Aggregate is not null && SameName(name, ExpectedOf(aggregates, moduleName, useCase.Aggregate)))
                .Select(useCase => useCase.Name)
                .ToList();

            if (under.Count > 0)
            {
                CheckAggregateUseCaseLevel(config, child, name, under, "Application", findings);
                continue;
            }

            var flat = owned.FirstOrDefault(useCase => useCase.Aggregate is not null && SameName(name, useCase.Name));

            if (flat.Name is not null)
            {
                var expected = ExpectedOf(aggregates, moduleName, flat.Aggregate!);
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names the use case '{flat.Name}', which sits in its aggregate folder 'UseCases/{expected}/'.", child, 1, null));
                continue;
            }

            var known = false;

            foreach (var aggregate in aggregates)
            {
                if (!SameName(moduleName, aggregate.Module) || !SameAggregate(name, aggregate.Aggregate))
                {
                    continue;
                }

                known = true;

                if (SameName(name, aggregate.Expected))
                {
                    findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no use case of aggregate '{name}'; UseCases/{name}/ holds only one folder per use case.", child, 1, null));
                }
                else
                {
                    findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no declared aggregate; the aggregate folder is 'UseCases/{aggregate.Expected}/'.", child, 1, null));
                }

                break;
            }

            if (!known)
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no declared aggregate or module-level use case of module '{moduleName}'.", child, 1, null));
            }
        }

        foreach (var file in ChildFiles(useCases))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in UseCases/, which holds only one folder per aggregate and module-level use case.", file, 1, null));
        }
    }

    /// <summary>Reports every On fact folder under a module Application Reactions folder that the module declares no reaction for, every file directly beside them, and every reaction home that breaks its shape.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="reactions">The absolute Reactions folder under Application of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/workspace/naming#place-each-trigger-with-what-it-runs</follows>
    private static void CheckReactionsLevel(ConsumerConfig config, string reactions, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        var wanted = homes
            .Where(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "Reactions", StringComparison.OrdinalIgnoreCase))
            .Select(home => home.Folder)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var child in ChildFolders(reactions))
        {
            var name = Path.GetFileName(child);

            if (!name.StartsWith("On", StringComparison.Ordinal) || name.Length <= 2)
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in Reactions/, which holds only one 'On{{Fact}}/' folder per fact the module reacts to.", child, 1, null));
                continue;
            }

            if (wanted.Count > 0 && !wanted.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no fact a reaction of module '{moduleName}' reacts to.", child, 1, null));
            }

            CheckReactionOnLevel(config, child, findings);
        }

        foreach (var file in ChildFiles(reactions))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Reactions/, which holds only one 'On{{Fact}}/' folder per fact.", file, 1, null));
        }
    }

    /// <summary>Reports every subfolder under one Reactions On fact folder, which holds handler files only, and every file in it that is no reaction handler of the fact.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="onFact">The absolute On fact folder under Reactions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/workspace/naming#place-each-trigger-with-what-it-runs</follows>
    private static void CheckReactionOnLevel(ConsumerConfig config, string onFact, List<Finding> findings)
    {
        var fact = Path.GetFileName(onFact);

        foreach (var child in ChildFolders(onFact))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in '{fact}/', which holds handler files only.", child, 1, null));
        }

        foreach (var file in ChildFiles(onFact))
        {
            var fileName = Path.GetFileName(file);

            if (!fileName.EndsWith("Handler.cs", StringComparison.Ordinal) || !fileName.Contains(fact, StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{fact}/', which holds only '{{Reaction}}{fact}Handler.cs' files.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every job folder under a module Application Jobs folder that the module declares no job for, every file directly beside them, and every job home that breaks its shape.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="jobs">The absolute Jobs folder under Application of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/workspace/naming#place-each-trigger-with-what-it-runs</follows>
    private static void CheckJobsLevel(ConsumerConfig config, string jobs, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        var wanted = homes
            .Where(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "Jobs", StringComparison.OrdinalIgnoreCase))
            .Select(home => home.Folder)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var child in ChildFolders(jobs))
        {
            var name = Path.GetFileName(child);

            if (wanted.Count > 0 && !wanted.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no job of module '{moduleName}'.", child, 1, null));
            }

            CheckJobHomeLevel(config, child, findings);
        }

        foreach (var file in ChildFiles(jobs))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Jobs/, which holds only one folder per job.", file, 1, null));
        }
    }

    /// <summary>Reports every subfolder under one Jobs job folder, which holds the job files only, every file in it outside the job file, its schedule and its selection, and each missing job file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="job">The absolute job folder under Jobs.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/workspace/naming#place-each-trigger-with-what-it-runs</follows>
    private static void CheckJobHomeLevel(ConsumerConfig config, string job, List<Finding> findings)
    {
        var name = Path.GetFileName(job);

        foreach (var child in ChildFolders(job))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in job '{name}', which holds files only.", child, 1, null));
        }

        var held = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in ChildFiles(job))
        {
            var fileName = Path.GetFileName(file);
            held.Add(fileName);

            var jobFile = name + "Job.cs";
            var schedule = name + "Schedule.cs";
            var selection = name + "Selection.cs";

            if (!string.Equals(fileName, jobFile, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, schedule, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, selection, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in job '{name}', which holds only '{jobFile}', '{schedule}' and '{selection}'.", file, 1, null));
            }
        }

        if (!held.Contains(name + "Job.cs"))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, job)}' holds no '{name}Job.cs' file for its job.", job, 1, null));
        }

        if (!held.Contains(name + "Schedule.cs"))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, job)}' holds no '{name}Schedule.cs' file for its job.", job, 1, null));
        }
    }

    /// <summary>Reports every folder under a module Application Processes folder that names no process the module drives, every subfolder inside a process folder, which holds files only, and every file directly in Processes/.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="processes">The absolute Processes folder under Application of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#place-each-process-orchestrator-in-application-processes</follows>
    private static void CheckProcessesLevel(ConsumerConfig config, string processes, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        var wanted = homes
            .Where(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "Processes", StringComparison.OrdinalIgnoreCase))
            .Select(home => home.Folder)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var child in ChildFolders(processes))
        {
            var name = Path.GetFileName(child);

            if (!wanted.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no process of module '{moduleName}'.", child, 1, null));
                continue;
            }

            CheckUseCaseFilesOnly(config, child, "process", findings);
        }

        foreach (var file in ChildFiles(processes))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Processes/, which holds only one folder per process the module drives.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under a module WebApi folder that names no declared aggregate or module-level use case of the module.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="webApi">The absolute WebApi folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="declared">The declared use cases by module, aggregate and name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckWebApiLevel(ConsumerConfig config, string webApi, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> declared, List<Finding> findings)
    {
        var owned = declared
            .Where(useCase => SameName(moduleName, useCase.Module))
            .ToList();

        foreach (var child in ChildFolders(webApi))
        {
            if (owned.Count == 0)
            {
                CheckWebApiUseCaseFolder(config, child, findings);
                continue;
            }

            if (CheckLayerChildFolder(config, child, "WebApi", moduleName, aggregates, owned, findings))
            {
                continue;
            }

            findings.Add(new Finding(
                "code-placement-drift",
                $"Folder '{PathText.Relative(config.Root, child)}' names no declared use case.",
                child,
                1,
                null));
        }

        foreach (var file in ChildFiles(webApi))
        {
            if (owned.Count > 0)
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in WebApi/, which holds only one folder per aggregate and use case.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every folder under a module Mcp folder that names no declared aggregate or module-level use case of the module.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="mcp">The absolute Mcp folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="declared">The declared use cases by module, aggregate and name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMcpLevel(ConsumerConfig config, string mcp, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> declared, List<Finding> findings)
    {
        var owned = declared
            .Where(useCase => SameName(moduleName, useCase.Module))
            .ToList();

        foreach (var child in ChildFolders(mcp))
        {
            if (owned.Count == 0)
            {
                CheckMcpUseCaseFolder(config, child, findings);
                continue;
            }

            if (CheckLayerChildFolder(config, child, "Mcp", moduleName, aggregates, owned, findings))
            {
                continue;
            }

            findings.Add(new Finding(
                "code-placement-drift",
                $"Folder '{PathText.Relative(config.Root, child)}' names no declared use case.",
                child,
                1,
                null));
        }

        foreach (var file in ChildFiles(mcp))
        {
            if (owned.Count > 0)
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Mcp/, which holds only one folder per aggregate and use case.", file, 1, null));
            }
        }
    }

    /// <summary>
    ///     Checks one folder under a use case layer folder: a module-level use case folder holds its use case files, a plural
    ///     aggregate folder of an aggregate that has use cases holds only its use case folders, and anything else reports.
    ///     A use case folder flat under the layer that names an aggregate-owned use case names the aggregate folder it sits in.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="child">The absolute child folder under the layer folder.</param>
    /// <param name="layer">The layer folder holding the child: Application, WebApi or Mcp.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="owned">The declared use cases of the module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <returns>True when the child was checked, so the caller reports nothing more for it.</returns>
    private static bool CheckLayerChildFolder(ConsumerConfig config, string child, string layer, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> owned, List<Finding> findings)
    {
        var name = Path.GetFileName(child);

        if (owned.Any(useCase => useCase.Aggregate is null && SameName(name, useCase.Name)))
        {
            CheckUseCaseFolder(config, child, layer, findings);
            return true;
        }

        var under = owned
            .Where(useCase => useCase.Aggregate is not null && SameName(name, ExpectedOf(aggregates, moduleName, useCase.Aggregate)))
            .Select(useCase => useCase.Name)
            .ToList();

        if (under.Count > 0)
        {
            CheckAggregateUseCaseLevel(config, child, name, under, layer, findings);
            return true;
        }

        var flat = owned.FirstOrDefault(useCase => useCase.Aggregate is not null && SameName(name, useCase.Name));

        if (flat.Name is not null)
        {
            var expected = ExpectedOf(aggregates, moduleName, flat.Aggregate!);
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names the use case '{flat.Name}', which sits in its aggregate folder '{expected}/'.", child, 1, null));
            return true;
        }

        foreach (var aggregate in aggregates)
        {
            if (!SameName(moduleName, aggregate.Module) || !SameAggregate(name, aggregate.Aggregate))
            {
                continue;
            }

            // A plural folder of an aggregate that holds no use case stays with the caller,
            // which names the use case folders the level holds. A singular folder reports here.
            if (SameName(name, aggregate.Expected))
            {
                return false;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no declared aggregate.", child, 1, null));
            return true;
        }

        return false;
    }

    /// <summary>Reports every folder under a plural aggregate folder under a layer folder that names no use case of that aggregate, and every file directly beside them.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="aggregate">The absolute aggregate folder under the layer folder.</param>
    /// <param name="name">The aggregate folder name as written on disk.</param>
    /// <param name="under">The declared use case names under the aggregate.</param>
    /// <param name="layer">The layer folder holding the aggregate folder: Application, WebApi or Mcp.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAggregateUseCaseLevel(ConsumerConfig config, string aggregate, string name, IReadOnlyList<string> under, string layer, List<Finding> findings)
    {
        foreach (var child in ChildFolders(aggregate))
        {
            var childName = Path.GetFileName(child);

            if (under.Any(useCase => SameName(childName, useCase)))
            {
                CheckUseCaseFolder(config, child, layer, findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no use case of aggregate '{name}'.", child, 1, null));
        }

        foreach (var file in ChildFiles(aggregate))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in {name}/, which holds only one folder per use case.", file, 1, null));
        }
    }

    /// <summary>The expected plural folder of an aggregate folder: the declared aggregate's plural, or the folder itself when no declared aggregate matches.</summary>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="module">The module folder name as written on disk.</param>
    /// <param name="folder">The aggregate folder the use case sits under.</param>
    /// <returns>The expected plural folder.</returns>
    private static string ExpectedOf(IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, string module, string folder)
    {
        foreach (var aggregate in aggregates)
        {
            if (SameName(module, aggregate.Module) && SameAggregate(folder, aggregate.Aggregate))
            {
                return aggregate.Expected;
            }
        }

        return Naming.Pascal(folder);
    }

    /// <summary>Reports every folder under a module Settings folder, which holds files only, and every file in it that is not the module options class.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="settings">The absolute Settings folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSettingsLevel(ConsumerConfig config, string settings, string moduleName, List<Finding> findings)
    {
        foreach (var child in ChildFolders(settings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Settings/', which holds files only.", child, 1, null));
        }

        var options = moduleName + "Options.cs";

        foreach (var file in ChildFiles(settings))
        {
            if (!string.Equals(Path.GetFileName(file), options, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Settings/', which holds only '{options}'.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every folder under a module Startup folder, which holds module startup validator files only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="startup">The absolute Startup folder of one module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStartupLevel(ConsumerConfig config, string startup, List<Finding> findings)
    {
        foreach (var child in ChildFolders(startup))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Startup/', which holds files only.", child, 1, null));
        }
    }

    /// <summary>Checks one use case folder against the closed set of its layer: an Application folder with its inputs, outputs and definitions, a WebApi folder with its endpoint and transport models, or an Mcp folder with its tool and tool models.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under Application UseCases, WebApi or Mcp.</param>
    /// <param name="layer">The layer folder holding the use case folder: Application, WebApi or Mcp.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/core/backend-application#use-this-use-case-layout</follows>
    private static void CheckUseCaseFolder(ConsumerConfig config, string useCase, string layer, List<Finding> findings)
    {
        if (string.Equals(layer, "Application", StringComparison.OrdinalIgnoreCase))
        {
            CheckApplicationUseCaseFolder(config, useCase, findings);
        }
        else if (string.Equals(layer, "WebApi", StringComparison.OrdinalIgnoreCase))
        {
            CheckWebApiUseCaseFolder(config, useCase, findings);
        }
        else
        {
            CheckMcpUseCaseFolder(config, useCase, findings);
        }
    }

    /// <summary>Reports the layout of one Application use case folder: any subfolder outside Inputs, Outputs and Definitions, each invented helper or flat sub-type beside the handler, and each nested record inside its messages and results. Inputs, Outputs and Definitions are the only allowed homes for sub-types, and each exists only when it holds a part.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under Application UseCases.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/core/backend-application#use-this-use-case-layout</follows>
    private static void CheckApplicationUseCaseFolder(ConsumerConfig config, string useCase, List<Finding> findings)
    {
        var name = Path.GetFileName(useCase);

        foreach (var child in ChildFolders(useCase))
        {
            var part = Path.GetFileName(child);

            if (!ApplicationUseCaseSubFolders.Contains(part))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in use case '{name}', which holds only 'Inputs/', 'Outputs/' and 'Definitions/'.", child, 1, null));
                continue;
            }

            if (string.Equals(part, "Definitions", StringComparison.OrdinalIgnoreCase))
            {
                CheckUseCaseFilesOnly(config, child, "use case subfolder", findings);
            }
            else
            {
                CheckLayerPartLevel(config, child, part, findings);
            }
        }

        CheckUngrouped(config, useCase, ChildFolders(useCase), "keep the use case folder flat and small, so move fan-out into a job", findings, [".cs"]);

        foreach (var file in ChildFiles(useCase))
        {
            var fileName = Path.GetFileName(file);

            if (HelperSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' is an invented helper; its type moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
                continue;
            }

            if (fileName.EndsWith("Endpoint.cs", StringComparison.Ordinal)
                || TransportSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal))
                || fileName.EndsWith("McpTool.cs", StringComparison.Ordinal)
                || fileName.Contains("McpTool", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' is a transport type, which sits in WebApi/ or Mcp/, not Application/.", file, 1, null));
                continue;
            }

            if (!ApplicationUseCaseRootSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits flat in use case '{name}'; its sub-type moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
                continue;
            }

            if (fileName.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                var rest = fileName[name.Length..];
                var ownMessage = ApplicationUseCaseRootSuffixes.Any(suffix => string.Equals(rest, suffix, StringComparison.OrdinalIgnoreCase));
                var qualifiedHandler = rest.EndsWith("Handler.cs", StringComparison.OrdinalIgnoreCase)
                    || rest.EndsWith("Validator.cs", StringComparison.OrdinalIgnoreCase)
                    || rest.EndsWith("Parser.cs", StringComparison.OrdinalIgnoreCase);

                if (rest.Length > 0 && !ownMessage && !qualifiedHandler)
                {
                    findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits flat in use case '{name}'; its sub-type moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
                    continue;
                }
            }

            foreach (var nested in NestedTypesOf(file))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
            }
        }
    }

    /// <summary>Reports the layout of one WebApi use case folder: any subfolder outside Requests and Responses, each file outside the endpoint and its request and response, each Mcp tool inside WebApi, and each nested record inside its transport models. Requests and Responses are the only allowed homes for transport sub-types, and each exists only when it holds a part.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under WebApi.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders</follows>
    private static void CheckWebApiUseCaseFolder(ConsumerConfig config, string useCase, List<Finding> findings)
    {
        var name = Path.GetFileName(useCase);

        foreach (var child in ChildFolders(useCase))
        {
            var part = Path.GetFileName(child);

            if (!WebApiUseCaseSubFolders.Contains(part))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in use case '{name}', which holds only 'Requests/' and 'Responses/'.", child, 1, null));
                continue;
            }

            CheckLayerPartLevel(config, child, part, findings);
        }

        CheckUngrouped(config, useCase, ChildFolders(useCase), "keep the use case folder flat and small, so move fan-out into a job", findings, [".cs"]);

        var endpoint = name + "Endpoint.cs";
        var request = name + "Request.cs";
        var response = name + "Response.cs";

        foreach (var file in ChildFiles(useCase))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.Contains("Mcp", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an Mcp tool, which sits in Mcp/, not WebApi/.", file, 1, null));
                continue;
            }

            if (!string.Equals(fileName, endpoint, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, request, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, response, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in use case '{name}', which holds only '{endpoint}', '{request}', '{response}', 'Requests/' and 'Responses/'.", file, 1, null));
                continue;
            }

            foreach (var nested in NestedTypesOf(file))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into 'Requests/' or 'Responses/' under its use case name.", file, 1, null));
            }

            if (FileTextContains(file, "IMcpTool"))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' carries an Mcp tool, which sits in Mcp/, not WebApi/.", file, 1, null));
            }
        }
    }

    /// <summary>Reports the layout of one Mcp use case folder: any subfolder outside Inputs and Outputs, each file outside the use case tool, and each nested record inside its tool models.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under Mcp.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</follows>
    private static void CheckMcpUseCaseFolder(ConsumerConfig config, string useCase, List<Finding> findings)
    {
        var name = Path.GetFileName(useCase);

        foreach (var child in ChildFolders(useCase))
        {
            var part = Path.GetFileName(child);

            if (!McpUseCaseSubFolders.Contains(part))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in use case '{name}', which holds only 'Inputs/' and 'Outputs/'.", child, 1, null));
                continue;
            }

            CheckLayerPartLevel(config, child, part, findings);
        }

        var tool = name + "McpTool.cs";

        CheckUngrouped(config, useCase, ChildFolders(useCase), "keep the use case folder flat and small, so move fan-out into a job", findings, [".cs"]);

        foreach (var file in ChildFiles(useCase))
        {
            var fileName = Path.GetFileName(file);

            if (!string.Equals(fileName, tool, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits flat in use case '{name}'; its sub-type moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
                continue;
            }

            foreach (var nested in NestedTypesOf(file))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every concept subfolder under one use case part folder while the part holds no more than ten files directly, and every folder under a concept subfolder, which holds files only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="part">The absolute Inputs, Outputs, Requests or Responses folder under a use case folder.</param>
    /// <param name="partName">The part folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckLayerPartLevel(ConsumerConfig config, string part, string partName, List<Finding> findings)
    {
        var direct = ChildFiles(part).Count(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));

        foreach (var child in ChildFolders(part))
        {
            var name = Path.GetFileName(child);

            if (direct <= ConceptSubfolderThreshold || !Naming.Pascal(name).Equals(name, StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in '{partName}/', which holds files only until it groups past {ConceptSubfolderThreshold} files into concept subfolders.", child, 1, null));
                continue;
            }

            CheckUseCaseFilesOnly(config, child, "use case subfolder", findings);
        }
    }

    /// <summary>Whether the file states the text anywhere in its bytes: a light read for a marker interface a layer never holds.</summary>
    /// <param name="file">The absolute file to read.</param>
    /// <param name="text">The marker text as written in code.</param>
    /// <returns>True when the file contains the text; otherwise false.</returns>
    private static bool FileTextContains(string file, string text)
    {
        try
        {
            return File.Exists(file) && File.ReadAllText(file).Contains(text, StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
