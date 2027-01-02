using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Standards;
using static LiteSpec.Cli.Scaffold.ReactionScaffoldPlan;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     Renders one reaction scaffold as C#: the event handler answering its fact in its On fact
///     folder, sending its declared command with explicit mediation settings.
/// </summary>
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
        var synced = IsReactionDispatchSynced(root, Path.Combine(root, dir, plan.ClassName + ".generated.cs"));

        return
        [
            new ScaffoldPlan.ScaffoldFile(
                Path.Combine(dir, plan.ClassName + ".cs"),
                synced ? PartialHandler(plan) : Handler(plan)),
        ];
    }

    /// <summary>Whether <c>reaction-dispatch</c> continuous sync is active for this consumer root or already materialized on disk.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="generatedFiles">Any sibling <c>.generated.cs</c> files whose presence also indicates synced dispatch.</param>
    /// <returns>True when continuous dispatch partials are emitted by sync; otherwise false.</returns>
    internal static bool IsReactionDispatchSynced(string root, params string[] generatedFiles)
    {
        if (generatedFiles.Any(File.Exists))
        {
            return true;
        }

        var projectFile = ConsumerRoot.ProjectFile(root);

        if (!File.Exists(projectFile))
        {
            return false;
        }

        try
        {
            var text = File.ReadAllText(projectFile);

            if (RecordText.Parse(text, RecordText.IsYaml(projectFile)) is not JsonObject document
                || document["sync"] is not JsonArray targets)
            {
                return false;
            }

            foreach (var target in targets.OfType<JsonObject>())
            {
                if (!string.Equals(JsonValues.PropString(target, "kind"), "reaction-dispatch", StringComparison.Ordinal))
                {
                    continue;
                }

                var stack = JsonValues.PropString(target, "stack");

                if (stack is null || string.Equals(stack, "dotnet", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return false;
    }

    /// <summary>Renders a thin partial companion class that pairs with the synced <c>.generated.cs</c> reaction dispatcher.</summary>
    /// <param name="plan">The resolved reaction scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string PartialHandler(ScaffoldedReaction plan)
    {
        var summary = plan.Title.Length > 0 ? $"{plan.Title}." : $"Answers {plan.EventId}.";
        var lines = new List<string>
        {
            $"namespace {plan.NamespaceBase}.Application.Reactions.{plan.FactFolder};",
            "",
            $"/// <summary>{summary}</summary>",
            ScaffoldNaming.ImplementsLine(plan.ReactionId),
            $"internal sealed partial class {plan.ClassName}",
            "{",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the event handler: one subscription to the trigger event, sending its command with explicit mediation settings.</summary>
    /// <param name="plan">The resolved reaction scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Handler(ScaffoldedReaction plan)
    {
        var lines = new List<string>();
        var unmatched = UnmatchedRequired(plan);
        var sendCommand = plan.Command is not null && unmatched.Count == 0;

        if (sendCommand)
        {
            lines.Add("using LiteBus.Commands.Abstractions;");
        }

        lines.Add("using LiteBus.Events.Abstractions;");

        if (sendCommand)
        {
            lines.Add("using LiteBus.Mediation.Abstractions;");
        }

        lines.Add($"using {plan.EventNamespace};");

        if (sendCommand)
        {
            lines.Add($"using {plan.Command!.Namespace};");
        }

        lines.Add("");
        lines.Add($"namespace {plan.NamespaceBase}.Application.Reactions.{plan.FactFolder};");
        lines.Add("");
        lines.Add(plan.Title.Length > 0 ? $"/// <summary>{plan.Title}.</summary>" : $"/// <summary>Answers {plan.EventId}.</summary>");
        lines.Add(ScaffoldNaming.ImplementsLine(plan.ReactionId));
        lines.Add($"internal sealed class {plan.ClassName} : IEventHandler<{plan.EventType}>");
        lines.Add("{");

        if (sendCommand)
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

        if (sendCommand)
        {
            lines.Add($"    public async Task HandleAsync({plan.EventType} @event, CancellationToken cancellationToken)");
        }
        else
        {
            lines.Add($"    public Task HandleAsync({plan.EventType} @event, CancellationToken cancellationToken)");
        }

        lines.Add("    {");

        if (sendCommand)
        {
            lines.Add($"        await _commands.SendAsync({Construction(plan)}, MediationSettings.System, cancellationToken);");
        }
        else if (plan.Command is not null)
        {
            lines.Add($"        throw new InvalidOperationException(\"Map the {ScaffoldNaming.Escape(unmatched[0].Name)} input of {ScaffoldNaming.Escape(plan.Command.Message)} from the {ScaffoldNaming.Escape(plan.EventType)} event.\");");
        }
        else
        {
            lines.Add($"        throw new InvalidOperationException(\"Answer the {plan.EventType} fact through its declared effect.\");");
        }

        lines.Add("    }");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The required inputs of the nested command no trigger event field names, in command order.</summary>
    /// <param name="plan">The resolved reaction scaffold.</param>
    /// <returns>The unmatched required inputs.</returns>
    private static List<ScaffoldPlan.ScaffoldInput> UnmatchedRequired(ScaffoldedReaction plan)
    {
        if (plan.Command is null)
        {
            return [];
        }

        return plan.Command.Inputs
            .Where(input => input.Required
                && !plan.EventFields.Any(field => string.Equals(field, input.Name, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    /// <summary>The construction of the nested command from the trigger event fields.</summary>
    /// <param name="plan">The resolved reaction scaffold.</param>
    /// <returns>The construction expression.</returns>
    private static string Construction(ScaffoldedReaction plan)
    {
        var command = plan.Command!;
        if (command.Inputs.Count == 0)
        {
            return $"new {command.Message}()";
        }

        var assignments = command.Inputs.Select(input =>
        {
            var prop = ScaffoldNaming.PropertyName(input.Name);
            var value = plan.EventFields.Any(field => string.Equals(field, input.Name, StringComparison.OrdinalIgnoreCase))
                ? $"@event.{ScaffoldNaming.PropertyName(plan.EventFields.Single(field => string.Equals(field, input.Name, StringComparison.OrdinalIgnoreCase)))}"
                : "default";
            return $"{prop} = {value}";
        });

        return $"new {command.Message} {{ {string.Join(", ", assignments)} }}";
    }
}
