using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the command, query and result messages of every use case the records
///     declare: one sealed partial record per message in the Inputs folder of the use
///     case Application folder and one per result in its Outputs folder, each carrying
///     the implements mark of its use case record. An aggregate-scoped use case writes
///     to <c>Application/UseCases/{Aggregates}/{Stem}/Inputs/</c> and
///     <c>Application/UseCases/{Aggregates}/{Stem}/Outputs/</c>, and a module-level use
///     case writes to <c>Application/UseCases/Module/{Stem}/Inputs/</c> and
///     <c>Application/UseCases/Module/{Stem}/Outputs/</c>. A hand-written file of the
///     same name in the same folder replaces the generated file, so an existing
///     hand-written command, query or result is never duplicated.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class UseCaseMessagesRenderer
{
    /// <summary>One typed field a use-case message or result declares: its name as written, its meaning, the C# type it renders as, the record it identifies when it identifies one, and the part record it carries when it is an object or a list of rows.</summary>
    /// <param name="Name">The field name as the record writes it, such as copyId.</param>
    /// <param name="Meaning">The field meaning the record states.</param>
    /// <param name="CSharpType">The C# type the field renders as, such as CopyId or string.</param>
    /// <param name="Identifies">The identifies value behind a typed identifier field, or null when the field identifies nothing.</param>
    /// <param name="NestedFields">The fields of the part record an object field or a multi-field list row carries, or null when the field carries no part record.</param>
    /// <param name="NestedTypeName">The top-level name of the part record the field carries, such as BorrowCopyCommandAddress or ListLoansQueryResultLoanRow, or null.</param>
    public sealed record MessageField(
        string Name,
        string Meaning,
        string CSharpType,
        string? Identifies = null,
        IReadOnlyList<MessageField>? NestedFields = null,
        string? NestedTypeName = null);

    /// <summary>Whether a field is a message input, a result output, or a row leaf of a part record: the contexts type it with the scaffold required rules of each place.</summary>
    private enum FieldContext
    {
        /// <summary>A message input: optional unless the record marks it required.</summary>
        Input,

        /// <summary>A result output: always present unless the record marks the field optional.</summary>
        Output,

        /// <summary>A leaf of a part row record: always present unless the record marks it optional.</summary>
        Leaf,
    }

    /// <summary>The message type name of one use case: the stem with the Command or Query suffix, such as BorrowCopyCommand.</summary>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <returns>The message type name.</returns>
    public static string MessageNameOf(string stem, string kind) =>
        stem + (kind == "command" ? "Command" : "Query");

    /// <summary>The result type name of one use case: the stem with the CommandResult or QueryResult suffix, such as BorrowCopyCommandResult.</summary>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <returns>The result type name.</returns>
    public static string ResultNameOf(string stem, string kind) =>
        stem + (kind == "command" ? "CommandResult" : "QueryResult");

    /// <summary>
    ///     Renders one command or query message as C#: a public sealed partial record
    ///     implementing <c>ICommand</c> or <c>IQuery</c> of its result, with one
    ///     positional parameter per declared input in record order. An object input or
    ///     a list of rows renders as a top-level part record in its own Inputs file.
    /// </summary>
    /// <param name="useCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="title">The use case title the record states.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <param name="messageName">The message type name, such as BorrowCopyCommand.</param>
    /// <param name="resultName">The result type name, such as BorrowCopyCommandResult.</param>
    /// <param name="fields">The typed inputs the use case record declares, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced message, including its Application, UseCases, aggregate or Module, stem and Inputs folders.</param>
    /// <param name="outputsNamespace">The C# namespace holding the result type.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderMessageDotnet(
        string useCaseId,
        string title,
        string kind,
        string messageName,
        string resultName,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string outputsNamespace,
        string targetNamespace)
    {
        var usings = UsingsOf(fields, @namespace, targetNamespace);
        usings.Add(kind == "command" ? "LiteBus.Commands.Abstractions" : "LiteBus.Queries.Abstractions");
        usings.Add(outputsNamespace);
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        var heading = title.Length > 0 ? title : useCaseId;
        var summary = heading.EndsWith('.') ? heading : heading + ".";
        AddDocs(lines, summary, fields, ParameterNamesOf(fields), "");
        lines.Add(SyncNaming.ImplementsLine(useCaseId, "inputs"));
        var contract = kind == "command" ? $"ICommand<{resultName}>" : $"IQuery<{resultName}>";

        if (fields.Count == 0)
        {
            lines.Add($"public sealed partial record {messageName} : {contract};");
        }
        else
        {
            AddRecordDeclaration(lines, messageName, fields, "", $" : {contract}");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders one command or query result as C#: a public sealed partial record
    ///     with one positional parameter per declared output in record order. An
    ///     object output or a list of rows renders as a top-level part record in its
    ///     own Outputs file.
    /// </summary>
    /// <param name="useCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="summary">The result summary text.</param>
    /// <param name="resultName">The result type name, such as BorrowCopyCommandResult.</param>
    /// <param name="fields">The typed outputs the use case record declares, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced result, including its Application, UseCases, aggregate or Module, stem and Outputs folders.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderResultDotnet(
        string useCaseId,
        string summary,
        string resultName,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string targetNamespace)
    {
        var usings = UsingsOf(fields, @namespace, targetNamespace);
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        AddDocs(lines, summary, fields, ParameterNamesOf(fields), "");
        lines.Add(SyncNaming.ImplementsLine(useCaseId, "outputs"));

        if (fields.Count == 0)
        {
            lines.Add($"public sealed partial record {resultName};");
        }
        else
        {
            AddRecordDeclaration(lines, resultName, fields, "", "");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>One top-level part record a message or result carries: its type name, its meaning, and its fields.</summary>
    /// <param name="TypeName">The part type name, such as ListLoansQueryResultLoanRow.</param>
    /// <param name="Meaning">The meaning the record states for the carrying field.</param>
    /// <param name="Fields">The fields of the part record.</param>
    private sealed record MessagePart(
        string TypeName,
        string Meaning,
        IReadOnlyList<MessageField> Fields);

    /// <summary>
    ///     Renders one top-level part record of a message as C#: its own file in the
    ///     Inputs folder, named for its type, with one positional parameter per
    ///     declared field of the part.
    /// </summary>
    /// <param name="useCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="partTypeName">The part type name, such as BorrowCopyCommandAddress.</param>
    /// <param name="meaning">The meaning the record states for the carrying field.</param>
    /// <param name="fields">The typed fields of the part record, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced part record.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderMessagePartDotnet(
        string useCaseId,
        string partTypeName,
        string meaning,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string targetNamespace) =>
        RenderPartDotnet(useCaseId, partTypeName, meaning, fields, @namespace, targetNamespace, "inputs");

    /// <summary>
    ///     Renders one top-level part record of a result as C#: its own file in the
    ///     Outputs folder, named for its type, with one positional parameter per
    ///     declared field of the part.
    /// </summary>
    /// <param name="useCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="partTypeName">The part type name, such as BorrowCopyCommandResultLoanRow.</param>
    /// <param name="meaning">The meaning the record states for the carrying field.</param>
    /// <param name="fields">The typed fields of the part record, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced part record.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderResultPartDotnet(
        string useCaseId,
        string partTypeName,
        string meaning,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string targetNamespace) =>
        RenderPartDotnet(useCaseId, partTypeName, meaning, fields, @namespace, targetNamespace, "outputs");

    /// <summary>Renders one top-level part record as C#: the header, the usings its direct fields need, and one public sealed partial record with one positional parameter per field.</summary>
    /// <param name="useCaseId">The use case identifier the part implements.</param>
    /// <param name="partTypeName">The part type name.</param>
    /// <param name="meaning">The meaning the record states for the carrying field.</param>
    /// <param name="fields">The typed fields of the part record, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced part record.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="facet">The facet the part mark carries: inputs or outputs.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderPartDotnet(
        string useCaseId,
        string partTypeName,
        string meaning,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string targetNamespace,
        string facet)
    {
        var usings = UsingsOf(fields, @namespace, targetNamespace);
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        var summary = meaning.Length > 0 ? meaning : partTypeName + ".";
        AddDocs(lines, summary, fields, ParameterNamesOf(fields), "");
        lines.Add(SyncNaming.ImplementsLine(useCaseId, facet));

        if (fields.Count == 0)
        {
            lines.Add($"public sealed partial record {partTypeName};");
        }
        else
        {
            AddRecordDeclaration(lines, partTypeName, fields, "", "");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Adds one generated file per top-level part record the fields carry, in traversal order, skipping a part a hand-written file already defines.</summary>
    /// <param name="useCaseId">The use case identifier the parts implement.</param>
    /// <param name="fields">The typed fields of the owner record.</param>
    /// <param name="ownerTypeName">The owner record name, for the summary fallback.</param>
    /// <param name="folder">The Inputs or Outputs folder holding the part files.</param>
    /// <param name="namespace">The C# namespace of the folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="isResult">Whether the parts belong to the result record, or to the message record.</param>
    /// <param name="files">The output list to append generated files to.</param>
    private static void AddPartFiles(
        string useCaseId,
        IReadOnlyList<MessageField> fields,
        string ownerTypeName,
        string folder,
        string @namespace,
        string targetNamespace,
        bool isResult,
        List<SyncPlan.SyncedFile> files)
    {
        foreach (var part in PartsOf(fields, ownerTypeName))
        {
            if (File.Exists(Path.Combine(folder, part.TypeName + ".cs")))
            {
                continue;
            }

            var content = isResult
                ? RenderResultPartDotnet(useCaseId, part.TypeName, part.Meaning, part.Fields, @namespace, targetNamespace)
                : RenderMessagePartDotnet(useCaseId, part.TypeName, part.Meaning, part.Fields, @namespace, targetNamespace);
            files.Add(new SyncPlan.SyncedFile(Path.Combine(folder, part.TypeName + ".generated.cs"), content));
        }
    }

    /// <summary>Every top-level part record the fields carry, in traversal order: one part per object or list row field, then the parts those parts carry.</summary>
    /// <param name="fields">The typed fields to read.</param>
    /// <param name="ownerName">The simple name of the record holding the fields, for the summary fallback.</param>
    /// <returns>The part records in traversal order.</returns>
    private static List<MessagePart> PartsOf(IReadOnlyList<MessageField> fields, string ownerName)
    {
        var parts = new List<MessagePart>();

        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedTypeName is null)
            {
                continue;
            }

            var meaning = field.Meaning.Length > 0 ? field.Meaning : $"{field.NestedTypeName} of {ownerName}.";
            parts.Add(new MessagePart(field.NestedTypeName, meaning, field.NestedFields));
            parts.AddRange(PartsOf(field.NestedFields, field.NestedTypeName));
        }

        return parts;
    }

    /// <summary>
    ///     Collects one generated message file and one generated result file per
    ///     command or query use case of the target module, in the Application folder
    ///     the scaffold resolves: under
    ///     <c>Application/UseCases/{Aggregates}/{Stem}/Inputs/</c> and
    ///     <c>Application/UseCases/{Aggregates}/{Stem}/Outputs/</c> when an aggregate
    ///     holds the use case, and under
    ///     <c>Application/UseCases/Module/{Stem}/Inputs/</c> and
    ///     <c>Application/UseCases/Module/{Stem}/Outputs/</c> when none does. A
    ///     hand-written file of the message or result name in the same folder
    ///     suppresses that generated file; the other file still renders. A generated
    ///     file from an earlier sync never suppresses a render.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated use-case-messages sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            var kind = record.Field(RecordFields.Kind);

            if (kind is not ("command" or "query"))
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out var module, out var useCaseName)
                || module is null
                || useCaseName.Length == 0)
            {
                continue;
            }

            var stem = Naming.Pascal(useCaseName);
            var messageName = MessageNameOf(stem, kind);
            var resultName = ResultNameOf(stem, kind);
            var (segment, aggregateName) = AggregateFolderOf(model, record);
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var appNamespace = segment is null
                ? $"{moduleNamespace}.Application.UseCases.Module.{stem}"
                : $"{moduleNamespace}.Application.UseCases.{segment}.{stem}";
            var inputsNamespace = appNamespace + ".Inputs";
            var outputsNamespace = appNamespace + ".Outputs";
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var appFolder = segment is null
                ? Path.Combine(moduleFolder, "Application", "UseCases", "Module", stem)
                : Path.Combine(moduleFolder, "Application", "UseCases", segment, stem);
            var inputsFolder = Path.Combine(appFolder, "Inputs");
            var outputsFolder = Path.Combine(appFolder, "Outputs");

            var inputFields = InputFieldsOf(record, messageName);

            if (!File.Exists(Path.Combine(inputsFolder, messageName + ".cs")))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(inputsFolder, messageName + ".generated.cs"),
                    RenderMessageDotnet(
                        record.Id,
                        record.Title,
                        kind,
                        messageName,
                        resultName,
                        inputFields,
                        inputsNamespace,
                        outputsNamespace,
                        target.Namespace)));
            }

            AddPartFiles(record.Id, inputFields, messageName, inputsFolder, inputsNamespace, target.Namespace, isResult: false, files);
            var declaredFields = DeclaredResultFieldsOf(record, kind, resultName);
            var resultFields = declaredFields.Count > 0 || kind != "command" || aggregateName is null
                ? declaredFields
                : ResultFieldsOf(record, kind, resultName, aggregateName);

            if (!File.Exists(Path.Combine(outputsFolder, resultName + ".cs")))
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(outputsFolder, resultName + ".generated.cs"),
                    RenderResultDotnet(
                        record.Id,
                        ResultSummaryOf(model, record, kind, declaredFields),
                        resultName,
                        resultFields,
                        outputsNamespace,
                        target.Namespace)));
            }

            AddPartFiles(record.Id, resultFields, resultName, outputsFolder, outputsNamespace, target.Namespace, isResult: true, files);
        }
    }

    /// <summary>The aggregate plural folder segment and the aggregate name holding one use case, or null for a module-level use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The plural segment and the kebab-case aggregate name, both null when no aggregate holds the use case.</returns>
    private static (string? Segment, string? AggregateName) AggregateFolderOf(ProjectModel model, Record record)
    {
        var aggregate = UseCaseQueries.AggregateOf(model, record);

        return aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0
                ? (Naming.PluralPascal(holder), holder)
                : (null, null);
    }

    /// <summary>
    ///     Adds one record declaration: the parameter list in field order, with the
    ///     base contract text on the closing parameter when the record declares one.
    ///     Part records a field carries render as top-level types in their own files.
    /// </summary>
    /// <param name="lines">The output lines to append the declaration to.</param>
    /// <param name="typeName">The record type name.</param>
    /// <param name="fields">The fields of the record.</param>
    /// <param name="indent">The indentation of the declaration.</param>
    /// <param name="contract">The base contract text after the closing parameter, such as the command contract, or empty.</param>
    private static void AddRecordDeclaration(
        List<string> lines,
        string typeName,
        IReadOnlyList<MessageField> fields,
        string indent,
        string contract)
    {
        var parameterNames = ParameterNamesOf(fields);

        lines.Add($"{indent}public sealed partial record {typeName}(");

        for (var index = 0; index < fields.Count; index++)
        {
            var comma = index + 1 < fields.Count
                ? ","
                : $"){contract};";

            lines.Add($"{indent}    {fields[index].CSharpType} {parameterNames[index]}{comma}");
        }
    }

    /// <summary>Adds the summary and the parameter documents of one record: one summary line per meaning line, and one parameter line per field that states a meaning.</summary>
    /// <param name="lines">The output lines to append the documentation to.</param>
    /// <param name="summary">The record summary text.</param>
    /// <param name="fields">The fields of the record.</param>
    /// <param name="parameterNames">The rendered parameter name of each field, in field order.</param>
    /// <param name="indent">The indentation before each documentation line.</param>
    private static void AddDocs(
        List<string> lines,
        string summary,
        IReadOnlyList<MessageField> fields,
        List<string> parameterNames,
        string indent)
    {
        lines.AddRange(SyncNaming.XmlDocLines(summary, indent));

        for (var index = 0; index < fields.Count; index++)
        {
            if (fields[index].Meaning.Length > 0)
            {
                lines.Add($"{indent}/// <param name=\"{SyncNaming.EscapeXml(parameterNames[index])}\">{SyncNaming.EscapeXml(fields[index].Meaning)}</param>");
            }
        }
    }

    /// <summary>The rendered parameter name of every field, in field order, de-duplicated among siblings as the scaffold row records de-duplicate theirs.</summary>
    /// <param name="fields">The fields of one record.</param>
    /// <returns>The parameter names in field order.</returns>
    private static List<string> ParameterNamesOf(IReadOnlyList<MessageField> fields)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var names = new List<string>(fields.Count);

        foreach (var field in fields)
        {
            names.Add(SyncNaming.UniqueName(ScaffoldNaming.PropertyName(field.Name), taken));
        }

        return names;
    }

    /// <summary>The typed inputs of one use case record, in record order: every declared input except a derived server-only input, which the server mints instead of the caller.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="messageName">The message type name prefixing the part records of its inputs.</param>
    /// <returns>The typed inputs, with fields that state no name left out.</returns>
    internal static List<MessageField> InputFieldsOf(Record record, string messageName)
    {
        var nodes = record.Objects(RecordFields.Inputs)
            .Where(node => TextOf(node, RecordFields.Origin) != "derived");

        return FieldsOf(nodes, messageName, FieldContext.Input);
    }

    /// <summary>The typed outputs of one use case record, in record order: the fields of its outputs declaration, or for a command that declares none under an aggregate the identity of that aggregate, as the scaffold result states it.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <param name="resultName">The result type name prefixing the part records of its outputs.</param>
    /// <param name="aggregateName">The aggregate name in kebab-case holding the use case, or null for a module-level use case.</param>
    /// <returns>The typed outputs, with fields that state no name left out.</returns>
    internal static List<MessageField> ResultFieldsOf(Record record, string kind, string resultName, string? aggregateName)
    {
        var fields = DeclaredResultFieldsOf(record, kind, resultName);

        if (fields.Count > 0 || kind != "command" || aggregateName is null)
        {
            return fields;
        }

        var aggregateType = Naming.Pascal(aggregateName);

        return
        [
            new MessageField(
                Naming.Kebab(aggregateType) + "Id",
                $"The identity of the {aggregateName}.",
                aggregateType + "Id",
                "aggregate/" + aggregateName),
        ];
    }

    /// <summary>The declared typed outputs of one use case record, before the aggregate identity fallback of an empty command result applies.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <param name="resultName">The result type name prefixing the part records of its outputs.</param>
    /// <returns>The typed declared outputs, in record order.</returns>
    private static List<MessageField> DeclaredResultFieldsOf(Record record, string kind, string resultName) =>
        FieldsOf(
            kind == "command" ? CommandOutputNodes(record) : QueryOutputNodes(record),
            resultName,
            FieldContext.Output);

    /// <summary>The output field nodes of a command record: the entries of its outputs array, in record order.</summary>
    /// <param name="record">The command record.</param>
    /// <returns>The output field nodes, or none when the record declares no outputs array.</returns>
    private static List<JsonElement> CommandOutputNodes(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            || outputs.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return outputs.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList();
    }

    /// <summary>The output field nodes of a query record: the fields of every group its outputs include declaration states, in declaration order.</summary>
    /// <param name="record">The query record.</param>
    /// <returns>The output field nodes, or none when the record declares no include groups.</returns>
    private static List<JsonElement> QueryOutputNodes(Record record)
    {
        var nodes = new List<JsonElement>();

        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            && outputs.ValueKind == JsonValueKind.Object
            && outputs.TryGetProperty(RecordFields.Include, out var include)
            && include.ValueKind == JsonValueKind.Object)
        {
            foreach (var group in include.EnumerateObject())
            {
                if (group.Value.ValueKind == JsonValueKind.Object
                    && group.Value.TryGetProperty(RecordFields.Fields, out var listed)
                    && listed.ValueKind == JsonValueKind.Array)
                {
                    nodes.AddRange(listed.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object));
                }
            }
        }

        return nodes;
    }

    /// <summary>The result summary of one use case: the success meaning its results state, or its title with a full stop; a command that declares outputs always carries its title.</summary>
    /// <param name="model">The built project model holding the result records.</param>
    /// <param name="record">The use case record.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <param name="fields">The rendered result fields, decided before the aggregate identity fallback counts as a declared output.</param>
    /// <returns>The result summary text.</returns>
    private static string ResultSummaryOf(ProjectModel model, Record record, string kind, List<MessageField> fields)
    {
        var title = record.Title.Length > 0 ? record.Title : record.Id;

        if (kind == "command" && fields.Count > 0)
        {
            return title.EndsWith('.') ? title : title + ".";
        }

        if (SuccessMeaningOf(model, record) is { Length: > 0 } meaning)
        {
            return meaning;
        }

        return title.EndsWith('.') ? title : title + ".";
    }

    /// <summary>The success result meaning, or null when no success result states one.</summary>
    /// <param name="model">The built project model holding the result records.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The first success meaning, or null.</returns>
    private static string? SuccessMeaningOf(ProjectModel model, Record record)
    {
        foreach (var entry in record.Objects(RecordFields.Results))
        {
            if (TextOf(entry, RecordFields.Outcome) == "success" && TextOf(entry, RecordFields.Meaning) is { Length: > 0 } meaning)
            {
                return meaning;
            }

            if (TextOf(entry, RecordFields.Id) is { Length: > 0 } id
                && model.ById.TryGetValue(id, out var result)
                && TextOf(result.Raw, RecordFields.Outcome) == "success"
                && TextOf(result.Raw, RecordFields.Meaning) is { Length: > 0 } held)
            {
                return held;
            }
        }

        return null;
    }

    /// <summary>The typed fields of the field nodes, qualified by the record holding them: a scalar field as the scaffold types it, an object field as its top-level part record under the holding record name, and a list of rows as a list of its top-level part row record.</summary>
    /// <param name="nodes">The field nodes as written, in record order.</param>
    /// <param name="ownerTypeName">The type name the part records of these fields are named under, such as the message type name.</param>
    /// <param name="context">Whether the fields are inputs, outputs, or row leaves.</param>
    /// <returns>The typed fields, in record order, with fields that state no name left out.</returns>
    private static List<MessageField> FieldsOf(IEnumerable<JsonElement> nodes, string ownerTypeName, FieldContext context)
    {
        var fields = new List<MessageField>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (TextOf(node, RecordFields.Name) is not { Length: > 0 })
            {
                continue;
            }

            fields.Add(FieldOf(node, ownerTypeName, taken, context));
        }

        return fields;
    }

    /// <summary>One typed field of an input, output or row leaf node: the part record named from the field when the node carries rows or a group, else the scalar type of the node in its context.</summary>
    /// <param name="node">The field node as written.</param>
    /// <param name="ownerTypeName">The type name the part record of this field is named under.</param>
    /// <param name="taken">The part record names already taken among the sibling fields.</param>
    /// <param name="context">Whether the field is an input, an output, or a row leaf.</param>
    /// <returns>The typed field.</returns>
    private static MessageField FieldOf(JsonElement node, string ownerTypeName, HashSet<string> taken, FieldContext context)
    {
        var name = TextOf(node, RecordFields.Name);
        var type = TextOf(node, RecordFields.Type);
        var meaning = TextOf(node, RecordFields.Meaning);
        var required = RequiredOf(node, context);

        if (type == "object")
        {
            var nestedName = SyncNaming.UniqueName(ownerTypeName + ScaffoldNaming.PropertyName(name), taken);
            var children = FieldsOf(RowFieldsOf(node) ?? [], nestedName, FieldContext.Leaf);
            var body = nestedName;

            return new MessageField(
                name,
                meaning,
                required ? body : body + "?",
                null,
                children,
                nestedName);
        }

        if (type == "list"
            && ItemNodeOf(node) is { } item
            && RowFieldsOf(item) is { } rows)
        {
            var nestedName = SyncNaming.UniqueName(ownerTypeName + RowNameOf(name), taken);
            var children = FieldsOf(rows, nestedName, FieldContext.Leaf);

            return new MessageField(
                name,
                meaning,
                ScaffoldNaming.FieldType("list", required, nestedName),
                null,
                children,
                nestedName);
        }

        return new MessageField(name, meaning, ScalarTypeOf(node, context, required), IdentifiesOf(node));
    }

    /// <summary>Whether a field node is required in its context: an input only when it marks required, an output or a leaf unless it marks itself optional.</summary>
    /// <param name="node">The field node as written.</param>
    /// <param name="context">Whether the field is an input, an output, or a row leaf.</param>
    /// <returns>True when the field is required in its context.</returns>
    private static bool RequiredOf(JsonElement node, FieldContext context)
    {
        bool? stated = node.TryGetProperty(RecordFields.Required, out var flag)
            && flag.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? flag.ValueKind == JsonValueKind.True
                : null;

        return context == FieldContext.Input ? stated == true : stated ?? true;
    }

    /// <summary>The C# type of a scalar or scalar-list field node in its context, mapped as the scaffold maps it: outputs always present, inputs and leaves nullable when optional, identities as typed identifiers.</summary>
    /// <param name="node">The field node as written.</param>
    /// <param name="context">Whether the field is an input, an output, or a row leaf.</param>
    /// <param name="required">Whether the field is required in its context.</param>
    /// <returns>The C# type text.</returns>
    private static string ScalarTypeOf(JsonElement node, FieldContext context, bool required)
    {
        var type = TextOf(node, RecordFields.Type);

        if (type == "list")
        {
            var scalarType = ItemNodeOf(node) is { } item && TextOf(item, RecordFields.Type) is { Length: > 0 } itemType
                ? ScaffoldNaming.FieldType(itemType, true)
                : "string";

            return ScaffoldNaming.FieldType("list", context == FieldContext.Output || required, scalarType);
        }

        if (type == "id")
        {
            var id = ScaffoldNaming.IdType(TextOf(node, RecordFields.Identifies) is { Length: > 0 } identifies ? identifies : null);

            return context == FieldContext.Output || required ? id : id + "?";
        }

        return ScaffoldNaming.FieldType(type, context == FieldContext.Output || required);
    }

    /// <summary>The row part name of a list field, such as LoanRow for loans, under its owner record name.</summary>
    /// <param name="fieldName">The list field name as written.</param>
    /// <returns>The row record name.</returns>
    private static string RowNameOf(string fieldName) =>
        ScaffoldNaming.PropertyName(ScaffoldNaming.Singular(fieldName)) + "Row";

    /// <summary>The identifies value behind the type of one field node: its own, or for a list the one its item names.</summary>
    /// <param name="field">The field node as written.</param>
    /// <returns>The identifies value, or null when the field identifies nothing.</returns>
    private static string? IdentifiesOf(JsonElement field)
    {
        if (TextOf(field, RecordFields.Identifies) is { Length: > 0 } identifies)
        {
            return identifies;
        }

        if (TextOf(field, RecordFields.Type) == "list"
            && ItemNodeOf(field) is { } item)
        {
            return IdentifiesOf(item);
        }

        return null;
    }

    /// <summary>The item node of a list field, or null when the field states none.</summary>
    /// <param name="field">The field node as written.</param>
    /// <returns>The item node, or null.</returns>
    private static JsonElement? ItemNodeOf(JsonElement field) =>
        field.ValueKind == JsonValueKind.Object
        && field.TryGetProperty(RecordFields.Items, out var items)
        && items.ValueKind == JsonValueKind.Object
            ? items
            : null;

    /// <summary>The row fields a list item node or an object node states, or null when it states no fields array.</summary>
    /// <param name="node">The list item node or object node as written.</param>
    /// <returns>The row field nodes in record order, or null.</returns>
    private static List<JsonElement>? RowFieldsOf(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return fields.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList();
    }

    /// <summary>Reads one string member of a JSON object, or an empty string when it is missing or not a string.</summary>
    /// <param name="node">The JSON object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or an empty string.</returns>
    private static string TextOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>Whether a rendered field type writes the given simple type name.</summary>
    /// <param name="typeText">The rendered C# type text.</param>
    /// <param name="simpleName">The simple type name to find.</param>
    /// <returns>True when the type text holds the name as one word.</returns>
    private static bool HoldsType(string typeText, string simpleName)
    {
        foreach (var part in typeText.Split(['<', '>', '[', ']', ' ', '.', '?'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == simpleName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The using namespaces one message or result needs, in sorted order: the framework types its fields write, the Kernel money value, and the identifier folder of each typed identifier it carries, resolved in the module its identifies value names.</summary>
    /// <param name="fields">The typed fields the message or result declares.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    private static SortedSet<string> UsingsOf(IReadOnlyList<MessageField> fields, string @namespace, string targetNamespace)
    {
        var moduleNamespace = ModuleNamespaceOf(@namespace);
        var root = moduleNamespace.Split('.')[0];
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var field in fields)
        {
            if (HoldsType(field.CSharpType, "Guid")
                || HoldsType(field.CSharpType, "DateTimeOffset")
                || HoldsType(field.CSharpType, "DateOnly")
                || HoldsType(field.CSharpType, "TimeSpan"))
            {
                usings.Add("System");
            }

            if (field.CSharpType.Contains("IReadOnlyList<", StringComparison.Ordinal))
            {
                usings.Add("System.Collections.Generic");
            }

            if (HoldsType(field.CSharpType, "Money"))
            {
                usings.Add(root + ".Kernel.Values");
            }

            if (field.Identifies is { Length: > 0 } identifies
                && (identifies.StartsWith("aggregate/", StringComparison.Ordinal)
                    || identifies.StartsWith("actor/", StringComparison.Ordinal)))
            {
                var name = NameOfIdentifies(identifies);

                if (name.Length > 0 && HoldsType(field.CSharpType, ScaffoldNaming.IdType(identifies)))
                {
                    var module = ModuleOf(identifies);
                    var resolvedModuleNamespace = module.Length > 0
                        ? SyncNaming.ResolveModule(targetNamespace, module)
                        : moduleNamespace;
                    usings.Add(resolvedModuleNamespace + ".Domain." + Naming.PluralPascal(name) + ".Identifiers");
                }
            }
        }

        return usings;
    }

    /// <summary>The module namespace above one message namespace: the namespace without its Application segments.</summary>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The module namespace, or the namespace itself when it carries no Application segment.</returns>
    private static string ModuleNamespaceOf(string @namespace)
    {
        var marker = ".Application";
        var at = @namespace.IndexOf(marker, StringComparison.Ordinal);

        return at > 0 ? @namespace[..at] : @namespace;
    }

    /// <summary>The name segment of an identifies value, without its entry fragment and its module segment.</summary>
    /// <param name="identifies">The identifies value, such as aggregate/lending.copy or aggregate/lending.loan#line-item.</param>
    /// <returns>The name in kebab-case, or an empty string when it names none.</returns>
    private static string NameOfIdentifies(string identifies)
    {
        var slash = identifies.LastIndexOf('/');
        var tail = slash >= 0 ? identifies[(slash + 1)..] : identifies;
        var fragment = tail.IndexOf('#');

        if (fragment >= 0)
        {
            tail = tail[..fragment];
        }

        var dot = tail.LastIndexOf('.');

        return dot >= 0 ? tail[(dot + 1)..] : tail;
    }

    /// <summary>The module segment of an identifies value: its home in aggregate/&lt;module&gt;.&lt;name&gt;, or an empty string when it names none.</summary>
    /// <param name="identifies">The identifies value, such as aggregate/spending.expense.</param>
    /// <returns>The module name in kebab-case, or an empty string when it names none.</returns>
    private static string ModuleOf(string identifies)
    {
        var slash = identifies.LastIndexOf('/');
        var tail = slash >= 0 ? identifies[(slash + 1)..] : identifies;
        var dot = tail.IndexOf('.');

        return dot > 0 ? tail[..dot] : "";
    }
}

/// <summary>The use-case message part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated use-case command, query, and result message files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectUseCaseMessages(ProjectModel model, SyncTarget target, List<SyncedFile> files) =>
        UseCaseMessagesRenderer.Collect(model, target, files);
}
#pragma warning restore SA1402
