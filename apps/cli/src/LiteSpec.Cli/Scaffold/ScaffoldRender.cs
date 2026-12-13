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
    /// <returns>The rendered files with consumer-relative paths.</returns>
    public static IReadOnlyList<ScaffoldFile> Render(ScaffoldedUseCase plan, string root)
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
        var files = new List<ScaffoldFile>
        {
            new(At(inputsDir, names.Message + ".cs"), Message(plan, names)),
        };

        foreach (var row in messageRows)
        {
            files.Add(new(At(inputsDir, row.Name + ".cs"), RowFile(names.Inputs, plan, row)));
        }

        files.Add(new(At(appDir, names.Message + "Handler.cs"), Handler(plan, names)));

        if (HasStructuralRules(plan))
        {
            files.Add(new(At(inputsDir, names.Message + "ValidationFinding.cs"), ValidationFinding(plan, names)));
            files.Add(new(At(appDir, names.Message + "Validator.cs"), Validator(plan, names)));
        }

        files.Add(new(At(outputsDir, names.Result + ".cs"), Result(plan, names)));

        foreach (var row in resultRows)
        {
            if (messageRows.All(message => message.Name != row.Name))
            {
                files.Add(new(At(outputsDir, row.Name + ".cs"), RowFile(names.Outputs, plan, row)));
            }
        }

        if (plan.Grant is not null)
        {
            files.Add(new(At(definitionsDir, names.Message + "AuthorizationDefinition.cs"), Authorization(plan, names)));
        }

        if (!plan.AuditExempt)
        {
            files.Add(new(At(definitionsDir, names.Message + "AuditDefinition.cs"), Audit(plan, names)));
        }

        if (plan.Tenant is not null)
        {
            files.Add(new(At(definitionsDir, names.Message + "TenancyDefinition.cs"), Tenancy(plan, names)));
        }

        if (plan.Kind == "command" && plan.IdempotencyMode is not null)
        {
            files.Add(new(At(definitionsDir, names.Message + "IdempotencyDefinition.cs"), Idempotency(plan, names)));
        }

        if (plan.WriteEndpoint)
        {
            var webDir = Path.Combine([moduleDir, "WebApi", .. webLayers, plan.Stem]);
            var requestsDir = Path.Combine(webDir, "Requests");
            var responsesDir = Path.Combine(webDir, "Responses");
            files.Add(new(At(webDir, plan.Stem + "Endpoint.cs"), Endpoint(plan, names)));
            files.Add(new(At(requestsDir, plan.Stem + "Request.cs"), Request(plan, names)));

            foreach (var row in RequestRows(plan))
            {
                files.Add(new(At(requestsDir, row.Name + ".cs"), RowFile(names.Requests, plan, row)));
            }

            files.Add(new(At(responsesDir, plan.Stem + "Response.cs"), Response(plan, names)));

            foreach (var row in ResponseRows(plan))
            {
                files.Add(new(At(responsesDir, row.Name + ".cs"), RowFile(names.Responses, plan, row)));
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
            $"namespace {names.Inputs};",
            "",
            $"/// <summary>{plan.Title}.</summary>",
        };

        foreach (var input in plan.Inputs)
        {
            lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(input.Name)}\">{input.Meaning}</param>");
        }

        lines.Add($"/// <implements>{plan.UseCaseId}</implements>");

        if (plan.Inputs.Count == 0)
        {
            lines.Add($"internal sealed record {names.Message};");
        }
        else
        {
            lines.Add($"internal sealed record {names.Message}(");

            for (var index = 0; index < plan.Inputs.Count; index++)
            {
                var input = plan.Inputs[index];
                var last = index == plan.Inputs.Count - 1;
                var comma = last ? ");" : ",";
                lines.Add($"    {InputType(input, names.Message)} {ScaffoldNaming.PropertyName(input.Name)}{comma}");
            }
        }

        return string.Join('\n', lines) + "\n";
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
    /// <returns>The file text with LF line endings.</returns>
    private static string RowFile(string rowNamespace, ScaffoldedUseCase plan, ScaffoldRow row)
    {
        var lines = new List<string>
        {
            $"namespace {rowNamespace};",
            "",
            $"/// <summary>{row.Meaning}</summary>",
        };

        foreach (var leaf in row.Leaves)
        {
            lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(leaf.Name)}\">{leaf.Meaning}</param>");
        }

        lines.Add($"/// <implements>{plan.UseCaseId}</implements>");
        lines.Add($"internal sealed record {row.Name}(");

        for (var index = 0; index < row.Leaves.Count; index++)
        {
            var comma = index == row.Leaves.Count - 1 ? ");" : ",";
            lines.Add($"    {RowLeafType(row.Leaves[index])} {ScaffoldNaming.PropertyName(row.Leaves[index].Name)}{comma}");
        }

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
    /// <returns>The file text with LF line endings.</returns>
    private static string Handler(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var lines = new List<string>
        {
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
        lines.Add($"/// <implements>{plan.UseCaseId}</implements>");

        return plan.Kind == "command"
            ? string.Join('\n', CommandHandler(plan, names, lines)) + "\n"
            : string.Join('\n', QueryHandler(plan, names, lines)) + "\n";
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
            ? factory ?? "throw new NotImplementedException(\"Wire aggregate factory arguments from command.\");"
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
        lines.Add($"        {load}");

        if (!creation || factory is not null)
        {
            if (!creation)
            {
                lines.Add($"        {variable}.{plan.Act}();");
            }

            lines.Add($"        {field}.Store({variable});");
            lines.Add($"        return {ResultValue(plan, names, variable)};");
        }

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

    /// <summary>The result value the command handler returns.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <param name="variable">The aggregate variable name.</param>
    /// <returns>The return expression.</returns>
    private static string ResultValue(ScaffoldedUseCase plan, ScaffoldNames names, string variable)
    {
        if (plan.CommandOutputs is null || plan.CommandOutputs.Count == 0)
        {
            return $"new {names.Result}({variable}.Id)";
        }

        var identity = names.Aggregate + "Id";
        var values = plan.CommandOutputs
            .Select(output => string.Equals(ScaffoldNaming.PropertyName(output.Name), identity, StringComparison.Ordinal)
                ? variable + ".Id"
                : "default")
            .ToList();

        return $"new {names.Result}({string.Join(", ", values)})";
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

    /// <summary>Renders the validator finding of a command with inputs: the finding record the validator reports.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string ValidationFinding(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        return string.Join('\n', new List<string>
        {
            $"namespace {names.Inputs};",
            "",
            $"/// <summary>A structural finding of {plan.Title}: the member, the reason code, and the caller-safe message.</summary>",
            "/// <param name=\"Member\">The input member the finding reports on.</param>",
            "/// <param name=\"Code\">The stable reason code.</param>",
            "/// <param name=\"Message\">The caller-safe message.</param>",
            $"/// <implements>{plan.UseCaseId}</implements>",
            $"internal sealed record {names.Message}ValidationFinding(string Member, string Code, string Message);",
        }) + "\n";
    }

    /// <summary>Renders the validator of a command with inputs: one presence check per required caller input.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Validator(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var lines = new List<string>
        {
            $"using {names.Inputs};",
            "",
            $"namespace {names.App};",
            "",
            $"/// <summary>Checks the structural input of {plan.UseCaseName} before Domain runs.</summary>",
            $"/// <implements>{plan.UseCaseId}</implements>",
            $"internal sealed class {names.Message}Validator",
            "{",
            "    /// <summary>Validates the message, reporting every structural problem in one answer.</summary>",
            $"    /// <param name=\"command\">The command to validate.</param>",
            "    /// <returns>The structural findings; empty when the input is well formed.</returns>",
            $"    public IReadOnlyList<{names.Message}ValidationFinding> Validate({names.Message} command)",
            "    {",
            $"        var findings = new List<{names.Message}ValidationFinding>();",
            "",
        };

        foreach (var input in plan.Inputs)
        {
            if (input is { Required: true, Origin: "caller" } && PresenceCheck(input) is { } check)
            {
                var member = ScaffoldNaming.PropertyName(input.Name);
                lines.Add($"        if ({check})");
                lines.Add("        {");
                lines.Add($"            findings.Add(new {names.Message}ValidationFinding(\"{member}\", \"required\", \"A {input.Name} is required.\"));");
                lines.Add("        }");
                lines.Add("");
            }
        }

        lines.Add("        return findings;");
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
        var lines = new List<string>
        {
            $"namespace {names.Outputs};",
            "",
        };

        if (plan.Kind == "command")
        {
            var outputs = plan.CommandOutputs ?? [];
            var summary = outputs.Count == 0 && plan.SuccessMeaning is { Length: > 0 } meaning
                ? meaning
                : plan.Title + ".";

            if (outputs.Count == 0 && plan.AggregateName is not null)
            {
                lines.Add($"/// <summary>{summary}</summary>");
                lines.Add($"/// <param name=\"{names.Aggregate}Id\">The identity of the {plan.AggregateName}.</param>");
                lines.Add($"/// <implements>{plan.UseCaseId}</implements>");
                lines.Add($"internal sealed record {names.Result}({names.Aggregate}Id {names.Aggregate}Id);");
            }
            else
            {
                lines.Add($"/// <summary>{summary}</summary>");

                foreach (var output in outputs)
                {
                    lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(output.Name)}\">{output.Meaning}</param>");
                }

                lines.Add($"/// <implements>{plan.UseCaseId}</implements>");
                lines.Add($"internal sealed record {names.Result}(");

                for (var index = 0; index < outputs.Count; index++)
                {
                    var comma = index == outputs.Count - 1 ? ");" : ",";
                    lines.Add($"    {ShapeType(outputs[index], names.Result)} {ScaffoldNaming.PropertyName(outputs[index].Name)}{comma}");
                }
            }
        }
        else
        {
            var summary = plan.SuccessMeaning is { Length: > 0 } meaning ? meaning : plan.Title + ".";
            var fields = (plan.QueryGroups ?? []).SelectMany(group => group.Fields).ToList();
            lines.Add($"/// <summary>{summary}</summary>");

            foreach (var field in fields)
            {
                lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(field.Name)}\">{field.Meaning}</param>");
            }

            lines.Add($"/// <implements>{plan.UseCaseId}</implements>");

            if (fields.Count == 0)
            {
                lines.Add($"internal sealed record {names.Result};");
            }
            else
            {
                lines.Add($"internal sealed record {names.Result}(");

                for (var index = 0; index < fields.Count; index++)
                {
                    var comma = index == fields.Count - 1 ? ");" : ",";
                    lines.Add($"    {ShapeType(fields[index], names.Result)} {ScaffoldNaming.PropertyName(fields[index].Name)}{comma}");
                }
            }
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
            $"namespace {names.App}.Definitions;",
            "",
            $"/// <summary>Authorizes {plan.Title} from the {plan.Grant} grant.</summary>",
            $"/// <implements>{plan.UseCaseId}</implements>",
            $"internal sealed class {names.Message}AuthorizationDefinition : IAuthorizationDefinition<{names.Message}>",
            "{",
            "    /// <summary>Gets the authorization the guard evaluates for the message.</summary>",
            $"    public AuthorizationDeclaration Authorization => {declaration};",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The authorization declaration for the access grant.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The declaration expression.</returns>
    private static string AuthorizationOf(ScaffoldedUseCase plan)
    {
        var grant = plan.Grant ?? "anonymous";
        string declaration = grant switch
        {
            "anonymous" => "AuthorizationDeclaration.Exempt(\"Anonymous callers reach this use case.\")",
            "system" => "AuthorizationDeclaration.Authorized(AccessPolicies.System)",
            "signed-in" => "AuthorizationDeclaration.Authorized(AccessPolicies.SignedIn)",
            _ when grant.StartsWith("self(permission/", StringComparison.Ordinal) && grant.EndsWith(')') =>
                $"AuthorizationDeclaration.Authorized(AccessPolicies.Self(\"{ScaffoldNaming.Escape(grant["self(permission/".Length..^1])}\"))",
            _ when grant.StartsWith("permission/", StringComparison.Ordinal) =>
                $"AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"{ScaffoldNaming.Escape(grant["permission/".Length..])}\"))",
            _ => $"AuthorizationDeclaration.Exempt(\"The {grant} grant reaches this use case.\")",
        };

        if (plan.RecentSignInWindow is { Length: > 0 } window)
        {
            declaration += $".WithRecentSignIn(\"{ScaffoldNaming.Escape(window)}\")";
        }

        return declaration;
    }

    /// <summary>Renders the audit definition from the audit target.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Audit(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        var declaration = $"AuditDeclaration.Audited(\"{plan.UseCaseId}\")";
        var summary = plan.AuditCategory is { Length: > 0 } category
            ? $"Audits {plan.Title} under {category}."
            : $"Audits {plan.Title}.";

        if (plan.AuditTargetInputs is { Count: > 0 } targets)
        {
            var projector = targets.Count == 1
                ? $"static command => command.{ScaffoldNaming.PropertyName(targets[0])}"
                : $"static command => new {{ {string.Join(", ", targets.Select(target => "command." + ScaffoldNaming.PropertyName(target)))} }}";
            declaration += $".WithTargetFrom<{names.Message}>({projector})";
        }

        var lines = new List<string>
        {
            $"namespace {names.App}.Definitions;",
            "",
            $"/// <summary>{summary}</summary>",
            $"/// <implements>{plan.UseCaseId}</implements>",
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
            "cross" => "TenancyDeclaration.CrossTenant()",
            "none" => plan.TenantReason is { Length: > 0 } reason
                ? $"TenancyDeclaration.None(\"{ScaffoldNaming.Escape(reason)}\")"
                : "TenancyDeclaration.None()",
            "public" => "TenancyDeclaration.Public()",
            _ => "TenancyDeclaration.Required()",
        };
        var summary = plan.TenantReason is { Length: > 0 } tenantReason
            ? $"Declares the {plan.Tenant} tenant reach: {tenantReason}."
            : $"Declares the {plan.Tenant} tenant reach for the message.";
        var lines = new List<string>
        {
            $"namespace {names.App}.Definitions;",
            "",
            $"/// <summary>{summary}</summary>",
            $"/// <implements>{plan.UseCaseId}</implements>",
            $"internal sealed class {names.Message}TenancyDefinition : ITenancyDefinition<{names.Message}>",
            "{",
            "    /// <summary>Gets the tenancy the guard enforces for the message.</summary>",
            $"    public TenancyDeclaration Tenancy => {declaration};",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the idempotency definition from the idempotency mode.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <param name="names">The computed namespaces and type names.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Idempotency(ScaffoldedUseCase plan, ScaffoldNames names)
    {
        string declaration = plan.IdempotencyMode switch
        {
            "key" => $"IdempotencyDeclaration.KeyedBy<{names.Message}>({KeySelector(plan)})",
            _ => $"IdempotencyDeclaration.Exempt(\"{ScaffoldNaming.Escape(plan.IdempotencyReason ?? plan.IdempotencyMode ?? "none")}\")",
        };
        var lines = new List<string>
        {
            $"namespace {names.App}.Definitions;",
            "",
            $"/// <summary>Declares the {plan.IdempotencyMode} idempotency of {plan.Title}.</summary>",
            $"/// <implements>{plan.UseCaseId}</implements>",
            $"internal sealed class {names.Message}IdempotencyDefinition : IIdempotencyDefinition<{names.Message}>",
            "{",
            "    /// <summary>Gets the idempotency the pipeline enforces for the message.</summary>",
            $"    public IdempotencyDeclaration Idempotency => {declaration};",
            "}",
        };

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
            names.Add(property);
            builder.Append(template[index..open]);
            builder.Append("{command.");
            builder.Append(property);
            builder.Append('}');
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

    /// <summary>The message arguments the endpoint builds from route identities and the request body.</summary>
    /// <param name="plan">The resolved use case scaffold.</param>
    /// <returns>The argument expressions in record order.</returns>
    private static string EndpointArguments(ScaffoldedUseCase plan)
    {
        var routes = new HashSet<string>(RouteIds(plan).Select(routeId => routeId.Name), StringComparer.Ordinal);

        return string.Join(", ", plan.Inputs.Select(input =>
            routes.Contains(input.Name)
                ? input.Name
                : input.Origin == VerifiedClaim
                    ? "session." + ScaffoldNaming.PropertyName(input.Name)
                    : input.Origin == Derived
                        ? DerivedValue(input)
                        : "request." + ScaffoldNaming.PropertyName(input.Name)));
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

            return id == "Guid" ? "Guid.NewGuid()" : id + ".New()";
        }

        if (input.Type == "date-time")
        {
            return "timeProvider.GetUtcNow()";
        }

        if (input.Type == "date")
        {
            return "DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime)";
        }

        return "default";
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
        var mediator = plan.Kind == "command" ? "ICommandMediator" : "IQueryMediator";
        var request = plan.Stem + "Request";
        var response = plan.Stem + "Response";
        var routeIds = RouteIds(plan);
        var body = BodyInputs(plan);
        var claimed = plan.Inputs.Any(input => input.Origin == VerifiedClaim);
        var clock = NeedsTimeProvider(plan);
        var creation = IsCreation(plan);
        var route = RouteTemplate(plan);
        var parameters = routeIds
            .Select(routeId => $"{ScaffoldNaming.IdType(routeId.Identifies)} {routeId.Name}")
            .ToList();

        if (body.Count > 0)
        {
            parameters.Add($"{request} request");
        }

        if (claimed)
        {
            parameters.Add("VerifiedSession session");
        }

        if (clock)
        {
            parameters.Add("TimeProvider timeProvider");
        }

        parameters.Add($"{mediator} commands");
        parameters.Add("CancellationToken cancellationToken");
        var arguments = EndpointArguments(plan);
        var lines = new List<string>
        {
            $"using {names.Inputs};",
            $"using {names.Requests};",
            $"using {names.Responses};",
            "using Microsoft.AspNetCore.Http.HttpResults;",
            "using Microsoft.AspNetCore.Routing;",
            "",
            $"namespace {names.Web};",
            "",
            $"/// <summary>Serves {plan.Title} over HTTP.</summary>",
            $"/// <implements>{plan.UseCaseId}</implements>",
            $"internal static class {plan.Stem}Endpoint",
            "{",
            "    /// <summary>Maps the route the use case answers on.</summary>",
            "    /// <param name=\"group\">The route builder the endpoint maps on.</param>",
            "    public static void Map(IEndpointRouteBuilder group)",
            "    {",
            $"        group.{map}(\"{route}\", HandleAsync).WithName(\"{plan.Stem}\");",
            "    }",
            "",
            "    /// <summary>Handles the HTTP call: converts the request, sends the message, and maps the result back.</summary>",
        };

        foreach (var routeId in routeIds)
        {
            lines.Add($"    /// <param name=\"{routeId.Name}\">The route identity.</param>");
        }

        if (body.Count > 0)
        {
            lines.Add($"    /// <param name=\"request\">The HTTP request.</param>");
        }

        if (claimed)
        {
            lines.Add("    /// <param name=\"session\">The verified session the shared binder supplies.</param>");
        }

        if (clock)
        {
            lines.Add("    /// <param name=\"timeProvider\">The clock the endpoint mints derived timestamps through.</param>");
        }

        lines.Add($"    /// <param name=\"commands\">The mediator the endpoint sends through.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The HTTP response.</returns>");
        lines.Add($"    private static async Task<{(creation ? $"Created<{response}>" : $"Ok<{response}>")}> HandleAsync({string.Join(", ", parameters)})");
        lines.Add("    {");
        lines.Add($"        var result = await commands.SendAsync(new {names.Message}({arguments}), cancellationToken);");
        lines.Add(creation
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
        var lines = new List<string>();

        lines.Add($"namespace {names.Requests};");
        lines.Add("");
        lines.Add($"/// <summary>{plan.Title} over HTTP.</summary>");

        foreach (var input in body)
        {
            lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(input.Name)}\">{input.Meaning}</param>");
        }

        lines.Add($"/// <implements>{plan.UseCaseId}</implements>");

        if (body.Count == 0)
        {
            lines.Add($"internal sealed record {plan.Stem}Request;");
        }
        else
        {
            lines.Add($"internal sealed record {plan.Stem}Request(");

            for (var index = 0; index < body.Count; index++)
            {
                var input = body[index];
                var comma = index == body.Count - 1 ? ");" : ",";
                lines.Add($"    {RequestType(input, plan.Stem + "Request")} {ScaffoldNaming.PropertyName(input.Name)}{comma}");
            }
        }

        return string.Join('\n', lines) + "\n";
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
        var owner = plan.Stem + "Request";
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

        lines.Add($"namespace {names.Responses};");
        lines.Add("");
        lines.Add($"/// <summary>{plan.Title} answer over HTTP.</summary>");

        if (plan.Kind == "command" && (plan.CommandOutputs is null || plan.CommandOutputs.Count == 0))
        {
            lines.Add($"/// <param name=\"{names.Aggregate}Id\">The identity of the {plan.AggregateName}.</param>");
            lines.Add($"/// <implements>{plan.UseCaseId}</implements>");
            lines.Add($"internal sealed record {plan.Stem}Response({names.Aggregate}Id {names.Aggregate}Id);");
        }
        else
        {
            foreach (var field in fields)
            {
                lines.Add($"/// <param name=\"{ScaffoldNaming.PropertyName(field.Name)}\">{field.Meaning}</param>");
            }

            lines.Add($"/// <implements>{plan.UseCaseId}</implements>");
            lines.Add($"internal sealed record {plan.Stem}Response(");

            for (var index = 0; index < fields.Count; index++)
            {
                var comma = index == fields.Count - 1 ? ");" : ",";
                lines.Add($"    {ResponseType(fields[index], plan.Stem + "Response")} {ScaffoldNaming.PropertyName(fields[index].Name)}{comma}");
            }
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
