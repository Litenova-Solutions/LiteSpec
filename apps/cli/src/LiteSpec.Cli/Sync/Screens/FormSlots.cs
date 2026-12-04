using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The resolved slot values of one form screen that the route renderer reads: the command
///     and load helpers, the sections, lines, variants and inputs with the lookups the
///     renderer would otherwise repeat. A renderer stays pure string templating over this
///     record; every record lookup lives in <see cref="From" />.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed record FormSlots(
    string Id,
    string ScreenName,
    string Route,
    string QueryModule,
    string QueryOptions,
    string CommandModule,
    string CommandMethod,
    IReadOnlyList<ScreenSlotLookup.SlotSection> Sections,
    ScreenSlotLookup.SlotLines? Lines,
    IReadOnlyList<ScreenSlotLookup.SlotVariant> Variants,
    IReadOnlyList<ScreenSlotLookup.SlotCommandInput> CommandInputs,
    string CancelHref,
    IReadOnlyDictionary<string, string> FieldTypes,
    IReadOnlyList<string> LoadedFields,
    IReadOnlyList<ScreenSlotLookup.SlotFieldChoice>? Choices = null,
    IReadOnlyList<ScreenSlotLookup.SlotFieldProposal>? Proposals = null,
    IReadOnlyList<ScreenSlotLookup.SlotLineChoice>? LineChoices = null)
{
    /// <summary>
    ///     Resolves the slot values of one form screen against the built model: the module and
    ///     helper names from the command and load use cases, the sections, lines and variants
    ///     from the slots, the caller inputs of each command, and the cancel target from the
    ///     screen it names.
    /// </summary>
    /// <param name="screen">The screen record holding the page type slots.</param>
    /// <param name="model">The built project model holding the use cases and screens the slots name.</param>
    /// <returns>The resolved slot values the renderer reads.</returns>
    public static FormSlots From(Record screen, ProjectModel model)
    {
        var slots = ScreenSlotLookup.SlotsOf(screen);
        var command = ScreenSlotLookup.TextOf(slots, "command");
        var (commandModule, commandMethod) = ScreenSlotLookup.CommandOf(command);
        var commandRecord = ScreenSlotLookup.CommandRecordOf(command, model);
        var load = ScreenSlotLookup.TextOf(slots, "load");
        var loadRecord = ScreenSlotLookup.QueryRecordOf(load, model);
        var (queryModule, queryOptions, _, _, _, _, _) =
            ScreenSlotLookup.QueryNamesOf(load, loadRecord);
        var sections = SectionsOf(slots);
        var variants = VariantsOf(slots, model, screen);
        var sectionFields = SectionFieldsOf(sections, variants);
        var lines = LinesOf(slots);
        var objectRoots = new List<JsonElement> { ScreenSlotLookup.InputsNodeOf(commandRecord), ScreenSlotLookup.OutputsNodeOf(loadRecord) };

        foreach (var variant in variants)
        {
            objectRoots.Add(ScreenSlotLookup.InputsNodeOf(ScreenSlotLookup.CommandRecordOf(variant.Command, model)));
        }

        ScreenSlotLookup.FailOnObjectInner(
            screen,
            "sections",
            sectionFields.Concat(lines?.Columns.Select(static column => column.Field) ?? []),
            [.. objectRoots]);

        var suppliedFields = SuppliedFieldsOf(sectionFields, lines);
        var routeParameters = ScreenRouteRenderers.RouteParameters(screen.Field(RecordFields.Route) ?? "");
        var queryInputs = ScreenSlotLookup.QueryInputsOf(loadRecord).Select(static input => input.Name).ToList();
        var loadedFields = ScreenSlotLookup.LoadedFieldsOf(loadRecord);
        var commandInputNames = CommandInputNamesOf([commandRecord, .. variants.Select(variant => ScreenSlotLookup.CommandRecordOf(variant.Command, model))]);

        return new FormSlots(
            screen.Id,
            ScreenSlotLookup.NameOf(screen.Id),
            screen.Field(RecordFields.Route) ?? "",
            queryModule,
            queryOptions,
            commandModule,
            commandMethod,
            sections,
            lines,
            VariantsWithInputs(variants, model, suppliedFields, queryInputs, routeParameters, screen),
            ScreenSlotLookup.CommandInputsOf(commandRecord, new ScreenSlotLookup.CommandInputSources(routeParameters, suppliedFields, queryInputs, ScreenSlotLookup.SessionHeldOf(screen, model), []), screen.Id, command ?? "", "command"),
            CancelHrefOf(slots, model, screen),
            ScreenSlotLookup.InputTypesOf([commandRecord, .. variants.Select(variant => ScreenSlotLookup.CommandRecordOf(variant.Command, model))]),
            loadedFields,
            ChoicesOf(slots, model, screen, routeParameters, loadedFields, sectionFields, commandInputNames),
            ProposalsOf(slots, model, screen, routeParameters, loadedFields, sectionFields, commandInputNames),
            LineChoicesOf(slots, model, screen, routeParameters, loadedFields, sectionFields, commandInputNames));
    }

    /// <summary>One parsed variant with its command id, before its inputs resolve.</summary>
    /// <param name="Value">The camelCase command name.</param>
    /// <param name="Label">The literal variant label.</param>
    /// <param name="CommandModule">The module the command lives in.</param>
    /// <param name="CommandMethod">The command helper name.</param>
    /// <param name="Sections">The field groups the variant shows.</param>
    /// <param name="Command">The command use case id the variant runs.</param>
    sealed record ParsedVariant(
        string Value,
        string Label,
        string CommandModule,
        string CommandMethod,
        IReadOnlyList<ScreenSlotLookup.SlotSection> Sections,
        string Command);

    /// <summary>The field groups of one section list: the authored title with the input fields it shows.</summary>
    /// <param name="node">The slots object or variant entry holding the sections array.</param>
    /// <returns>The sections in slot order.</returns>
    static List<ScreenSlotLookup.SlotSection> SectionsOf(JsonElement node)
    {
        var sections = new List<ScreenSlotLookup.SlotSection>();

        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty("sections", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return sections;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(entry, RecordFields.Title) is not { Length: > 0 } title
                || !entry.TryGetProperty(RecordFields.Fields, out var fields)
                || fields.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var names = new List<string>();

            foreach (var field in fields.EnumerateArray())
            {
                if (field.ValueKind == JsonValueKind.String && field.GetString() is { Length: > 0 } name)
                {
                    names.Add(name);
                }
                else if (field.ValueKind == JsonValueKind.Object
                    && ScreenSlotLookup.TextOf(field, RecordFields.Field) is { Length: > 0 } fieldName)
                {
                    names.Add(fieldName);
                }
            }

            sections.Add(new ScreenSlotLookup.SlotSection(title, names));
        }

        return sections;
    }

    /// <summary>The collection field one form edits as lines: the first lines entry with its columns.</summary>
    /// <param name="slots">The slots object holding the lines array.</param>
    /// <returns>The lines, or null when the screen edits none.</returns>
    static ScreenSlotLookup.SlotLines? LinesOf(JsonElement slots)
    {
        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("lines", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object
                && ScreenSlotLookup.TextOf(entry, RecordFields.Field) is { Length: > 0 } field)
            {
                return new ScreenSlotLookup.SlotLines(field, ScreenSlotLookup.ColumnsOf(entry));
            }
        }

        return null;
    }

    /// <summary>The named alternatives of one form with their command ids, before their inputs resolve.</summary>
    /// <param name="slots">The slots object holding the variants array.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="screen">The screen record holding the page type slots.</param>
    /// <returns>The parsed variants in slot order.</returns>
    static List<ParsedVariant> VariantsOf(JsonElement slots, ProjectModel model, Record screen)
    {
        var variants = new List<ParsedVariant>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty(RecordFields.Variants, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return variants;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.LabelOf(entry) is not { Length: > 0 } label
                || ScreenSlotLookup.TextOf(entry, "command") is not { Length: > 0 } command)
            {
                continue;
            }

            if (!Identifiers.TrySplit(command, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var (module, method) = ScreenSlotLookup.CommandOf(command);

            variants.Add(new ParsedVariant(
                ScreenSlotLookup.Camel(Naming.Pascal(name)),
                label,
                module,
                method,
                SectionsOf(entry),
                command));
        }

        return variants;
    }

    /// <summary>The named alternatives of one form with the caller inputs of each variant command.</summary>
    /// <param name="parsed">The parsed variants.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="suppliedFields">Every field the route supplies, which supplies an input value.</param>
    /// <param name="queryInputs">The caller inputs of the load query, which the module helper supplies.</param>
    /// <param name="routeParameters">The screen route address parameters.</param>
    /// <param name="screen">The screen record holding the page type slots, for the failure message.</param>
    /// <returns>The variants in slot order.</returns>
    static List<ScreenSlotLookup.SlotVariant> VariantsWithInputs(
        List<ParsedVariant> parsed,
        ProjectModel model,
        IReadOnlyCollection<string> suppliedFields,
        IReadOnlyCollection<string> queryInputs,
        IReadOnlyList<string> routeParameters,
        Record screen) =>
        parsed.Select(variant => new ScreenSlotLookup.SlotVariant(
            variant.Value,
            variant.Label,
            variant.CommandModule,
            variant.CommandMethod,
            variant.Sections,
            ScreenSlotLookup.CommandInputsOf(ScreenSlotLookup.CommandRecordOf(variant.Command, model), new ScreenSlotLookup.CommandInputSources(routeParameters, suppliedFields, queryInputs, ScreenSlotLookup.SessionHeldOf(screen, model), []), screen.Id, variant.Command, "variants")))
        .ToList();

    /// <summary>Every field the route supplies: each section field with the collection lines field, in slot order without repeats.</summary>
    /// <param name="sectionFields">Every section field of the screen, in slot order.</param>
    /// <param name="lines">The slot collection input field, or null when the screen edits none.</param>
    /// <returns>The field names.</returns>
    static List<string> SuppliedFieldsOf(IReadOnlyList<string> sectionFields, ScreenSlotLookup.SlotLines? lines)
    {
        var fields = new List<string>(sectionFields);

        if (lines?.Field is { Length: > 0 } field && !fields.Contains(field, StringComparer.Ordinal))
        {
            fields.Add(field);
        }

        return fields;
    }

    /// <summary>Every section field of the screen: the base sections then each variant's sections, in slot order without repeats.</summary>
    /// <param name="sections">The base sections.</param>
    /// <param name="variants">The parsed variants.</param>
    /// <returns>The field names.</returns>
    static List<string> SectionFieldsOf(
        IReadOnlyList<ScreenSlotLookup.SlotSection> sections,
        IReadOnlyList<ParsedVariant> variants)
    {
        var fields = new List<string>();

        foreach (var section in sections)
        {
            AddFields(fields, section.Fields);
        }

        foreach (var variant in variants)
        {
            foreach (var section in variant.Sections)
            {
                AddFields(fields, section.Fields);
            }
        }

        return fields;
    }

    /// <summary>Records the field names a section reads that no earlier section read.</summary>
    /// <param name="fields">The field names read so far.</param>
    /// <param name="listed">The section field names.</param>
    static void AddFields(List<string> fields, IReadOnlyList<string> listed)
    {
        foreach (var field in listed)
        {
            if (!fields.Contains(field, StringComparer.Ordinal))
            {
                fields.Add(field);
            }
        }
    }

    /// <summary>Every input name the form commands accept: the base command with each variant command, in input order without repeats.</summary>
    /// <param name="commands">The command use case records, null where the slot names none the model holds.</param>
    /// <returns>The input names.</returns>
    static List<string> CommandInputNamesOf(IEnumerable<Record?> commands)
    {
        var names = new List<string>();

        foreach (var command in commands)
        {
            foreach (var name in ScreenSlotLookup.CommandInputNamesOf(command))
            {
                if (!names.Contains(name, StringComparer.Ordinal))
                {
                    names.Add(name);
                }
            }
        }

        return names;
    }

    /// <summary>The form fields whose choices come from an offered query: each sections and variant field naming options, in slot order without repeats.</summary>
    /// <param name="slots">The slots object holding the sections and variants arrays.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="screen">The screen record holding the slots, for the failure message.</param>
    /// <param name="routeParameters">The screen route address parameters.</param>
    /// <param name="loadedFields">The top-level output fields of the loaded record.</param>
    /// <param name="formFields">Every section field of the screen, in slot order.</param>
    /// <param name="commandInputNames">Every input name the form commands accept.</param>
    /// <returns>The choices in slot order.</returns>
    static List<ScreenSlotLookup.SlotFieldChoice> ChoicesOf(
        JsonElement slots,
        ProjectModel model,
        Record screen,
        IReadOnlyList<string> routeParameters,
        IReadOnlyList<string> loadedFields,
        IReadOnlyList<string> formFields,
        IReadOnlyList<string> commandInputNames)
    {
        var choices = new List<ScreenSlotLookup.SlotFieldChoice>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (field, options) in FieldLookupsOf(slots))
        {
            if (options.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(options, "query") is not { Length: > 0 } query
                || ScreenSlotLookup.TextOf(options, "value") is not { Length: > 0 } value
                || ScreenSlotLookup.TextOf(options, "label") is not { Length: > 0 } label
                || !seen.Add(field))
            {
                continue;
            }

            choices.Add(ResolveChoice(screen, model, field, null, query, ScreenSlotLookup.TextOf(options, "list"), value, label, options, routeParameters, loadedFields, formFields, commandInputNames));
        }

        return choices;
    }

    /// <summary>The form fields an offered query proposes: each sections and variant field naming suggestedBy, in slot order without repeats.</summary>
    /// <param name="slots">The slots object holding the sections and variants arrays.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="screen">The screen record holding the slots, for the failure message.</param>
    /// <param name="routeParameters">The screen route address parameters.</param>
    /// <param name="loadedFields">The top-level output fields of the loaded record.</param>
    /// <param name="formFields">Every section field of the screen, in slot order.</param>
    /// <param name="commandInputNames">Every input name the form commands accept.</param>
    /// <returns>The proposals in slot order.</returns>
    static List<ScreenSlotLookup.SlotFieldProposal> ProposalsOf(
        JsonElement slots,
        ProjectModel model,
        Record screen,
        IReadOnlyList<string> routeParameters,
        IReadOnlyList<string> loadedFields,
        IReadOnlyList<string> formFields,
        IReadOnlyList<string> commandInputNames)
    {
        var proposals = new List<ScreenSlotLookup.SlotFieldProposal>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (field, suggestion) in FieldSuggestionsOf(slots))
        {
            if (suggestion.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(suggestion, "query") is not { Length: > 0 } query
                || ScreenSlotLookup.TextOf(suggestion, "field") is not { Length: > 0 } proposalField
                || !seen.Add(field))
            {
                continue;
            }

            var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model)
                ?? throw new InvalidOperationException(
                    $"Screen '{screen.Id}' names query '{query}' in 'suggestedBy' of field '{field}', which resolves to no use case.");

            var (queryModule, queryOptions, _, _, _, _, _) = ScreenSlotLookup.QueryNamesOf(query, queryRecord);

            if (queryModule.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' names query '{query}' in 'suggestedBy' of field '{field}', which names no query module.");
            }

            proposals.Add(new ScreenSlotLookup.SlotFieldProposal(
                field,
                query,
                proposalField,
                queryModule,
                queryOptions,
                LookupInputsOf(screen, model, query, queryRecord, routeParameters, loadedFields, formFields, commandInputNames, ScreenSlotLookup.InputMapOf(suggestion))));
        }

        return proposals;
    }

    /// <summary>The form line columns whose choices come from an offered query: each lines column naming options, in slot order.</summary>
    /// <param name="slots">The slots object holding the lines array.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="screen">The screen record holding the slots, for the failure message.</param>
    /// <param name="routeParameters">The screen route address parameters.</param>
    /// <param name="loadedFields">The top-level output fields of the loaded record.</param>
    /// <param name="formFields">Every section field of the screen, in slot order.</param>
    /// <param name="commandInputNames">Every input name the form commands accept.</param>
    /// <returns>The line choices in slot order.</returns>
    static List<ScreenSlotLookup.SlotLineChoice> LineChoicesOf(
        JsonElement slots,
        ProjectModel model,
        Record screen,
        IReadOnlyList<string> routeParameters,
        IReadOnlyList<string> loadedFields,
        IReadOnlyList<string> formFields,
        IReadOnlyList<string> commandInputNames)
    {
        var choices = new List<ScreenSlotLookup.SlotLineChoice>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("lines", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return choices;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(entry, RecordFields.Field) is not { Length: > 0 } linesField
                || !entry.TryGetProperty("columns", out var columns)
                || columns.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var column in columns.EnumerateArray())
            {
                if (column.ValueKind != JsonValueKind.Object
                    || ScreenSlotLookup.TextOf(column, RecordFields.Field) is not { Length: > 0 } columnField
                    || !column.TryGetProperty("options", out var options)
                    || options.ValueKind != JsonValueKind.Object
                    || ScreenSlotLookup.TextOf(options, "query") is not { Length: > 0 } query
                    || ScreenSlotLookup.TextOf(options, "value") is not { Length: > 0 } value
                    || ScreenSlotLookup.TextOf(options, "label") is not { Length: > 0 } label)
                {
                    continue;
                }

                var resolved = ResolveChoice(screen, model, columnField, linesField, query, ScreenSlotLookup.TextOf(options, "list"), value, label, options, routeParameters, loadedFields, formFields, commandInputNames);
                choices.Add(new ScreenSlotLookup.SlotLineChoice(
                    linesField,
                    resolved.Field,
                    resolved.Query,
                    resolved.List,
                    resolved.Value,
                    resolved.Label,
                    resolved.QueryModule,
                    resolved.QueryOptions,
                    resolved.RowMapper,
                    resolved.Items,
                    resolved.Inputs));
            }
        }

        return choices;
    }

    /// <summary>Resolves one choice lookup against the built model: the module helper, row mapper and items with the query inputs.</summary>
    /// <param name="screen">The screen record holding the slots, for the failure message.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="field">The field the choice fills.</param>
    /// <param name="linesField">The collection field holding the lines, or null for a section field.</param>
    /// <param name="query">The offered query listing the choices.</param>
    /// <param name="list">The named list output, or null for the only list output.</param>
    /// <param name="value">The row field the command receives.</param>
    /// <param name="label">The row field the reader reads.</param>
    /// <param name="options">The options entry holding the optional inputs map.</param>
    /// <param name="routeParameters">The screen route address parameters.</param>
    /// <param name="loadedFields">The top-level output fields of the loaded record.</param>
    /// <param name="formFields">Every section field of the screen, in slot order.</param>
    /// <param name="commandInputNames">Every input name the form commands accept.</param>
    /// <returns>The resolved choice.</returns>
    static ScreenSlotLookup.SlotFieldChoice ResolveChoice(
        Record screen,
        ProjectModel model,
        string field,
        string? linesField,
        string query,
        string? list,
        string value,
        string label,
        JsonElement options,
        IReadOnlyList<string> routeParameters,
        IReadOnlyList<string> loadedFields,
        IReadOnlyList<string> formFields,
        IReadOnlyList<string> commandInputNames)
    {
        var queryRecord = ScreenSlotLookup.QueryRecordOf(query, model)
            ?? throw new InvalidOperationException(
                $"Screen '{screen.Id}' names query '{query}' in 'options' of field '{field}', which resolves to no use case.");

        var (queryModule, queryOptions, _, _, _, _, _) = ScreenSlotLookup.QueryNamesOf(query, queryRecord);

        if (queryModule.Length == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' names query '{query}' in 'options' of field '{field}', which names no query module.");
        }

        var (items, mapper) = ScreenSlotLookup.ChoiceNamesOf(queryRecord, list);

        if (items.Length == 0 || mapper.Length == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' names query '{query}' in 'options' of field '{field}', which outputs no matching list.");
        }

        return new ScreenSlotLookup.SlotFieldChoice(
            field,
            query,
            list,
            value,
            label,
            queryModule,
            queryOptions,
            mapper,
            items,
            LookupInputsOf(screen, model, query, queryRecord, routeParameters, loadedFields, formFields, commandInputNames, ScreenSlotLookup.InputMapOf(options)));
    }

    /// <summary>The caller inputs one lookup query reads: each caller input the page fills from the route, the loaded record or the form, with a mapped input reading its mapped field from the same sources.</summary>
    /// <param name="screen">The screen record holding the slots, for the failure message.</param>
    /// <param name="model">The built project model holding the entry point whose session supplies each input identifying a record it holds.</param>
    /// <param name="query">The lookup query use case id, for the failure message.</param>
    /// <param name="queryRecord">The lookup query use case record.</param>
    /// <param name="routeParameters">The screen route address parameters.</param>
    /// <param name="loadedFields">The top-level output fields of the loaded record.</param>
    /// <param name="formFields">Every section field of the screen, in slot order.</param>
    /// <param name="commandInputNames">Every input name the form commands accept.</param>
    /// <param name="inputMap">The entry input map, by input name, or null when the entry maps none.</param>
    /// <returns>The lookup inputs in input order, omitting each optional input nothing supplies.</returns>
    static List<ScreenSlotLookup.SlotLookupInput> LookupInputsOf(
        Record screen,
        ProjectModel model,
        string query,
        Record? queryRecord,
        IReadOnlyList<string> routeParameters,
        IReadOnlyList<string> loadedFields,
        IReadOnlyList<string> formFields,
        IReadOnlyList<string> commandInputNames,
        IReadOnlyDictionary<string, string>? inputMap = null)
    {
        var inputs = new List<ScreenSlotLookup.SlotLookupInput>();

        if (queryRecord?.Raw.ValueKind != JsonValueKind.Object
            || !queryRecord.Raw.TryGetProperty(RecordFields.Inputs, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return inputs;
        }

        var combinedForm = new HashSet<string>(formFields, StringComparer.Ordinal);
        var sessionInputs = ScreenSlotLookup.SessionInputsOf(queryRecord, ScreenSlotLookup.SessionHeldOf(screen, model));

        foreach (var name in commandInputNames)
        {
            combinedForm.Add(name);
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(entry, RecordFields.Name) is not { Length: > 0 } name
                || !string.Equals(ScreenSlotLookup.TextOf(entry, "origin"), "caller", StringComparison.Ordinal))
            {
                continue;
            }

            var required = true;

            if (entry.TryGetProperty("required", out var flag) && flag.ValueKind == JsonValueKind.False)
            {
                required = false;
            }

            if (ScreenSlotLookup.BesideSourceOf(name, inputMap, routeParameters, loadedFields, combinedForm, sessionInputs) is { } source)
            {
                if (source.Source == "session")
                {
                    continue;
                }

                inputs.Add(new ScreenSlotLookup.SlotLookupInput(name, source.Source, source.Reference));
                continue;
            }

            if (!required)
            {
                continue;
            }

            throw new InvalidOperationException(
                $"Screen '{screen.Id}' names query '{query}' with input '{name}' that no route parameter, no loaded record field and no form field supplies.");
        }

        return inputs;
    }

    /// <summary>The field lookups of the sections and variant sections: each field entry naming an options object, in slot order.</summary>
    /// <param name="slots">The slots object holding the sections and variants arrays.</param>
    /// <returns>Each field name with its options object.</returns>
    static List<(string Field, JsonElement Options)> FieldLookupsOf(JsonElement slots)
    {
        var lookups = new List<(string Field, JsonElement Options)>();

        if (slots.ValueKind != JsonValueKind.Object)
        {
            return lookups;
        }

        if (slots.TryGetProperty("sections", out var sections) && sections.ValueKind == JsonValueKind.Array)
        {
            foreach (var group in sections.EnumerateArray())
            {
                CollectFieldLookups(group, lookups);
            }
        }

        if (slots.TryGetProperty(RecordFields.Variants, out var variants) && variants.ValueKind == JsonValueKind.Array)
        {
            foreach (var variant in variants.EnumerateArray())
            {
                if (variant.ValueKind != JsonValueKind.Object
                    || !variant.TryGetProperty("sections", out var variantSections)
                    || variantSections.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var group in variantSections.EnumerateArray())
                {
                    CollectFieldLookups(group, lookups);
                }
            }
        }

        return lookups;
    }

    /// <summary>The field suggestions of the sections and variant sections: each field entry naming a suggestedBy object, in slot order.</summary>
    /// <param name="slots">The slots object holding the sections and variants arrays.</param>
    /// <returns>Each field name with its suggestion object.</returns>
    static List<(string Field, JsonElement Suggestion)> FieldSuggestionsOf(JsonElement slots)
    {
        var suggestions = new List<(string Field, JsonElement Suggestion)>();

        if (slots.ValueKind != JsonValueKind.Object)
        {
            return suggestions;
        }

        if (slots.TryGetProperty("sections", out var sections) && sections.ValueKind == JsonValueKind.Array)
        {
            foreach (var group in sections.EnumerateArray())
            {
                CollectFieldSuggestions(group, suggestions);
            }
        }

        if (slots.TryGetProperty(RecordFields.Variants, out var variants) && variants.ValueKind == JsonValueKind.Array)
        {
            foreach (var variant in variants.EnumerateArray())
            {
                if (variant.ValueKind != JsonValueKind.Object
                    || !variant.TryGetProperty("sections", out var variantSections)
                    || variantSections.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var group in variantSections.EnumerateArray())
                {
                    CollectFieldSuggestions(group, suggestions);
                }
            }
        }

        return suggestions;
    }

    /// <summary>Collects the options lookups of one field group: each object field entry naming an options object.</summary>
    /// <param name="group">The field group entry whose fields are read.</param>
    /// <param name="lookups">The lookups found so far, appended in place.</param>
    static void CollectFieldLookups(JsonElement group, List<(string Field, JsonElement Options)> lookups)
    {
        if (group.ValueKind != JsonValueKind.Object
            || !group.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var field in fields.EnumerateArray())
        {
            if (field.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(field, RecordFields.Field) is not { Length: > 0 } name
                || !field.TryGetProperty("options", out var options)
                || options.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            lookups.Add((name, options));
        }
    }

    /// <summary>Collects the suggestions of one field group: each object field entry naming a suggestedBy object.</summary>
    /// <param name="group">The field group entry whose fields are read.</param>
    /// <param name="suggestions">The suggestions found so far, appended in place.</param>
    static void CollectFieldSuggestions(JsonElement group, List<(string Field, JsonElement Suggestion)> suggestions)
    {
        if (group.ValueKind != JsonValueKind.Object
            || !group.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var field in fields.EnumerateArray())
        {
            if (field.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(field, RecordFields.Field) is not { Length: > 0 } name
                || !field.TryGetProperty("suggestedBy", out var suggestion)
                || suggestion.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            suggestions.Add((name, suggestion));
        }
    }

    /// <summary>The route the form cancel returns to.</summary>
    /// <param name="slots">The slots object holding the cancel target screen.</param>
    /// <param name="model">The built project model holding the screen records.</param>
    /// <param name="screen">The screen record holding the cancel target, for the failure message.</param>
    /// <returns>The cancel route.</returns>
    static string CancelHrefOf(JsonElement slots, ProjectModel model, Record screen)
    {
        if (ScreenSlotLookup.TextOf(slots, "cancelTo") is { Length: > 0 } target)
        {
            if (model.ById.TryGetValue(target, out var record)
                && record.Field(RecordFields.Route) is { Length: > 0 } route)
            {
                return route;
            }

            throw new InvalidOperationException(
                $"Screen '{screen.Id}' names target '{target}' in slot 'cancelTo', which resolves to no routed screen.");
        }

        throw new InvalidOperationException(
            $"Screen '{screen.Id}' fills FormPage without a cancel target in its slots.");
    }
}
