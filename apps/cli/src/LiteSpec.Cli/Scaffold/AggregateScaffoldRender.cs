using static LiteSpec.Cli.Scaffold.AggregateScaffoldPlan;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     Renders one aggregate scaffold as C#: the hand-written partial aggregate root holding
///     one custom body stub per declared transition, and its repository interface staging
///     through Store and Remove, in the Domain folder of the aggregate. The generated
///     companion of the aggregate-transition-guards sync kind declares the root state, its
///     typed properties, and the guard methods that call these bodies.
/// </summary>
/// <follows>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</follows>
static class AggregateScaffoldRender
{
    /// <summary>Renders every scaffold file of the plan, in write order.</summary>
    /// <param name="plan">The resolved aggregate scaffold.</param>
    /// <param name="root">The consumer root the relative paths resolve under.</param>
    /// <returns>The rendered files with consumer-relative paths.</returns>
    public static IReadOnlyList<ScaffoldPlan.ScaffoldFile> Render(ScaffoldedAggregate plan, string root)
    {
        var moduleDir = Path.GetRelativePath(root, plan.ModuleProject);
        var dir = Path.Combine(moduleDir, "Domain", plan.Plural);

        return
        [
            new ScaffoldPlan.ScaffoldFile(Path.Combine(dir, plan.Root + ".cs"), RootShell(plan)),
            new ScaffoldPlan.ScaffoldFile(Path.Combine(dir, "I" + plan.Root + "Repository.cs"), Repository(plan)),
        ];
    }

    /// <summary>The Domain namespace of the aggregate.</summary>
    /// <param name="plan">The resolved aggregate scaffold.</param>
    /// <returns>The namespace.</returns>
    private static string DomainOf(ScaffoldedAggregate plan) => $"{plan.NamespaceBase}.Domain.{plan.Plural}";

    /// <summary>The product root segment of the namespace base, such as Library for Library.Lending.</summary>
    /// <param name="plan">The resolved aggregate scaffold.</param>
    /// <returns>The root segment.</returns>
    private static string RootSegmentOf(ScaffoldedAggregate plan) => plan.NamespaceBase.Split('.')[0];

    /// <summary>Renders the hand-written partial root: one custom body stub per declared transition, and nothing the generated companion declares.</summary>
    /// <param name="plan">The resolved aggregate scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RootShell(ScaffoldedAggregate plan)
    {
        var domain = DomainOf(plan);
        var kebab = LiteSpec.Model.Naming.Kebab(plan.Root);
        var lines = new List<string>
        {
            $"using {domain}.Identifiers;",
            $"using {RootSegmentOf(plan)}.Kernel.Domain;",
            "",
            $"namespace {domain};",
            "",
            plan.Title.Length > 0 ? $"/// <summary>{plan.Title}.</summary>" : $"/// <summary>The {kebab} aggregate.</summary>",
            ScaffoldNaming.ImplementsLine(plan.AggregateId),
            $"internal sealed partial class {plan.Root} : AggregateRoot<{plan.Root}Id>",
            "{",
        };
        var first = true;

        foreach (var transition in plan.Transitions)
        {
            if (!first)
            {
                lines.Add("");
            }

            first = false;
            lines.AddRange(BodyStub(plan, transition));
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders one custom body stub: the hand-written implementation of the body hook its generated guard calls.</summary>
    /// <param name="plan">The resolved aggregate scaffold.</param>
    /// <param name="transition">The transition whose body is stubbed.</param>
    /// <returns>The stub lines.</returns>
    private static List<string> BodyStub(ScaffoldedAggregate plan, AggregateTransition transition)
    {
        var kebab = LiteSpec.Model.Naming.Kebab(plan.Root);
        var lines = new List<string>();
        var summary = transition.Creation
            ? $"Creates a new {kebab} and enters the {transition.To} state."
            : $"Moves the {kebab} from {transition.From} to {transition.To}.";

        lines.Add($"    /// <summary>{summary}</summary>");

        foreach (var argument in transition.Arguments)
        {
            var meaning = argument.Meaning.Length > 0 ? argument.Meaning : $"The {argument.Name}.";
            lines.Add($"    /// <param name=\"{LiteSpec.Model.Naming.Camel(argument.Name)}\">{meaning}</param>");
        }

        if (transition.MovedBy.Length > 0)
        {
            lines.Add("    " + ScaffoldNaming.ImplementsLine(transition.MovedBy));
        }

        var parameters = string.Join(", ", transition.Arguments.Select(argument => $"{ArgumentType(argument)} {LiteSpec.Model.Naming.Camel(argument.Name)}"));
        var signature = $"    private partial void {transition.Act}Body({parameters})";
        var body = transition.Creation
            ? $"        throw new InvalidOperationException(\"Create the {plan.Root} and raise its creation event.\");"
            : $"        throw new InvalidOperationException(\"Move the {plan.Root} from {ScaffoldNaming.Escape(transition.From)} to {ScaffoldNaming.Escape(transition.To)}.\");";

        lines.Add(signature);
        lines.Add("    {");
        lines.Add(body);
        lines.Add("    }");

        return lines;
    }

    /// <summary>The C# type of one act argument, with identities as typed identifiers.</summary>
    /// <param name="argument">The argument to type.</param>
    /// <returns>The C# type name.</returns>
    private static string ArgumentType(ScaffoldPlan.ScaffoldInput argument)
    {
        if (argument.Type == "id")
        {
            var id = ScaffoldNaming.IdType(argument.Identifies);

            return argument.Required ? id : id + "?";
        }

        if (argument.Type == "list")
        {
            var item = ScaffoldNaming.FieldType(argument.ScalarItem ?? "string", true);

            return ScaffoldNaming.FieldType("list", argument.Required, item);
        }

        return ScaffoldNaming.FieldType(argument.Type, argument.Required);
    }

    /// <summary>Renders the repository interface: load by identity, and stage through Store and Remove.</summary>
    /// <param name="plan">The resolved aggregate scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Repository(ScaffoldedAggregate plan)
    {
        var domain = DomainOf(plan);
        var kebab = LiteSpec.Model.Naming.Kebab(plan.Root);
        var variable = LiteSpec.Model.Naming.Camel(plan.Root);
        var lines = new List<string>
        {
            $"using {domain}.Identifiers;",
            "",
            $"namespace {domain};",
            "",
            $"/// <summary>Loads and stages {LiteSpec.Model.Naming.PluralKebab(plan.Root)}: load and stage only, no queries beyond the load",
            "/// the record use case needs; reads project through the read session.</summary>",
            ScaffoldNaming.ImplementsLine(plan.AggregateId, "repository"),
            $"internal interface I{plan.Root}Repository",
            "{",
            $"    /// <summary>Loads a {kebab} by its identifier, or throws when it is unknown.</summary>",
            $"    /// <param name=\"id\">The {kebab} identifier.</param>",
            "    /// <param name=\"cancellationToken\">The cancellation token.</param>",
            $"    /// <returns>The stored {kebab}.</returns>",
            $"    Task<{plan.Root}> GetByIdAsync({plan.Root}Id id, CancellationToken cancellationToken);",
            "",
            $"    /// <summary>Stages a {kebab} into the current commit.</summary>",
            $"    /// <param name=\"{variable}\">The {kebab}.</param>",
            $"    void Store({plan.Root} {variable});",
            "",
            $"    /// <summary>Stages a {kebab} removal into the current commit.</summary>",
            $"    /// <param name=\"{variable}\">The {kebab}.</param>",
            $"    void Remove({plan.Root} {variable});",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }
}
