using System.Globalization;
using LiteSpec.Cli.Model.Configuration;
using static LiteSpec.Cli.Scaffold.ScaffoldPlan;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     Renders one use case scaffold as C#: the message in Inputs and the result in
///     Outputs of the use case Application folder with the handler and validator at its
///     root, one definition file per pipeline concern in the Definitions subfolder, and
///     the endpoint at the WebApi use case root with its request models in Requests and
///     its response models in Responses when a web entry point reaches it.
/// </summary>
/// <follows>litespec/core/backend-application#organize-application-by-use-case</follows>
static class ScaffoldRender
{
    /// <summary>Renders every scaffold file of the plan, in write order.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="root">The consumer root the relative paths resolve under.</param>
    /// <param name="syncTargets">The project sync targets; when a command-handlers or query-handlers target is active, the handler is a thin partial companion instead of a full stub.</param>
    /// <returns>The rendered files with consumer-relative paths.</returns>
    public static IReadOnlyList<ScaffoldFile> Render(ScaffoldedUseCase plan, string root, IReadOnlyList<SyncTarget>? syncTargets = null)
    {
        var names = NamesOf(plan);
        var moduleDir = Path.GetRelativePath(root, plan.ModuleProject);
        string[] appLayers = plan.AggregateName is null ? ["UseCases", "Module"] : ["UseCases", names.Aggregates];
        string[] webLayers = plan.AggregateName is null ? ["Module"] : [names.Aggregates];
        var appDir = Path.Combine([moduleDir, "Application", .. appLayers, plan.Stem]);
        var inputsDir = Path.Combine(appDir, "Inputs");
        var outputsDir = Path.Combine(appDir, "Outputs");
        var definitionsDir = Path.Combine(appDir, "Definitions");
        var messageRows = MessageRows(plan, names.Message);
        var resultRows = ResultRows(plan, names.Result);
        var commandHandlersActive = syncTargets?.Any(target => target.Kind == "command-handlers") == true;
        var queryTarget = syncTargets?.FirstOrDefault(target => target.Kind == "query-handlers");
        var queryHandlersActive = queryTarget is not null;

        var files = new List<ScaffoldFile>
        {
            new(At(inputsDir, names.Message + ".cs"), Message(plan, names)),
        };

        foreach (var row in messageRows)
        {
            files.Add(new(At(inputsDir, row.Name + ".cs"), RowFile(names.Inputs, plan, row, "inputs")));
        }

        var handlerCompanion = plan.Kind == "command" ? commandHandlersActive : queryHandlersActive;
        files.Add(new(At(appDir, names.Message + "Handler.cs"), Handler(plan, names, handlerCompanion, queryTarget?.PersistenceDialect)));

        if (HasStructuralRules(plan))
        {
            files.Add(new(At(appDir, names.Message + "Validator.cs"), Validator(plan, names)));
        }

        files.Add(new(At(outputsDir, names.Result + ".cs"), Result(plan, names)));

        foreach (var row in resultRows)
        {
            if (messageRows.All(message => message.Name != row.Name))
            {
                files.Add(new(At(outputsDir, row.Name + ".cs"), RowFile(names.Outputs, plan, row, "outputs")));
            }
        }

        files.Add(new(At(definitionsDir, names.Message + "AuthorizationDefinition.cs"), Authorization(plan, names)));
        files.Add(new(At(definitionsDir, names.Message + "AuditDefinition.cs"), Audit(plan, names)));
        files.Add(new(At(definitionsDir, names.Message + "TenancyDefinition.cs"), Tenancy(plan, names)));
        files.Add(new(At(definitionsDir, names.Message + "IdempotencyDefinition.cs"), Idempotency(plan, names)));

        if (plan.WriteEndpoint)
        {
            var webDir = Path.Combine([moduleDir, "WebApi", .. webLayers, plan.Stem]);
            var requestsDir = Path.Combine(webDir, "Requests");
            var responsesDir = Path.Combine(webDir, "Responses");
            files.Add(new(At(webDir, plan.Stem + "Endpoint.cs"), Endpoint(plan, names)));
            files.Add(new(At(requestsDir, plan.Stem + InboundName(plan) + ".cs"), Request(plan, names)));

            foreach (var row in RequestRows(plan))
            {
                files.Add(new(At(requestsDir, row.Name + ".cs"), RowFile(names.Requests, plan, row, IsGet(plan) ? "query-string" : "request")));
            }

            if (!IsOutputLessCommand(plan))
            {
                files.Add(new(At(responsesDir, plan.Stem + "Response.cs"), Response(plan, names)));

                foreach (var row in ResponseRows(plan))
                {
                    files.Add(new(At(responsesDir, row.Name + ".cs"), RowFile(names.Responses, plan, row, "response")));
                }
            }
        }

        return files;
    }

    /// <summary>The computed namespaces and type names of the scaffold.</summary>
    /// <param name="App">The Application folder namespace.</param>
    /// <param name="Inputs">The Application Inputs folder namespace.</param>
    /// <param name="Outputs">The Application Outputs folder namespace.</param>
    /// <param name="Web">The WebApi folder namespace.</param>
    /// <param name="Requests">The WebApi Requests folder namespace.</param>
    /// <param name="Responses">The WebApi Responses folder namespace.</param>
    /// <param name="Domain">The aggregate Domain namespace.</param>
    /// <param name="Aggregates">The plural aggregate folder name, or empty for a module-level use case.</param>
    /// <param name="Aggregate">The aggregate type name.</param>
    /// <param name="Message">The message type name.</param>
    /// <param name="Result">The result type name.</param>
    private sealed record ScaffoldNames(
        string App,
        string Inputs,
        string Outputs,
        string Web,
        string Requests,
        string Responses,
        string Domain,
        string Aggregates,
        string Aggregate,
        string Message,
        string Result);

    /// <summary>The computed namespaces and type names of the plan.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The names the renderers share.</returns>
    private static ScaffoldNames NamesOf(ScaffoldedUseCase plan)
    {
        var aggregates = plan.AggregateName is null ? "" : LiteSpec.Model.Naming.PluralPascal(plan.AggregateName);
        var aggregate = plan.AggregateName is null ? "" : LiteSpec.Model.Naming.Pascal(plan.AggregateName);
        var segment = plan.AggregateName is null ? "Module" : aggregates;
        var message = plan.Stem + (plan.Kind == "command" ? "Command" : "Query");
        var result = plan.Stem + (plan.Kind == "command" ? "CommandResult" : "QueryResult");
        var app = $"{plan.NamespaceBase}.Application.UseCases.{segment}.{plan.Stem}";
        var web = $"{plan.NamespaceBase}.WebApi.{segment}.{plan.Stem}";
        var domain = aggregates.Length == 0 ? $"{plan.NamespaceBase}.Domain" : $"{plan.NamespaceBase}.Domain.{aggregates}";

        return new ScaffoldNames(
            app,
            $"{app}.Inputs",
            $"{app}.Outputs",
            web,
            $"{web}.Requests",
            $"{web}.Responses",
            domain,
            aggregates,
            aggregate,
            message,
            result);
    }

    /// <summary>The consumer-relative path of a file in a folder.</summary>
    /// <param name="folder">The folder relative to the consumer root.</param>
    /// <param name="file">The file name.</param>
    /// <returns>The relative file path.</returns>
    private static string At(string folder, string file) => Path.Combine(folder, file);

    /// <summary>Renders the command or query message from the record inputs.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Message(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var lines = new List<string>
        {
            plan.Kind == "command" ? "using LiteBus.Commands.Abstractions;" : "using LiteBus.Queries.Abstractions;",
            $"using {names.Outputs};",
        };

        if (plan.Inputs.Any(InputNeedsIdentifiers))
        {
            lines.Add($"using {names.Domain}.Identifiers;");
        }

        lines.Add("");
        lines.Add($"namespace {names.Inputs};");
        lines.Add("");
        lines.Add($"/// <summary>{plan.Title}.</summary>");

