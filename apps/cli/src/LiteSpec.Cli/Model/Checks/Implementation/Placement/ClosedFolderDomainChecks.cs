using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the domain: the module Domain folder with one plural folder per declared aggregate, the module rulebook tables beside them, and each aggregate with its fixed grouping folders.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Reports every folder under a module Domain folder that names no declared aggregate of the module and no module rulebook folder, and every type directly in Domain/ that belongs to an aggregate: one plural folder per declared aggregate, so a singular folder reports too.</summary>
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
        foreach (var child in ChildFolders(domain))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "Services", StringComparison.OrdinalIgnoreCase))
            {
                CheckDomainServicesLevel(config, child, findings);
                continue;
            }

            if (string.Equals(name, "Rulebooks", StringComparison.OrdinalIgnoreCase))
            {
                CheckModuleRulebooksLevel(config, child, findings);
                continue;
            }

            if (aggregates.Count > 0 && !aggregates.Any(aggregate => SameName(moduleName, aggregate.Module) && SameName(name, aggregate.Expected)))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no declared aggregate.", child, 1, null));
                continue;
            }

            CheckAggregateLevel(config, child, moduleName, useCases, model, findings);
        }

        foreach (var file in ChildFiles(domain))
        {
            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                && aggregateMarked.TryGetValue(file, out var expected))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in Domain/, but its types belong to an aggregate; move them into '{expected}/'.", file, 1, null));
            }
        }

        CheckSharedTypePlacement(config, domain, findings);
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
        var children = ChildFolders(aggregate);
        var aggregateName = Path.GetFileName(aggregate);

        foreach (var child in children)
        {
            var name = Path.GetFileName(child);

            if (!AggregateSubFolders.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no Domain grouping folder; an aggregate holds States/, Entities/, Values/, Events/, Exceptions/ and UseCases/.", child, 1, null));
                continue;
            }

            if (string.Equals(name, "Exceptions", StringComparison.OrdinalIgnoreCase))
            {
                CheckExceptionsLevel(config, child, findings);
            }
            else if (string.Equals(name, "Events", StringComparison.OrdinalIgnoreCase))
            {
                CheckEventsFiles(config, child, findings);
            }
            else if (string.Equals(name, "Values", StringComparison.OrdinalIgnoreCase))
            {
                CheckValuesLevel(config, child, findings);
            }
            else if (string.Equals(name, "UseCases", StringComparison.OrdinalIgnoreCase))
            {
                CheckDomainUseCasesLevel(config, child, moduleName, aggregateName, useCases, model, findings);
            }
            else
            {
                CheckUseCaseFilesOnly(config, child, "grouping", findings);
                CheckGroupingEventFiles(config, child, findings);
            }
        }

        foreach (var file in ChildFiles(aggregate))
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
        }

        CheckStoreInterfaces(config, aggregate, findings);

        if (children.Any(child => string.Equals(Path.GetFileName(child), "UseCases", StringComparison.OrdinalIgnoreCase)))
        {
            CheckLooseUseCasePartials(config, aggregate, model, findings);
        }

        CheckUngrouped(config, aggregate, children, "group them into States/, Entities/, Values/, Events/, Exceptions/ or UseCases/", findings, [".cs"]);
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

        foreach (var child in ChildFolders(useCasesRoot))
        {
            var name = Path.GetFileName(child);

            if (!owned.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no declared use case of aggregate '{aggregate}'; a Domain UseCases/ folder holds one folder per declared use case in exact PascalCase.", child, 1, null));
                continue;
            }

            CheckDomainUseCaseFolder(config, child, model, findings);
        }

        foreach (var file in ChildFiles(useCasesRoot))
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

    /// <summary>Reports every dotted partial beside one aggregate root once the aggregate groups its state-changing methods under UseCases/: the root keeps its own files, and every Root.Part file lives in its use case folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="aggregate">The absolute aggregate folder under Domain.</param>
    /// <param name="model">The loaded project model that holds every marked code element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckLooseUseCasePartials(ConsumerConfig config, string aggregate, ProjectModel model, List<Finding> findings)
    {
        foreach (var file in ChildFiles(aggregate))
        {
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var stem = Path.GetFileName(file)[..^".cs".Length];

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

        foreach (var file in ChildFiles(aggregate))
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
        foreach (var file in ChildFiles(grouping))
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

    /// <summary>Reports every exception file under one aggregate Events folder, which holds domain events only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="events">The absolute Events folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckEventsFiles(ConsumerConfig config, string events, List<Finding> findings)
    {
        foreach (var file in ChildFiles(events))
        {
            if (Path.GetFileName(file).EndsWith("Exception.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an exception outside its Exceptions/ folder; it belongs in 'Exceptions/'.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every event file under one aggregate Exceptions folder, which holds refusals only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="exceptions">The absolute Exceptions folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckExceptionsFiles(ConsumerConfig config, string exceptions, List<Finding> findings)
    {
        foreach (var file in ChildFiles(exceptions))
        {
            if (Path.GetFileName(file).EndsWith("Event.cs", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an event outside its Events/ folder; it belongs in 'Events/'.", file, 1, null));
            }
        }
    }

    /// <summary>Reports every folder under one aggregate Values folder outside one level of PascalCase concept subfolders, every event or exception file under it, and the folder past 12 files beside its concept folders.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="values">The absolute Values folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckValuesLevel(ConsumerConfig config, string values, List<Finding> findings)
    {
        var children = ChildFolders(values);

        foreach (var child in children)
        {
            var name = Path.GetFileName(child);

            if (!IsConceptFolder(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no concept in PascalCase; a Values/ folder holds files and one level of PascalCase concept folders.", child, 1, null));
                continue;
            }

            CheckUseCaseFilesOnly(config, child, "concept", findings);
            CheckGroupingEventFiles(config, child, findings);
        }

        CheckUngrouped(config, values, children, "group them into one folder per concept", findings, [".cs"]);
    }

    /// <summary>Reports every folder under one aggregate Exceptions folder outside one level of PascalCase concept subfolders, every event file under it, and the folder past 12 files beside its concept folders.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="exceptions">The absolute Exceptions folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckExceptionsLevel(ConsumerConfig config, string exceptions, List<Finding> findings)
    {
        var children = ChildFolders(exceptions);

        foreach (var child in children)
        {
            var name = Path.GetFileName(child);

            if (!IsConceptFolder(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no concept in PascalCase; an Exceptions/ folder holds files and one level of PascalCase concept folders.", child, 1, null));
                continue;
            }

            CheckUseCaseFilesOnly(config, child, "concept", findings);

            foreach (var file in ChildFiles(child))
            {
                if (Path.GetFileName(file).EndsWith("Event.cs", StringComparison.Ordinal))
                {
                    findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' holds an event outside its Events/ folder; it belongs in 'Events/'.", file, 1, null));
                }
            }
        }

        CheckExceptionsFiles(config, exceptions, findings);
        CheckUngrouped(config, exceptions, children, "group them into one folder per concept", findings, [".cs"]);
    }

    /// <summary>Whether a folder name is one PascalCase concept: it starts with a capital letter, holds only letters and digits, and reads back from its PascalCase form unchanged.</summary>
    /// <param name="name">The folder name as written on disk.</param>
    /// <returns>True when the folder names one PascalCase concept; otherwise false.</returns>
    private static bool IsConceptFolder(string name) =>
        name.Length > 0
        && char.IsUpper(name[0])
        && name.All(character => char.IsLetterOrDigit(character))
        && string.Equals(name, Naming.Pascal(name), StringComparison.Ordinal);

    /// <summary>Reports every folder under a module Domain Services folder outside one level of PascalCase concept folders, every folder inside a concept folder, and the folder past 12 files beside its concept folders.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="services">The absolute Services folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDomainServicesLevel(ConsumerConfig config, string services, List<Finding> findings)
    {
        var children = ChildFolders(services);

        foreach (var child in children)
        {
            if (!IsConceptFolder(Path.GetFileName(child)))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no concept in PascalCase; a Services/ folder holds files and one level of PascalCase concept folders.", child, 1, null));
                continue;
            }

            CheckUseCaseFilesOnly(config, child, "concept", findings);
        }

        CheckUngrouped(config, services, children, "group the services into one folder per concept they compute, after moving each service that one use case alone needs into that use case's folder", findings, [".cs"]);
    }

    /// <summary>Reports the module-private rulebook tables of one module Domain folder: each subject folder past 12 files beside its own folders.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="rulebooks">The absolute Rulebooks folder under Domain.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModuleRulebooksLevel(ConsumerConfig config, string rulebooks, List<Finding> findings)
    {
        var children = ChildFolders(rulebooks);

        foreach (var child in children)
        {
            CheckUseCaseFilesOnly(config, child, "subject", findings);
            CheckUngrouped(config, child, ChildFolders(child), "a rulebook subject stays flat and small", findings, [".cs"]);
        }

        CheckUngrouped(config, rulebooks, children, "group them into one folder per subject", findings, [".cs"]);
    }
}
