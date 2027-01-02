using static LiteSpec.Cli.Scaffold.ProcessScaffoldPlan;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     Renders one process scaffold as C#: the process orchestrator driving the record
///     steps through the saga contract, with one saga step per record step, and the
///     process state record it carries between steps, in the process Application folder
///     of the module driving the process.
/// </summary>
static class ProcessScaffoldRender
{
    /// <summary>Renders every scaffold file of the plan, in write order.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <param name="root">The consumer root the relative paths resolve under.</param>
    /// <returns>The rendered files with consumer-relative paths.</returns>
    public static IReadOnlyList<ScaffoldPlan.ScaffoldFile> Render(ScaffoldedProcess plan, string root)
    {
        var moduleDir = Path.GetRelativePath(root, plan.ModuleProject);
        var dir = Path.Combine(moduleDir, "Application", "Processes", plan.Stem);
        var synced = ReactionScaffoldRender.IsReactionDispatchSynced(
            root,
            Path.Combine(root, dir, plan.Stem + "ProcessOrchestrator.generated.cs"),
            Path.Combine(root, dir, plan.Stem + "ProcessState.generated.cs"));

        return
        [
            new ScaffoldPlan.ScaffoldFile(
                Path.Combine(dir, plan.Stem + "ProcessOrchestrator.cs"),
                synced ? PartialOrchestrator(plan) : Orchestrator(plan)),
            new ScaffoldPlan.ScaffoldFile(
                Path.Combine(dir, plan.Stem + "ProcessState.cs"),
                synced ? PartialProcessState(plan) : ProcessState(plan)),
        ];
    }

