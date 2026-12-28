using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.NamespacePlacement;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the domain: the module Domain folder with one plural folder per declared aggregate, the module rulebook tables beside them, and each aggregate with its fixed grouping folders.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Reports every folder under a module Domain folder that names no declared aggregate of the module and no module rulebook folder, and every file directly in Domain/: one plural folder per declared aggregate, so a singular folder reports too.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="domain">The absolute Domain folder of one module.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregates">The declared aggregates by module, aggregate folder and expected plural folder.</param>
    /// <param name="useCases">The declared use cases by module, aggregate and name.</param>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    /// <param name="aggregateMarked">The expected aggregate folder per file whose marks name an aggregate-homed aggregate, event or rule.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDomainLevel(ConsumerConfig config, string domain, string moduleName, IReadOnlyList<(string Module, string Aggregate, string Expected)> aggregates, IReadOnlyList<(string Module, string? Aggregate, string Name)> useCases, ProjectModel model, IReadOnlyDictionary<string, string> aggregateMarked, List<Finding> findings)
    {
        foreach (var child in ChildFolders(domain, findings))
        {
            var name = Path.GetFileName(child);

            if (RetiredDomainBucketFolders.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' uses retired technical-bucket name '{name}/'; place single-file shared value objects directly in 'Domain/' or group multi-file concepts into 'Domain/<Concept>/'.", child, 1, null));
                continue;
            }

            if (string.Equals(name, "Services", StringComparison.OrdinalIgnoreCase))
            {
                CheckDomainServicesLevel(config, child, findings);
                continue;
            }

            if (string.Equals(name, "Exceptions", StringComparison.OrdinalIgnoreCase))
            {
                CheckModuleSharedExceptionsLevel(config, child, findings);
                continue;
            }

            if (string.Equals(name, "Rulebooks", StringComparison.OrdinalIgnoreCase))
            {
                CheckModuleRulebooksLevel(config, child, findings);
                continue;
            }

            if (aggregates.Count == 0 || aggregates.Any(aggregate => SameName(moduleName, aggregate.Module) && SameName(name, aggregate.Expected)))
            {
                CheckAggregateLevel(config, child, moduleName, useCases, model, findings);
                continue;
            }

            if (IsConceptFolder(name))
            {
                CheckModuleConceptFolderLevel(config, child, findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names neither a declared aggregate nor a PascalCase shared concept folder.", child, 1, null));
        }

        CheckCodeFilesOnly(config, domain, findings);

        foreach (var file in ChildFiles(domain, findings))
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (aggregateMarked.TryGetValue(file, out var expected))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Domain/, but its types belong to an aggregate; move them into '{expected}/'.", file, 1, null));
            }
        }

        CheckSharedTypePlacement(config, domain, findings, model);
    }

    /// <summary>Reports every folder under one aggregate in Domain outside its grouping folders, every exception file beside the root instead of its Exceptions folder, every event file outside its Events folder, every state file beside the root instead of its States folder, and the aggregate past 12 files beside its grouping folders.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="aggregate">The absolute aggregate folder under Domain.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="useCases">The declared use cases by module, aggregate and name.</param>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAggregateLevel(ConsumerConfig config, string aggregate, string moduleName, IReadOnlyList<(string Module, string? Aggregate, string Name)> useCases, ProjectModel model, List<Finding> findings)
    {
        CheckCodeFilesOnly(config, aggregate, findings);
        var children = ChildFolders(aggregate, findings);
        var aggregateName = Path.GetFileName(aggregate);
        var root = SingularOf(aggregateName);

        foreach (var child in children)
        {
            var name = Path.GetFileName(child);

            if (RetiredDomainBucketFolders.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' uses retired technical-bucket name '{name}/'; place single-file value objects beside the aggregate root or group multi-file concepts into '{aggregateName}/<Concept>/'.", child, 1, null));
                continue;
            }

            if (string.Equals(name, "Exceptions", StringComparison.OrdinalIgnoreCase))
            {
                CheckExceptionsLevel(config, child, root, findings);
            }
            else if (string.Equals(name, "Events", StringComparison.OrdinalIgnoreCase))
            {
                CheckEventsLevel(config, child, root, findings);
            }
            else if (string.Equals(name, "States", StringComparison.OrdinalIgnoreCase))
            {
                CheckStatesLevel(config, child, root, findings);
            }
            else if (string.Equals(name, "Identifiers", StringComparison.OrdinalIgnoreCase))
            {
                CheckIdentifiersLevel(config, child, root, findings);
            }
            else if (string.Equals(name, "Policies", StringComparison.OrdinalIgnoreCase))
            {
                CheckPoliciesLevel(config, child, root, findings);
            }
            else if (string.Equals(name, "UseCases", StringComparison.OrdinalIgnoreCase))
            {
                CheckDomainUseCasesLevel(config, child, moduleName, aggregateName, useCases, model, findings);
            }
            else if (IsConceptFolder(name))
            {
                CheckAggregateConceptFolderLevel(config, child, root, findings);
            }
            else
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names neither a Domain grouping folder nor a PascalCase concept folder.", child, 1, null));
            }
        }

        foreach (var file in ChildFiles(aggregate, findings))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith("Exception.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an exception beside its aggregate root; it belongs in 'Exceptions/'.", file, 1, null));
            }
            else if (fileName.EndsWith("Event.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an event outside its Events/ folder; it belongs in 'Events/'.", file, 1, null));
            }
            else if (fileName.EndsWith("State.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds a state beside its aggregate root; it belongs in 'States/'.", file, 1, null));
            }
            else if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                CheckAggregateRootPrefix(config, file, fileName, root, findings);
            }
        }

        CheckStoreInterfaces(config, aggregate, findings);

        if (children.Any(child => string.Equals(Path.GetFileName(child), "UseCases", StringComparison.OrdinalIgnoreCase)))
        {
            CheckLooseUseCasePartials(config, aggregate, model, findings);
        }

        CheckUngrouped(config, aggregate, children, "group them into States/, Entities/, Values/, Events/, Exceptions/, Policies/ or UseCases/", findings, [".cs"]);
    }

    /// <summary>Reports every folder under one aggregate UseCases folder that names no declared use case of the aggregate in exact PascalCase, every file directly beside them, and every use case folder whose marks name more than one use case or name another use case.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCasesRoot">The absolute UseCases folder under one aggregate.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregate">The aggregate folder name as written on disk.</param>
    /// <param name="declared">The declared use cases by module, aggregate and name.</param>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDomainUseCasesLevel(ConsumerConfig config, string useCasesRoot, string moduleName, string aggregate, IReadOnlyList<(string Module, string? Aggregate, string Name)> declared, ProjectModel model, List<Finding> findings)
    {
        var owned = declared
            .Where(useCase => SameName(moduleName, useCase.Module) && useCase.Aggregate is not null && SameAggregate(aggregate, useCase.Aggregate))
            .Select(useCase => Naming.Pascal(useCase.Name))
            .Concat(WritingUseCases(model, moduleName, aggregate))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var child in ChildFolders(useCasesRoot, findings))
        {
            var name = Path.GetFileName(child);

            if (!owned.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no declared use case of aggregate '{aggregate}'; a Domain UseCases/ folder holds one folder per declared use case in exact PascalCase.", child, 1, null));
                continue;
            }

            CheckDomainUseCaseFolder(config, child, model, findings);
        }

        foreach (var file in ChildFiles(useCasesRoot, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in UseCases/, which holds only one folder per declared use case.", file, 1, null));
        }
    }

    /// <summary>The PascalCase names of the use cases of one module that write an aggregate without being declared on it: a use case declared on another aggregate whose writes field names this one also takes a folder under this aggregate's UseCases/.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregate">The aggregate folder name under Domain.</param>
    /// <returns>The use case folder names the writes fields allow.</returns>
    private static IEnumerable<string> WritingUseCases(ProjectModel model, string moduleName, string aggregate)
    {
        foreach (var record in model.Records)
        {
            if (record.Type != RecordTypes.UseCase || record.Module is null || !SameName(moduleName, record.Module))
            {
                continue;
            }

            foreach (var written in record.Ids(RecordFields.Writes))
            {
                if (model.ById.TryGetValue(written, out var target)
                    && PathOf(target).Aggregate is { } targetAggregate
                    && SameAggregate(aggregate, targetAggregate)
                    && PathOf(record).Name is { } useCaseName)
                {
                    yield return Naming.Pascal(useCaseName);
                }
            }
        }
    }

    /// <summary>Reports a Domain use case folder whose implements marks name more than one use case or name a use case its folder does not name, and every folder under it, which holds files only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute use case folder under a Domain UseCases folder.</param>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDomainUseCaseFolder(ConsumerConfig config, string folder, ProjectModel model, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, folder, "use case", findings);
        CheckCodeFilesOnly(config, folder, findings);

        var marked = ImplementsUseCasesOf(model, folder).ToList();

        if (marked.Count > 1)
        {
            var held = string.Join(", ", marked.Order(StringComparer.Ordinal).Select(id => $"'{id}'"));
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, folder)}' carries implements marks for {marked.Count} use cases ({held}); a Domain use case folder holds one use case.", folder, 1, null));
            return;
        }

        if (marked.Count == 1
            && Identifiers.TrySplit(marked[0], out _, out _, out var useName)
            && useName.Length > 0
            && !string.Equals(Path.GetFileName(folder), Naming.Pascal(useName), StringComparison.Ordinal))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, folder)}' carries the implements mark '{marked[0]}', which names another use case.", folder, 1, null));
        }
    }

    /// <summary>Reports every dotted partial beside one aggregate root once the aggregate groups its state-changing methods under UseCases/: the root keeps its own files, including the generated companion of the root itself, and every Root.Part file lives in its use case folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="aggregate">The absolute aggregate folder under Domain.</param>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckLooseUseCasePartials(ConsumerConfig config, string aggregate, ProjectModel model, List<Finding> findings)
    {
        foreach (var file in ChildFiles(aggregate, findings))
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var stem = Path.GetFileName(file)[..^".cs".Length];

            if (stem.EndsWith(".generated", StringComparison.OrdinalIgnoreCase))
            {
                stem = stem[..^".generated".Length];
            }

            if (!stem.Contains('.', StringComparison.Ordinal))
            {
                continue;
            }

            var marked = model.Code.Elements
                .Where(element => string.Equals(element.File, file, StringComparison.OrdinalIgnoreCase))
                .SelectMany(element => element.Marks)
                .Where(mark => mark.Verb == MarkVerb.Implements && mark.RecordId.StartsWith(RecordTypes.UseCase + "/", StringComparison.Ordinal))
                .Select(mark => mark.RecordId)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (marked.Count > 0)
            {
                var home = Identifiers.TrySplit(marked[0], out _, out _, out var useName) && useName.Length > 0
                    ? $"UseCases/{Naming.Pascal(useName)}/"
                    : "UseCases/";

                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' carries the implements mark '{marked[0]}' outside UseCases/; it belongs in '{home}'.", file, 1, null));
            }
            else
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in '{Path.GetFileName(aggregate)}/', which holds only the root files once 'UseCases/' exists; move it into its use case folder under 'UseCases/'.", file, 1, null));
            }
        }
    }

    /// <summary>The distinct use case identifiers the implements marks name under one Domain use case folder.</summary>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    /// <param name="folder">The absolute use case folder under a Domain UseCases folder.</param>
    /// <returns>The distinct use case identifiers in no fixed order.</returns>
    private static IEnumerable<string> ImplementsUseCasesOf(ProjectModel model, string folder)
    {
        var prefix = folder + Path.DirectorySeparatorChar;

        return model.Code.Elements
            .Where(element => element.File.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .SelectMany(element => element.Marks)
            .Where(mark => mark.Verb == MarkVerb.Implements && mark.RecordId.StartsWith(RecordTypes.UseCase + "/", StringComparison.Ordinal))
            .Select(mark => mark.RecordId)
            .Distinct(StringComparer.Ordinal);
    }

    /// <summary>Reports a second store interface beside one aggregate root: the repository interface is the aggregate's only store interface.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="aggregate">The absolute aggregate folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStoreInterfaces(ConsumerConfig config, string aggregate, List<Finding> findings)
    {
        var faces = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in ChildFiles(aggregate, findings))
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var face in InterfacesOf(file))
            {
                if (face.Name.EndsWith("Repository", StringComparison.Ordinal))
                {
                    faces.Add(face.Name);
                }
            }
        }

        if (faces.Count > 1)
        {
            var held = string.Join(", ", faces.Order(StringComparer.Ordinal).Select(face => $"'{face}'"));
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, aggregate)}' declares {faces.Count} store interfaces ({held}); the repository interface is the aggregate's only store interface.", aggregate, 1, null));
        }
    }

    /// <summary>Reports every event or exception file under one States or Entities grouping, which holds aggregate parts only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="grouping">The absolute grouping folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckGroupingEventFiles(ConsumerConfig config, string grouping, List<Finding> findings)
    {
        foreach (var file in ChildFiles(grouping, findings))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith("Exception.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an exception outside its Exceptions/ folder; it belongs in 'Exceptions/'.", file, 1, null));
            }
            else if (fileName.EndsWith("Event.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an event outside its Events/ folder; it belongs in 'Events/'.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every file under one aggregate root that names no aggregate root prefix: every type under the aggregate folder starts with the singular aggregate root.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="file">The absolute file under the aggregate folder.</param>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAggregateRootPrefix(ConsumerConfig config, string file, string fileName, string root, List<Finding> findings)
    {
        if (!fileName.StartsWith(root, StringComparison.Ordinal)
            && !fileName.StartsWith("I" + root, StringComparison.Ordinal))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' names no aggregate root prefix; every type under '{root}' starts with '{root}'.", file, 1, null));
        }
    }

    /// <summary>The file name a grouping suffix check judges: a synced generated file judges by the hand-written name it generates, so <c>HealthCheckState.generated.cs</c> judges as <c>HealthCheckState.cs</c>.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <returns>The name with any <c>.generated</c> segment before the extension removed.</returns>
    private static string CheckedFileName(string fileName) =>
        fileName.EndsWith(".generated.cs", StringComparison.Ordinal)
            ? fileName[..^".generated.cs".Length] + ".cs"
            : fileName;

    /// <summary>Reports every subfolder under one aggregate Events folder, which stays flat, every exception file under it, every event file that names no aggregate root prefix or domain event suffix, and every nested type in an event or payload file: payload records stand alone as top-level files beside their event.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="events">The absolute Events folder under Domain.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckEventsLevel(ConsumerConfig config, string events, string root, List<Finding> findings)
    {
        foreach (var child in ChildFolders(events, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Events/', which stays flat and holds only '<Root><Fact>DomainEvent.cs' files and their standalone payload files.", child, 1, null));
        }

        CheckEventsFiles(config, events, root, findings);
    }

    /// <summary>Whether a file name is a standalone domain event payload file: a generated or hand-written file starting with the aggregate root, containing DomainEvent, and naming a part beyond the root, such as a payload record hoisted out of its event. Every hoisted payload record takes its event type name plus a part, and every event type name contains DomainEvent, so a file without DomainEvent in its name is never a payload file.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <returns>True when the file is a standalone payload file of the aggregate; otherwise false.</returns>
    private static bool IsDomainEventPayloadFile(string fileName, string root)
    {
        if (!fileName.StartsWith(root, StringComparison.Ordinal)
            || !fileName.Contains("DomainEvent", StringComparison.Ordinal))
        {
            return false;
        }

        if (fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return fileName.Length > root.Length + ".generated.cs".Length;
        }

        return fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            && fileName.Length > root.Length + ".cs".Length;
    }

    /// <summary>Reports every exception file under one aggregate Events folder, which holds domain events and their standalone payload files only, every event or payload file that names no aggregate root prefix or no DomainEvent, and every nested type in those files.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="events">The absolute Events folder under Domain.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckEventsFiles(ConsumerConfig config, string events, string root, List<Finding> findings)
    {
        foreach (var file in ChildFiles(events, findings))
        {
            foreach (var nested in NestedTypesOf(file))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into a standalone top-level file in 'Events/' under '{root}'.", file, 1, null));
            }

            var rawName = Path.GetFileName(file);
            var fileName = CheckedFileName(rawName);

            if (fileName.EndsWith("Exception.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an exception outside its Exceptions/ folder; it belongs in 'Exceptions/'.", file, 1, null));
                continue;
            }

            var isEvent = fileName.EndsWith("DomainEvent.cs", StringComparison.Ordinal)
                && fileName.StartsWith(root, StringComparison.Ordinal);

            if (!isEvent && !IsDomainEventPayloadFile(rawName, root))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Events/', which holds only '<Root><Fact>DomainEvent.cs' files starting with '{root}' and their standalone payload files '<Root>*DomainEvent*.generated.cs' and '<Root>*DomainEvent*.cs'.", file, 1, null));
            }
        }
    }

    /// <summary>Whether a file name is a standalone state payload file: a generated or hand-written file starting with the aggregate root, naming a state, and naming a part beyond the state file, such as a payload record hoisted out of its state case.</summary>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <returns>True when the file is a standalone state payload file of the aggregate; otherwise false.</returns>
    private static bool IsStatePayloadFile(string fileName, string root)
    {
        if (!fileName.StartsWith(root, StringComparison.Ordinal)
            || !fileName.Contains("State", StringComparison.Ordinal))
        {
            return false;
        }

        if (fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return fileName.Length > root.Length + ".generated.cs".Length;
        }

        return fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            && fileName.Length > root.Length + ".cs".Length;
    }

    /// <summary>Reports every subfolder under one aggregate States folder, which stays flat, every state file that names no aggregate root prefix or state suffix, and every nested type in a state or payload file. The generated transitions file for the aggregate sits here beside its state files, and each state case and payload record stands alone as a top-level file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="states">The absolute States folder under Domain.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStatesLevel(ConsumerConfig config, string states, string root, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, states, "grouping", findings);
        CheckGroupingEventFiles(config, states, findings);

        foreach (var file in ChildFiles(states, findings))
        {
            foreach (var nested in NestedTypesOf(file))
            {
                findings.Add(new Finding("code-placement-drift", $"Type '{nested}' in '{PathText.Relative(config.Root, file)}' is nested; its record moves into a standalone top-level file in 'States/' under '{root}'.", file, 1, null));
            }

            var rawName = Path.GetFileName(file);
            var fileName = CheckedFileName(rawName);

            if (fileName.EndsWith("Exception.cs", StringComparison.Ordinal) || fileName.EndsWith("Event.cs", StringComparison.Ordinal))
            {
                continue;
            }

            if (string.Equals(fileName, root + "Transitions.cs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, root + "Transitions.generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var isState = fileName.EndsWith("State.cs", StringComparison.Ordinal)
                && fileName.StartsWith(root, StringComparison.Ordinal);

            if (!isState && !IsStatePayloadFile(rawName, root))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'States/', which holds only '<Root>State.cs' files starting with '{root}', their standalone payload files '<Root>*State*.generated.cs', and the '<Root>Transitions.generated.cs' file.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every subfolder under one aggregate Entities folder, which holds files only, and every entity file that names no aggregate root prefix.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="entities">The absolute Entities folder under Domain.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckEntitiesLevel(ConsumerConfig config, string entities, string root, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, entities, "grouping", findings);
        CheckCodeFilesOnly(config, entities, findings);
        CheckGroupingEventFiles(config, entities, findings);

        foreach (var file in ChildFiles(entities, findings))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith("Exception.cs", StringComparison.Ordinal) || fileName.EndsWith("Event.cs", StringComparison.Ordinal))
            {
                continue;
            }

            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                CheckAggregateRootPrefix(config, file, fileName, root, findings);
            }
        }
    }

    /// <summary>Reports every subfolder under one aggregate Policies folder, which stays flat, every event or exception file under it, and every policy file that names no aggregate root prefix or policy suffix.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="policies">The absolute Policies folder under Domain.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPoliciesLevel(ConsumerConfig config, string policies, string root, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, policies, "grouping", findings);
        CheckCodeFilesOnly(config, policies, findings);
        CheckGroupingEventFiles(config, policies, findings);

        foreach (var file in ChildFiles(policies, findings))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith("Exception.cs", StringComparison.Ordinal) || fileName.EndsWith("Event.cs", StringComparison.Ordinal))
            {
                continue;
            }

            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                && (!fileName.EndsWith("Policy.cs", StringComparison.Ordinal) || !fileName.StartsWith(root, StringComparison.Ordinal)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Policies/', which holds only '<Root><Concept>Policy.cs' files starting with '{root}'.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every event file under one aggregate Exceptions folder, which holds generated refusals only, every refusal file that names no aggregate root prefix or domain exception suffix, and every handwritten refusal file: Exceptions holds only generated refusal files.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="exceptions">The absolute Exceptions folder under Domain.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckExceptionsFiles(ConsumerConfig config, string exceptions, string root, List<Finding> findings)
    {
        foreach (var file in ChildFiles(exceptions, findings))
        {
            var fileName = CheckedFileName(Path.GetFileName(file));

            if (fileName.EndsWith("Event.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an event outside its Events/ folder; it belongs in 'Events/'.", file, 1, null));
                continue;
            }

            if (!fileName.EndsWith("DomainException.cs", StringComparison.Ordinal) || !fileName.StartsWith(root, StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Exceptions/', which holds only '<Root><Refusal>DomainException.cs' files starting with '{root}'.", file, 1, null));
            }
        }
    }

    /// <summary>Reports subfolders and non-exception files under module-shared <c>Domain/Exceptions/</c>.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="exceptions">The absolute module-shared Exceptions folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModuleSharedExceptionsLevel(ConsumerConfig config, string exceptions, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, exceptions, "exceptions", findings);
        CheckCodeFilesOnly(config, exceptions, findings);

        foreach (var file in ChildFiles(exceptions, findings))
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = CheckedFileName(Path.GetFileName(file));
            if (!fileName.EndsWith("DomainException.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Domain/Exceptions/', which holds only '*DomainException.cs' files.", file, 1, null));
            }
        }
    }

    /// <summary>Reports subfolders, non-code files, and misplaced events or exceptions under a module-shared concept folder such as <c>Domain/Vat/</c>.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="concept">The absolute concept folder directly under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModuleConceptFolderLevel(ConsumerConfig config, string concept, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, concept, "concept", findings);
        CheckCodeFilesOnly(config, concept, findings);
        CheckGroupingEventFiles(config, concept, findings);
    }

    /// <summary>Reports subfolders, non-code files, misplaced events/exceptions, and unprefixed files under an aggregate concept subfolder such as <c>Domain/Invoices/Lines/</c>.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="concept">The absolute concept folder under an aggregate.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAggregateConceptFolderLevel(ConsumerConfig config, string concept, string root, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, concept, "concept", findings);
        CheckCodeFilesOnly(config, concept, findings);
        CheckGroupingEventFiles(config, concept, findings);

        foreach (var file in ChildFiles(concept, findings))
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = Path.GetFileName(file);
            if (fileName.EndsWith("Exception.cs", StringComparison.Ordinal) || fileName.EndsWith("Event.cs", StringComparison.Ordinal))
            {
                continue;
            }

            CheckAggregateRootPrefix(config, file, fileName, root, findings);
        }
    }

    /// <summary>Reports every folder under one aggregate Values folder outside one level of PascalCase concept subfolders, every concept subfolder the aggregate neither declares in its conceptGroups field nor earns by grouping past ten files, every value file directly in Values beside a concept subfolder, every value file whose declared namespace does not end with the namespace its folder states, every event or exception file under it, every value file that names no aggregate root prefix, and the folder past 12 files beside its concept folders. A Values folder is flat or grouped, never mixed: a file directly in Values declares a namespace ending in Values, and a file in Values/{Concept}/ declares a namespace ending in Values.{Concept}, so folder and namespace never diverge.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="values">The absolute Values folder under Domain.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="model">The loaded project model that holds the declared aggregate record.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregateName">The aggregate folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckValuesLevel(ConsumerConfig config, string values, string root, ProjectModel model, string moduleName, string aggregateName, List<Finding> findings)
    {
        var children = ChildFolders(values, findings);
        var directFiles = ChildFiles(values, findings);
        var declared = ConceptGroupsOf(model, moduleName, aggregateName);
        var namespaces = new Dictionary<string, string>(StringComparer.Ordinal);

        var total = directFiles.Count(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));

        foreach (var child in children)
        {
            total += ChildFiles(child, findings).Count(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));
        }

        foreach (var child in children)
        {
            var name = Path.GetFileName(child);

            if (!IsConceptFolder(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no concept in PascalCase; a Values/ folder holds files and one level of PascalCase concept folders.", child, 1, null));
                continue;
            }

            if (!declared.Contains(name) && total <= ConceptSubfolderThreshold)
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Values/', which holds concept subfolders only when the aggregate declares them in 'conceptGroups' or groups past {ConceptSubfolderThreshold} files into one folder per concept.", child, 1, null));
                continue;
            }

            CheckUseCaseFilesOnly(config, child, "concept", findings);
            CheckGroupingEventFiles(config, child, findings);
            CheckValuesPrefix(config, child, root, findings);
            CheckValuesNamespace(config, child, "Values." + name, root, model, namespaces, findings);
        }

        CheckValuesPrefix(config, values, root, findings);
        CheckValuesNamespace(config, values, "Values", root, model, namespaces, findings);

        if (children.Count > 0)
        {
            foreach (var file in directFiles)
            {
                if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in 'Values/', which also holds concept subfolders; a Values folder is flat or grouped, never mixed.", file, 1, null));
                }
            }
        }

        CheckUngrouped(config, values, children, "group them into one folder per concept", findings, [".cs"]);
    }

    /// <summary>Reports every value file directly in one Values folder or concept folder whose declared namespace does not end with the namespace its folder states: a flat file declares a namespace ending in Values, and a file in a concept folder declares a namespace ending in Values.{Concept}. The generated closed-set and hoisted data and row companions keep the prefix exemptions of the value prefix check.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute Values folder or concept folder under Domain.</param>
    /// <param name="suffix">The namespace suffix the folder states: Values for a flat file, Values.{Concept} in a concept folder.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="model">The loaded project model holding the parsed backend trees.</param>
    /// <param name="namespaces">The parsed namespace per file, filled as files are read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckValuesNamespace(ConsumerConfig config, string folder, string suffix, string root, ProjectModel model, Dictionary<string, string> namespaces, List<Finding> findings)
    {
        var expected = suffix.Split('.');

        foreach (var file in ChildFiles(folder, findings))
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith("Exception.cs", StringComparison.Ordinal) || fileName.EndsWith("Event.cs", StringComparison.Ordinal))
            {
                continue;
            }

            if (fileName.EndsWith("ClosedSet.generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (fileName.StartsWith(root, StringComparison.Ordinal)
                && (fileName.EndsWith("Data.generated.cs", StringComparison.OrdinalIgnoreCase)
                    || fileName.EndsWith("Row.generated.cs", StringComparison.OrdinalIgnoreCase)
                    || fileName.EndsWith("Data.cs", StringComparison.Ordinal)
                    || fileName.EndsWith("Row.cs", StringComparison.Ordinal)))
            {
                continue;
            }

            var actual = NamespaceOf(file, namespaces, model);
            var segments = actual.Split('.').Where(segment => segment.Length > 0).ToList();

            var agrees = segments.Count >= expected.Length
                && expected.Select((segment, index) => string.Equals(segments[segments.Count - expected.Length + index], segment, StringComparison.Ordinal)).All(matches => matches);

            if (!agrees)
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' declares namespace '{actual}', but a file in '{Path.GetFileName(folder)}/' declares a namespace ending in '{suffix}'.", file, 1, null));
            }
        }
    }

    /// <summary>The concept subfolder names one aggregate declares for its Values folder: each conceptGroups entry of the aggregate record, in PascalCase, with any namespace prefix dropped.</summary>
    /// <param name="model">The loaded project model that holds every declared record.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="aggregateName">The aggregate folder name as written on disk.</param>
    /// <returns>The declared PascalCase concept names.</returns>
    private static HashSet<string> ConceptGroupsOf(ProjectModel model, string moduleName, string aggregateName)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (record.Type != RecordTypes.Aggregate)
            {
                continue;
            }

            var path = PathOf(record);

            if (path.Module is null || path.Aggregate is null
                || !SameName(path.Module, moduleName) || !SameAggregate(path.Aggregate, aggregateName))
            {
                continue;
            }

            foreach (var entry in record.Strings("conceptGroups"))
            {
                var name = entry.Split('.').LastOrDefault(segment => segment.Length > 0);

                if (name is { Length: > 0 })
                {
                    declared.Add(Naming.Pascal(name));
                }
            }
        }

        return declared;
    }

    /// <summary>Reports every value file directly in one Values folder or concept folder that names no aggregate root prefix. Standalone transition data and row records hoisted out of the aggregate root stand beside the values under their root-prefixed data and row names.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="values">The absolute Values folder or concept folder under Domain.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckValuesPrefix(ConsumerConfig config, string values, string root, List<Finding> findings)
    {
        CheckCodeFilesOnly(config, values, findings);

        foreach (var file in ChildFiles(values, findings))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith("Exception.cs", StringComparison.Ordinal) || fileName.EndsWith("Event.cs", StringComparison.Ordinal))
            {
                continue;
            }

            if (fileName.EndsWith("ClosedSet.generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (fileName.StartsWith(root, StringComparison.Ordinal)
                && (fileName.EndsWith("Data.generated.cs", StringComparison.OrdinalIgnoreCase)
                    || fileName.EndsWith("Row.generated.cs", StringComparison.OrdinalIgnoreCase)
                    || fileName.EndsWith("Data.cs", StringComparison.Ordinal)
                    || fileName.EndsWith("Row.cs", StringComparison.Ordinal)))
            {
                continue;
            }

            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                CheckAggregateRootPrefix(config, file, fileName, root, findings);
            }
        }
    }

    /// <summary>Reports every subfolder under one aggregate Identifiers folder, which holds files only, every file in it that is no typed identifier file, and every identifier file that names no aggregate root prefix.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="identifiers">The absolute Identifiers folder under Domain.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckIdentifiersLevel(ConsumerConfig config, string identifiers, string root, List<Finding> findings)
    {
        CheckUseCaseFilesOnly(config, identifiers, "grouping", findings);
        CheckCodeFilesOnly(config, identifiers, findings);

        foreach (var file in ChildFiles(identifiers, findings))
        {
            var fileName = Path.GetFileName(file);

            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!fileName.EndsWith("Id.cs", StringComparison.Ordinal)
                && !fileName.EndsWith("Id.generated.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{root}/Identifiers/', which holds only typed identifier files ('*Id.cs' and '*Id.generated.cs') starting with '{root}'.", file, 1, null));
                continue;
            }

            CheckAggregateRootPrefix(config, file, fileName, root, findings);
        }
    }

    /// <summary>Reports every subfolder under one aggregate Exceptions folder, which stays flat and holds generated refusal files only, and every file under it that CheckExceptionsFiles judges.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="exceptions">The absolute Exceptions folder under Domain.</param>
    /// <param name="root">The singular aggregate root name in PascalCase.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckExceptionsLevel(ConsumerConfig config, string exceptions, string root, List<Finding> findings)
    {
        foreach (var child in ChildFolders(exceptions, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Exceptions/', which stays flat and holds only generated '<Root><Refusal>DomainException.generated.cs' files.", child, 1, null));
        }

        CheckExceptionsFiles(config, exceptions, root, findings);
    }

    /// <summary>Whether a folder name is one PascalCase concept: it starts with a capital letter, holds only letters and digits, and reads back from its PascalCase form unchanged.</summary>
    /// <param name="name">The folder name as written on disk.</param>
    /// <returns>True when the folder names one PascalCase concept; otherwise false.</returns>
    private static bool IsConceptFolder(string name) =>
        name.Length > 0
        && char.IsUpper(name[0])
        && name.All(character => char.IsLetterOrDigit(character))
        && string.Equals(name, Naming.Pascal(name), StringComparison.Ordinal);

    /// <summary>Reports every folder under a module Domain Services folder, which stays flat with no concept subfolder and no Models subfolder, every service file that names no domain service suffix, and a Services folder that holds more than 5 domain services for its module.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="services">The absolute Services folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDomainServicesLevel(ConsumerConfig config, string services, List<Finding> findings)
    {
        foreach (var child in ChildFolders(services, findings))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'Services/', which holds only flat '*DomainService.cs' files; a Services/ folder holds no concept subfolder and no 'Models/' subfolder.", child, 1, null));
        }

        CheckCodeFilesOnly(config, services, findings);
        CheckDomainServiceSuffix(config, services, findings);

        var count = ChildFiles(services, findings).Count(file => Path.GetFileName(file).EndsWith("DomainService.cs", StringComparison.Ordinal));

        if (count > 5)
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, services)}' holds {count} domain services; a module holds at most 5 domain services in 'Domain/Services/'.", services, 1, null));
        }
    }

    /// <summary>Reports every service file directly in one Services folder that names no domain service suffix: every service class ends in DomainService.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute Services folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDomainServiceSuffix(ConsumerConfig config, string folder, List<Finding> findings)
    {
        foreach (var file in ChildFiles(folder, findings))
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!Path.GetFileName(file).EndsWith("DomainService.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Services/', which holds only flat '*DomainService.cs' files.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every subfolder under the module-shared Domain Values folder, which holds files only, and every shared value file that names no module prefix: a shared value starts with the module name.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="values">The absolute Values folder directly under Domain.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModuleSharedValuesLevel(ConsumerConfig config, string values, string moduleName, List<Finding> findings)
    {
        var prefix = Naming.Pascal(moduleName);
        CheckUseCaseFilesOnly(config, values, "module values", findings);
        CheckCodeFilesOnly(config, values, findings);

        foreach (var file in ChildFiles(values, findings))
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (Path.GetFileName(file).EndsWith("ClosedSet.generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!Path.GetFileName(file).StartsWith(prefix, StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'Domain/Values/', which holds only shared values starting with '{prefix}' and generated closed-set files.", file, 1, null));
            }
        }
    }

    /// <summary>Reports the module-private rulebook tables of one module Domain folder: each subject folder past 12 files beside its own folders.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="rulebooks">The absolute Rulebooks folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModuleRulebooksLevel(ConsumerConfig config, string rulebooks, List<Finding> findings)
    {
        var children = ChildFolders(rulebooks, findings);
        CheckCodeFilesOnly(config, rulebooks, findings);

        foreach (var child in children)
        {
            CheckUseCaseFilesOnly(config, child, "subject", findings);
            CheckCodeFilesOnly(config, child, findings);
            CheckUngrouped(config, child, ChildFolders(child, findings), "a rulebook subject stays flat and small", findings, [".cs"]);
        }

        CheckUngrouped(config, rulebooks, children, "group them into one folder per subject", findings, [".cs"]);
    }
}
