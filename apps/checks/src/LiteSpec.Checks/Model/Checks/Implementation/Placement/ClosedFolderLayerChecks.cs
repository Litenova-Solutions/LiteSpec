using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the layer folders: the fixed Application folder set with its use case, reaction and job homes, each WebApi and Mcp folder with its aggregate and use case folders, and each use case folder with its layer files.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Reports every folder directly under a module Application folder outside its fixed closed set and every file directly beside them, with the retired Application/Contexts/ folder reported by its own remedy.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="application">The absolute Application folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="declared">The declared use cases by module, aggregate and name.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckApplicationLevel(ConsumerConfig config, string application, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> declared, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings, ProjectModel? model = null)
    {
        var owned = declared
            .Where(useCase => SameName(moduleName, useCase.Module))
            .ToList();
        var expectedByAggregate = ExpectedByAggregate(aggregates, moduleName, owned);

        foreach (var child in ChildFolders(application, findings))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Settings", StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' uses retired 'Application/Settings/'; place module options classes in module-root 'Options/'.", child, 1, null));
                continue;
            }

            if (ApplicationFolders.Contains(name))
            {
                if (string.Equals(name, "UseCases", StringComparison.OrdinalIgnoreCase))
                {
                    CheckUseCasesLevel(config, child, moduleName, aggregates, declared, findings, model);
                }
                else if (string.Equals(name, "Module", StringComparison.OrdinalIgnoreCase))
                {
                    CheckModuleUseCaseLevel(config, child, moduleName, owned, "Application", findings, model);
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
                else if (string.Equals(name, "Notifications", StringComparison.OrdinalIgnoreCase))
                {
                    CheckNotificationsLevel(config, child, moduleName, homes, findings);
                }
                else if (string.Equals(name, "Startup", StringComparison.OrdinalIgnoreCase))
                {
                    CheckStartupLevel(config, child, findings);
                }
                else if (string.Equals(name, "Telemetry", StringComparison.OrdinalIgnoreCase))
                {
                    CheckTelemetryLevel(config, child, moduleName, findings);
                }
                else if (string.Equals(name, "Security", StringComparison.OrdinalIgnoreCase))
                {
                    CheckSecurityLevel(config, child, moduleName, findings);
                }
                else if (string.Equals(name, "Refusals", StringComparison.OrdinalIgnoreCase))
                {
                    CheckRefusalsLevel(config, child, moduleName, findings);
                }

                continue;
            }

            if (string.Equals(name, "Contexts", StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' is the retired 'Application/Contexts/' folder: inject the repository or reader directly for single-aggregate handlers.", child, 1, null));
                continue;
            }

            if (owned.Count == 0 && aggregates.Any(aggregate => SameName(moduleName, aggregate.Module) && SameName(name, aggregate.Expected)))
            {
                foreach (var slice in ChildFolders(child, findings))
                {
                    CheckApplicationUseCaseFolder(config, slice, findings, model);
                }

                continue;
            }

            if (CheckLayerChildFolder(config, child, "Application", moduleName, aggregates, owned, expectedByAggregate, findings, model))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits directly in Application/, which holds aggregate use-case folders, Module/, UseCases/, Reactions/, Jobs/, Processes/, Notifications/, Startup/, Telemetry/, Security/ and Refusals/.", child, 1, null));
        }

        foreach (var file in ChildFiles(application, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Application/, which holds aggregate use-case folders and fixed Application subfolders.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under a module Application UseCases folder that names no declared aggregate or module-level use case of the module, and every file directly beside them.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCases">The absolute UseCases folder under Application of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="declared">The declared use cases by module, aggregate and name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckUseCasesLevel(ConsumerConfig config, string useCases, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> declared, List<Finding> findings, ProjectModel? model = null)
    {
        var owned = declared
            .Where(useCase => SameName(moduleName, useCase.Module))
            .ToList();
        var expectedByAggregate = ExpectedByAggregate(aggregates, moduleName, owned);

        foreach (var child in ChildFolders(useCases, findings))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Module", StringComparison.OrdinalIgnoreCase))
            {
                CheckModuleUseCaseLevel(config, child, moduleName, owned, "Application", findings, model);
                continue;
            }

            if (owned.Any(useCase => useCase.Aggregate is null && SameName(name, useCase.Name)))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names a module-level use case, which sits in 'UseCases/Module/'.", child, 1, null));
                continue;
            }

            var under = owned
                .Where(useCase => useCase.Aggregate is not null && SameName(name, expectedByAggregate[useCase.Aggregate]))
                .Select(useCase => useCase.Name)
                .ToList();

            if (under.Count > 0)
            {
                CheckAggregateUseCaseLevel(config, child, name, under, "Application", findings, model);
                continue;
            }

            var flat = owned.FirstOrDefault(useCase => useCase.Aggregate is not null && SameName(name, useCase.Name));

            if (flat.Name is not null)
            {
                var expected = expectedByAggregate[flat.Aggregate!];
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

        foreach (var file in ChildFiles(useCases, findings))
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
    private static void CheckReactionsLevel(ConsumerConfig config, string reactions, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        var wanted = homes
            .Where(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "Reactions", StringComparison.OrdinalIgnoreCase))
            .Select(home => home.Folder)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var child in ChildFolders(reactions, findings))
        {
            var name = Path.GetFileName(child);

            if (!name.StartsWith("On", StringComparison.Ordinal) || name.Length <= 2)
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in Reactions/, which holds only one 'On{{Fact}}/' folder per fact the module reacts to.", child, 1, null));
                continue;
            }

            if (!wanted.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no fact a reaction of module '{moduleName}' reacts to.", child, 1, null));
            }

            CheckReactionOnLevel(config, child, findings);
        }

        foreach (var file in ChildFiles(reactions, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Reactions/, which holds only one 'On{{Fact}}/' folder per fact.", file, 1, null));
        }
    }

    /// <summary>Reports every subfolder under one Reactions On fact folder, which holds handler files only, and every file in it that is no reaction handler of the fact.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="onFact">The absolute On fact folder under Reactions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckReactionOnLevel(ConsumerConfig config, string onFact, List<Finding> findings)
    {
        var fact = Path.GetFileName(onFact);

        foreach (var child in ChildFolders(onFact, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in '{fact}/', which holds handler files only.", child, 1, null));
        }

        foreach (var file in ChildFiles(onFact, findings))
        {
            var fileName = Path.GetFileName(file);
            var normalizedFileName = fileName.EndsWith(".generated.cs", StringComparison.Ordinal)
                ? fileName[..^".generated.cs".Length] + ".cs"
                : fileName;

            if (normalizedFileName.EndsWith("Mappings.cs", StringComparison.Ordinal))
            {
                continue;
            }

            if (!IsReactionHandlerFile(fileName, normalizedFileName, fact))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{fact}/', which holds only '<Action>{fact}EventHandler.cs' and '*Mappings.cs' files.", file, 1, null));
            }
        }
    }

    /// <summary>Whether a file in one Reactions On fact folder is a reaction handler file of the fact: a hand-written <c>&lt;Action&gt;{Fact}EventHandler.cs</c> file naming the fact folder, or a generated <c>*EventHandler(.generated).cs</c> file whose stem names the fact, its deduplicated action ending, or a word-boundary suffix of the fact behind an <c>On</c> segment, as the reaction dispatch renderer emits.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="normalizedFileName">The file name with any <c>.generated</c> segment removed.</param>
    /// <param name="fact">The On fact folder name holding the file.</param>
    /// <returns>True when the file is a reaction handler file of the fact; otherwise false.</returns>
    private static bool IsReactionHandlerFile(string fileName, string normalizedFileName, string fact)
    {
        var stem = normalizedFileName.EndsWith(".cs", StringComparison.Ordinal)
            ? normalizedFileName[..^".cs".Length]
            : normalizedFileName;
        string core;

        if (stem.EndsWith("EventHandler", StringComparison.Ordinal))
        {
            core = stem[..^"EventHandler".Length];
        }
        else if (fileName.EndsWith(".generated.cs", StringComparison.Ordinal))
        {
            // A repeated stem takes a digit suffix from the renderer's unique naming.
            var at = stem.LastIndexOf("EventHandler", StringComparison.Ordinal);

            if (at < 0)
            {
                return false;
            }

            var tail = stem[(at + "EventHandler".Length)..];

            if (tail.Length == 0 || !tail.All(char.IsDigit))
            {
                return false;
            }

            core = stem[..at];
        }
        else
        {
            return false;
        }

        if (core.Length == 0)
        {
            return false;
        }

        if (!fileName.EndsWith(".generated.cs", StringComparison.Ordinal))
        {
            return normalizedFileName.EndsWith("EventHandler.cs", StringComparison.Ordinal)
                && fileName.Contains(fact, StringComparison.Ordinal);
        }

        if (fileName.Contains(fact, StringComparison.Ordinal))
        {
            return true;
        }

        var factCore = fact.StartsWith("On", StringComparison.Ordinal) && fact.Length > 2
            ? fact[2..]
            : fact;

        for (var index = 0; index < factCore.Length; index++)
        {
            if (index > 0 && !char.IsUpper(factCore[index]))
            {
                continue;
            }

            var suffix = factCore[index..];

            if (core.EndsWith(suffix, StringComparison.Ordinal)
                || core.Contains("On" + suffix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports every job folder under a module Application Jobs folder that the module declares no job for, every file directly beside them, and every job home that breaks its shape.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="jobs">The absolute Jobs folder under Application of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckJobsLevel(ConsumerConfig config, string jobs, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        var wanted = homes
            .Where(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "Jobs", StringComparison.OrdinalIgnoreCase))
            .Select(home => home.Folder)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var child in ChildFolders(jobs, findings))
        {
            var name = Path.GetFileName(child);

            if (!wanted.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no job of module '{moduleName}'.", child, 1, null));
            }

            CheckJobHomeLevel(config, child, findings);
        }

        foreach (var file in ChildFiles(jobs, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Jobs/, which holds only one folder per job.", file, 1, null));
        }
    }

    /// <summary>Reports every subfolder under one Jobs job folder, which holds the job files only, every file in it outside the job file, its schedule and its selection, and each missing job file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="job">The absolute job folder under Jobs.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckJobHomeLevel(ConsumerConfig config, string job, List<Finding> findings)
    {
        var name = Path.GetFileName(job);

        foreach (var child in ChildFolders(job, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in job '{name}', which holds files only.", child, 1, null));
        }

        var held = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in ChildFiles(job, findings))
        {
            var fileName = Path.GetFileName(file);
            held.Add(fileName);

            var jobFile = name + "Job.cs";
            var generatedJobFile = name + "Job.generated.cs";
            var schedule = name + "Schedule.cs";
            var generatedSchedule = name + "Schedule.generated.cs";
            var selection = name + "Selection.cs";
            var recurringRegistration = name + "RecurringRegistration.cs";
            var generatedRecurringRegistration = name + "RecurringRegistration.generated.cs";
            var batchSource = name + "BatchSource.cs";
            var generatedBatchSource = name + "BatchSource.generated.cs";

            if (!string.Equals(fileName, jobFile, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, generatedJobFile, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, schedule, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, generatedSchedule, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, selection, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, recurringRegistration, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, generatedRecurringRegistration, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, batchSource, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, generatedBatchSource, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in job '{name}', which holds only '{jobFile}', '{schedule}', '{selection}', '{recurringRegistration}' and '{batchSource}'.", file, 1, null));
            }
        }

        if (!held.Contains(name + "Job.cs") && !held.Contains(name + "Job.generated.cs"))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, job)}' holds no '{name}Job.cs' file for its job.", job, 1, null));
        }

        if (!held.Contains(name + "Schedule.cs") && !held.Contains(name + "Schedule.generated.cs"))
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
    private static void CheckProcessesLevel(ConsumerConfig config, string processes, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        var wanted = homes
            .Where(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "Processes", StringComparison.OrdinalIgnoreCase))
            .Select(home => home.Folder)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var child in ChildFolders(processes, findings))
        {
            var name = Path.GetFileName(child);

            if (!wanted.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no process of module '{moduleName}'.", child, 1, null));
                continue;
            }

            CheckProcessHomeLevel(config, child, findings);
        }

        foreach (var file in ChildFiles(processes, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Processes/, which holds only one folder per process the module drives.", file, 1, null));
        }
    }

    /// <summary>Reports every subfolder under one Application Processes process folder, which holds files only, and every file in it outside a process orchestrator or process state.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="process">The absolute process folder under Processes.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckProcessHomeLevel(ConsumerConfig config, string process, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, process, "process", findings);

        foreach (var file in ChildFiles(process, findings))
        {
            var fileName = Path.GetFileName(file);

            if (!fileName.EndsWith("ProcessOrchestrator.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("ProcessOrchestrator.generated.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("ProcessState.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("ProcessState.generated.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in process '{Path.GetFileName(process)}', which holds only '<Process>ProcessOrchestrator.cs' and '<Process>ProcessState.cs'.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every folder under a module Application Notifications folder that names no declared notification of the module, and every file directly in Notifications/ outside the generated registry and its standalone expected template file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="notifications">The absolute Notifications folder under Application of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="homes">The declared trigger, process, notification and read model folders by module, container and folder name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckNotificationsLevel(ConsumerConfig config, string notifications, string moduleName, IReadOnlyList<(string Module, string Container, string Folder)> homes, List<Finding> findings)
    {
        var wanted = homes
            .Where(home => SameName(moduleName, home.Module) && string.Equals(home.Container, "Notifications", StringComparison.OrdinalIgnoreCase))
            .Select(home => home.Folder)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var child in ChildFolders(notifications, findings))
        {
            var name = Path.GetFileName(child);

            if (!wanted.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no notification of module '{moduleName}'.", child, 1, null));
            }

            CheckNotificationHomeLevel(config, child, findings);
        }

        foreach (var file in ChildFiles(notifications, findings))
        {
            var fileName = Path.GetFileName(file);

            if (!string.Equals(fileName, "NotificationRegistry.generated.cs", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, "NotificationJournalAssertions.generated.cs", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, "NotificationExpectedTemplate.generated.cs", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, "NotificationExpectedTemplate.cs", StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Notifications/, which holds only one '{{Notification}}/' folder per notification and 'NotificationRegistry.generated.cs'.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every subfolder under one Notifications notification folder, which holds files only, and every file in it outside the sealed generated notification, deduplication key and dispatcher files.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="notification">The absolute notification folder under Notifications.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckNotificationHomeLevel(ConsumerConfig config, string notification, List<Finding> findings)
    {
        var name = Path.GetFileName(notification);

        CheckUseCaseFilesOnly(config, notification, "notification", findings);

        var admitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            name + "Notification.generated.cs",
            name + "NotificationDeduplicationKey.generated.cs",
            name + "NotificationDispatcher.generated.cs",
        };

        foreach (var file in ChildFiles(notification, findings))
        {
            if (!admitted.Contains(Path.GetFileName(file)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in notification '{name}', which holds only '{name}Notification.generated.cs', '{name}NotificationDeduplicationKey.generated.cs' and '{name}NotificationDispatcher.generated.cs'.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every folder under a module WebApi folder that names no declared aggregate or module-level use case of the module.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="webApi">The absolute WebApi folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="declared">The declared use cases by module, aggregate and name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckWebApiLevel(ConsumerConfig config, string webApi, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> declared, List<Finding> findings, ProjectModel? model = null)
    {
        var owned = declared
            .Where(useCase => SameName(moduleName, useCase.Module))
            .ToList();
        var expectedByAggregate = ExpectedByAggregate(aggregates, moduleName, owned);

        foreach (var child in ChildFolders(webApi, findings))
        {
            var childName = Path.GetFileName(child);

            if (string.Equals(childName, "Refusals", StringComparison.OrdinalIgnoreCase))
            {
                CheckWebApiRefusalsLevel(config, child, findings);
                continue;
            }

            if (string.Equals(childName, "Webhooks", StringComparison.OrdinalIgnoreCase))
            {
                CheckWebApiWebhooksLevel(config, child, findings, model);
                continue;
            }

            if (owned.Count == 0)
            {
                CheckWebApiUseCaseFolder(config, child, findings, model);
                continue;
            }

            if (CheckLayerChildFolder(config, child, "WebApi", moduleName, aggregates, owned, expectedByAggregate, findings, model))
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

        foreach (var file in ChildFiles(webApi, findings))
        {
            var fileName = Path.GetFileName(file);

            if (string.Equals(fileName, moduleName + "Endpoints.cs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, "I" + moduleName + "Endpoint.cs", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith("RefusalProblemCatalogExtensions.cs", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith("RefusalClassifier.cs", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith("Dto.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in WebApi/, which holds only endpoint registration files, shared WebApi DTOs, aggregate folders, 'Webhooks/' and 'Refusals/'.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under a module ModuleApi folder that names no declared aggregate or module-level use case of the module.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="moduleApi">The absolute ModuleApi folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="declared">The declared use cases by module, aggregate and name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckModuleApiLevel(ConsumerConfig config, string moduleApi, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> declared, List<Finding> findings, ProjectModel? model = null)
    {
        var owned = declared
            .Where(useCase => SameName(moduleName, useCase.Module))
            .ToList();
        var expectedByAggregate = ExpectedByAggregate(aggregates, moduleName, owned);

        foreach (var child in ChildFolders(moduleApi, findings))
        {
            if (owned.Count == 0)
            {
                foreach (var slice in ChildFolders(child, findings))
                {
                    CheckModuleApiUseCaseFolder(config, slice, findings, model);
                }

                continue;
            }

            if (CheckLayerChildFolder(config, child, "ModuleApi", moduleName, aggregates, owned, expectedByAggregate, findings, model))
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

        foreach (var file in ChildFiles(moduleApi, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in ModuleApi/, which holds only one folder per aggregate and use case.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under a module Mcp folder that names no declared aggregate or module-level use case of the module.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="mcp">The absolute Mcp folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="declared">The declared use cases by module, aggregate and name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckMcpLevel(ConsumerConfig config, string mcp, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> declared, List<Finding> findings, ProjectModel? model = null)
    {
        var owned = declared
            .Where(useCase => SameName(moduleName, useCase.Module))
            .ToList();
        var expectedByAggregate = ExpectedByAggregate(aggregates, moduleName, owned);

        foreach (var child in ChildFolders(mcp, findings))
        {
            if (owned.Count == 0)
            {
                CheckMcpUseCaseFolder(config, child, findings, model);
                continue;
            }

            if (CheckLayerChildFolder(config, child, "Mcp", moduleName, aggregates, owned, expectedByAggregate, findings, model))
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

        foreach (var file in ChildFiles(mcp, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Mcp/, which holds only one folder per aggregate and use case.", file, 1, null));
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
    /// <param name="expectedByAggregate">The expected plural folder by declared aggregate folder.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>True when the child was checked, so the caller reports nothing more for it.</returns>
    private static bool CheckLayerChildFolder(ConsumerConfig config, string child, string layer, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> owned, Dictionary<string, string> expectedByAggregate, List<Finding> findings, ProjectModel? model = null)
    {
        var name = Path.GetFileName(child);

        if (string.Equals(name, "Module", StringComparison.OrdinalIgnoreCase))
        {
            CheckModuleUseCaseLevel(config, child, moduleName, owned, layer, findings, model);
            return true;
        }

        if (owned.Any(useCase => useCase.Aggregate is null && SameName(name, useCase.Name)))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names a module-level use case, which sits in '{layer}/Module/'.", child, 1, null));
            return true;
        }

        var under = owned
            .Where(useCase => useCase.Aggregate is not null && SameName(name, expectedByAggregate[useCase.Aggregate]))
            .Select(useCase => useCase.Name)
            .ToList();

        if (under.Count > 0)
        {
            CheckAggregateUseCaseLevel(config, child, name, under, layer, findings, model);
            return true;
        }

        var flat = owned.FirstOrDefault(useCase => useCase.Aggregate is not null && SameName(name, useCase.Name));

        if (flat.Name is not null)
        {
            var expected = expectedByAggregate[flat.Aggregate!];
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
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckAggregateUseCaseLevel(ConsumerConfig config, string aggregate, string name, IReadOnlyList<string> under, string layer, List<Finding> findings, ProjectModel? model = null)
    {
        foreach (var child in ChildFolders(aggregate, findings))
        {
            var childName = Path.GetFileName(child);

            if (under.Any(useCase => SameName(childName, useCase)))
            {
                CheckUseCaseFolder(config, child, layer, findings, model);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no use case of aggregate '{name}'.", child, 1, null));
        }

        foreach (var file in ChildFiles(aggregate, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in {name}/, which holds only one folder per use case.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under a Module use case home that names no module-level use case, and every file directly beside them.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="module">The absolute Module folder under a layer folder.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="owned">The declared use cases of the module.</param>
    /// <param name="layer">The layer folder holding the Module folder: Application, WebApi or Mcp.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckModuleUseCaseLevel(ConsumerConfig config, string module, string moduleName, IReadOnlyList<(string Module, string? Aggregate, string Name)> owned, string layer, List<Finding> findings, ProjectModel? model = null)
    {
        var under = owned
            .Where(useCase => useCase.Aggregate is null && SameName(moduleName, useCase.Module))
            .Select(useCase => useCase.Name)
            .ToList();

        foreach (var child in ChildFolders(module, findings))
        {
            var childName = Path.GetFileName(child);

            if (under.Any(useCase => SameName(childName, useCase)))
            {
                CheckUseCaseFolder(config, child, layer, findings, model);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no module-level use case of module '{moduleName}'.", child, 1, null));
        }

        foreach (var file in ChildFiles(module, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Module/, which holds only one folder per module-level use case.", file, 1, null));
        }
    }

    /// <summary>The expected plural folder of each aggregate the module's use cases sit under, resolved once per aggregate instead of once per folder.</summary>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="module">The module folder name as written on disk.</param>
    /// <param name="owned">The declared use cases of the module.</param>
    /// <returns>The expected plural folder by declared aggregate folder, in declared order.</returns>
    private static Dictionary<string, string> ExpectedByAggregate(IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, string module, IReadOnlyList<(string Module, string? Aggregate, string Name)> owned)
    {
        var expectedByAggregate = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var useCase in owned)
        {
            if (useCase.Aggregate is not null && !expectedByAggregate.ContainsKey(useCase.Aggregate))
            {
                expectedByAggregate.Add(useCase.Aggregate, ExpectedOf(aggregates, module, useCase.Aggregate));
            }
        }

        return expectedByAggregate;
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

    /// <summary>Reports subfolders and non-options files under module-root <c>Options/</c>.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="options">The absolute Options folder at a module root.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModuleOptionsLevel(ConsumerConfig config, string options, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, options, "Options", findings);
        CheckCodeFilesOnly(config, options, findings);

        foreach (var file in ChildFiles(options, findings))
        {
            var fileName = Path.GetFileName(file);
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!fileName.EndsWith("Options.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Options/', which holds only '*Options.cs' files.", file, 1, null));
            }
        }
    }

    /// <summary>Reports files directly under <c>WebApi/Webhooks/</c> and validates each vendor webhook slice folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="webhooks">The absolute Webhooks folder under WebApi.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckWebApiWebhooksLevel(ConsumerConfig config, string webhooks, List<Finding> findings, ProjectModel? model = null)
    {
        foreach (var child in ChildFolders(webhooks, findings))
        {
            CheckWebApiUseCaseFolder(config, child, findings, model);
        }

        foreach (var file in ChildFiles(webhooks, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in 'WebApi/Webhooks/', which holds one folder per webhook endpoint.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under a module Telemetry folder, which holds files only, and every file in it other than the module-prefixed generated telemetry wiring file and the module-prefixed standalone use case telemetry record file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="telemetry">The absolute Telemetry folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckTelemetryLevel(ConsumerConfig config, string telemetry, string moduleName, List<Finding> findings)
    {
        foreach (var child in ChildFolders(telemetry, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Telemetry/', which holds files only.", child, 1, null));
        }

        var held = $"'{moduleName}TelemetryWiring.generated.cs' and '{moduleName}UseCaseTelemetry.generated.cs'";

        foreach (var file in ChildFiles(telemetry, findings))
        {
            var fileName = Path.GetFileName(file);

            if (string.Equals(fileName, moduleName + "TelemetryWiring.generated.cs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, moduleName + "UseCaseTelemetry.generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Telemetry/', which holds only {held}.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under a module Security folder, which holds files only, and every file in it other than the module-prefixed generated permissions file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="security">The absolute Security folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSecurityLevel(ConsumerConfig config, string security, string moduleName, List<Finding> findings)
    {
        CheckGeneratedWiringLevel(config, security, "Security", [$"{moduleName}Permissions.generated.cs"], findings);
    }

    /// <summary>Reports every folder under a module Application Refusals folder, which holds files only, and every file in it other than the module-prefixed generated refusal codes file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="refusals">The absolute Refusals folder under Application of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRefusalsLevel(ConsumerConfig config, string refusals, string moduleName, List<Finding> findings)
    {
        CheckGeneratedWiringLevel(config, refusals, "Refusals", [$"{moduleName}RefusalCodes.generated.cs"], findings);
    }

    /// <summary>Reports every folder under a WebApi Refusals folder, which holds files only, and every file in it that is not a refusal fields file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="refusals">The absolute Refusals folder under WebApi of one module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckWebApiRefusalsLevel(ConsumerConfig config, string refusals, List<Finding> findings)
    {
        foreach (var child in ChildFolders(refusals, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'WebApi/Refusals/', which holds files only.", child, 1, null));
        }

        foreach (var file in ChildFiles(refusals, findings))
        {
            var fileName = Path.GetFileName(file);

            if ((fileName.EndsWith("RefusalFields.generated.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "RefusalFields.generated.cs".Length)
                || (fileName.EndsWith("RefusalFields.cs", StringComparison.OrdinalIgnoreCase)
                    && fileName.Length > "RefusalFields.cs".Length))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'WebApi/Refusals/', which holds only '*RefusalFields.generated.cs' and '*RefusalFields.cs' files.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under one generated wiring folder, which holds files only, and every file in it outside its admitted generated files.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute folder that holds the generated wiring files.</param>
    /// <param name="kind">The folder kind as printed in a finding, such as Telemetry, Security or Refusals.</param>
    /// <param name="admitted">The admitted file names, matched without regard to case.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckGeneratedWiringLevel(ConsumerConfig config, string folder, string kind, string[] admitted, List<Finding> findings)
    {
        foreach (var child in ChildFolders(folder, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in '{kind}/', which holds files only.", child, 1, null));
        }

        var held = string.Join(", ", admitted.Select(name => $"'{name}'"));

        foreach (var file in ChildFiles(folder, findings))
        {
            var fileName = Path.GetFileName(file);

            if (admitted.Any(name => string.Equals(fileName, name, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{kind}/', which holds only {held}.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under a module Startup folder, which holds files only, and every file in it outside the startup validators, checks, options validators, module initializers and generated files, including the generated module wiring file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="startup">The absolute Startup folder of one module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStartupLevel(ConsumerConfig config, string startup, List<Finding> findings)
    {
        // Generated files sit here beside the startup validators: the module wiring
        // files '{Module}ModuleWiring.generated.cs', '{Module}RefusalWiring.generated.cs',
        // '{Module}MessageContracts.generated.cs' and the standalone records
        // '{Module}MessageContract.generated.cs' and '{Module}RefusalProblemEntry.generated.cs'.
        foreach (var child in ChildFolders(startup, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Startup/', which holds files only.", child, 1, null));
        }

        foreach (var file in ChildFiles(startup, findings))
        {
            var fileName = Path.GetFileName(file);

            if (!fileName.EndsWith("StartupValidator.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("StartupValidator.generated.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("StartupCheck.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("StartupCheck.generated.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("OptionsValidator.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("OptionsValidator.generated.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("ModuleInitializer.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("ModuleInitializer.generated.cs", StringComparison.Ordinal)
                && !fileName.EndsWith(".generated.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Startup/', which holds only '*StartupValidator.cs', '*StartupCheck.cs', '*OptionsValidator.cs', '*ModuleInitializer.cs' and generated files.", file, 1, null));
            }
        }
    }

    /// <summary>Checks one use case folder against the closed set of its layer: an Application folder with its inputs, outputs and definitions, a WebApi folder with its endpoint and transport models, or an Mcp folder with its tool and tool models.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under Application UseCases, WebApi or Mcp.</param>
    /// <param name="layer">The layer folder holding the use case folder: Application, WebApi or Mcp.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckUseCaseFolder(ConsumerConfig config, string useCase, string layer, List<Finding> findings, ProjectModel? model = null)
    {
        if (string.Equals(layer, "Application", StringComparison.OrdinalIgnoreCase))
        {
            CheckApplicationUseCaseFolder(config, useCase, findings, model);
        }
        else if (string.Equals(layer, "WebApi", StringComparison.OrdinalIgnoreCase))
        {
            CheckWebApiUseCaseFolder(config, useCase, findings, model);
        }
        else if (string.Equals(layer, "ModuleApi", StringComparison.OrdinalIgnoreCase))
        {
            CheckModuleApiUseCaseFolder(config, useCase, findings, model);
        }
        else
        {
            CheckMcpUseCaseFolder(config, useCase, findings, model);
        }
    }

    /// <summary>File name suffixes of the actor files one Application use case folder holds at its root: the handler, validator, mappings, and parser entries of the use case root suffixes.</summary>
    private static readonly string[] ActorRootSuffixes =
    [
        .. ApplicationUseCaseRootSuffixes.Where(suffix => suffix is "Handler.cs" or "Validator.cs" or "Parser.cs" or "Mappings.cs"),
        "Handler.generated.cs",
        "Validator.generated.cs",
        "Parser.generated.cs",
        "Parsed.generated.cs",
        "Mappings.generated.cs",
    ];

    /// <summary>Reports the layout of one Application use case folder: any subfolder outside Inputs, Outputs and Definitions, each message or result beside the actor, each invented helper or flat sub-type, and each nested record inside its messages and results. Inputs, Outputs and Definitions are the only allowed homes for sub-types, and each exists only when it holds a part.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under Application UseCases.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckApplicationUseCaseFolder(ConsumerConfig config, string useCase, List<Finding> findings, ProjectModel? model = null)
    {
        var name = Path.GetFileName(useCase);
        var children = ChildFolders(useCase, findings);

        foreach (var child in children)
        {
            var part = Path.GetFileName(child);

            if (!ApplicationUseCaseSubFolders.Contains(part))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in use case '{name}', which holds only 'Inputs/', 'Outputs/' and 'Definitions/'.", child, 1, null));
                continue;
            }

            if (string.Equals(part, "Inputs", StringComparison.OrdinalIgnoreCase))
            {
                CheckApplicationInputsLevel(config, child, name, findings);
            }
            else if (string.Equals(part, "Outputs", StringComparison.OrdinalIgnoreCase))
            {
                CheckApplicationOutputsLevel(config, child, name, findings);
            }
            else if (string.Equals(part, "Definitions", StringComparison.OrdinalIgnoreCase))
            {
                CheckApplicationDefinitionsLevel(config, child, name, findings);
            }
            else
            {
                CheckLayerPartLevel(config, child, part, findings);
            }
        }

        var files = ChildFiles(useCase, findings);

        CheckUngrouped(config, useCase, children, "keep the use case folder flat and small, so move fan-out into a job", findings, [".cs"], files);

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);
            var normalizedFileName = fileName.EndsWith(".generated.cs", StringComparison.Ordinal)
                ? fileName[..^".generated.cs".Length] + ".cs"
                : fileName;

            if (HelperSuffixes.Any(suffix => normalizedFileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' is an invented helper; its type moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
                continue;
            }

            if (normalizedFileName.EndsWith("Endpoint.cs", StringComparison.Ordinal)
                || TransportSuffixes.Any(suffix => normalizedFileName.EndsWith(suffix, StringComparison.Ordinal))
                || normalizedFileName.EndsWith("McpTool.cs", StringComparison.Ordinal)
                || fileName.Contains("McpTool", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' is a transport type, which sits in WebApi/ or Mcp/, not Application/.", file, 1, null));
                continue;
            }

            if (normalizedFileName.EndsWith("Command.cs", StringComparison.Ordinal)
                || normalizedFileName.EndsWith("Query.cs", StringComparison.Ordinal)
                || normalizedFileName.EndsWith("CommandResult.cs", StringComparison.Ordinal)
                || normalizedFileName.EndsWith("QueryResult.cs", StringComparison.Ordinal)
                || normalizedFileName.StartsWith(name + "Command", StringComparison.Ordinal)
                || normalizedFileName.StartsWith(name + "Query", StringComparison.Ordinal))
            {
                if (!fileName.StartsWith(name, StringComparison.Ordinal))
                {
                    findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in use case '{name}', which holds only '{name}' files.", file, 1, null));
                }

                continue;
            }

            if (!ActorRootSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal) || normalizedFileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits flat in use case '{name}'; keep files prefixed with '{name}' or place sub-types in 'Inputs/' or 'Outputs/'.", file, 1, null));
                continue;
            }

            if (!fileName.StartsWith(name, StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in use case '{name}', which holds only '{name}' actor files at its root.", file, 1, null));
                continue;
            }

            foreach (var nested in NestedTypesOf(file, model))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every message file under one Application Inputs folder that names no use case command, query or parsed input: the folder holds the top-level message with its input sub-parts and the optional Parsed{UseCase}.cs under the use case name.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="inputs">The absolute Inputs folder under an Application use case folder.</param>
    /// <param name="useCase">The use case folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckApplicationInputsLevel(ConsumerConfig config, string inputs, string useCase, List<Finding> findings)
    {
        var files = ChildFiles(inputs, findings);

        CheckLayerPartLevel(config, inputs, "Inputs", findings, files, useCase, "application-inputs");
        CheckPartFiles(config, inputs, "Inputs", useCase, "application-inputs", findings, files);
    }

    /// <summary>Reports every result file under one Application Outputs folder that names no use case command or query result: the folder holds the top-level result with its output sub-parts under the use case name.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="outputs">The absolute Outputs folder under an Application use case folder.</param>
    /// <param name="useCase">The use case folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckApplicationOutputsLevel(ConsumerConfig config, string outputs, string useCase, List<Finding> findings)
    {
        var files = ChildFiles(outputs, findings);

        CheckLayerPartLevel(config, outputs, "Outputs", findings, files, useCase, "application-outputs");
        CheckPartFiles(config, outputs, "Outputs", useCase, "application-outputs", findings, files);
    }

    /// <summary>Reports every definition file under one Application Definitions folder that names no use case pipeline definition: the folder holds pipeline definitions under the use case name, each hand-written in its own file with a PascalCase concern or in its own synced per-concern generated file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="definitions">The absolute Definitions folder under an Application use case folder.</param>
    /// <param name="useCase">The use case folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckApplicationDefinitionsLevel(ConsumerConfig config, string definitions, string useCase, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, definitions, "use case subfolder", findings);

        foreach (var file in ChildFiles(definitions, findings))
        {
            var fileName = Path.GetFileName(file);
            var generated = IsGeneratedDefinition(fileName, useCase + "Command")
                || IsGeneratedDefinition(fileName, useCase + "Query");
            var handWritten = IsHandWrittenDefinition(fileName, useCase + "Command")
                || IsHandWrittenDefinition(fileName, useCase + "Query");

            if (!generated && !handWritten)
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Definitions/', which holds only '{useCase}(Command|Query)<Concern>Definition.cs' and '{useCase}(Command|Query)<Concern>Definition.generated.cs'.", file, 1, null));
            }
        }
    }

    /// <summary>Decides whether a file name is a hand-written pipeline definition for one message: the message name, a non-empty PascalCase ASCII concern, and the Definition suffix.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="message">The use case message name, such as BorrowCopyCommand.</param>
    /// <returns>True when the file name names one pipeline definition of the message.</returns>
    private static bool IsHandWrittenDefinition(string fileName, string message)
    {
        const string suffix = "Definition.cs";
        var concernLength = fileName.Length - message.Length - suffix.Length;

        if (concernLength <= 0
            || !fileName.StartsWith(message, StringComparison.Ordinal)
            || !fileName.EndsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        return IsPascalCaseConcern(fileName.AsSpan(message.Length, concernLength));
    }

    /// <summary>Decides whether a file name is a generated pipeline definition for one message: the message name, a non-empty PascalCase ASCII concern, and the generated Definition suffix.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="message">The use case message name, such as BorrowCopyCommand.</param>
    /// <returns>True when the file name names one generated pipeline definition of the message.</returns>
    private static bool IsGeneratedDefinition(string fileName, string message)
    {
        const string suffix = "Definition.generated.cs";
        var concernLength = fileName.Length - message.Length - suffix.Length;

        if (concernLength <= 0
            || !fileName.StartsWith(message, StringComparison.Ordinal)
            || !fileName.EndsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        return IsPascalCaseConcern(fileName.AsSpan(message.Length, concernLength));
    }

    /// <summary>Decides whether a pipeline definition concern is a non-empty PascalCase ASCII identifier.</summary>
    /// <param name="concern">The concern named between the message and the Definition suffix.</param>
    /// <returns>True when the concern starts with an upper-case ASCII letter and holds only ASCII letters and digits.</returns>
    private static bool IsPascalCaseConcern(ReadOnlySpan<char> concern)
    {
        if (concern.Length == 0 || concern[0] is not (>= 'A' and <= 'Z'))
        {
            return false;
        }

        foreach (var character in concern)
        {
            if (character is not ((>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9')))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reports the layout of one WebApi use case folder: any subfolder outside Requests and Responses, each file outside the endpoint and its sealed generated endpoint contract, permissions and refusal codes files, each request or response beside the endpoint, each Mcp tool inside WebApi, and each nested record inside its transport models. Requests and Responses are the only allowed homes for transport sub-types, and each exists only when it holds a part.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under WebApi.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckWebApiUseCaseFolder(ConsumerConfig config, string useCase, List<Finding> findings, ProjectModel? model = null)
    {
        var name = Path.GetFileName(useCase);
        var children = ChildFolders(useCase, findings);

        foreach (var child in children)
        {
            var part = Path.GetFileName(child);

            if (!WebApiUseCaseSubFolders.Contains(part))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in use case '{name}', which holds only 'Requests/' and 'Responses/'.", child, 1, null));
                continue;
            }

            if (string.Equals(part, "Requests", StringComparison.OrdinalIgnoreCase))
            {
                CheckWebApiRequestsLevel(config, child, name, findings);
            }
            else
            {
                CheckWebApiResponsesLevel(config, child, name, findings);
            }
        }

        var files = ChildFiles(useCase, findings);

        CheckUngrouped(config, useCase, children, "keep the use case folder flat and small, so move fan-out into a job", findings, [".cs"], files);

        var endpoint = name + "Endpoint.cs";
        var generatedEndpoint = name + "Endpoint.generated.cs";
        var endpointContract = name + "EndpointContract.generated.cs";
        var permissions = name + "Permissions.generated.cs";
        var refusalCodes = name + "RefusalCodes.generated.cs";

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);

            if (fileName.Contains("Mcp", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an Mcp tool, which sits in Mcp/, not WebApi/.", file, 1, null));
                continue;
            }

            if (fileName.StartsWith(name + "Request", StringComparison.Ordinal)
                || fileName.StartsWith(name + "Response", StringComparison.Ordinal)
                || fileName.StartsWith(name + "QueryString", StringComparison.Ordinal)
                || string.Equals(fileName, name + "Route.cs", StringComparison.Ordinal))
            {
                continue;
            }

            if (string.Equals(fileName, endpointContract, StringComparison.Ordinal)
                || string.Equals(fileName, permissions, StringComparison.Ordinal)
                || string.Equals(fileName, refusalCodes, StringComparison.Ordinal)
                || string.Equals(fileName, generatedEndpoint, StringComparison.Ordinal))
            {
                continue;
            }

            if (!string.Equals(fileName, endpoint, StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in use case '{name}', which holds only '{endpoint}', '{name}Request*.cs', '{name}Response*.cs', 'Requests/' and 'Responses/'.", file, 1, null));
                continue;
            }

            foreach (var nested in NestedTypesOf(file, model))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into 'Requests/' or 'Responses/' under its use case name.", file, 1, null));
            }

            if (FileTextContains(file, "IMcpTool", model))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' carries an Mcp tool, which sits in Mcp/, not WebApi/.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every transport file under one WebApi Requests folder that names no use case route, query string or request: the folder holds inbound HTTP bindings under the use case name.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="requests">The absolute Requests folder under a WebApi use case folder.</param>
    /// <param name="useCase">The use case folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckWebApiRequestsLevel(ConsumerConfig config, string requests, string useCase, List<Finding> findings)
    {
        var files = ChildFiles(requests, findings);

        CheckLayerPartLevel(config, requests, "Requests", findings, files, useCase, "webapi-requests");
        CheckPartFiles(config, requests, "Requests", useCase, "webapi-requests", findings, files);
    }

    /// <summary>Reports every transport file under one WebApi Responses folder that names no use case response: the folder holds the top-level response with its response sub-parts under the use case name.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="responses">The absolute Responses folder under a WebApi use case folder.</param>
    /// <param name="useCase">The use case folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckWebApiResponsesLevel(ConsumerConfig config, string responses, string useCase, List<Finding> findings)
    {
        var files = ChildFiles(responses, findings);

        CheckLayerPartLevel(config, responses, "Responses", findings, files, useCase, "webapi-responses");
        CheckPartFiles(config, responses, "Responses", useCase, "webapi-responses", findings, files);
    }

    /// <summary>Reports the layout of one ModuleApi use case folder: files only, holding the use case's operation handler, optional validator, and optional mappings, with operation contracts placed in Contracts rather than ModuleApi.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under ModuleApi.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckModuleApiUseCaseFolder(ConsumerConfig config, string useCase, List<Finding> findings, ProjectModel? model = null)
    {
        var name = Path.GetFileName(useCase);
        CheckUseCaseFilesOnly(config, useCase, "ModuleApi use case", findings);

        var files = ChildFiles(useCase, findings);
        CheckUngrouped(config, useCase, [], "keep each ModuleApi adapter slice focused on one operation", findings, [".cs"], files);

        var handler = name + "OperationHandler.cs";
        var validator = name + "OperationValidator.cs";
        var mappings = name + "Mappings.cs";

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);

            if (OperationSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds a public operation contract inside ModuleApi/; place '*Operation.cs' and '*OperationResult.cs' in the module's Contracts project.", file, 1, null));
                continue;
            }

            if (!string.Equals(fileName, handler, StringComparison.Ordinal)
                && !string.Equals(fileName, validator, StringComparison.Ordinal)
                && !string.Equals(fileName, mappings, StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in ModuleApi use case '{name}', which holds only '{handler}', '{validator}' and '{mappings}'.", file, 1, null));
                continue;
            }

            foreach (var nested in NestedTypesOf(file, model))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; move public contract types into the module's Contracts project.", file, 1, null));
            }
        }
    }

    /// <summary>Reports the layout of one Mcp use case folder: any subfolder outside Inputs and Outputs, each file outside the use case tool, each tool model outside its part folder, and each nested record inside its tool models.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under Mcp.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    private static void CheckMcpUseCaseFolder(ConsumerConfig config, string useCase, List<Finding> findings, ProjectModel? model = null)
    {
        var name = Path.GetFileName(useCase);
        var children = ChildFolders(useCase, findings);

        foreach (var child in children)
        {
            var part = Path.GetFileName(child);

            if (!McpUseCaseSubFolders.Contains(part))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in use case '{name}', which holds only 'Inputs/' and 'Outputs/'.", child, 1, null));
                continue;
            }

            var partFiles = ChildFiles(child, findings);
            var kind = string.Equals(part, "Inputs", StringComparison.OrdinalIgnoreCase) ? "mcp-inputs" : "mcp-outputs";

            CheckLayerPartLevel(config, child, part, findings, partFiles, name, kind);
            CheckPartFiles(config, child, part, name, kind, findings, partFiles);
        }

        var tool = name + "McpTool.cs";
        var generatedTool = name + "McpTool.generated.cs";
        var files = ChildFiles(useCase, findings);

        CheckUngrouped(config, useCase, children, "keep the use case folder flat and small, so move fan-out into a job", findings, [".cs"], files);

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);

            if (!string.Equals(fileName, tool, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(fileName, generatedTool, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits flat in use case '{name}'; its sub-type moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
                continue;
            }

            foreach (var nested in NestedTypesOf(file, model))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into 'Inputs/' or 'Outputs/' under its use case name.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every file under one use case part folder, or under one of its concept subfolders, that names no part file of the layer the part belongs to.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="part">The absolute part folder, or one of its concept subfolders.</param>
    /// <param name="partName">The part folder name as written on disk, for the finding text.</param>
    /// <param name="useCase">The use case folder name as written on disk.</param>
    /// <param name="kind">The part kind: application-inputs, application-outputs, webapi-requests, webapi-responses, mcp-inputs or mcp-outputs.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="files">The files directly in the folder.</param>
    private static void CheckPartFiles(ConsumerConfig config, string part, string partName, string useCase, string kind, List<Finding> findings, List<string> files)
    {
        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);

            switch (kind)
            {
                case "application-inputs":
                {
                    var isCommand = fileName.StartsWith(useCase + "Command", StringComparison.Ordinal)
                        || fileName.StartsWith("I" + useCase + "Command", StringComparison.Ordinal);
                    var isQuery = fileName.StartsWith(useCase + "Query", StringComparison.Ordinal)
                        || fileName.StartsWith("I" + useCase + "Query", StringComparison.Ordinal);
                    var isParsed = string.Equals(fileName, "Parsed" + useCase + ".cs", StringComparison.Ordinal);

                    if (!isCommand && !isQuery && !isParsed)
                    {
                        findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{partName}/', which holds only '{useCase}Command.cs', '{useCase}Query.cs' and 'Parsed{useCase}.cs' with its input sub-parts.", file, 1, null));
                    }

                    break;
                }

                case "application-outputs":
                {
                    var isCommand = fileName.StartsWith(useCase + "CommandResult", StringComparison.Ordinal);
                    var isQuery = fileName.StartsWith(useCase + "QueryResult", StringComparison.Ordinal);

                    if (!isCommand && !isQuery)
                    {
                        findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{partName}/', which holds only '{useCase}CommandResult.cs' or '{useCase}QueryResult.cs' with its output sub-parts.", file, 1, null));
                    }

                    break;
                }

                case "webapi-requests":
                {
                    var isRoute = string.Equals(fileName, useCase + "Route.cs", StringComparison.Ordinal)
                        || string.Equals(fileName, useCase + "Route.generated.cs", StringComparison.Ordinal);
                    var isQuery = fileName.StartsWith(useCase + "QueryString", StringComparison.Ordinal);
                    var isRequest = fileName.StartsWith(useCase + "Request", StringComparison.Ordinal);

                    if (!isRoute && !isQuery && !isRequest)
                    {
                        findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{partName}/', which holds only '{useCase}Route.cs', '{useCase}QueryString*.cs' and '{useCase}Request*.cs'.", file, 1, null));
                    }

                    break;
                }

                case "webapi-responses":
                    if (!fileName.StartsWith(useCase + "Response", StringComparison.Ordinal))
                    {
                        findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{partName}/', which holds only '{useCase}Response.cs' with its response sub-parts.", file, 1, null));
                    }

                    break;

                case "mcp-inputs":
                case "mcp-outputs":
                {
                    var expected = string.Equals(kind, "mcp-inputs", StringComparison.Ordinal)
                        ? useCase + "McpToolInput"
                        : useCase + "McpToolOutput";

                    if (!fileName.StartsWith(expected, StringComparison.Ordinal))
                    {
                        findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{partName}/', which holds only '{expected}*.cs'.", file, 1, null));
                    }

                    break;
                }
            }
        }
    }

    /// <summary>Reports every concept subfolder under one use case part folder while the part holds no more than ten files directly, every folder under a concept subfolder, which holds files only, and every file in a concept subfolder that names no part file of the part folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="part">The absolute Inputs, Outputs, Requests or Responses folder under a use case folder.</param>
    /// <param name="partName">The part folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckLayerPartLevel(ConsumerConfig config, string part, string partName, List<Finding> findings)
    {
        CheckLayerPartLevel(config, part, partName, findings, ChildFiles(part, findings), null, null);
    }

    /// <summary>Reports every concept subfolder under one use case part folder while the part holds no more than ten files directly, every folder under a concept subfolder, which holds files only, and every file in a concept subfolder that names no part file of the part folder, from files the caller already read.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="part">The absolute Inputs, Outputs, Requests or Responses folder under a use case folder.</param>
    /// <param name="partName">The part folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="files">The files directly in the part folder.</param>
    /// <param name="useCase">The use case folder name as written on disk, or null when the part names no use case files.</param>
    /// <param name="kind">The part kind the concept subfolder files keep, or null when it names none.</param>
    private static void CheckLayerPartLevel(ConsumerConfig config, string part, string partName, List<Finding> findings, List<string> files, string? useCase = null, string? kind = null)
    {
        var direct = files.Count(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));

        foreach (var child in ChildFolders(part, findings))
        {
            var name = Path.GetFileName(child);

            if (direct <= ConceptSubfolderThreshold || !Naming.Pascal(name).Equals(name, StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in '{partName}/', which holds files only until it groups past {ConceptSubfolderThreshold} files into concept subfolders.", child, 1, null));
                continue;
            }

            CheckUseCaseFilesOnly(config, child, "use case subfolder", findings);

            if (useCase is not null && kind is not null)
            {
                CheckPartFiles(config, child, partName, useCase, kind, findings, ChildFiles(child, findings));
            }
        }
    }

    /// <summary>Whether the file states the text anywhere in its bytes: a light read for a marker interface a layer never holds.</summary>
    /// <param name="file">The absolute file to read.</param>
    /// <param name="text">The marker text as written in code.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees, or null when the caller holds none.</param>
    /// <returns>True when the file contains the text; otherwise false.</returns>
    private static bool FileTextContains(string file, string text, ProjectModel? model = null)
    {
        try
        {
            return File.Exists(file) && TextOf(model, file).Contains(text, StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
