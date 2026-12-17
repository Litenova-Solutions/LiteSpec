using System.Text.Json;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the declared records: the modules, aggregates, use cases, facts, ports and trigger homes the folder checks read.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>The declared module names.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>The module names in model order.</returns>
    internal static List<string> DeclaredModules(ProjectModel model)
    {
        var modules = new List<string>();

        foreach (var record in model.RecordsOfType(RecordTypes.Module))
        {
            modules.Add(NameOf(record));
        }

        return modules;
    }

    /// <summary>The external-system marks each port interface carries, by file.</summary>
    /// <param name="model">The loaded project model that holds each marked port.</param>
    /// <returns>The file and record identifier of each port mark naming an external system.</returns>
    private static List<(string File, string RecordId)> DeclaredPortMarks(ProjectModel model)
    {
        var marks = new List<(string File, string RecordId)>();

        foreach (var element in model.Code.Elements)
        {
            if (element.Kind != CodeKind.Port)
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (mark.Verb != MarkVerb.Follows
                    && mark.RecordId.StartsWith(RecordTypes.ExternalSystem + "/", StringComparison.Ordinal))
                {
                    marks.Add((element.File, mark.RecordId));
                }
            }
        }

        return marks;
    }

    /// <summary>The expected aggregate folder per file whose marks name an aggregate-homed aggregate, domain event or rule.</summary>
    /// <param name="model">The loaded project model that holds every record and each marked element.</param>
    /// <returns>The expected plural aggregate folder per carrying file.</returns>
    private static Dictionary<string, string> AggregateMarkedFiles(ProjectModel model)
    {
        var marked = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var element in model.Code.Elements)
        {
            foreach (var mark in element.Marks)
            {
                if (mark.Verb != MarkVerb.Implements
                    || !model.ById.TryGetValue(mark.RecordId, out var record)
                    || record.Type is not (RecordTypes.Aggregate or RecordTypes.DomainEvent or RecordTypes.Rule))
                {
                    continue;
                }

                var path = PathOf(record);

                if (path.Module is null || path.Aggregate is null)
                {
                    continue;
                }

                marked.TryAdd(element.File, ExpectedAggregateFolder(model, path.Module, path.Aggregate));
            }
        }

        return marked;
    }

    /// <summary>The record name of each declared external system, by identifier.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>The name segment of each external-system identifier.</returns>
    private static Dictionary<string, string> DeclaredExternalNames(ProjectModel model)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var record in model.RecordsOfType(RecordTypes.ExternalSystem))
        {
            names.TryAdd(record.Id, NameOf(record));
        }

        return names;
    }

    /// <summary>The declared aggregates by module, aggregate folder and expected plural folder.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>The module, aggregate folder and expected plural folder of each aggregate record placed in a module folder.</returns>
    internal static List<(string Module, string Aggregate, string Expected)> DeclaredAggregates(ProjectModel model)
    {
        var aggregates = new List<(string Module, string Aggregate, string Expected)>();

        foreach (var record in model.RecordsOfType(RecordTypes.Aggregate))
        {
            var path = PathOf(record);

            if (path.Module is not null && path.Aggregate is not null)
            {
                aggregates.Add((path.Module, path.Aggregate, ExpectedAggregateFolder(model, path.Module, path.Aggregate)));
            }
        }

        return aggregates;
    }

    /// <summary>The declared domain type names by module: each aggregate with the child entities and value objects its parts declare, by record name.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>The module and name of each aggregate record placed in a module folder, with the part name of each of its parts.</returns>
    internal static List<(string Module, string Name)> DeclaredDomainTypeNames(ProjectModel model)
    {
        var names = new List<(string Module, string Name)>();

        foreach (var record in model.RecordsOfType(RecordTypes.Aggregate))
        {
            if (record.Module is not { Length: > 0 })
            {
                continue;
            }

            names.Add((record.Module, NameOf(record)));

            foreach (var part in record.Objects(RecordFields.Parts))
            {
                if (part.TryGetProperty(RecordFields.Name, out var name)
                    && name.ValueKind == JsonValueKind.String
                    && name.GetString() is { Length: > 0 } partName)
                {
                    names.Add((record.Module, partName));
                }
            }
        }

        return names;
    }

    /// <summary>The declared use cases by module, aggregate and name.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>The module, aggregate and name of each use case record placed in a module folder.</returns>
    internal static List<(string Module, string? Aggregate, string Name)> DeclaredUseCases(ProjectModel model)
    {
        var useCases = new List<(string Module, string? Aggregate, string Name)>();

        foreach (var record in model.RecordsOfType(RecordTypes.UseCase))
        {
            var path = PathOf(record);

            if (path.Module is not null && path.Name is not null)
            {
                useCases.Add((path.Module, path.Aggregate, path.Name));
            }
        }

        return useCases;
    }

    /// <summary>
    ///     The declared trigger, process, notification and read model folders by module, container and folder name. Every reaction
    ///     takes its On fact folder under Reactions, and every job takes its own folder under Jobs, whatever
    ///     effect it carries. Every process takes its own folder under Processes, named for the process. Each
    ///     notification takes a Notifications folder under Application, named for the notification. Each
    ///     read model takes a ReadModels folder, named for its plural.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>The module, container and folder name of each trigger, process, notification and read model placed in a module folder.</returns>
    /// <follows>litespec/workspace/naming#place-each-trigger-with-what-it-runs</follows>
    /// <follows>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</follows>
    /// <follows>litespec/packs/dotnet/architecture#place-each-process-orchestrator-in-application-processes</follows>
    private static List<(string Module, string Container, string Folder)> DeclaredTriggerHomes(ProjectModel model)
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
                foreach (var home in TriggerHomesOf(model, record))
                {
                    homes.Add((path.Module, home.Container, home.Name));
                }
            }
            else if (record.Type == RecordTypes.Process && path.Name is not null)
            {
                homes.Add((path.Module, "Processes", Naming.Pascal(path.Name)));
            }
            else if (record.Type == RecordTypes.Notification && path.Name is not null)
            {
                homes.Add((path.Module, "Notifications", Naming.Pascal(path.Name)));
            }
            else if (record.Type == "read-model" && path.Name is not null)
            {
                homes.Add((path.Module, "ReadModels", ReadModelFolderOf(path.Name)));
            }
        }

        return homes;
    }
}
