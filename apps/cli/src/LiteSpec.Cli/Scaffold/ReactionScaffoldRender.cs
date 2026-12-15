using static LiteSpec.Cli.Scaffold.ReactionScaffoldPlan;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     Renders one reaction scaffold as C#: the event handler answering its fact in its On fact
///     folder, sending its declared command with explicit mediation settings.
/// </summary>
/// <follows>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</follows>
static class ReactionScaffoldRender
{
    /// <summary>Renders every scaffold file of the plan, in write order.</summary>
    /// <param name="plan">The resolved reaction scaffold.</param>
    /// <param name="root">The consumer root the relative paths resolve under.</param>
    /// <returns>The rendered files with consumer-relative paths.</returns>
    public static IReadOnlyList<ScaffoldPlan.ScaffoldFile> Render(ScaffoldedReaction plan, string root)
    {
        var moduleDir = Path.GetRelativePath(root, plan.ModuleProject);
        var dir = Path.Combine(moduleDir, "Application", "Reactions", plan.FactFolder);

        return
        [
            new ScaffoldPlan.ScaffoldFile(Path.Combine(dir, plan.ClassName + ".cs"), Handler(plan)),
        ];
    }

    /// <summary>Renders the event handler: one subscription to the trigger event, sending its command with explicit mediation settings.</summary>
    /// <param name="plan">The resolved reaction scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Handler(ScaffoldedReaction plan)
    {
        var lines = new List<string>();

        if (plan.Command is not null)
        {
            lines.Add("using LiteBus.Commands.Abstractions;");
        }

        lines.Add("using LiteBus.Events.Abstractions;");

        if (plan.Command is not null)
        {
            lines.Add("using LiteBus.Mediation.Abstractions;");
        }

        lines.Add($"using {plan.EventNamespace};");

        if (plan.Command is not null)
        {
            lines.Add($"using {plan.Command.Namespace};");
        }

        lines.Add("");
        lines.Add($"namespace {plan.NamespaceBase}.Application.Reactions.{plan.FactFolder};");
        lines.Add("");
        lines.Add(plan.Title.Length > 0 ? $"/// <summary>{plan.Title}.</summary>" : $"/// <summary>Answers {plan.EventId}.</summary>");
        lines.Add($"/// <implements>{plan.ReactionId}</implements>");
        lines.Add($"internal sealed class {plan.ClassName} : IEventHandler<{plan.EventType}>");
        lines.Add("{");

        if (plan.Command is not null)
        {
            lines.Add("    /// <summary>The mediator the handler sends its command through.</summary>");
            lines.Add("    private readonly ICommandMediator _commands;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{plan.ClassName}\"/> class.</summary>");
            lines.Add("    /// <param name=\"commands\">The mediator the handler sends its command through.</param>");
            lines.Add($"    public {plan.ClassName}(ICommandMediator commands)");
            lines.Add("    {");
            lines.Add("        _commands = commands;");
            lines.Add("    }");
            lines.Add("");
        }

        lines.Add($"    /// <summary>Handles the {plan.EventType}: answers the fact through its declared effect.</summary>");
        lines.Add("    /// <param name=\"event\">The event the handler answers.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>A task.</returns>");
        lines.Add($"    public async Task HandleAsync({plan.EventType} @event, CancellationToken cancellationToken)");
        lines.Add("    {");

        if (plan.Command is not null)
        {
            lines.Add($"        await _commands.SendAsync({Construction(plan)}, MediationSettings.System, cancellationToken);");
        }
        else
        {
            lines.Add($"        throw new InvalidOperationException(\"Answer the {plan.EventType} fact through its declared effect.\");");
        }

        lines.Add("    }");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The construction of the nested command from the trigger event fields.</summary>
    /// <param name="plan">The resolved reaction scaffold.</param>
    /// <returns>The construction expression.</returns>
    private static string Construction(ScaffoldedReaction plan)
    {
        var command = plan.Command!;
        var args = command.Inputs.Select(input =>
            plan.EventFields.Any(field => string.Equals(field, input.Name, StringComparison.OrdinalIgnoreCase))
                ? $"@event.{ScaffoldNaming.PropertyName(plan.EventFields.Single(field => string.Equals(field, input.Name, StringComparison.OrdinalIgnoreCase)))}"
                : "default");

        return $"new {command.Message}({string.Join(", ", args)})";
    }
}