        foreach (var input in plan.Inputs)
        {
            lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(input.Name)}\">{input.Meaning}</param>");
        }

        lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId, "inputs"));
        var baseClause = plan.Kind == "command" ? $": ICommand<{names.Result}>" : $": IQuery<{names.Result}>";
        var fields = plan.Inputs.Select(input => (InputType(input, names.Message), ScaffoldNaming.PropertyName(input.Name))).ToList();
        lines.AddRange(RecordLines(names.Message, fields, baseClause));

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The most positional record parameters the style budget allows before a record takes init properties.</summary>
    private const int MaxPositionalFields = 6;

    /// <summary>Whether an input names a typed identifier type from the Domain identifiers folder.</summary>
    /// <param name="input">The input to check.</param>
    /// <returns>True when the input type or a row leaf type is an identity.</returns>
    private static bool InputNeedsIdentifiers(ScaffoldInput input) =>
        input.Type == "id" || (input.RowFields?.Any(leaf => leaf.Type == "id") ?? false);

    /// <summary>Whether any field names a typed identifier type from the Domain identifiers folder.</summary>
    /// <param name="fields">The fields to check.</param>
    /// <returns>True when a field or a row leaf type is an identity.</returns>
    private static bool NeedsIdentifiers(IEnumerable<FieldShape> fields) =>
        fields.Any(field => field.Type == "id" || (field.RowFields?.Any(leaf => leaf.Type == "id") ?? false));

    /// <summary>The product root segment of the namespace base, such as Library for Library.Lending.</summary>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The root segment.</returns>
    private static string RootSegment(ScaffoldNames names) => names.Domain.Split('.')[0];

    /// <summary>The declaration lines of one record: a positional record within the parameter budget, otherwise init properties.</summary>
    /// <param name="typeName">The record type name.</param>
    /// <param name="fields">The field types and names in record order.</param>
    /// <param name="baseClause">The base interface clause of the record, or null.</param>
    /// <returns>The declaration lines.</returns>
    private static List<string> RecordLines(string typeName, List<(string Type, string Name)> fields, string? baseClause = null)
    {
        var clause = baseClause is null ? "" : $" {baseClause}";

        if (fields.Count == 0)
        {
            return [$"internal sealed record {typeName}{clause};"];
        }

        if (fields.Count > MaxPositionalFields)
        {
            var lines = new List<string> { $"internal sealed record {typeName}{clause}", "{" };

            foreach (var field in fields)
            {
                lines.Add($"    public required {field.Type} {field.Name} {{ get; init; }}");
            }

            lines.Add("}");

            return lines;
        }

        var positional = new List<string> { $"internal sealed record {typeName}(" };

        for (var index = 0; index < fields.Count; index++)
        {
            var comma = index == fields.Count - 1 ? $"){clause};" : ",";
            positional.Add($"    {fields[index].Type} {fields[index].Name}{comma}");
        }

        return positional;
    }

    /// <summary>One complex sub-type of the message, result, request or response, written as one file in its part folder.</summary>
    /// <param name="Name">The row record name.</param>
    /// <param name="Meaning">The row meaning the record states.</param>
    /// <param name="Leaves">The leaf fields in record order.</param>
    private sealed record ScaffoldRow(string Name, string Meaning, IReadOnlyList<FieldShape> Leaves);

    /// <summary>The complex sub-types of message list inputs carrying rows and object inputs carrying groups, in record order.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="owner">The message type name holding the sub-types.</param>
    /// <returns>The message rows, one per list input carrying rows and one per object input carrying groups.</returns>
    private static List<ScaffoldRow> MessageRows(ScaffoldedUseCase plan, string owner)
    {
        var rows = new List<ScaffoldRow>();

        foreach (var input in plan.Inputs)
        {
            if (input.RowFields is not null)
            {
                rows.Add(new ScaffoldRow(RowTypeName(owner, input.Name, input.Type), input.Meaning, input.RowFields));
            }
        }

        return rows;
    }

    /// <summary>The complex sub-types of the command outputs or query fields carrying rows or groups, in record order.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="owner">The result type name holding the sub-types.</param>
    /// <returns>The result rows, one per output value carrying rows and one per object value carrying groups.</returns>
    private static List<ScaffoldRow> ResultRows(ScaffoldedUseCase plan, string owner)
    {
        var rows = new List<ScaffoldRow>();

        var outputs = plan.Kind == "command"
            ? (IReadOnlyList<FieldShape>)(plan.CommandOutputs ?? [])
            : (plan.QueryGroups ?? []).SelectMany(group => group.Fields).ToList();

        foreach (var output in outputs)
        {
            if (output.RowFields is not null)
            {
                rows.Add(new ScaffoldRow(RowTypeName(owner, output.Name, output.Type), output.Meaning, output.RowFields));
            }
        }

        return rows;
    }

    /// <summary>Renders one part folder file for a complex sub-type: a row of the message, result, request or response.</summary>
    /// <param name="rowNamespace">The namespace of the part folder the file sits in.</param>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="row">The row to render.</param>
    /// <param name="facet">The facet the part mark carries for its folder.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RowFile(string rowNamespace, ScaffoldedUseCase plan, ScaffoldRow row, string facet)
    {
        var lines = new List<string>();

        if (NeedsIdentifiers(row.Leaves))
        {
            lines.Add($"using {NamesOf(plan).Domain}.Identifiers;");
            lines.Add("");
        }

        lines.Add($"namespace {rowNamespace};");
        lines.Add("");
        lines.Add($"/// <summary>{row.Meaning}</summary>");

        foreach (var leaf in row.Leaves)
        {
            lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(leaf.Name)}\">{leaf.Meaning}</param>");
        }

        lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId, facet));
        var fields = row.Leaves.Select(leaf => (RowLeafType(leaf), ScaffoldNaming.PropertyName(leaf.Name))).ToList();
        lines.AddRange(RecordLines(row.Name, fields));

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The row record name of a list field, such as LoanRow for loans.</summary>
    /// <param name="fieldName">The field name as written.</param>
    /// <returns>The row record name.</returns>
    private static string RowName(string fieldName) => ScaffoldNaming.PropertyName(ScaffoldNaming.Singular(fieldName)) + "Row";

    /// <summary>The sub-type name of a complex field: the holding type name with the field for an object, the holding type name with the row record for a list.</summary>
    /// <param name="owner">The holding type name.</param>
    /// <param name="fieldName">The field name as written.</param>
    /// <param name="type">The record field type.</param>
    /// <returns>The sub-type name.</returns>
    private static string RowTypeName(string owner, string fieldName, string type) =>
        type == "object" ? owner + ScaffoldNaming.PropertyName(fieldName) : owner + RowName(fieldName);

    /// <summary>The C# type of a row leaf, with aggregate identities as typed identifiers.</summary>
    /// <param name="leaf">The leaf field to type.</param>
    /// <returns>The C# type name.</returns>
    private static string RowLeafType(FieldShape leaf)
    {
        if (leaf.Type == "id")
        {
            var id = ScaffoldNaming.IdType(leaf.Identifies);

            return leaf.Required ? id : id + "?";
        }

        return ScaffoldNaming.FieldType(leaf.Type, leaf.Required);
    }

    /// <summary>The C# type of a message input, with complex rows and groups named for the Inputs folder.</summary>
    /// <param name="input">The input to type.</param>
    /// <param name="owner">The message type name holding the sub-types.</param>
    /// <returns>The C# type name.</returns>
    private static string InputType(ScaffoldInput input, string owner)
    {
        if (input.RowFields is not null && input.Type == "object")
        {
            var body = "Inputs." + RowTypeName(owner, input.Name, input.Type);
            return input.Required ? body : body + "?";
        }

        if (input.RowFields is not null)
        {
            return ScaffoldNaming.FieldType("list", input.Required, "Inputs." + RowTypeName(owner, input.Name, input.Type));
        }

        if (input.Type == "list")
        {
            return ScaffoldNaming.FieldType("list", input.Required, ScaffoldNaming.FieldType(input.ScalarItem ?? "string", true));
        }

        if (input.Type == "id")
        {
            var id = ScaffoldNaming.IdType(input.Identifies);

            return input.Required ? id : id + "?";
        }

        return ScaffoldNaming.FieldType(input.Type, input.Required);
    }

    /// <summary>Whether the command carries a structural rule: a required caller input with an empty value.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>True when the command keeps a validator file; otherwise false.</returns>
    private static bool HasStructuralRules(ScaffoldedUseCase plan) =>
        plan.Kind == "command"
        && plan.Inputs.Any(input => input is { Required: true, Origin: "caller" } && PresenceCheck(input) is not null);

    /// <summary>Renders the command or query handler: load, call and stage for a command, projection for a query.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <param name="companion">Whether to emit a thin partial companion with commented hook stubs instead of a full handler stub.</param>
    /// <param name="queryDialect">The persistence dialect of the query-handlers sync target, or null when none is active.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Handler(ScaffoldedUseCase plan, ScaffoldNames names, bool companion, string? queryDialect)
    {
        if (companion)
        {
            return plan.Kind == "command"
                ? string.Join('\n', CommandHandlerCompanion(plan, names)) + "\n"
                : string.Join('\n', QueryHandlerCompanion(plan, names, queryDialect)) + "\n";
        }

        var lines = new List<string>
        {
            plan.Kind == "command" ? "using LiteBus.Commands.Abstractions;" : "using LiteBus.Queries.Abstractions;",
            $"using {names.Inputs};",
            $"using {names.Outputs};",
        };

        if (plan.Kind == "command")
        {
            lines.Add($"using {names.Domain};");
        }

        lines.Add("");
        lines.Add($"namespace {names.App};");
        lines.Add("");
        lines.Add($"/// <summary>{plan.FirstStatement ?? plan.Title + "."}</summary>");
        lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId));

        return plan.Kind == "command"
            ? string.Join('\n', CommandHandler(plan, names, lines)) + "\n"
            : string.Join('\n', QueryHandler(plan, names, lines)) + "\n";
    }

    /// <summary>Renders a thin partial command handler companion with commented hook stubs, used when a command-handlers sync target is active.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file lines.</returns>
    private static List<string> CommandHandlerCompanion(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var lines = new List<string>
        {
            $"using {names.Inputs};",
        };

        if (names.Aggregate.Length > 0)
        {
            lines.Add($"using {names.Domain};");
        }

        lines.Add("");
        lines.Add($"namespace {names.App};");
        lines.Add("");
        lines.Add($"/// <summary>Optional hook companion for <see cref=\"{names.Message}Handler\"/>.</summary>");
        lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId));
        lines.Add($"internal sealed partial class {names.Message}Handler");
        lines.Add("{");

        if (names.Aggregate.Length > 0)
        {
            lines.Add($"    // partial void OnAfterAct({names.Message} command, {names.Aggregate} aggregate);");
            lines.Add($"    // partial void ConfigureAudit({names.Message} command, {names.Aggregate} aggregate, IAuditScope auditScope);");
        }

        lines.Add("}");

        return lines;
    }

    /// <summary>Renders a thin partial query handler companion with a commented ApplyCustomFilter stub, used when a query-handlers sync target is active.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <param name="dialect">The persistence dialect of the query-handlers sync target, or null when the target names none.</param>
    /// <returns>The file lines.</returns>
    private static List<string> QueryHandlerCompanion(ScaffoldedUseCase plan, ScaffoldNames names, string? dialect)
    {
        var marten = dialect switch
        {
            "marten-standard" or "marten-module-store" => true,
            "relational" or "hybrid-sqlite" => false,
            _ => string.Equals(plan.PersistenceOrm, "marten", StringComparison.OrdinalIgnoreCase),
        };
        var sourceType = marten ? "IMartenQueryable<TSource>" : "IQueryable<TSource>";

        var lines = new List<string>
        {
            $"using {names.Inputs};",
            "",
            $"namespace {names.App};",
            "",
            $"/// <summary>Optional hook companion for <see cref=\"{names.Message}Handler\"/>.</summary>",
            ScaffoldNaming.ImplementsLine(plan.UseCaseId),
            $"internal sealed partial class {names.Message}Handler",
            "{",
            $"    // partial void ApplyCustomFilter({names.Message} query, ref {sourceType} source);",
        };

        if (string.Equals(dialect, "hybrid-sqlite", StringComparison.Ordinal))
        {
            lines.Add($"    // partial void ApplyPostLoadFilter({names.Message} query, ref IEnumerable<TSource> rows);");
        }

        lines.Add("}");

        return lines;
    }

    /// <summary>Appends the command handler body: load the aggregate, call the act, and stage it.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <param name="lines">The file lines built so far.</param>
    /// <returns>The complete file lines.</returns>
    private static List<string> CommandHandler(ScaffoldedUseCase plan, ScaffoldNames names, List<string> lines)
    {
        var variable = char.ToLowerInvariant(names.Aggregate[0]) + names.Aggregate[1..];
        var repository = "I" + names.Aggregate + "Repository";
        var field = "_" + variable + "Repository";
        var loader = LoadInput(plan);
        var creation = loader is null;
        var factory = creation ? FactoryCall(plan, names, variable) : null;
        var load = creation
            ? factory
            : $"var {variable} = await {field}.GetByIdAsync(command.{ScaffoldNaming.PropertyName(loader!.Name)}, cancellationToken);";

        lines.Add($"internal sealed class {names.Message}Handler : ICommandHandler<{names.Message}, {names.Result}>");
        lines.Add("{");
        lines.Add($"    /// <summary>The {plan.AggregateName} store the handler loads and stages.</summary>");
        lines.Add($"    private readonly {repository} {field};");
        lines.Add("");
        lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{names.Message}Handler\"/> class.</summary>");
        lines.Add($"    /// <param name=\"{variable}Repository\">The {plan.AggregateName} store the handler loads and stages.</param>");
        lines.Add($"    public {names.Message}Handler({repository} {variable}Repository)");
        lines.Add("    {");
        lines.Add($"        {field} = {variable}Repository;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Handles the message: loads the aggregate, calls the act, and stages the change.</summary>");
        lines.Add("    /// <param name=\"command\">The command to handle.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The command result.</returns>");
        lines.Add($"    public async Task<{names.Result}> HandleAsync({names.Message} command, CancellationToken cancellationToken)");
        lines.Add("    {");
        if (creation && factory is null)
        {
            lines.Add("        throw new NotImplementedException(\"Wire aggregate factory arguments from command.\");");
            lines.Add("    }");
            lines.Add("}");

            return lines;
        }

        lines.Add($"        {load}");

        if (!creation)
        {
            var arguments = string.Join(", ", plan.Inputs
                .Where(input => !ReferenceEquals(input, loader))
                .Select(input => "command." + ScaffoldNaming.PropertyName(input.Name)));
            lines.Add($"        {variable}.{plan.Act}({arguments});");
        }

        lines.Add(IsRemoval(plan)
            ? $"        {field}.Remove({variable});"
            : $"        {field}.Store({variable});");
        var resultValue = ResultValue(plan, names, variable);

        lines.Add(resultValue is null
            ? "        throw new NotImplementedException(\"Map command outputs to the result.\");"
            : $"        return {resultValue};");

        lines.Add("    }");
        lines.Add("}");

        return lines;
    }

    /// <summary>The input the handler loads the aggregate by: the first caller id input, else the first id input.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The loading input, or null when no input carries an id.</returns>
    private static ScaffoldInput? LoadInput(ScaffoldedUseCase plan)
    {
        foreach (var input in plan.Inputs)
        {
            if (input.Type == "id" && input.Origin == "caller")
            {
                return input;
            }
        }

        foreach (var input in plan.Inputs)
        {
            if (input.Type == "id")
            {
                return input;
            }
        }

        return null;
    }

    /// <summary>The static factory call that creates the aggregate for a creation command, or null when a complex input cannot be mapped from the command.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <param name="variable">The aggregate variable name.</param>
    /// <returns>The factory call assignment, or null.</returns>
    private static string? FactoryCall(ScaffoldedUseCase plan, ScaffoldNames names, string variable)
    {
        if (plan.Inputs.Any(input => input.RowFields is not null))
        {
            return null;
        }

        var arguments = string.Join(", ", plan.Inputs.Select(input => "command." + ScaffoldNaming.PropertyName(input.Name)));

        return $"var {variable} = {names.Aggregate}.{plan.Act}({arguments});";
    }

    /// <summary>Whether the use case creates its aggregate: a command that loads no aggregate by an identity input and answers on POST.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>True for a creation command; otherwise false.</returns>
    private static bool IsCreation(ScaffoldedUseCase plan) =>
        plan.Kind == "command"
        && LoadInput(plan) is null
        && string.Equals(plan.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the command removes its aggregate: it answers on DELETE, so the handler stages a removal.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>True for a DELETE command; otherwise false.</returns>
    private static bool IsRemoval(ScaffoldedUseCase plan) =>
        plan.Kind == "command"
        && string.Equals(plan.HttpMethod, "DELETE", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the use case answers on GET, so its inbound binding is a query string and never a body.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>True for a GET use case; otherwise false.</returns>
    private static bool IsGet(ScaffoldedUseCase plan) =>
        string.Equals(plan.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase);

    /// <summary>The inbound binding suffix of the use case: QueryString on GET, Request otherwise.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The suffix, without the stem.</returns>
    private static string InboundName(ScaffoldedUseCase plan) => IsGet(plan) ? "QueryString" : "Request";

    /// <summary>Whether the command declares no outputs, so its endpoint answers 204 No Content with no response model.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>True for a command with no output fields; otherwise false.</returns>
    private static bool IsOutputLessCommand(ScaffoldedUseCase plan) =>
        plan.Kind == "command" && (plan.CommandOutputs is null || plan.CommandOutputs.Count == 0);

    /// <summary>The result value the command handler returns, or null when an output cannot be mapped from the aggregate.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <param name="variable">The aggregate variable name.</param>
    /// <returns>The return expression, or null when an output has no mapping.</returns>
    private static string? ResultValue(ScaffoldedUseCase plan, ScaffoldNames names, string variable)
    {
        if (plan.CommandOutputs is null || plan.CommandOutputs.Count == 0)
        {
            return $"new {names.Result}({variable}.Id)";
        }

        var identity = names.Aggregate + "Id";

        foreach (var output in plan.CommandOutputs)
        {
            if (!string.Equals(ScaffoldNaming.PropertyName(output.Name), identity, StringComparison.Ordinal))
            {
                return null;
            }
        }

        if (plan.CommandOutputs.Count > MaxPositionalFields)
        {
            var assignments = string.Join(", ", plan.CommandOutputs.Select(output => $"{ScaffoldNaming.PropertyName(output.Name)} = {variable}.Id"));

            return $"new {names.Result} {{ {assignments} }}";
        }

        var values = string.Join(", ", plan.CommandOutputs.Select(output => variable + ".Id"));

        return $"new {names.Result}({values})";
    }

    /// <summary>Appends the query handler body: project the read through the configured read session or database context.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <param name="lines">The file lines built so far.</param>
    /// <returns>The complete file lines.</returns>
    private static List<string> QueryHandler(ScaffoldedUseCase plan, ScaffoldNames names, List<string> lines)
    {
        var efCore = string.Equals(plan.PersistenceOrm, "efcore", StringComparison.OrdinalIgnoreCase);
        var contextType = efCore ? "IReadDbContext" : "IQuerySession";
        var paramName = efCore ? "readContext" : "session";
        var fieldName = efCore ? "_readContext" : "_session";
        var role = efCore ? "read database context" : "read session";

        lines.Add($"internal sealed class {names.Message}Handler : IQueryHandler<{names.Message}, {names.Result}>");
        lines.Add("{");
        lines.Add($"    /// <summary>The {role} the handler projects through.</summary>");
        lines.Add($"    private readonly {contextType} {fieldName};");
        lines.Add("");
        lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{names.Message}Handler\"/> class.</summary>");
        lines.Add($"    /// <param name=\"{paramName}\">The {role} the handler projects through.</param>");
        lines.Add($"    public {names.Message}Handler({contextType} {paramName})");
        lines.Add("    {");
        lines.Add($"        {fieldName} = {paramName};");
        lines.Add("    }");
        lines.Add("");
        lines.Add($"    /// <summary>Handles the query: projects the {role} into the result.</summary>");
        lines.Add("    /// <param name=\"query\">The query to handle.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The query result.</returns>");
        lines.Add($"    public Task<{names.Result}> HandleAsync({names.Message} query, CancellationToken cancellationToken)");
        lines.Add("    {");
        lines.Add("        throw new NotImplementedException(\"Implement query projection.\");");
        lines.Add("    }");
        lines.Add("}");

        return lines;
    }

    /// <summary>Renders the validator of a command with inputs: one presence check per required caller input, on the LiteBus validator contract.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Validator(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var lines = new List<string>
        {
            "using LiteBus.Commands.Abstractions;",
            $"using {names.Outputs};",
            $"using {names.Inputs};",
            "using LiteBus.Messaging.Abstractions;",
            $"using {RootSegment(names)}.Kernel.Domain;",
            "",
            $"namespace {names.App};",
            "",
            $"/// <summary>Checks the structural input of {plan.UseCaseName} before Domain runs.</summary>",
            ScaffoldNaming.ImplementsLine(plan.UseCaseId, "validation"),
            $"internal sealed class {names.Message}Validator : ICommandValidator<{names.Message}>",
            "{",
            "    /// <inheritdoc />",
            $"    public Task<Validity> ValidateAsync({names.Message} command, CancellationToken cancellationToken = default)",
            "    {",
            "        ArgumentNullException.ThrowIfNull(command);",
            "        var failures = new List<ValidationFailure>();",
            "",
        };

        foreach (var input in plan.Inputs)
        {
            if (input is { Required: true, Origin: "caller" } && PresenceCheck(input) is { } check)
            {
                var member = ScaffoldNaming.PropertyName(input.Name);
                lines.Add($"        if ({check})");
                lines.Add("        {");
                lines.Add("            failures.Add(new ValidationFailure(");
                lines.Add($"                \"A {ScaffoldNaming.Escape(input.Name)} is required.\", nameof(command.{member}), ValidationCodes.Required));");
                lines.Add("        }");
                lines.Add("");
            }
        }

        lines.Add("        return Task.FromResult(failures.Count == 0 ? Validity.Valid : Validity.Invalid(failures));");
        lines.Add("    }");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The presence check of a required caller input, or null when its type carries no empty value.</summary>
    /// <param name="input">The input to check.</param>
    /// <returns>The check expression, or null.</returns>
    private static string? PresenceCheck(ScaffoldInput input)
    {
        var member = "command." + ScaffoldNaming.PropertyName(input.Name);

        if (input.Type is "text" or "email" or "choice")
        {
            return $"string.IsNullOrWhiteSpace({member})";
        }

        if (input.Type == "id")
        {
            return ScaffoldNaming.IdType(input.Identifies) == "Guid"
                ? $"{member} == Guid.Empty"
                : $"{member} == default";
        }

        if (input.Type == "list")
        {
            return $"{member} is null || {member}.Count == 0";
        }

        return null;
    }

    /// <summary>Renders the command or query result from the record outputs.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Result(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var lines = new List<string>();

        if (plan.Kind == "command")
        {
            var outputs = plan.CommandOutputs ?? [];
            var summary = outputs.Count == 0 && plan.SuccessMeaning is { Length: > 0 } meaning
                ? meaning
                : plan.Title + ".";

            if ((outputs.Count == 0 && plan.AggregateName is not null) || NeedsIdentifiers(outputs))
            {
                lines.Add($"using {names.Domain}.Identifiers;");
                lines.Add("");
            }

            lines.Add($"namespace {names.Outputs};");
            lines.Add("");

            if (outputs.Count == 0 && plan.AggregateName is not null)
            {
                lines.Add($"/// <summary>{summary}</summary>");
                lines.Add($"/// <param name=\"{names.Aggregate}Id\">The identity of the {plan.AggregateName}.</param>");
                lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId, "outputs"));
                lines.Add($"internal sealed record {names.Result}({names.Aggregate}Id {names.Aggregate}Id);");
            }
            else
            {
                lines.Add($"/// <summary>{summary}</summary>");

                foreach (var output in outputs)
                {
                    lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(output.Name)}\">{output.Meaning}</param>");
                }

                lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId, "outputs"));
                var fields = outputs.Select(output => (ShapeType(output, names.Result), ScaffoldNaming.PropertyName(output.Name))).ToList();
                lines.AddRange(RecordLines(names.Result, fields));
            }
        }
        else
        {
            var summary = plan.SuccessMeaning is { Length: > 0 } meaning ? meaning : plan.Title + ".";
            var fields = (plan.QueryGroups ?? []).SelectMany(group => group.Fields).ToList();

            if (NeedsIdentifiers(fields))
            {
                lines.Add($"using {names.Domain}.Identifiers;");
                lines.Add("");
            }

            lines.Add($"namespace {names.Outputs};");
            lines.Add("");
            lines.Add($"/// <summary>{summary}</summary>");

            foreach (var field in fields)
            {
                lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(field.Name)}\">{field.Meaning}</param>");
            }

            lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId, "outputs"));
            var shapes = fields.Select(field => (ShapeType(field, names.Result), ScaffoldNaming.PropertyName(field.Name))).ToList();
            lines.AddRange(RecordLines(names.Result, shapes));
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The C# type of an output value, with complex rows and groups named for the Outputs folder.</summary>
    /// <param name="field">The output value to type.</param>
    /// <param name="owner">The result type name holding the sub-types.</param>
    /// <returns>The C# type name.</returns>
    private static string ShapeType(FieldShape field, string owner)
    {
        if (field.RowFields is not null && field.Type == "object")
        {
            var body = "Outputs." + RowTypeName(owner, field.Name, field.Type);
            return field.Required ? body : body + "?";
        }

        if (field.RowFields is not null)
        {
            return ScaffoldNaming.FieldType("list", field.Required, "Outputs." + RowTypeName(owner, field.Name, field.Type));
        }

        if (field.Type == "list")
        {
            return ScaffoldNaming.FieldType("list", true, ScaffoldNaming.FieldType(field.ScalarItem ?? "string", true));
        }

        if (field.Type == "id")
        {
            return ScaffoldNaming.IdType(field.Identifies);
        }

        return ScaffoldNaming.FieldType(field.Type, true);
    }

    /// <summary>Renders the authorization definition from the access grant.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Authorization(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var declaration = AuthorizationOf(plan);
        var lines = new List<string>
        {
            "using LiteBus.Messaging.Abstractions;",
            $"using {names.Outputs};",
            $"using {names.Inputs};",
        };

        if (declaration.Contains("TimeSpan", StringComparison.Ordinal))
        {
            lines.Insert(0, "using System;");
        }

        if (declaration.Contains("AccessPolicies", StringComparison.Ordinal))
        {
            lines.Add($"using {RootSegment(names)}.Platform.Access;");
        }

        lines.Add("");
        lines.Add($"namespace {names.App}.Definitions;");
        lines.Add("");
        var summary = plan.Grant is null
            ? $"Authorizes {plan.Title}."
            : $"Authorizes {plan.Title} from the {plan.Grant} grant.";
        lines.Add($"/// <summary>{summary}</summary>");
        lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId, "authorization"));
        lines.Add($"internal sealed class {names.Message}AuthorizationDefinition : IAuthorizationDefinition<{names.Message}>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the authorization the guard evaluates for the message.</summary>");

        lines.Add($"    public AuthorizationDeclaration Authorization => {declaration};");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The authorization declaration for the access grant: the authorized policy with the recent sign-in policy appended when the record states its window.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The declaration expression.</returns>
    private static string AuthorizationOf(ScaffoldedUseCase plan)
    {
        var grant = plan.Grant ?? "anonymous";

        if (PolicyOf(grant) is not { } policy)
        {
            return grant == "anonymous"
                ? "AuthorizationDeclaration.Exempt(\"Anonymous callers reach this use case.\")"
                : $"AuthorizationDeclaration.Exempt(\"The {ScaffoldNaming.Escape(grant)} grant reaches this use case.\")";
        }

        if (plan.RecentSignInWindow is { Length: > 0 } window)
        {
            policy += $", {RecentSignInOf(window)}";
        }

        return $"AuthorizationDeclaration.Authorized({policy})";
    }

    /// <summary>The access policy expression of one grant, or null when the grant exempts the use case instead.</summary>
    /// <param name="grant">The access grant as written.</param>
    /// <returns>The policy expression, or null.</returns>
    private static string? PolicyOf(string grant) => grant switch
    {
        "system" => "AccessPolicies.System",
        "signed-in" => "AccessPolicies.SignedIn",
        _ when grant.StartsWith("self(permission/", StringComparison.Ordinal) && grant.EndsWith(')') =>
            $"AccessPolicies.Self(\"{ScaffoldNaming.Escape(grant["self(permission/".Length..^1])}\")",
        _ when grant.StartsWith("permission/", StringComparison.Ordinal) =>
            $"AccessPolicies.Permission(\"{ScaffoldNaming.Escape(grant["permission/".Length..])}\")",
        _ => null,
    };

    /// <summary>The recent sign-in policy binding of one window: the setting identifier it names, or the duration it states as a TimeSpan.</summary>
    /// <param name="window">The recent sign-in window as written.</param>
    /// <returns>The policy expression.</returns>
    private static string RecentSignInOf(string window) =>
        window.StartsWith("setting/", StringComparison.Ordinal)
            ? $"AccessPolicies.RecentSignIn(\"{ScaffoldNaming.Escape(window)}\")"
            : IsoDurationTicks(window, out var ticks)
                ? $"AccessPolicies.RecentSignIn({DurationOf(ticks)})"
                : $"AccessPolicies.RecentSignIn(\"{ScaffoldNaming.Escape(window)}\")";

    /// <summary>The TimeSpan expression of one duration in ticks, in the largest whole unit that divides it.</summary>
    /// <param name="ticks">The duration ticks.</param>
    /// <returns>The TimeSpan factory expression.</returns>
    private static string DurationOf(long ticks)
    {
        if (ticks % TimeSpan.TicksPerDay == 0)
        {
            return $"TimeSpan.FromDays({ticks / TimeSpan.TicksPerDay})";
        }

        if (ticks % TimeSpan.TicksPerHour == 0)
        {
            return $"TimeSpan.FromHours({ticks / TimeSpan.TicksPerHour})";
        }

        if (ticks % TimeSpan.TicksPerMinute == 0)
        {
            return $"TimeSpan.FromMinutes({ticks / TimeSpan.TicksPerMinute})";
        }

        if (ticks % TimeSpan.TicksPerSecond == 0)
        {
            return $"TimeSpan.FromSeconds({ticks / TimeSpan.TicksPerSecond})";
        }

        return $"TimeSpan.FromTicks({ticks})";
    }

    /// <summary>Reads one ISO 8601 duration as ticks: weeks, days and the time part, each with a whole or fractional value.</summary>
    /// <param name="text">The duration text, such as PT15M.</param>
    /// <param name="ticks">The duration ticks when the text parses.</param>
    /// <returns>True when the text is an ISO 8601 duration.</returns>
    private static bool IsoDurationTicks(string text, out long ticks)
    {
        ticks = 0;

        if (text.Length < 2 || text[0] != 'P')
        {
            return false;
        }

        var index = 1;
        var inTime = false;
        var any = false;
        decimal total = 0;

        while (index < text.Length)
        {
            if (text[index] == 'T')
            {
                if (inTime)
                {
                    return false;
                }

                inTime = true;
                index++;
                continue;
            }

            var start = index;

            while (index < text.Length && (char.IsDigit(text[index]) || text[index] == '.'))
            {
                index++;
            }

            if (start == index || index >= text.Length
                || !decimal.TryParse(text[start..index], NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            {
                return false;
            }

            var unit = text[index++];
            long unitTicks;

            switch (unit)
            {
                case 'W' when !inTime:
                    unitTicks = TimeSpan.TicksPerDay * 7;
                    break;
                case 'D' when !inTime:
                    unitTicks = TimeSpan.TicksPerDay;
                    break;
                case 'H' when inTime:
                    unitTicks = TimeSpan.TicksPerHour;
                    break;
                case 'M' when inTime:
                    unitTicks = TimeSpan.TicksPerMinute;
                    break;
                case 'S' when inTime:
                    unitTicks = TimeSpan.TicksPerSecond;
                    break;
                default:
                    return false;
            }

            total += value * unitTicks;
            any = true;
        }

        if (!any || total > long.MaxValue)
        {
            return false;
        }

        ticks = (long)decimal.Round(total);
        return true;
    }

    /// <summary>The audit target inputs the message carries: the stated targets validated against the declared inputs when the record declares any.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The target input names, or null when the target comes from outputs or is absent.</returns>
    private static List<string>? AuditTargetsOf(ScaffoldedUseCase plan)
    {
        if (plan.AuditTargetInputs is not { Count: > 0 } targets)
        {
            return null;
        }

        if (plan.Inputs.Count == 0)
        {
            return targets.ToList();
        }

        var declared = plan.Inputs.Select(input => ScaffoldNaming.PropertyName(input.Name)).ToHashSet(StringComparer.Ordinal);
        var kept = targets.Where(target => declared.Contains(ScaffoldNaming.PropertyName(target))).ToList();

        return kept.Count > 0 ? kept : null;
    }

    /// <summary>Renders the audit definition from the audit target.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Audit(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        string declaration;
        string summary;

        if (plan.AuditExempt)
        {
            var reason = plan.AuditReason is { Length: > 0 } exemptReason
                ? exemptReason
                : "The record exempts this use case from auditing.";
            declaration = $"AuditDeclaration.Exempt(\"{ScaffoldNaming.Escape(reason)}\")";
            summary = $"Declares {plan.Title} exempt from auditing.";
        }
        else
        {
            declaration = plan.AuditCategory is { Length: > 0 } auditedCategory
                ? $"AuditDeclaration.Audited(\"{ScaffoldNaming.Escape(plan.UseCaseId)}\", \"{ScaffoldNaming.Escape(auditedCategory)}\")"
                : $"AuditDeclaration.Audited(\"{ScaffoldNaming.Escape(plan.UseCaseId)}\")";
            summary = plan.AuditCategory is { Length: > 0 } category
                ? $"Audits {plan.Title} under {category}."
                : $"Audits {plan.Title}.";

            var targets = AuditTargetsOf(plan);

            if (targets is { Count: > 0 })
            {
                var projector = targets.Count == 1
                    ? $"static command => command.{ScaffoldNaming.PropertyName(targets[0])}.ToString()"
                    : $"static command => $\"{string.Join(":", targets.Select(target => $"{{command.{ScaffoldNaming.PropertyName(target)}}}"))}\"";
                declaration += $".WithTargetFrom<{names.Message}>({projector})";
            }
        }

        var lines = new List<string>
        {
            "using LiteBus.Auditing.Abstractions;",
            $"using {names.Outputs};",
            $"using {names.Inputs};",
            "using LiteBus.Messaging.Abstractions;",
            "",
            $"namespace {names.App}.Definitions;",
            "",
            $"/// <summary>{summary}</summary>",
            ScaffoldNaming.ImplementsLine(plan.UseCaseId, "audit"),
            $"internal sealed class {names.Message}AuditDefinition : IAuditDefinition<{names.Message}>",
            "{",
            "    /// <summary>Gets the audit the pipeline records for the message.</summary>",
            $"    public AuditDeclaration Audit => {declaration};",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the tenancy definition from the access tenant reach.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Tenancy(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var declaration = plan.Tenant switch
        {
            "cross" => plan.TenantReason is { Length: > 0 } crossReason
                ? $"TenancyDeclaration.CrossTenant(\"{ScaffoldNaming.Escape(crossReason)}\")"
                : "TenancyDeclaration.CrossTenant(\"The record declares cross-tenant reach.\")",
            "none" => plan.TenantReason is { Length: > 0 } reason
                ? $"TenancyDeclaration.None(\"{ScaffoldNaming.Escape(reason)}\")"
                : "TenancyDeclaration.None(\"The record declares no tenant.\")",
            "public" => plan.TenantReason is { Length: > 0 } publicReason
                ? $"TenancyDeclaration.None(\"{ScaffoldNaming.Escape(publicReason)}\")"
                : "TenancyDeclaration.None(\"public request carries no tenant\")",
            null => "TenancyDeclaration.None(\"The record states no tenant reach.\")",
            _ => "TenancyDeclaration.Required()",
        };
        var summary = plan.Tenant is null
            ? $"Declares the tenancy of {plan.Title}."
            : plan.TenantReason is { Length: > 0 } tenantReason
                ? $"Declares the {plan.Tenant} tenant reach: {tenantReason}."
                : $"Declares the {plan.Tenant} tenant reach for the message.";
        var lines = new List<string>
        {
            "using LiteBus.Messaging.Abstractions.Tenancy;",
            $"using {names.Outputs};",
            $"using {names.Inputs};",
            "",
            $"namespace {names.App}.Definitions;",
            "",
            $"/// <summary>{summary}</summary>",
            ScaffoldNaming.ImplementsLine(plan.UseCaseId, "tenancy"),
            $"internal sealed class {names.Message}TenancyDefinition : ITenancyDefinition<{names.Message}>",
            "{",
            "    /// <summary>Gets the tenancy the guard enforces for the message.</summary>",
            $"    public TenancyDeclaration Tenancy => {declaration};",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The keyed idempotency declaration of one command: its key selector with its replay position and its non-default scope.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <param name="comment">The note a refuses replay on a result-producing command keeps, or null.</param>
    /// <returns>The declaration expression.</returns>
    private static string IdempotencyDeclarationOf(ScaffoldedUseCase plan, ScaffoldNames names, out string? comment)
    {
        comment = null;
        var declaration = $"IdempotencyDeclaration.KeyedBy<{names.Message}>({KeySelector(plan)})";
        string? replayPart = plan.IdempotencyReplay switch
        {
            "returns-first-result" => "ReplayResult = true",
            "acts-again" => "ReplayResult = true",
            "refuses" when plan.CommandOutputs is not { Count: > 0 } => "ReplayResult = false",
            "refuses" => "ReplayResult = true",
            _ => null,
        };

        if (plan.IdempotencyReplay == "acts-again")
        {
            declaration += $".ReleaseClaimWhen<{names.Result}>(static _ => true)";
        }
        else if (plan.IdempotencyReplay == "refuses" && plan.CommandOutputs is { Count: > 0 })
        {
            comment = "ERROR: replay refuses cannot be declared ReplayResult = false for a result-producing command; LiteBus 8.2.0 requires ReplayResult = true. Hand-write this definition to refuse repeats.";
        }

        var parts = new List<string>();

        if (replayPart is not null)
        {
            parts.Add(replayPart);
        }

        if (plan.IdempotencyScope is { Length: > 0 } scope && scope != "global")
        {
            parts.Add($"Scope = \"{ScaffoldNaming.Escape(scope)}\"");
        }

        if (parts.Count > 0)
        {
            declaration += $" with {{ {string.Join(", ", parts)} }}";
        }

        return declaration;
    }

    /// <summary>Renders the idempotency definition from the idempotency mode.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Idempotency(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        string? comment = null;
        string declaration = plan.IdempotencyMode switch
        {
            "key" => IdempotencyDeclarationOf(plan, names, out comment),
            null when plan.Kind == "query" => "IdempotencyDeclaration.Exempt(\"A query changes no state, so it carries no idempotency key.\")",
            null => "IdempotencyDeclaration.Exempt(\"The record states no idempotency mode.\")",
            _ => $"IdempotencyDeclaration.Exempt(\"{ScaffoldNaming.Escape(plan.IdempotencyReason ?? plan.IdempotencyMode ?? "none")}\")",
        };
        var summary = plan.IdempotencyMode is null
            ? $"Declares {plan.Title} exempt from idempotency keys."
            : $"Declares the {plan.IdempotencyMode} idempotency of {plan.Title}.";
        var lines = new List<string>
        {
            "using LiteBus.Messaging.Abstractions;",
            $"using {names.Outputs};",
            $"using {names.Inputs};",
            "",
            $"namespace {names.App}.Definitions;",
            "",
            $"/// <summary>{summary}</summary>",
            ScaffoldNaming.ImplementsLine(plan.UseCaseId, "idempotency"),
            $"internal sealed class {names.Message}IdempotencyDefinition : IIdempotencyDefinition<{names.Message}>",
            "{",
            "    /// <summary>Gets the idempotency the pipeline enforces for the message.</summary>",
        };

        if (comment is { Length: > 0 })
        {
            lines.Add($"    // {comment}");
        }

        lines.Add($"    public IdempotencyDeclaration Idempotency => {declaration};");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The key lambda of a keyed idempotency: the key template with each placeholder read from the command.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The key selector expression.</returns>
    private static string KeySelector(ScaffoldedUseCase plan)
    {
        var template = ScaffoldNaming.Escape(plan.IdempotencyKey ?? string.Empty);
        var names = new List<string>();
        var builder = new System.Text.StringBuilder();
        var index = 0;

        while (index < template.Length)
        {
            var open = template.IndexOf('{', index);

            if (open < 0)
            {
                builder.Append(template[index..]);
                break;
            }

            var close = template.IndexOf('}', open + 1);

            if (close < 0)
            {
                builder.Append(template[index..]);
                break;
            }

            var placeholder = template[(open + 1)..close];
            var property = ScaffoldNaming.PropertyName(placeholder);
            builder.Append(template[index..open]);

            if (plan.Inputs.Count > 0 && !plan.Inputs.Any(input => ScaffoldNaming.PropertyName(input.Name) == property))
            {
                builder.Append("{{");
                builder.Append(placeholder);
                builder.Append("}}");
            }
            else
            {
                names.Add(property);
                builder.Append("{command.");
                builder.Append(property);
                builder.Append('}');
            }

            index = close + 1;
        }

        if (names.Count == 1 && builder.Length == names[0].Length + "{command.}".Length)
        {
            return $"static command => command.{names[0]}.ToString()";
        }

        return $"static command => $\"{builder}\"";
    }

    /// <summary>The caller identity inputs the endpoint binds from the route through parsable typed identifiers.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The route identity inputs, in record order.</returns>
    private static List<ScaffoldInput> RouteIds(ScaffoldedUseCase plan) =>
        plan.Inputs
            .Where(input => input is { Type: "id", Origin: "caller" } && ScaffoldNaming.IdType(input.Identifies) != "Guid")
            .ToList();

    /// <summary>The endpoint route with each typed identity as a route parameter.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The route template.</returns>
    private static string RouteTemplate(ScaffoldedUseCase plan)
    {
        var route = plan.HttpRoute;

        foreach (var routeId in RouteIds(plan))
        {
            route += "/{" + routeId.Name + "}";
        }

        return route;
    }

    /// <summary>The message construction the endpoint builds from route identities and the request body.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The construction expression, positional within the parameter budget and an object initializer past it.</returns>
    private static string MessageConstruction(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var routes = new HashSet<string>(RouteIds(plan).Select(routeId => routeId.Name), StringComparer.Ordinal);
        var source = IsGet(plan) ? "query" : "request";
        var values = plan.Inputs.Select(input =>
            routes.Contains(input.Name)
                ? input.Name
                : input.Origin == VerifiedClaim
                    ? "session." + ScaffoldNaming.PropertyName(input.Name)
                    : input.Origin == Derived
                        ? DerivedValue(input)
                        : source + "." + ScaffoldNaming.PropertyName(input.Name)).ToList();

        if (values.Count > MaxPositionalFields)
        {
            var assignments = string.Join(", ", plan.Inputs.Zip(values, (input, value) => $"{ScaffoldNaming.PropertyName(input.Name)} = {value}"));

            return $"new {names.Message} {{ {assignments} }}";
        }

        return $"new {names.Message}({string.Join(", ", values)})";
    }

    /// <summary>The origin of an input a provider verifies: it comes from the verified session, never from the request.</summary>
    private const string VerifiedClaim = "verified-claim";

    /// <summary>The origin of an input the server derives: the endpoint mints it, never the request.</summary>
    private const string Derived = "derived";

    /// <summary>The value the endpoint mints for a derived input instead of reading it from the request.</summary>
    /// <param name="input">The derived input to mint.</param>
    /// <returns>The minting expression.</returns>
    private static string DerivedValue(ScaffoldInput input)
    {
        if (input.Type == "id")
        {
            var id = ScaffoldNaming.IdType(input.Identifies);

            return id == "Guid" ? "Guid.CreateVersion7()" : id + ".New()";
        }

        if (input.Type == "date-time")
        {
            return "timeProvider.GetUtcNow()";
        }

        if (input.Type == "date")
        {
            return "DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime)";
        }

        return $"throw new NotImplementedException(\"Mint the derived {ScaffoldNaming.Escape(input.Name)} value.\")";
    }

    /// <summary>Whether any derived input mints its value from the clock the endpoint receives.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>True when a derived timestamp input exists; otherwise false.</returns>
    private static bool NeedsTimeProvider(ScaffoldedUseCase plan) =>
        plan.Inputs.Any(input => input.Origin == Derived && input.Type is "date-time" or "date");

    /// <summary>The inputs the request body carries: the caller's inputs that are not route identities. A verified claim or a derived value never travels in the body.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The body inputs, in record order.</returns>
    private static List<ScaffoldInput> BodyInputs(ScaffoldedUseCase plan)
    {
        var routeIds = RouteIds(plan);
        return plan.Inputs
            .Where(input => input.Origin != VerifiedClaim && input.Origin != Derived && !routeIds.Any(routeId => ReferenceEquals(routeId, input)))
            .ToList();
    }

    /// <summary>Renders the endpoint: maps the route, converts the request, and maps the result back.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Endpoint(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var map = plan.HttpMethod.ToUpperInvariant() switch
        {
            "GET" => "MapGet",
            "PUT" => "MapPut",
            "PATCH" => "MapPatch",
            "DELETE" => "MapDelete",
            _ => "MapPost",
        };
        var isCommand = plan.Kind == "command";
        var mediator = isCommand ? "ICommandMediator" : "IQueryMediator";
        var mediatorName = isCommand ? "commands" : "queries";
        var get = IsGet(plan);
        var inbound = plan.Stem + InboundName(plan);
        var inboundName = get ? "query" : "request";
        var response = plan.Stem + "Response";
        var outputLess = IsOutputLessCommand(plan);
        var routeIds = RouteIds(plan);
        var body = BodyInputs(plan);
        var claimed = plan.Inputs.Any(input => input.Origin == VerifiedClaim);
        var clock = NeedsTimeProvider(plan);
        var creation = !outputLess && IsCreation(plan);
        var route = RouteTemplate(plan);
        var parameters = routeIds
            .Select(routeId => $"{ScaffoldNaming.IdType(routeId.Identifies)} {routeId.Name}")
            .ToList();

        if (body.Count > 0)
        {
            parameters.Add($"{inbound} {inboundName}");
        }

        if (claimed)
        {
            parameters.Add("VerifiedSession session");
        }

        if (clock)
        {
            parameters.Add("TimeProvider timeProvider");
        }

        parameters.Add($"{mediator} {mediatorName}");
        parameters.Add("CancellationToken cancellationToken");
        var lines = new List<string>
        {
            isCommand ? "using LiteBus.Commands.Abstractions;" : "using LiteBus.Queries.Abstractions;",
            $"using {names.Inputs};",
            $"using {names.Requests};",
            "using Microsoft.AspNetCore.Http.HttpResults;",
            "using Microsoft.AspNetCore.Routing;",
            $"using {RootSegment(names)}.Platform.Http;",
            "",
            $"namespace {names.Web};",
            "",
            $"/// <summary>Serves {plan.Title} over HTTP.</summary>",
            ScaffoldNaming.ImplementsLine(plan.UseCaseId),
            $"internal sealed class {plan.Stem}Endpoint : IEndpoint",
            "{",
            "    /// <inheritdoc />",
            "    public void Map(IEndpointRouteBuilder group)",
            "    {",
            "        ArgumentNullException.ThrowIfNull(group);",
            $"        group.{map}(\"{route}\", HandleAsync).WithName(\"{plan.Stem}\");",
            "    }",
            "",
            "    /// <summary>Handles the HTTP call: converts the request, sends the message, and maps the result back.</summary>",
        };

        if (!outputLess)
        {
            lines.Insert(3, $"using {names.Responses};");
        }

        foreach (var routeId in routeIds)
        {
            lines.Add($"    /// <param name=\"{routeId.Name}\">The route identity.</param>");
        }

        if (body.Count > 0)
        {
            lines.Add(get
                ? "    /// <param name=\"query\">The HTTP query string.</param>"
                : "    /// <param name=\"request\">The HTTP request.</param>");
        }

        if (claimed)
        {
            lines.Add("    /// <param name=\"session\">The verified session the shared binder supplies.</param>");
        }

        if (clock)
        {
            lines.Add("    /// <param name=\"timeProvider\">The clock the endpoint mints derived timestamps through.</param>");
        }

        lines.Add($"    /// <param name=\"{mediatorName}\">The mediator the endpoint sends through.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The HTTP response.</returns>");
        var returnType = outputLess ? "NoContent" : creation ? $"Created<{response}>" : $"Ok<{response}>";
        lines.Add($"    private async Task<{returnType}> HandleAsync({string.Join(", ", parameters)})");
        lines.Add("    {");
        var send = isCommand ? "SendAsync" : "QueryAsync";
        lines.Add(outputLess
            ? $"        _ = await {mediatorName}.{send}({MessageConstruction(plan, names)}, cancellationToken);"
            : $"        var result = await {mediatorName}.{send}({MessageConstruction(plan, names)}, cancellationToken);");
        lines.Add(outputLess
            ? "        return TypedResults.NoContent();"
            : creation
                ? $"        return TypedResults.Created(\"{route}\", {ResponseValue(plan, names)});"
                : $"        return TypedResults.Ok({ResponseValue(plan, names)});");
        lines.Add("    }");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The response value the endpoint maps the result into.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The response expression.</returns>
    private static string ResponseValue(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var response = plan.Stem + "Response";

        if (plan.Kind == "command" && (plan.CommandOutputs is null || plan.CommandOutputs.Count == 0))
        {
            return $"new {response}(result.{names.Aggregate}Id)";
        }

        var fields = plan.Kind == "command"
            ? (IReadOnlyList<FieldShape>)(plan.CommandOutputs ?? [])
            : (plan.QueryGroups ?? []).SelectMany(group => group.Fields).ToList();
        if (fields.Count > MaxPositionalFields)
        {
            var assignments = string.Join(", ", fields.Select(field => $"{ScaffoldNaming.PropertyName(field.Name)} = result.{ScaffoldNaming.PropertyName(field.Name)}"));

            return $"new {response} {{ {assignments} }}";
        }

        var values = string.Join(", ", fields.Select(field => "result." + ScaffoldNaming.PropertyName(field.Name)));

        return $"new {response}({values})";
    }

    /// <summary>Renders the endpoint request model from the record inputs.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Request(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var body = BodyInputs(plan);
        var get = IsGet(plan);
        var typeName = plan.Stem + InboundName(plan);
        var lines = new List<string>();

        if (get && body.Count > 0)
        {
            lines.Add("using Microsoft.AspNetCore.Mvc;");
        }

        if (body.Any(InputNeedsIdentifiers))
        {
            lines.Add($"using {names.Domain}.Identifiers;");
        }

        if (lines.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {names.Requests};");
        lines.Add("");
        lines.Add($"/// <summary>{plan.Title} over HTTP.</summary>");

        foreach (var input in body)
        {
            lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(input.Name)}\">{input.Meaning}</param>");
        }

        lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId, IsGet(plan) ? "query-string" : "request"));
        var fields = body.Select(input => (RequestType(input, typeName), ScaffoldNaming.PropertyName(input.Name))).ToList();
        lines.AddRange(get ? QueryStringLines(typeName, body, fields) : RecordLines(typeName, fields));

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The declaration lines of the query string record: one FromQuery attribute with the camelCase name per property.</summary>
    /// <param name="typeName">The query string type name.</param>
    /// <param name="body">The bound inputs in record order.</param>
    /// <param name="fields">The field types and names in record order.</param>
    /// <returns>The declaration lines.</returns>
    private static List<string> QueryStringLines(string typeName, List<ScaffoldInput> body, List<(string Type, string Name)> fields)
    {
        if (fields.Count == 0)
        {
            return [$"internal sealed record {typeName};"];
        }

        if (fields.Count > MaxPositionalFields)
        {
            var lines = new List<string> { $"internal sealed record {typeName}", "{" };

            for (var index = 0; index < fields.Count; index++)
            {
                var queryName = LiteSpec.Model.Naming.Camel(body[index].Name);
                lines.Add($"    [FromQuery(Name = \"{queryName}\")] public required {fields[index].Type} {fields[index].Name} {{ get; init; }}");
            }

            lines.Add("}");

            return lines;
        }

        var positional = new List<string> { $"internal sealed record {typeName}(" };

        for (var index = 0; index < fields.Count; index++)
        {
            var queryName = LiteSpec.Model.Naming.Camel(body[index].Name);
            var comma = index == fields.Count - 1 ? ");" : ",";
            positional.Add($"    [FromQuery(Name = \"{queryName}\")] {fields[index].Type} {fields[index].Name}{comma}");
        }

        return positional;
    }

    /// <summary>The C# type of a request field, mirroring the message with rows and groups from the Requests folder.</summary>
    /// <param name="input">The input to type.</param>
    /// <param name="owner">The request type name holding the sub-types.</param>
    /// <returns>The C# type name.</returns>
    private static string RequestType(ScaffoldInput input, string owner)
    {
        if (input.RowFields is not null && input.Type == "object")
        {
            var body = RowTypeName(owner, input.Name, input.Type);
            return input.Required ? body : body + "?";
        }

        if (input.RowFields is not null)
        {
            return ScaffoldNaming.FieldType("list", input.Required, RowTypeName(owner, input.Name, input.Type));
        }

        return InputType(input, owner);
    }

    /// <summary>The complex sub-types of the endpoint request: object inputs carrying groups and list inputs carrying rows, in record order.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The request rows, one per object input carrying groups and one per list input carrying rows.</returns>
    private static List<ScaffoldRow> RequestRows(ScaffoldedUseCase plan)
    {
        var owner = plan.Stem + InboundName(plan);
        var rows = new List<ScaffoldRow>();

        foreach (var input in BodyInputs(plan))
        {
            if (input.RowFields is not null)
            {
                rows.Add(new ScaffoldRow(RowTypeName(owner, input.Name, input.Type), input.Meaning, input.RowFields));
            }
        }

        return rows;
    }

    /// <summary>Renders the endpoint response model from the record outputs.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Response(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var fields = plan.Kind == "command"
            ? (IReadOnlyList<FieldShape>)(plan.CommandOutputs ?? [])
            : (plan.QueryGroups ?? []).SelectMany(group => group.Fields).ToList();
        var lines = new List<string>();

        if ((plan.Kind == "command" && (plan.CommandOutputs is null || plan.CommandOutputs.Count == 0)) || NeedsIdentifiers(fields))
        {
            lines.Add($"using {names.Domain}.Identifiers;");
            lines.Add("");
        }

        lines.Add($"namespace {names.Responses};");
        lines.Add("");
        lines.Add($"/// <summary>{plan.Title} answer over HTTP.</summary>");

        if (plan.Kind == "command" && (plan.CommandOutputs is null || plan.CommandOutputs.Count == 0))
        {
            lines.Add($"/// <param name=\"{names.Aggregate}Id\">The identity of the {plan.AggregateName}.</param>");
            lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId, "response"));
            lines.Add($"internal sealed record {plan.Stem}Response({names.Aggregate}Id {names.Aggregate}Id);");
        }
        else
        {
            foreach (var field in fields)
            {
                lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(field.Name)}\">{field.Meaning}</param>");
            }

            lines.Add(ScaffoldNaming.ImplementsLine(plan.UseCaseId, "response"));
            var shapes = fields.Select(field => (ResponseType(field, plan.Stem + "Response"), ScaffoldNaming.PropertyName(field.Name))).ToList();
            lines.AddRange(RecordLines(plan.Stem + "Response", shapes));
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The C# type of a response field, with rows and groups named for the Responses folder.</summary>
    /// <param name="field">The output value to type.</param>
    /// <param name="owner">The response type name holding the sub-types.</param>
    /// <returns>The C# type name.</returns>
    private static string ResponseType(FieldShape field, string owner)
    {
        if (field.RowFields is not null && field.Type == "object")
        {
            var body = RowTypeName(owner, field.Name, field.Type);
            return field.Required ? body : body + "?";
        }

        if (field.RowFields is not null)
        {
            return ScaffoldNaming.FieldType("list", field.Required, RowTypeName(owner, field.Name, field.Type));
        }

        if (field.Type == "list")
        {
            return ScaffoldNaming.FieldType("list", true, ScaffoldNaming.FieldType(field.ScalarItem ?? "string", true));
        }

        if (field.Type == "id")
        {
            return ScaffoldNaming.IdType(field.Identifies);
        }

        return ScaffoldNaming.FieldType(field.Type, true);
    }

    /// <summary>The complex sub-types of the endpoint response: object outputs carrying groups and list outputs carrying rows, in record order.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The response rows, one per object output carrying groups and one per list output carrying rows.</returns>
    private static List<ScaffoldRow> ResponseRows(ScaffoldedUseCase plan)
    {
        var owner = plan.Stem + "Response";
        var rows = new List<ScaffoldRow>();
        var fields = plan.Kind == "command"
            ? (IReadOnlyList<FieldShape>)(plan.CommandOutputs ?? [])
            : (plan.QueryGroups ?? []).SelectMany(group => group.Fields).ToList();

        foreach (var field in fields)
        {
            if (field.RowFields is not null)
            {
                rows.Add(new ScaffoldRow(RowTypeName(owner, field.Name, field.Type), field.Meaning, field.RowFields));
            }
        }

        return rows;
    }
}
