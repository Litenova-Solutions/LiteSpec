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
    IReadOnlyList<string> LoadedFields)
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
            ScreenSlotLookup.LoadedFieldsOf(loadRecord));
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
