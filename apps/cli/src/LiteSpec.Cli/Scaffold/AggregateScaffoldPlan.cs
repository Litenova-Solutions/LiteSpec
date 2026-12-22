using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     The files <c>litespec scaffold aggregate/&lt;id&gt;</c> writes for one aggregate: the plan the
///     command renders in memory from the built model before it touches the disk.
/// </summary>
/// <follows>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</follows>
static class AggregateScaffoldPlan
{
    /// <summary>One declared transition the root shell stubs: its act, its states, and the arguments its moving use case passes.</summary>
    /// <param name="From">The state the transition leaves, or the creation marker.</param>
    /// <param name="To">The state the transition enters.</param>
    /// <param name="MovedBy">The identifier naming the moving use case or job, or empty when the transition names none.</param>
    /// <param name="Act">The root method name the stub takes.</param>
    /// <param name="Creation">Whether the transition creates the aggregate, so its stub is a static factory.</param>
    /// <param name="Arguments">The act arguments the moving use case record states, in record order.</param>
    public sealed record AggregateTransition(
        string From,
        string To,
        string MovedBy,
        string Act,
        bool Creation,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> Arguments);

    /// <summary>The resolved aggregate scaffold: every name, state and transition the renderer needs.</summary>
    /// <param name="AggregateId">The aggregate identifier.</param>
    /// <param name="Title">The aggregate title.</param>
    /// <param name="Module">The record module name.</param>
    /// <param name="Root">The aggregate root type name in PascalCase.</param>
    /// <param name="Plural">The plural aggregate folder name in PascalCase.</param>
    /// <param name="ModuleProject">The absolute module project folder the files go under.</param>
    /// <param name="NamespaceBase">The namespace root from the module project folder name.</param>
    /// <param name="States">The declared state names in record order.</param>
    /// <param name="Transitions">The declared transitions, one stub per act, in record order.</param>
    /// <param name="Files">The rendered files in write order.</param>
    public sealed record ScaffoldedAggregate(
        string AggregateId,
        string Title,
        string Module,
        string Root,
        string Plural,
        string ModuleProject,
        string NamespaceBase,
        IReadOnlyList<string> States,
        IReadOnlyList<AggregateTransition> Transitions,
        IReadOnlyList<ScaffoldPlan.ScaffoldFile> Files);

    /// <summary>Builds the scaffold plan for one aggregate id, without touching the disk.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The aggregate id, with or without the aggregate prefix.</param>
    /// <param name="plan">The resolved plan, or null when the id cannot scaffold.</param>
    /// <param name="error">Why the id cannot scaffold, or null when it can.</param>
    /// <returns>True when the plan built; otherwise false.</returns>
    public static bool TryBuild(ProjectModel model, string rawId, out ScaffoldedAggregate? plan, out string? error)
    {
        plan = null;
        error = null;

        var id = rawId.Contains('/', StringComparison.Ordinal) ? rawId : $"aggregate/{rawId}";

        if (!model.ById.TryGetValue(id, out var record) || record.Derived)
        {
            error = $"Aggregate '{id}' not found.";
            return false;
        }

        if (record.Type != RecordTypes.Aggregate)
        {
            error = $"Record '{id}' is a {record.Type}, not an aggregate.";
            return false;
        }

        if (!Identifiers.TrySplit(id, out _, out var module, out var name)
            || module is null
            || name.Length == 0)
        {
            error = $"Aggregate id '{id}' names no module and aggregate.";
            return false;
        }

        var project = ScaffoldPlan.ModuleProjectOf(model, module);

        if (project is null)
        {
            error = $"No module project for module '{module}': declare it in stackConfig.dotnet.modules.";
            return false;
        }

        var files = new List<ScaffoldPlan.ScaffoldFile>();
        var resolved = new ScaffoldedAggregate(
            id,
            record.Title,
            module,
            Naming.Pascal(name),
            Naming.PluralPascal(name),
            project,
            Path.GetFileName(project.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
            StatesOf(record),
            TransitionsOf(model, record, Naming.Pascal(name)),
            files);

        files.AddRange(AggregateScaffoldRender.Render(resolved, model.Config.Root));

        plan = resolved;

        return true;
    }

    /// <summary>The declared state names of the aggregate, in record order.</summary>
    /// <param name="record">The aggregate record.</param>
    /// <returns>The state names, or an empty list when the record declares none.</returns>
    private static List<string> StatesOf(Record record) =>
        record.Objects(RecordFields.States)
            .Select(entry => entry.TryGetProperty(RecordFields.Name, out var name) && name.ValueKind == System.Text.Json.JsonValueKind.String
                ? name.GetString() ?? ""
                : "")
            .Where(name => name.Length > 0)
            .ToList();

    /// <summary>The transition stubs of the aggregate: one per act, in record order, keeping the creation stub of an act over its instance stubs.</summary>
    /// <param name="model">The built project model holding the moving use case records.</param>
    /// <param name="record">The aggregate record.</param>
    /// <param name="root">The aggregate root type name.</param>
    /// <returns>The transition stubs with their act arguments.</returns>
    private static List<AggregateTransition> TransitionsOf(ProjectModel model, Record record, string root)
    {
        var byAct = new Dictionary<string, AggregateTransition>(StringComparer.Ordinal);
        var order = new List<string>();

        foreach (var fact in record.Transitions())
        {
            var movedBy = Naming.StripFragment(fact.MovedBy.Trim());
            var creation = fact.From.Trim() == "-";
            var act = movedBy.Length > 0
                ? Naming.Pascal(Naming.UseCaseStem(movedBy))
                : "MoveTo" + Naming.Pascal(fact.To.Trim());
            var stub = new AggregateTransition(
                fact.From.Trim(),
                fact.To.Trim(),
                movedBy,
                act,
                creation,
                ArgumentsOf(model, movedBy, root, creation));

            if (!byAct.TryGetValue(act, out var kept))
            {
                byAct.Add(act, stub);
                order.Add(act);
            }
            else if (creation && !kept.Creation)
            {
                byAct[act] = stub;
            }
        }

        return order.Select(act => byAct[act]).ToList();
    }

    /// <summary>The act arguments a moving use case states: every input of a creation, or every input but the loaded identity of an instance act.</summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="movedBy">The moving use case identifier, or empty when the transition names none.</param>
    /// <param name="root">The aggregate root type name.</param>
    /// <param name="creation">Whether the transition creates the aggregate.</param>
    /// <returns>The act arguments in record order; empty when no use case record names them.</returns>
    private static List<ScaffoldPlan.ScaffoldInput> ArgumentsOf(ProjectModel model, string movedBy, string root, bool creation)
    {
        if (movedBy.Length == 0
            || !model.ById.TryGetValue(movedBy, out var useCase)
            || useCase.Derived
            || useCase.Type != RecordTypes.UseCase)
        {
            return [];
        }

        var inputs = ScaffoldPlan.ReadInputs(useCase);

        if (creation)
        {
            return inputs;
        }

        var loader = inputs.FirstOrDefault(input => input.Type == "id" && input.Origin == "caller" && ScaffoldNaming.IdType(input.Identifies) == root + "Id")
            ?? inputs.FirstOrDefault(input => input.Type == "id" && ScaffoldNaming.IdType(input.Identifies) == root + "Id");

        return inputs.Where(input => !ReferenceEquals(input, loader)).ToList();
    }
}