    /// <summary>Renders a thin partial orchestrator companion that pairs with the synced <c>.generated.cs</c> dispatcher.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string PartialOrchestrator(ScaffoldedProcess plan)
    {
        var summary = plan.Title.Length > 0 ? $"{plan.Title}." : $"Orchestrates {plan.ProcessId}.";
        var lines = new List<string>
        {
            $"namespace {plan.NamespaceBase}.Application.Processes.{plan.Stem};",
            "",
            $"/// <summary>{summary}</summary>",
            ScaffoldNaming.ImplementsLine(plan.ProcessId),
            $"internal sealed partial class {plan.Stem}ProcessOrchestrator",
            "{",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders a thin partial process state companion that pairs with the synced <c>.generated.cs</c> state record.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string PartialProcessState(ScaffoldedProcess plan)
    {
        var summary = plan.Title.Length > 0 ? $"The saga state of {plan.Title}." : $"The saga state of {plan.ProcessId}.";
        var lines = new List<string>
        {
            $"namespace {plan.NamespaceBase}.Application.Processes.{plan.Stem};",
            "",
            $"/// <summary>{summary}</summary>",
            ScaffoldNaming.ImplementsLine(plan.ProcessId, "state"),
            $"internal sealed partial record {plan.Stem}ProcessState;",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the orchestrator: the saga contract with one saga step per record step.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Orchestrator(ScaffoldedProcess plan)
    {
        var lines = new List<string>
        {
            "using LiteBus.Commands.Abstractions;",
            "using LiteBus.Saga.Abstractions;",
            $"using {plan.TriggerNamespace};",
        };

        foreach (var space in plan.Commands.Select(command => InputsNamespace(command.Namespace)).Distinct(StringComparer.Ordinal).OrderBy(space => space, StringComparer.Ordinal))
        {
            lines.Add($"using {space};");
        }

        lines.Add(string.Empty);
        lines.Add($"namespace {plan.NamespaceBase}.Application.Processes.{plan.Stem};");
        lines.Add(string.Empty);
        lines.Add($"/// <summary>{plan.Title}.</summary>");
        lines.Add(ScaffoldNaming.ImplementsLine(plan.ProcessId));
        lines.Add($"internal sealed class {plan.Stem}ProcessOrchestrator : ISagaOrchestrator<{plan.Stem}ProcessState, {plan.TriggerType}>");
        lines.Add("{");
        lines.Add("    /// <summary>The saga definition id: the process record this orchestrator drives.</summary>");
        lines.Add($"    public string SagaDefinitionId => \"{plan.ProcessId}\";");
        lines.Add(string.Empty);
        lines.Add("    /// <summary>Keys one instance from the trigger field the record names.</summary>");
        lines.Add("    /// <param name=\"trigger\">The event starting or resuming the instance.</param>");
        lines.Add("    /// <returns>The correlation key value.</returns>");
        lines.Add("    public string CorrelationKey(" + plan.TriggerType + " trigger) => $\"{trigger." + plan.CorrelationProperty + "}\";");
        lines.Add(string.Empty);
        lines.Add("    /// <summary>Creates the initial state from the trigger.</summary>");
        lines.Add("    /// <param name=\"trigger\">The event starting the instance.</param>");
        lines.Add("    /// <returns>The initial state.</returns>");
        lines.Add($"    public {plan.Stem}ProcessState CreateInitialState({plan.TriggerType} trigger) => {InitialStateExpression(plan)};");
        lines.Add(string.Empty);
        lines.Add("    /// <summary>The process steps in record order, each sending its participant command.</summary>");
        lines.Add($"    public IReadOnlyList<SagaStep<{plan.Stem}ProcessState>> Steps =>");
        lines.Add("    [");

        for (var index = 0; index < plan.Steps.Count; index++)
        {
            lines.AddRange(Step(plan, plan.Steps[index], index == plan.Steps.Count - 1));
        }

        lines.Add("    ];");
        lines.Add(string.Empty);
        lines.Add("    /// <summary>Sends the completion command after every step reports done.</summary>");
        lines.Add("    /// <param name=\"state\">The saga state.</param>");
        lines.Add("    /// <param name=\"commands\">The mediator sending the completion command.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>A task.</returns>");
        var unmatched = UnmatchedRequired(plan, plan.CompletesWith);

        if (unmatched.Count == 0)
        {
            lines.Add($"    public async Task CompleteAsync({plan.Stem}ProcessState state, ICommandMediator commands, CancellationToken cancellationToken)");
            lines.Add("    {");
            lines.Add($"        await commands.SendAsync({Construction(plan, plan.CompletesWith)}, cancellationToken);");
            lines.Add("    }");
        }
        else
        {
            lines.Add($"    public Task CompleteAsync({plan.Stem}ProcessState state, ICommandMediator commands, CancellationToken cancellationToken)");
            lines.Add("    {");
            lines.Add($"        throw new InvalidOperationException(\"Map the {ScaffoldNaming.Escape(unmatched[0])} input of {ScaffoldNaming.Escape(plan.CompletesWith.Message)} from the process state before completing {ScaffoldNaming.Escape(plan.ProcessId)}.\");");
            lines.Add("    }");
        }
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the process state file: the state record the orchestrator carries between steps.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string ProcessState(ScaffoldedProcess plan)
    {
        var lines = new List<string>
        {
            $"namespace {plan.NamespaceBase}.Application.Processes.{plan.Stem};",
            "",
            $"/// <summary>The saga state of {plan.Title}.</summary>",
            ScaffoldNaming.ImplementsLine(plan.ProcessId, "state"),
        };

        if (plan.StateInputs.Count == 0)
        {
            lines.Add($"internal sealed record {plan.Stem}ProcessState;");
        }
        else
        {
            lines.Add($"internal sealed record {plan.Stem}ProcessState");
            lines.Add("{");

            for (var index = 0; index < plan.StateInputs.Count; index++)
            {
                if (index > 0)
                {
                    lines.Add("");
                }

                var input = plan.StateInputs[index];
                lines.Add($"    /// <summary>{input.Meaning}</summary>");
                lines.Add($"    public required {StateType(plan, OwnerOf(plan, input), input)} {ScaffoldNaming.PropertyName(input.Name)} {{ get; init; }}");
            }

            lines.Add("}");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders one saga step: the record key, the participant command, and the keys it waits for.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <param name="step">The record step to render.</param>
    /// <param name="last">Whether the step is the last one, closing the list.</param>
    /// <returns>The step lines.</returns>
    private static List<string> Step(ScaffoldedProcess plan, ProcessStep step, bool last)
    {
        var command = ById(plan, step.Runs);
        var after = step.After.Count == 0 ? "[]" : $"[{string.Join(", ", step.After.Select(key => $"\"{ScaffoldNaming.Escape(key)}\""))}]";
        var comma = last ? string.Empty : ",";
        var unmatched = UnmatchedRequired(plan, command);

        if (unmatched.Count > 0)
        {
            return
            [
                $"        new SagaStep<{plan.Stem}ProcessState>(",
                $"            \"{ScaffoldNaming.Escape(step.Id)}\",",
                $"            (state, commands, cancellationToken) => throw new InvalidOperationException(\"Map the {ScaffoldNaming.Escape(unmatched[0])} input of {ScaffoldNaming.Escape(command.Message)} from the process state.\"),",
                $"            {after}){comma}",
            ];
        }

        return
        [
            $"        new SagaStep<{plan.Stem}ProcessState>(",
            $"            \"{ScaffoldNaming.Escape(step.Id)}\",",
            "            async (state, commands, cancellationToken) =>",
            "            {",
            $"                await commands.SendAsync({Construction(plan, command)}, cancellationToken);",
            "                return new StepOutcome.Completed();",
            "            },",
            $"            {after}){comma}",
        ];
    }

    /// <summary>The names of the required inputs of one participant command no process state input names, in command order.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <param name="command">The participant command to check.</param>
    /// <returns>The unmatched required input names.</returns>
    private static List<string> UnmatchedRequired(ScaffoldedProcess plan, ProcessCommand command)
    {
        var state = plan.StateInputs.Select(input => ScaffoldNaming.PropertyName(input.Name)).ToHashSet(StringComparer.Ordinal);

        return command.Inputs
            .Where(input => input.Required && !state.Contains(ScaffoldNaming.PropertyName(input.Name)))
            .Select(input => input.Name)
            .ToList();
    }

    /// <summary>The construction of one participant command from the saga state.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <param name="command">The participant command to construct.</param>
    /// <returns>The construction expression.</returns>
    private static string Construction(ScaffoldedProcess plan, ProcessCommand command)
    {
        if (command.Inputs.Count == 0)
        {
            return $"new {command.Message}()";
        }

        var state = plan.StateInputs.Select(input => ScaffoldNaming.PropertyName(input.Name)).ToHashSet(StringComparer.Ordinal);
        var assignments = command.Inputs.Select(input =>
        {
            var prop = ScaffoldNaming.PropertyName(input.Name);
            var value = input.Required && state.Contains(prop) ? $"state.{prop}" : "default";
            return $"{prop} = {value}";
        });

        return $"new {command.Message} {{ {string.Join(", ", assignments)} }}";
    }

    /// <summary>The initial state expression: each state property from its trigger field, or a throw naming the state input no trigger field maps.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <returns>The object-initializer construction expression.</returns>
    private static string InitialStateExpression(ScaffoldedProcess plan)
    {
        if (plan.StateInputs.Count == 0)
        {
            return "new()";
        }

        var assignments = plan.StateInputs.Select(input =>
        {
            var prop = ScaffoldNaming.PropertyName(input.Name);
            var value = plan.TriggerFields.Any(field => string.Equals(field, input.Name, StringComparison.OrdinalIgnoreCase))
                ? $"trigger.{ScaffoldNaming.PropertyName(plan.TriggerFields.Single(field => string.Equals(field, input.Name, StringComparison.OrdinalIgnoreCase)))}"
                : $"throw new InvalidOperationException(\"Map the {ScaffoldNaming.Escape(prop)} state input from the {ScaffoldNaming.Escape(plan.TriggerType)} trigger.\")";
            return $"{prop} = {value}";
        });

        return $"new {plan.Stem}ProcessState {{ {string.Join(", ", assignments)} }}";
    }

    /// <summary>The participant command holding the state input, by first-seen order.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <param name="input">The state input to place.</param>
    /// <returns>The holding use case id.</returns>
    private static string OwnerOf(ScaffoldedProcess plan, ScaffoldPlan.ScaffoldInput input) =>
        plan.Commands.First(owner =>
                owner.Inputs.Any(entry => entry.Required && string.Equals(ScaffoldNaming.PropertyName(entry.Name), ScaffoldNaming.PropertyName(input.Name), StringComparison.Ordinal)))
            .UseCaseId;

    /// <summary>The participant command the use case id names.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <param name="useCaseId">The command use case id.</param>
    /// <returns>The resolved command.</returns>
    private static ProcessCommand ById(ScaffoldedProcess plan, string useCaseId) =>
        plan.Commands.Single(command => string.Equals(command.UseCaseId, useCaseId, StringComparison.Ordinal));

    /// <summary>The C# type of a state value, with complex rows named for the participant Inputs types.</summary>
    /// <param name="plan">The resolved process scaffold.</param>
    /// <param name="useCaseId">The command use case id holding the input.</param>
    /// <param name="input">The input to type.</param>
    /// <returns>The C# type name.</returns>
    private static string StateType(ScaffoldedProcess plan, string useCaseId, ScaffoldPlan.ScaffoldInput input)
    {
        var command = ById(plan, useCaseId);

        if (input.RowFields is not null && input.Type == "object")
        {
            return $"{InputsNamespace(command.Namespace)}.{command.Message}{ScaffoldNaming.PropertyName(input.Name)}";
        }

        if (input.RowFields is not null)
        {
            return ScaffoldNaming.FieldType("list", true, $"{InputsNamespace(command.Namespace)}.{command.Message}{ScaffoldNaming.PropertyName(ScaffoldNaming.Singular(input.Name))}Row");
        }

        if (input.Type == "list")
        {
            return ScaffoldNaming.FieldType("list", true, ScaffoldNaming.FieldType(input.ScalarItem ?? "string", true));
        }

        if (input.Type == "id")
        {
            return ScaffoldNaming.IdType(input.Identifies);
        }

        return ScaffoldNaming.FieldType(input.Type, true);
    }

    /// <summary>The Inputs namespace of one participant command, matching the use case scaffold message namespace.</summary>
    /// <param name="commandNamespace">The command namespace the plan resolved for the participant.</param>
    /// <returns>The Application Inputs namespace holding the command message.</returns>
    private static string InputsNamespace(string commandNamespace)
    {
        if (commandNamespace.EndsWith(".Inputs", StringComparison.Ordinal))
        {
            return commandNamespace;
        }

        var contracts = commandNamespace.IndexOf(".Contracts.", StringComparison.Ordinal);

        if (contracts >= 0)
        {
            return commandNamespace[..contracts] + ".Application." + commandNamespace[(contracts + ".Contracts.".Length)..] + ".Inputs";
        }

        if (commandNamespace.EndsWith(".Contracts", StringComparison.Ordinal))
        {
            return commandNamespace[..^".Contracts".Length] + ".Application.Inputs";
        }

        return commandNamespace + ".Inputs";
    }
}
