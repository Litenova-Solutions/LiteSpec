using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The slot lookups every page type route renderer shares: the screen-wide values, the
///     value records several page types read, and the query, address and column derivations
///     one slot object reads. Each page type keeps its own slot record with its own
///     <c>From</c>; no lookup lives in two files.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class ScreenSlotLookup
{
    /// <summary>One list column of a generated route: the output field, how the table draws it, and its label.</summary>
    /// <param name="Field">The query output field the column shows.</param>
    /// <param name="As">How the table draws the value: text, money, date, stateBadge, link or cell.</param>
    /// <param name="Label">The literal label, or null to read it from the dictionary.</param>
    public sealed record SlotColumn(string Field, string As, string? Label);

    /// <summary>One output field of a generated field group: the field name with how the page renders it.</summary>
    /// <param name="Field">The query output field the group shows.</param>
    /// <param name="As">How the page renders the value: text, money, date, stateBadge, link or cell, or null for the inferred shape.</param>
    public sealed record SlotField(string Field, string? As);

    /// <summary>Whether one as value names a product cell component.</summary>
    /// <param name="asValue">The slot as value, or null.</param>
    /// <returns>True for a cell value naming a component.</returns>
    internal static bool IsCell(string? asValue) =>
        asValue is { Length: > 0 } named && named.StartsWith("cell:", StringComparison.Ordinal);

    /// <summary>The component name of one cell as value, without the cell prefix.</summary>
    /// <param name="asValue">The slot as value naming a product cell component.</param>
    /// <returns>The component name.</returns>
    internal static string CellName(string asValue) => asValue.Substring("cell:".Length);

    /// <summary>The as value of one slot field entry, or null when the entry states none.</summary>
    /// <param name="entry">The slot column or field group entry.</param>
    /// <returns>The named render kind, or null.</returns>
    internal static string? AsOf(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty("as", out var asValue)
        && asValue.ValueKind == JsonValueKind.String
        && asValue.GetString() is { Length: > 0 } named
            ? named
            : null;

    /// <summary>One list filter of a generated route: a plain select filter, or a date range over two values.</summary>
    /// <param name="Key">The filter value key.</param>
    /// <param name="ToKey">The range end key, or null for a plain filter.</param>
    public sealed record SlotFilter(string Key, string? ToKey);

    /// <summary>One named saved view of a list route: the dictionary key of the view.</summary>
    /// <param name="Key">The camelCase view name, which the dictionary keys carry.</param>
    public sealed record SlotView(string Key);

    /// <summary>One metric tile of a home route: the query that answers it and the field it shows.</summary>
    /// <param name="QueryModule">The module the query lives in.</param>
    /// <param name="QueryOptions">The query options helper name.</param>
    /// <param name="Field">The query output field the tile shows, or a list output whose item count the tile shows.</param>
    /// <param name="Label">The literal label, or null to read it from the dictionary.</param>
    /// <param name="Money">Whether the query declares the field as money, which the tile draws as an amount.</param>
    /// <param name="IsCount">True when the field names a list output, so the tile shows the number of items.</param>
    /// <param name="Inputs">The caller inputs of the metric query, each supplied by an address parameter or a loaded record field.</param>
    public sealed record SlotMetric(
        string QueryModule,
        string QueryOptions,
        string Field,
        string? Label,
        bool Money,
        bool IsCount = false,
        IReadOnlyList<SlotCommandInput>? Inputs = null);

    /// <summary>One titled work list of a home route, with the list names the list route reads.</summary>
    /// <param name="Key">The kebab-case title, which the dictionary keys carry.</param>
    /// <param name="QueryModule">The module the query lives in.</param>
    /// <param name="QueryOptions">The query options helper name.</param>
    /// <param name="RowType">The row type the list draws.</param>
    /// <param name="Mapper">The helper that maps the query items to rows.</param>
    /// <param name="Items">The PascalCase collection field of the query result.</param>
    /// <param name="Columns">The columns in slot order.</param>
    /// <param name="RowHref">The row address expression.</param>
    /// <param name="RowKey">The stable row key field.</param>
    public sealed record SlotWorkList(
        string Key,
        string QueryModule,
        string QueryOptions,
        string RowType,
        string Mapper,
        string Items,
        IReadOnlyList<SlotColumn> Columns,
        string RowHref,
        string RowKey);

    /// <summary>One series of a chart: the output field it draws and its label.</summary>
    /// <param name="Field">The query output field the series draws.</param>
    /// <param name="Label">The literal label, or null to read it from the dictionary.</param>
    /// <param name="Money">Whether the query declares the field as money, which the chart plots by its amount.</param>
    public sealed record SlotChartSeries(string Field, string? Label, bool Money);

    /// <summary>One chart of a route: the query that answers its rows, the category field, and the series.</summary>
    /// <param name="QueryModule">The module the query lives in.</param>
    /// <param name="QueryOptions">The query options helper name.</param>
    /// <param name="Items">The PascalCase collection field of the query result.</param>
    /// <param name="Category">The first query output field no series draws, which labels each point.</param>
    /// <param name="Series">The series in slot order.</param>
    public sealed record SlotChart(
        string QueryModule,
        string QueryOptions,
        string Items,
        string Category,
        IReadOnlyList<SlotChartSeries> Series);

    /// <summary>One onboarding step of a home route: the screen name and the route it opens.</summary>
    /// <param name="Key">The name part of the step screen id, which the dictionary keys carry.</param>
    /// <param name="Href">The step screen route, or # when the step names no routed screen.</param>
    public sealed record SlotOnboardingStep(string Key, string Href);

    /// <summary>One titled field group of a form route.</summary>
    /// <param name="Title">The group title.</param>
    /// <param name="Fields">The command input fields in slot order.</param>
    public sealed record SlotSection(string Title, IReadOnlyList<string> Fields);

    /// <summary>One collection field a form route edits as lines.</summary>
    /// <param name="Field">The command input field holding the lines.</param>
    /// <param name="Columns">The line columns in slot order.</param>
    public sealed record SlotLines(string Field, IReadOnlyList<SlotColumn> Columns);

    /// <summary>One caller input of a form lookup query: the input name with the expression the route passes.</summary>
    /// <param name="Name">The query input name.</param>
    /// <param name="Source">Where the route reads the value: route, loaded or form.</param>
    /// <param name="Reference">The route parameter, loaded field or form field naming the value.</param>
    public sealed record SlotLookupInput(string Name, string Source, string Reference);

    /// <summary>One form field whose choices come from an offered query: the rows' label with the value the command receives.</summary>
    /// <param name="Field">The command input field the choice fills.</param>
    /// <param name="Query">The offered query use case id listing the choices.</param>
    /// <param name="List">The list output holding the choice rows, or null for the only list output.</param>
    /// <param name="Value">The row field the command receives.</param>
    /// <param name="Label">The row field the reader reads.</param>
    /// <param name="QueryModule">The module the query lives in.</param>
    /// <param name="QueryOptions">The query options helper name.</param>
    /// <param name="RowMapper">The module row mapper reading the choice rows.</param>
    /// <param name="Items">The PascalCase collection field holding the choice rows.</param>
    /// <param name="Inputs">The query inputs with their value source, in input order.</param>
    public sealed record SlotFieldChoice(
        string Field,
        string Query,
        string? List,
        string Value,
        string Label,
        string QueryModule,
        string QueryOptions,
        string RowMapper,
        string Items,
        IReadOnlyList<SlotLookupInput> Inputs);

    /// <summary>One form field an offered query proposes: the proposal output field filling the field until the reader edits it.</summary>
    /// <param name="Field">The command input field the proposal fills.</param>
    /// <param name="Query">The offered query use case id proposing the value.</param>
    /// <param name="ProposalField">The query output field holding the proposal.</param>
    /// <param name="QueryModule">The module the query lives in.</param>
    /// <param name="QueryOptions">The query options helper name.</param>
    /// <param name="Inputs">The query inputs with their value source, in input order.</param>
    public sealed record SlotFieldProposal(
        string Field,
        string Query,
        string ProposalField,
        string QueryModule,
        string QueryOptions,
        IReadOnlyList<SlotLookupInput> Inputs);

    /// <summary>One form line column whose choices come from an offered query, rendered as the same select per row.</summary>
    /// <param name="LinesField">The collection field holding the lines.</param>
    /// <param name="Column">The item input field the choice fills.</param>
    /// <param name="Query">The offered query use case id listing the choices.</param>
    /// <param name="List">The list output holding the choice rows, or null for the only list output.</param>
    /// <param name="Value">The row field the command receives.</param>
    /// <param name="Label">The row field the reader reads.</param>
    /// <param name="QueryModule">The module the query lives in.</param>
    /// <param name="QueryOptions">The query options helper name.</param>
    /// <param name="RowMapper">The module row mapper reading the choice rows.</param>
    /// <param name="Items">The PascalCase collection field holding the choice rows.</param>
    /// <param name="Inputs">The query inputs with their value source, in input order.</param>
    public sealed record SlotLineChoice(
        string LinesField,
        string Column,
        string Query,
        string? List,
        string Value,
        string Label,
        string QueryModule,
        string QueryOptions,
        string RowMapper,
        string Items,
        IReadOnlyList<SlotLookupInput> Inputs);

    /// <summary>One named alternative of a form route, running its own command over its own sections.</summary>
    /// <param name="Value">The camelCase command name, which the variant control carries.</param>
    /// <param name="Label">The literal variant label.</param>
    /// <param name="CommandModule">The module the command lives in.</param>
    /// <param name="CommandMethod">The command helper name.</param>
    /// <param name="Sections">The field groups the variant shows.</param>
    /// <param name="CommandInputs">The caller inputs of the variant command.</param>
    public sealed record SlotVariant(
        string Value,
        string Label,
        string CommandModule,
        string CommandMethod,
        IReadOnlyList<SlotSection> Sections,
        IReadOnlyList<SlotCommandInput> CommandInputs);

    /// <summary>One caller input of a command a generated route runs: its name, whether the route creates its idempotency key value, and the address parameter supplying it.</summary>
    /// <param name="Name">The command input name.</param>
    /// <param name="Mint">True for an input named in the use case idempotency key that no route parameter, field, screen query input, session-held record or loaded record field supplies.</param>
    /// <param name="PageParam">The address parameter supplying the input, or null when the caller types it or the route creates it.</param>
    /// <param name="LoadedField">The field of the loaded record supplying the input, or null when another source supplies it.</param>
    public sealed record SlotCommandInput(string Name, bool Mint, string? PageParam = null, string? LoadedField = null);

    /// <summary>The idempotency key inputs of one command use case: every placeholder the key template names.</summary>
    /// <param name="command">The command use case record, or null when the slot names none the model holds.</param>
    /// <returns>The key input names, or empty when the command carries no key.</returns>
    internal static IReadOnlySet<string> IdempotencyKeysOf(Record? command)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);

        if (command?.Raw.ValueKind != JsonValueKind.Object
            || !command.Raw.TryGetProperty(RecordFields.Idempotency, out var idempotency)
            || idempotency.ValueKind != JsonValueKind.Object
            || !idempotency.TryGetProperty(RecordFields.Key, out var template)
            || template.ValueKind != JsonValueKind.String
            || template.GetString() is not { Length: > 0 } text)
        {
            return keys;
        }

        var rest = text;

        while (rest.Length > 0)
        {
            var open = rest.IndexOf('{');
            var close = open >= 0 ? rest.IndexOf('}', open + 1) : -1;

            if (open < 0 || close < 0)
            {
                break;
            }

            var name = rest.Substring(open + 1, close - open - 1).Trim();

            if (name.Length > 0)
            {
                keys.Add(name);
            }

            rest = rest.Substring(close + 1);
        }

        return keys;
    }

    /// <summary>The sources one generated route supplies a command's caller inputs from.</summary>
    /// <param name="RouteParameters">The screen route address parameters, which supply an input value.</param>
    /// <param name="Fields">Every field the person fills on the screen, which supplies an input value.</param>
    /// <param name="QueryInputs">The caller inputs of the query the screen reads, which the module helper supplies to the command as it does to the query.</param>
    /// <param name="SessionHeld">The records whose chosen identity the session of the screen's entry point holds, which the module helper supplies to each input identifying one.</param>
    /// <param name="LoadedFields">The top-level output fields of the record the screen loads, which supply the input of the same name.</param>
    public sealed record CommandInputSources(
        IReadOnlyList<string> RouteParameters,
        IReadOnlyCollection<string> Fields,
        IReadOnlyCollection<string> QueryInputs,
        IReadOnlyCollection<string> SessionHeld,
        IReadOnlyCollection<string> LoadedFields);

    /// <summary>The caller inputs of one command a generated route runs: each required caller input with its address parameter, its field, its created key value or its loaded record field, leaving to the module helper each input the screen query also takes or the session holds. An input named in the map reads its mapped field from the same sources in the same order.</summary>
    /// <param name="command">The command use case record, or null when the slot names none the model holds.</param>
    /// <param name="sources">The sources the route supplies the inputs from.</param>
    /// <param name="screenId">The screen record id, for the failure message.</param>
    /// <param name="commandId">The command use case id the slot runs, for the failure message.</param>
    /// <param name="region">The slots region the command fills, for the failure message.</param>
    /// <param name="inputMap">The entry input map, by input name, or null when the entry maps none.</param>
    /// <returns>The caller inputs in input order, omitting each optional input nothing supplies.</returns>
    internal static List<SlotCommandInput> CommandInputsOf(
        Record? command,
        CommandInputSources sources,
        string screenId,
        string commandId,
        string region,
        IReadOnlyDictionary<string, string>? inputMap = null)
    {
        var inputs = new List<SlotCommandInput>();

        if (command?.Raw.ValueKind != JsonValueKind.Object
            || !command.Raw.TryGetProperty(RecordFields.Inputs, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return inputs;
        }

        var keys = IdempotencyKeysOf(command);

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || TextOf(entry, RecordFields.Name) is not { Length: > 0 } name
                || !string.Equals(TextOf(entry, "origin"), "caller", StringComparison.Ordinal))
            {
                continue;
            }

            var required = true;

            if (entry.TryGetProperty("required", out var flag))
            {
                if (flag.ValueKind == JsonValueKind.False)
                {
                    required = false;
                }
            }

            var effective = MappedFieldOf(name, inputMap);

            if (SuppliedParamOf(effective, sources.RouteParameters) is { } supplier)
            {
                inputs.Add(new SlotCommandInput(name, false, supplier));
                continue;
            }

            if (sources.Fields.Contains(effective, StringComparer.Ordinal))
            {
                inputs.Add(new SlotCommandInput(name, false, null));
                continue;
            }

            if (sources.QueryInputs.Contains(effective, StringComparer.Ordinal))
            {
                continue;
            }

            if (TextOf(entry, RecordFields.Identifies) is { } identifies && sources.SessionHeld.Contains(identifies, StringComparer.Ordinal))
            {
                continue;
            }

            if (sources.LoadedFields.Contains(effective, StringComparer.Ordinal))
            {
                inputs.Add(new SlotCommandInput(name, false, null, effective));
                continue;
            }

            if (keys.Contains(name, StringComparer.Ordinal))
            {
                inputs.Add(new SlotCommandInput(name, true, null));
                continue;
            }

            if (!required)
            {
                continue;
            }

            throw new InvalidOperationException(
                $"Screen '{screenId}' runs command '{commandId}' in '{region}' with input '{name}' that no route parameter, no field, no screen query input, no session-held record and no loaded record field supplies.");
        }

        return inputs;
    }

    /// <summary>One command a generated route runs in place with picked files: the file input the reader picks with the media types it accepts, and the other caller inputs the page fills.</summary>
    /// <param name="FileInput">The required caller input the reader picks, of type file or a list whose items are of type file, which no address parameter, field or loaded record field supplies.</param>
    /// <param name="Accept">The comma-joined content types the picked files accept, or null when the input states none.</param>
    /// <param name="Inputs">The other caller inputs in input order, each supplied by an address parameter, a loaded record field or a created key value, leaving to the module helper each input the screen query also takes or the session holds.</param>
    /// <param name="IsList">True when the picked input is a list of files the reader picks several of; false for one picked file.</param>
    internal sealed record InPlaceFileCommand(string FileInput, string? Accept, IReadOnlyList<SlotCommandInput> Inputs, bool IsList = false);

    /// <summary>Whether one command runs in place with picked files: exactly one required caller input has type file or is a list whose items have type file, and every other caller input fills from the address, a form field, the screen query, the session, a loaded record field or a created key value, as <see cref="CommandInputsOf" /> fills them. Each input whose origin is not caller is filled by the server, so it never blocks running in place.</summary>
    /// <param name="command">The command use case record, or null when the slot names none the model holds.</param>
    /// <param name="sources">The sources the route supplies the inputs from.</param>
    /// <returns>The file input with the other supplied inputs, or null when the command takes no file input, takes two file inputs, or leaves a required input no source supplies.</returns>
    internal static InPlaceFileCommand? InPlaceFileCommandOf(Record? command, CommandInputSources sources)
    {
        if (command?.Raw.ValueKind != JsonValueKind.Object
            || !command.Raw.TryGetProperty(RecordFields.Inputs, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var keys = IdempotencyKeysOf(command);
        var inputs = new List<SlotCommandInput>();
        string? file = null;
        JsonElement fileNode = default;
        var fileIsList = false;
        var files = 0;

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || TextOf(entry, RecordFields.Name) is not { Length: > 0 } name
                || !string.Equals(TextOf(entry, "origin"), "caller", StringComparison.Ordinal))
            {
                continue;
            }

            var required = true;

            if (entry.TryGetProperty("required", out var flag))
            {
                if (flag.ValueKind == JsonValueKind.False)
                {
                    required = false;
                }
            }

            if (required && string.Equals(TextOf(entry, RecordFields.Type), "file", StringComparison.Ordinal))
            {
                files++;
                file = name;
                fileNode = entry;
                fileIsList = false;
                continue;
            }

            if (required && FileListItemsOf(entry) is { } fileItems)
            {
                files++;
                file = name;
                fileNode = fileItems;
                fileIsList = true;
                continue;
            }

            if (SuppliedParamOf(name, sources.RouteParameters) is { } supplier)
            {
                inputs.Add(new SlotCommandInput(name, false, supplier));
                continue;
            }

            if (sources.Fields.Contains(name, StringComparer.Ordinal))
            {
                inputs.Add(new SlotCommandInput(name, false, null));
                continue;
            }

            if (sources.QueryInputs.Contains(name, StringComparer.Ordinal))
            {
                continue;
            }

            if (TextOf(entry, RecordFields.Identifies) is { } identifies && sources.SessionHeld.Contains(identifies, StringComparer.Ordinal))
            {
                continue;
            }

            if (sources.LoadedFields.Contains(name, StringComparer.Ordinal))
            {
                inputs.Add(new SlotCommandInput(name, false, null, name));
                continue;
            }

            if (keys.Contains(name, StringComparer.Ordinal))
            {
                inputs.Add(new SlotCommandInput(name, true, null));
                continue;
            }

            if (!required)
            {
                continue;
            }

            return null;
        }

        if (files != 1 || file is null)
        {
            return null;
        }

        return new InPlaceFileCommand(file, AcceptOf(fileNode), inputs, fileIsList);
    }

    /// <summary>The items node of one list input whose items are of type file, which the reader fills by picking several files, or null for any other input.</summary>
    /// <param name="entry">The command input entry.</param>
    /// <returns>The items node holding the accepted content types, or null.</returns>
    static JsonElement? FileListItemsOf(JsonElement entry)
    {
        if (!string.Equals(TextOf(entry, RecordFields.Type), "list", StringComparison.Ordinal)
            || !entry.TryGetProperty(RecordFields.Items, out var items)
            || items.ValueKind != JsonValueKind.Object
            || !string.Equals(TextOf(items, RecordFields.Type), "file", StringComparison.Ordinal))
        {
            return null;
        }

        return items;
    }

    /// <summary>The media types one file input accepts, comma-joined for the picker, or null when the input states none.</summary>
    /// <param name="entry">The file input entry, or the items node of a list of files.</param>
    /// <returns>The comma-joined content types, or null.</returns>
    static string? AcceptOf(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object
            || !entry.TryGetProperty("contentTypes", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var types = listed.EnumerateArray()
            .Where(candidate => candidate.ValueKind == JsonValueKind.String)
            .Select(candidate => candidate.GetString() ?? "")
            .Where(candidate => candidate.Length > 0)
            .ToList();

        return types.Count > 0 ? string.Join(",", types) : null;
    }

    /// <summary>One record command of a generated route: the use case id with the link target, the supplied inputs that run it in place, or the picked files that run it in place.</summary>
    /// <param name="Command">The command use case id the slot runs.</param>
    /// <param name="Key">The camelCase command name the dictionary keys carry.</param>
    /// <param name="Module">The module the command lives in.</param>
    /// <param name="Method">The command helper name.</param>
    /// <param name="Href">The link target route, or null when the route runs the command in place.</param>
    /// <param name="Inputs">The caller inputs of the command, each supplied by an address parameter.</param>
    /// <param name="FileInput">The required caller input the reader picks, of type file or a list whose items are of type file, or null when the command takes no picked files.</param>
    /// <param name="Accept">The comma-joined content types the picked files accept, or null when the command takes no picked files or the input states none.</param>
    /// <param name="IsList">True when the picked input is a list of files the reader picks several of; false for one picked file.</param>
    public sealed record SlotRecordCommand(
        string Command,
        string Key,
        string Module,
        string Method,
        string? Href,
        IReadOnlyList<SlotCommandInput> Inputs,
        string? FileInput = null,
        string? Accept = null,
        bool IsList = false);

    /// <summary>One named mode of a record route, with the commands the mode offers.</summary>
    /// <param name="Key">The mode name as authored, which the active mode matches.</param>
    /// <param name="Label">The literal mode label, or null to read it from the dictionary.</param>
    /// <param name="Commands">The commands the mode offers in slot order.</param>
    public sealed record SlotRecordMode(
        string Key,
        string? Label,
        IReadOnlyList<SlotRecordCommand> Commands);

    /// <summary>One named tab of a record route, with the field groups the tab shows.</summary>
    /// <param name="Key">The tab name as authored, which the address parameter matches.</param>
    /// <param name="Label">The literal tab label, or null to read it from the dictionary.</param>
    /// <param name="Sections">The field groups the tab shows.</param>
    public sealed record SlotRecordTab(
        string Key,
        string? Label,
        IReadOnlyList<SlotFieldGroup> Sections);

    /// <summary>One titled field group of a generated output region: the title with the output fields it shows.</summary>
    /// <param name="Title">The group title.</param>
    /// <param name="Fields">The output fields with how the page renders each.</param>
    public sealed record SlotFieldGroup(string Title, IReadOnlyList<SlotField> Fields);

    /// <summary>The screen name: the part of the screen id after the last dot, which the dictionary keys carry.</summary>
    /// <param name="id">The screen record id, such as screen/claimwick-app.expense-list.</param>
    /// <returns>The name part, such as expense-list.</returns>
    internal static string NameOf(string id) =>
        id.LastIndexOf('.') >= 0 ? id[(id.LastIndexOf('.') + 1)..] : id;

    /// <summary>The slots object of a screen record, or an empty object when the screen states none.</summary>
    /// <param name="screen">The screen record.</param>
    /// <returns>The slots object.</returns>
    internal static JsonElement SlotsOf(Record screen) =>
        screen.Raw.ValueKind == JsonValueKind.Object
        && screen.Raw.TryGetProperty(RecordFields.Slots, out var slots)
        && slots.ValueKind == JsonValueKind.Object
            ? slots
            : new JsonElement();

    /// <summary>The string a node holds under a key, or null.</summary>
    /// <param name="node">The slots object or slot entry.</param>
    /// <param name="key">The region name.</param>
    /// <returns>The string value, or null.</returns>
    internal static string? TextOf(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(key, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>The literal label a slot entry holds, or null to read it from the dictionary.</summary>
    /// <param name="node">The slot entry.</param>
    /// <returns>The label value, or null.</returns>
    internal static string? LabelOf(JsonElement node) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty("label", out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>The locale a generated route reads its dictionary in: the first language of the screen's entry point, or English.</summary>
    /// <param name="screen">The screen record.</param>
    /// <param name="model">The built project model holding the entry point records.</param>
    /// <returns>The locale folder name.</returns>
    internal static string LocaleOf(Record screen, ProjectModel model)
    {
        if (FrontendRecords.EntryPointOf(screen) is { } point
            && model.ById.TryGetValue(point, out var entry))
        {
            foreach (var language in entry.Strings(RecordFields.Languages))
            {
                return language;
            }
        }

        return "en";
    }

    /// <summary>The query use case record one slot id names, or null when the slot names none the model holds.</summary>
    /// <param name="query">The query use case id a slot names, or null when the slot names none.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <returns>The query use case record, or null.</returns>
    internal static Record? QueryRecordOf(string? query, ProjectModel model)
    {
        if (query is not null && model.ById.TryGetValue(query, out var useCase))
        {
            return useCase;
        }

        return null;
    }

    /// <summary>The output types of one query: each output field name with its declared type, the first declaration winning.</summary>
    /// <param name="query">The query use case record, or null when the slot names none the model holds.</param>
    /// <returns>The field types by field name.</returns>
    internal static Dictionary<string, string> OutputTypesOf(Record? query)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);

        if (query?.Raw.ValueKind == JsonValueKind.Object
            && query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            CollectOutputTypes(outputs, types);
        }

        return types;
    }

    /// <summary>The top-level output fields of one query: every named output entry that no list's items and no object's group fields hold, which the record a detail screen loads carries.</summary>
    /// <param name="query">The query use case record, or null when the slot names none the model holds.</param>
    /// <returns>The field names in declared order.</returns>
    internal static List<string> LoadedFieldsOf(Record? query)
    {
        var names = new List<string>();

        if (query?.Raw.ValueKind == JsonValueKind.Object
            && query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            CollectLoadedFields(outputs, names);
        }

        return names;
    }

    /// <summary>Collects the named entries of one output node, leaving out each list's items and each object's group fields.</summary>
    /// <param name="node">The output node to search.</param>
    /// <param name="names">The field names found so far.</param>
    static void CollectLoadedFields(JsonElement node, List<string> names)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (TextOf(node, RecordFields.Name) is { Length: > 0 } name && !names.Contains(name, StringComparer.Ordinal))
            {
                names.Add(name);
            }

            foreach (var property in node.EnumerateObject())
            {
                if (property.NameEquals(RecordFields.Items))
                {
                    continue;
                }

                if (property.NameEquals(RecordFields.Fields)
                    && string.Equals(TextOf(node, RecordFields.Type), "object", StringComparison.Ordinal))
                {
                    continue;
                }

                CollectLoadedFields(property.Value, names);
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in node.EnumerateArray())
            {
                CollectLoadedFields(item, names);
            }
        }
    }

    /// <summary>Whether one query declares an output field as money.</summary>
    /// <param name="query">The query use case record, or null when the slot names none the model holds.</param>
    /// <param name="field">The output field name.</param>
    /// <returns>True when the field's declared type is money.</returns>
    internal static bool IsMoneyOutput(Record? query, string field) =>
        OutputTypesOf(query).TryGetValue(field, out var type)
        && string.Equals(type, "money", StringComparison.Ordinal);

    /// <summary>Collects the output field types of a use case record node: every entry holding both a name and a type.</summary>
    /// <param name="node">The record node to search.</param>
    /// <param name="types">The field types by field name.</param>
    static void CollectOutputTypes(JsonElement node, Dictionary<string, string> types)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (TextOf(node, RecordFields.Name) is { Length: > 0 } name
                && TextOf(node, RecordFields.Type) is { Length: > 0 } type
                && !types.ContainsKey(name))
            {
                types[name] = type;
            }

            foreach (var property in node.EnumerateObject())
            {
                CollectOutputTypes(property.Value, types);
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in node.EnumerateArray())
            {
                CollectOutputTypes(entry, types);
            }
        }
    }

    /// <summary>One caller-set query input of a generated route: the input name with its declared type and the closed choices it offers.</summary>
    /// <param name="Name">The query input name.</param>
    /// <param name="Type">The declared input type, or null when the input declares none.</param>
    /// <param name="Choices">The closed choice values, or null when the input takes free text. A list of one choice field offers that field's choices.</param>
    public sealed record SlotQueryInput(string Name, string? Type, IReadOnlyList<string>? Choices);

    /// <summary>The query names one slot id reads: the module and options helper, the row helpers, the record helper, the aggregate and the items.</summary>
    /// <param name="query">The query use case id a slot names, or null when the slot names none.</param>
    /// <param name="record">The query use case record, or null when the slot names none the model holds.</param>
    /// <returns>The module and helper names with the aggregate and items the row helpers read.</returns>
    internal static (string Module, string Options, string RowType, string Mapper, string RecordMapper, string Aggregate, string Items) QueryNamesOf(
        string? query,
        Record? record)
    {
        var useCaseName = query is not null && Identifiers.TrySplit(query, out _, out _, out var named) ? Naming.Pascal(named) : "";
        var module = query is not null && Identifiers.TrySplit(query, out _, out var home, out _) && home is { Length: > 0 }
            ? home
            : "";
        var aggregate = AggregateOf(record);
        var items = ItemsOf(record, aggregate);

        return (
            module,
            Camel(useCaseName) + "QueryOptions",
            useCaseName + "Row",
            "to" + useCaseName + "Rows",
            "to" + useCaseName + "Record",
            aggregate,
            items);
    }

    /// <summary>The inputs of one use case that identify a record the session of the screen's entry point holds, which the module helper supplies from the session.</summary>
    /// <param name="useCase">The use case record whose inputs are read, or null when the slot names none the model holds.</param>
    /// <param name="sessionHeld">The records whose chosen identity the session holds.</param>
    /// <returns>The input names, empty when the session holds none of the identified records.</returns>
    internal static IReadOnlyList<string> SessionInputsOf(Record? useCase, IReadOnlyCollection<string> sessionHeld)
    {
        if (sessionHeld.Count == 0
            || useCase?.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Inputs, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return listed.EnumerateArray()
            .Where(entry => entry.ValueKind == JsonValueKind.Object
                && TextOf(entry, RecordFields.Identifies) is { } identifies
                && sessionHeld.Contains(identifies, StringComparer.Ordinal))
            .Select(entry => TextOf(entry, RecordFields.Name) ?? "")
            .Where(name => name.Length > 0)
            .ToList();
    }

    /// <summary>The records whose chosen identity the session of the screen's entry point holds, from the entry point's <c>session.holds</c>.</summary>
    /// <param name="screen">The screen record whose entry point is read.</param>
    /// <param name="model">The built project model holding the entry point record.</param>
    /// <returns>The held record ids, or an empty list when the session holds none.</returns>
    internal static IReadOnlyList<string> SessionHeldOf(Record screen, ProjectModel model)
    {
        if (FrontendRecords.EntryPointOf(screen) is not { } point
            || !model.ById.TryGetValue(point, out var entry)
            || entry.Raw.ValueKind != JsonValueKind.Object
            || !entry.Raw.TryGetProperty(RecordFields.Session, out var session)
            || session.ValueKind != JsonValueKind.Object
            || !session.TryGetProperty(RecordFields.Holds, out var holds)
            || holds.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return holds.EnumerateArray()
            .Where(held => held.ValueKind == JsonValueKind.String)
            .Select(held => held.GetString() ?? "")
            .Where(held => held.Length > 0)
            .ToList();
    }

    /// <summary>The declared type of each input the given commands take, the first command declaring a name winning.</summary>
    /// <param name="commands">The command use case records, null where a slot names none the model holds.</param>
    /// <returns>The input types by input name.</returns>
    internal static Dictionary<string, string> InputTypesOf(IEnumerable<Record?> commands)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var command in commands)
        {
            if (command?.Raw.ValueKind != JsonValueKind.Object
                || !command.Raw.TryGetProperty(RecordFields.Inputs, out var listed)
                || listed.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var entry in listed.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.Object
                    && TextOf(entry, RecordFields.Name) is { Length: > 0 } name
                    && TextOf(entry, RecordFields.Type) is { Length: > 0 } type)
                {
                    types.TryAdd(name, type);
                }
            }
        }

        return types;
    }

    /// <summary>The caller-set inputs of one query use case: every input with a caller origin, in input order, with the closed choices each offers.</summary>
    /// <param name="query">The query use case record, or null when the slot names none the model holds.</param>
    /// <returns>The caller inputs in input order.</returns>
    internal static List<SlotQueryInput> QueryInputsOf(Record? query)
    {
        var inputs = new List<SlotQueryInput>();

        if (query?.Raw.ValueKind != JsonValueKind.Object
            || !query.Raw.TryGetProperty(RecordFields.Inputs, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return inputs;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || TextOf(entry, RecordFields.Name) is not { Length: > 0 } name
                || !string.Equals(TextOf(entry, "origin"), "caller", StringComparison.Ordinal))
            {
                continue;
            }

            inputs.Add(new SlotQueryInput(name, TextOf(entry, RecordFields.Type), ChoicesOf(entry) ?? ListItemChoicesOf(entry)));
        }

        return inputs;
    }

    /// <summary>The closed choices one input field declares, or null when it declares none.</summary>
    /// <param name="field">The input field entry.</param>
    /// <returns>The distinct choice values in declared order, or null.</returns>
    static List<string>? ChoicesOf(JsonElement field)
    {
        if (!field.TryGetProperty(RecordFields.Choices, out var raw)
            || raw.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var values = new List<string>();

        foreach (var choice in raw.EnumerateArray())
        {
            if (choice.ValueKind == JsonValueKind.String
                && choice.GetString() is { Length: > 0 } value
                && !values.Contains(value, StringComparer.Ordinal))
            {
                values.Add(value);
            }
        }

        return values.Count > 0 ? values : null;
    }

    /// <summary>The choices of a list input whose items hold one choice field, which a filter offers one at a time, or null for any other input.</summary>
    /// <param name="input">The input entry.</param>
    /// <returns>The item field's choices, or null.</returns>
    static List<string>? ListItemChoicesOf(JsonElement input)
    {
        if (!string.Equals(TextOf(input, RecordFields.Type), "list", StringComparison.Ordinal)
            || !input.TryGetProperty("items", out var items)
            || items.ValueKind != JsonValueKind.Object
            || !items.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array
            || fields.GetArrayLength() != 1)
        {
            return null;
        }

        return ChoicesOf(fields[0]);
    }

    /// <summary>The command use case record one slot id names, or null when the slot names none the model holds.</summary>
    /// <param name="command">The command use case id a slot names, or null when the slot names none.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <returns>The command use case record, or null.</returns>
    internal static Record? CommandRecordOf(string? command, ProjectModel model)
    {
        if (command is not null && model.ById.TryGetValue(command, out var useCase))
        {
            return useCase;
        }

        return null;
    }

    /// <summary>The command names one slot id reads: the module and the command helper.</summary>
    /// <param name="command">The command use case id a slot names, or null when the slot names none.</param>
    /// <returns>The module and the command helper name.</returns>
    internal static (string Module, string Method) CommandOf(string? command)
    {
        if (command is null || !Identifiers.TrySplit(command, out _, out var home, out var name))
        {
            return ("", "");
        }

        return (
            home ?? "",
            Camel(Naming.Pascal(name)) + "Command");
    }

    /// <summary>The download names one export slot id reads: the module and the helper that saves the query answer as a file.</summary>
    /// <param name="query">The export query use case id a slot names, or null when the slot names none.</param>
    /// <returns>The module and the download helper name.</returns>
    internal static (string Module, string Method) DownloadOf(string? query)
    {
        if (query is null || !Identifiers.TrySplit(query, out _, out var home, out var name))
        {
            return ("", "");
        }

        return (
            home ?? "",
            Camel(Naming.Pascal(name)) + "Download");
    }

    /// <summary>The PascalCase aggregate the query reads first, which the row helper names carry, or the query module.</summary>
    /// <param name="query">The query use case record, or null when the slot names none.</param>
    /// <returns>The aggregate name in PascalCase.</returns>
    internal static string AggregateOf(Record? query)
    {
        if (query is not null)
        {
            foreach (var read in query.Ids(RecordFields.Reads))
            {
                if (Identifiers.TrySplit(read, out var prefix, out _, out var name)
                    && prefix == RecordTypes.Aggregate
                    && name.Length > 0)
                {
                    return Naming.Pascal(name);
                }
            }
        }

        return "Rows";
    }

    /// <summary>The PascalCase rows item the filter helpers carry: the collection wrapper field, or the aggregate plural.</summary>
    /// <param name="query">The query use case record, or null when the slot names none.</param>
    /// <param name="aggregate">The PascalCase aggregate name.</param>
    /// <returns>The item name in PascalCase.</returns>
    internal static string ItemsOf(Record? query, string aggregate)
    {
        if (query is not null
            && query.Raw.ValueKind == JsonValueKind.Object
            && query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            var wrapper = WrapperField(outputs);

            if (wrapper is { Length: > 0 })
            {
                return Naming.Pascal(wrapper);
            }
        }

        return Naming.PluralPascal(Naming.Kebab(aggregate));
    }

    /// <summary>The collection wrapper field: the first outputs field holding items with fields, read from its own name.</summary>
    /// <param name="outputs">The use case outputs node.</param>
    /// <returns>The wrapper field name, or null.</returns>
    internal static string? WrapperField(JsonElement outputs)
    {
        if (outputs.ValueKind == JsonValueKind.Object
            && outputs.TryGetProperty(RecordFields.Name, out var name)
            && name.ValueKind == JsonValueKind.String
            && name.GetString() is { Length: > 0 } field
            && outputs.TryGetProperty("items", out var items)
            && items.ValueKind == JsonValueKind.Object
            && items.TryGetProperty(RecordFields.Fields, out var fields)
            && fields.ValueKind == JsonValueKind.Array)
        {
            return field;
        }

        if (outputs.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in outputs.EnumerateObject())
            {
                var found = WrapperField(property.Value);

                if (found is not null)
                {
                    return found;
                }
            }
        }
        else if (outputs.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in outputs.EnumerateArray())
            {
                var found = WrapperField(entry);

                if (found is not null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    /// <summary>The category field of a chart query: the first output field that is neither the collection wrapper nor a series field.</summary>
    /// <param name="query">The chart query use case record, or null when the slot names none.</param>
    /// <param name="series">The series fields the chart draws.</param>
    /// <returns>The category field name, or id when no other output field qualifies.</returns>
    internal static string ChartCategoryOf(Record? query, IReadOnlyList<string> series)
    {
        if (query?.Raw.ValueKind == JsonValueKind.Object
            && query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            var wrapper = WrapperField(outputs);
            var uniques = new List<string>();
            var names = new List<string>();
            CollectOutputFields(outputs, uniques, names);

            foreach (var candidate in uniques.Concat(names))
            {
                if (!string.Equals(candidate, wrapper, StringComparison.Ordinal)
                    && !series.Contains(candidate, StringComparer.Ordinal))
                {
                    return candidate;
                }
            }
        }

        return "id";
    }

    /// <summary>The route of the screen the primary command opens: the first screen the screen leads to that offers it.</summary>
    /// <param name="screen">The screen record holding the leads-to screens.</param>
    /// <param name="slots">The slots object holding the primary command.</param>
    /// <param name="model">The built project model holding the screen records.</param>
    /// <returns>The route, or null when no screen the screen leads to offers the primary command.</returns>
    internal static string? PrimaryHrefOf(Record screen, JsonElement slots, ProjectModel model)
    {
        if (TextOf(slots, "primary") is not { } primary)
        {
            return null;
        }

        return CommandHrefOf(screen, primary, model);
    }

    /// <summary>The address of the command a group runs: the route of the first screen the screen leads to that offers the command.</summary>
    /// <param name="screen">The screen record holding the leads-to screens.</param>
    /// <param name="command">The command use case id the slot runs.</param>
    /// <param name="model">The built project model holding the screen records.</param>
    /// <returns>The route, or null when no screen the screen leads to offers the command.</returns>
    internal static string? CommandHrefOf(Record screen, string command, ProjectModel model)
    {
        foreach (var target in screen.Ids(RecordFields.LeadsTo))
        {
            if (model.ById.TryGetValue(target, out var record)
                && record.Ids(RecordFields.Offers).Contains(command, StringComparer.Ordinal)
                && record.Field(RecordFields.Route) is { Length: > 0 } route)
            {
                return route;
            }
        }

        return null;
    }

    /// <summary>The list filters of one slots array: a plain name reads as a select filter, a range as a date range.</summary>
    /// <param name="slots">The slots object.</param>
    /// <param name="key">The slots key holding the filter array.</param>
    /// <returns>The filters in slot order.</returns>
    internal static List<SlotFilter> FiltersOf(JsonElement slots, string key)
    {
        var filters = new List<SlotFilter>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty(key, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return filters;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } name)
            {
                filters.Add(new SlotFilter(name, null));
            }
            else if (entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty(RecordFields.Range, out var range)
                && range.ValueKind == JsonValueKind.Object
                && range.TryGetProperty(RecordFields.From, out var from)
                && from.ValueKind == JsonValueKind.String
                && from.GetString() is { Length: > 0 } fromName
                && range.TryGetProperty(RecordFields.To, out var to)
                && to.ValueKind == JsonValueKind.String
                && to.GetString() is { Length: > 0 } toName)
            {
                filters.Add(new SlotFilter(fromName, toName));
            }
        }

        return filters;
    }

    /// <summary>The columns of one slot node: a plain name reads as text, an entry carries its field, kind and label.</summary>
    /// <param name="node">The slots object or slot entry holding the columns array.</param>
    /// <returns>The columns in slot order.</returns>
    internal static List<SlotColumn> ColumnsOf(JsonElement node)
    {
        var columns = new List<SlotColumn>();

        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty("columns", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return columns;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } name)
            {
                columns.Add(new SlotColumn(name, "text", null));
            }
            else if (entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty(RecordFields.Field, out var field)
                && field.ValueKind == JsonValueKind.String
                && field.GetString() is { Length: > 0 } fieldName)
            {
                var kind = entry.TryGetProperty("as", out var asValue)
                    && asValue.ValueKind == JsonValueKind.String
                    && asValue.GetString() is { Length: > 0 } named
                        ? named
                        : "text";
                var label = LabelOf(entry);

                columns.Add(new SlotColumn(fieldName, kind, label));
            }
        }

        return columns;
    }

    /// <summary>The output fields of one field group entry: a plain name reads with the inferred shape, an entry carries its field and render kind.</summary>
    /// <param name="entry">The field group entry holding the fields array.</param>
    /// <returns>The fields in slot order.</returns>
    internal static List<SlotField> FieldsOf(JsonElement entry)
    {
        var fields = new List<SlotField>();

        if (entry.ValueKind != JsonValueKind.Object
            || !entry.TryGetProperty(RecordFields.Fields, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return fields;
        }

        foreach (var field in listed.EnumerateArray())
        {
            if (field.ValueKind == JsonValueKind.String && field.GetString() is { Length: > 0 } name)
            {
                fields.Add(new SlotField(name, null));
            }
            else if (field.ValueKind == JsonValueKind.Object
                && field.TryGetProperty(RecordFields.Field, out var named)
                && named.ValueKind == JsonValueKind.String
                && named.GetString() is { Length: > 0 } fieldName)
            {
                fields.Add(new SlotField(fieldName, AsOf(field)));
            }
        }

        return fields;
    }

    /// <summary>The route of the screen a slot entry opens, or null when the entry names no screen with a route.</summary>
    /// <param name="node">The slot entry holding the row target screen.</param>
    /// <param name="model">The built project model holding the screen records.</param>
    /// <returns>The route, or null.</returns>
    internal static string? RowOpensRouteOf(JsonElement node, ProjectModel model)
    {
        if (TextOf(node, "rowOpens") is not { } target
            || !model.ById.TryGetValue(target, out var record))
        {
            return null;
        }

        return record.Field(RecordFields.Route) is { Length: > 0 } route ? route : null;
    }

    /// <summary>The row address of a generated route: the row target route with each parameter reading its row field. A parameter named in the map reads its mapped item field.</summary>
    /// <param name="route">The route of the screen the row opens.</param>
    /// <param name="query">The query use case record, or null when the slot names none.</param>
    /// <param name="item">The row variable the address expression reads, row by default and item for record lines.</param>
    /// <param name="rowInputs">The line rowInputs map, by address input name, or null when the line maps none.</param>
    /// <returns>The address expression and the stable row key field.</returns>
    internal static (string Href, string Key) RowAddressOf(
        string route,
        Record? query,
        string item = "row",
        IReadOnlyDictionary<string, string>? rowInputs = null)
    {

        var uniques = new List<string>();
        var names = new List<string>();

        if (query?.Raw.ValueKind == JsonValueKind.Object
            && query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            CollectOutputFields(outputs, uniques, names);
        }

        var parameters = ScreenRouteRenderers.RouteParameters(route);
        var key = parameters.Count > 1
            ? "`" + string.Join("/", parameters.Select(parameter => $"${{{item}.{MappedRowFieldOf(parameter, uniques, names, rowInputs)}}}")) + "`"
            : parameters.Count == 1
                ? MappedRowFieldOf(parameters[0], uniques, names, rowInputs)
                : uniques.Count > 0 ? uniques[0] : names.Count > 0 ? names[0] : "id";
        var built = new System.Text.StringBuilder();
        var rest = route;

        while (rest.Length > 0)
        {
            var open = rest.IndexOf('{');

            if (open < 0)
            {
                built.Append(EscapeTemplate(rest));
                break;
            }

            var close = rest.IndexOf('}', open + 1);

            if (close < 0)
            {
                built.Append(EscapeTemplate(rest));
                break;
            }

            built.Append(EscapeTemplate(rest.Substring(0, open)));
            built.Append("${");
            built.Append(item);
            built.Append('.');
            built.Append(MappedRowFieldOf(rest.Substring(open + 1, close - open - 1), uniques, names, rowInputs));
            built.Append('}');
            rest = rest.Substring(close + 1);
        }

        return ("`" + built.ToString() + "`", key);
    }

    /// <summary>Formats a resolved row key into its arrow-body expression against the row item variable.</summary>
    /// <param name="rowKey">The field name or template literal returned for the row key.</param>
    /// <param name="item">The arrow parameter name.</param>
    /// <returns>A TypeScript expression reading the unique row key.</returns>
    internal static string RowKeyAccessor(string rowKey, string item = "row") =>
        rowKey.StartsWith('`') ? rowKey : $"{item}.{rowKey}";

    /// <summary>The stable row key field of one group query: the first unique output field, the first named field, or id.</summary>
    /// <param name="query">The query use case record, or null when the slot names none.</param>
    /// <returns>The row key field name.</returns>
    internal static string RowKeyOf(Record? query)
    {
        var uniques = new List<string>();
        var names = new List<string>();

        if (query?.Raw.ValueKind == JsonValueKind.Object
            && query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            CollectOutputFields(outputs, uniques, names);
        }

        if (uniques.Count > 0)
        {
            return uniques[0];
        }

        return names.Count > 0 ? names[0] : "id";
    }

    /// <summary>The items of one list output of a query: the output field with that name whose items hold fields.</summary>
    /// <param name="query">The query use case record, or null when the slot names none.</param>
    /// <param name="list">The list output field name.</param>
    /// <returns>The items node of the list, or null when the query outputs no list by that name.</returns>
    internal static JsonElement? ListItemsOf(Record? query, string list)
    {
        if (query?.Raw.ValueKind == JsonValueKind.Object
            && query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            return FindListItems(outputs, list);
        }

        return null;
    }

    /// <summary>Searches an outputs node for the list output with the given name.</summary>
    /// <param name="node">The outputs node or one of its children.</param>
    /// <param name="list">The list output field name.</param>
    /// <returns>The items node of the list, or null.</returns>
    static JsonElement? FindListItems(JsonElement node, string list)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty(RecordFields.Name, out var name)
                && name.ValueKind == JsonValueKind.String
                && name.GetString() == list
                && node.TryGetProperty("items", out var items)
                && items.ValueKind == JsonValueKind.Object
                && items.TryGetProperty(RecordFields.Fields, out var fields)
                && fields.ValueKind == JsonValueKind.Array)
            {
                return items;
            }

            foreach (var property in node.EnumerateObject())
            {
                if (FindListItems(property.Value, list) is { } found)
                {
                    return found;
                }
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in node.EnumerateArray())
            {
                if (FindListItems(entry, list) is { } found)
                {
                    return found;
                }
            }
        }

        return null;
    }

    /// <summary>The stable row key field of one list output: its first unique field, its first named field, or id.</summary>
    /// <param name="items">The items node of the list output.</param>
    /// <returns>The row key field name.</returns>
    internal static string RowKeyOfItems(JsonElement items)
    {
        var uniques = new List<string>();
        var names = new List<string>();
        CollectOutputFields(items, uniques, names);

        if (uniques.Count > 0)
        {
            return uniques[0];
        }

        return names.Count > 0 ? names[0] : "id";
    }

    /// <summary>The row field one address parameter reads: the output field it names, with or without its identifier suffix, or the parameter name itself.</summary>
    /// <param name="parameter">The address parameter name.</param>
    /// <param name="uniques">The unique output keys, in document order.</param>
    /// <param name="names">The output field names, in document order.</param>
    /// <returns>The field name the row reads.</returns>
    internal static string RowFieldOf(string parameter, List<string> uniques, List<string> names)
    {
        foreach (var candidate in uniques.Concat(names))
        {
            if (string.Equals(candidate, parameter, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        foreach (var candidate in uniques.Concat(names))
        {
            if (string.Equals(candidate, parameter + "Id", StringComparison.OrdinalIgnoreCase)
                || string.Equals(candidate + "Id", parameter, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        if (uniques.Count > 0)
        {
            return uniques[0];
        }

        return names.Count > 0 ? names[0] : parameter;
    }

    /// <summary>The item field one opened-screen address input reads: the mapped field when the line maps it, otherwise the name-matched row field.</summary>
    /// <param name="parameter">The opened screen address parameter name.</param>
    /// <param name="uniques">The unique output keys, in document order.</param>
    /// <param name="names">The output field names, in document order.</param>
    /// <param name="rowInputs">The line rowInputs map, by address input name, or null when the line maps none.</param>
    /// <returns>The item field name the row reads.</returns>
    internal static string MappedRowFieldOf(
        string parameter,
        List<string> uniques,
        List<string> names,
        IReadOnlyDictionary<string, string>? rowInputs)
    {
        if (rowInputs is not null
            && rowInputs.TryGetValue(parameter, out var mapped)
            && mapped.Length > 0)
        {
            return mapped;
        }

        return RowFieldOf(parameter, uniques, names);
    }

    /// <summary>The address parameter supplying one identifier input: the parameter naming the input, with or without its identifier suffix.</summary>
    /// <param name="inputName">The command input name.</param>
    /// <param name="routeParameters">The screen route address parameters.</param>
    /// <returns>The supplying parameter name, or null when the caller types the input.</returns>
    internal static string? SuppliedParamOf(string inputName, IReadOnlyList<string> routeParameters)
    {
        foreach (var parameter in routeParameters)
        {
            if (string.Equals(parameter, inputName, StringComparison.OrdinalIgnoreCase))
            {
                return parameter;
            }
        }

        foreach (var parameter in routeParameters)
        {
            if (string.Equals(parameter, inputName + "Id", StringComparison.OrdinalIgnoreCase))
            {
                return parameter;
            }
        }

        return null;
    }

    /// <summary>The mapped field filling one beside-query input: the field the entry maps the input to, or the input name itself.</summary>
    /// <param name="input">The query input name.</param>
    /// <param name="map">The entry input map, by input name, or null when the entry maps none.</param>
    /// <returns>The field that fills the input.</returns>
    internal static string MappedFieldOf(string input, IReadOnlyDictionary<string, string>? map) =>
        map is not null && map.TryGetValue(input, out var mapped) && mapped.Length > 0 ? mapped : input;

    /// <summary>The input map of one beside-query entry: each mapped input with the field that fills it.</summary>
    /// <param name="entry">The metric, options or suggestion entry holding the optional inputs object.</param>
    /// <returns>The mapped fields by input name, or an empty map when the entry maps none.</returns>
    internal static IReadOnlyDictionary<string, string> InputMapOf(JsonElement entry) => MapOf(entry, "inputs");

    /// <summary>The row input map of one record line: each address input of the opened screen with the item field that fills it.</summary>
    /// <param name="entry">The line entry holding the optional rowInputs object.</param>
    /// <returns>The mapped item fields by address input name, or an empty map when the line maps none.</returns>
    internal static IReadOnlyDictionary<string, string> RowInputsMapOf(JsonElement entry) => MapOf(entry, "rowInputs");

    /// <summary>The mapped fields of one entry object: each string value under the named key.</summary>
    /// <param name="entry">The slot entry holding the map.</param>
    /// <param name="key">The map key: inputs or rowInputs.</param>
    /// <returns>The mapped fields by input name.</returns>
    static Dictionary<string, string> MapOf(JsonElement entry, string key)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);

        if (entry.ValueKind == JsonValueKind.Object
            && entry.TryGetProperty(key, out var mapped)
            && mapped.ValueKind == JsonValueKind.Object)
        {
            foreach (var pair in mapped.EnumerateObject())
            {
                if (pair.Value.ValueKind == JsonValueKind.String
                    && pair.Value.GetString() is { Length: > 0 } field)
                {
                    map[pair.Name] = field;
                }
            }
        }

        return map;
    }

    /// <summary>Which source fills one beside-query input: the session of the entry point, the page address, the loaded record or the form values, in that order; an input the entry maps never reads the session.</summary>
    /// <param name="input">The query input name.</param>
    /// <param name="map">The entry input map, by input name.</param>
    /// <param name="routeParameters">The screen route address parameters.</param>
    /// <param name="loadedFields">The top-level output fields of the loaded record.</param>
    /// <param name="formFields">Every form or command field the page holds, or an empty list outside a form.</param>
    /// <param name="sessionInputs">The query inputs that identify a record the session holds, which the module helper supplies.</param>
    /// <returns>The source with the field that fills the input, or null when no source holds the mapped field.</returns>
    internal static (string Source, string Reference)? BesideSourceOf(
        string input,
        IReadOnlyDictionary<string, string>? map,
        IReadOnlyList<string> routeParameters,
        IReadOnlyCollection<string> loadedFields,
        IReadOnlyCollection<string> formFields,
        IReadOnlyCollection<string> sessionInputs)
    {
        if (map?.ContainsKey(input) != true && sessionInputs.Contains(input, StringComparer.Ordinal))
        {
            return ("session", input);
        }

        var effective = MappedFieldOf(input, map);

        if (SuppliedParamOf(effective, routeParameters) is { } supplier)
        {
            return ("route", supplier);
        }

        if (loadedFields.Contains(effective, StringComparer.Ordinal))
        {
            return ("loaded", effective);
        }

        if (formFields.Contains(effective, StringComparer.Ordinal))
        {
            return ("form", effective);
        }

        return null;
    }

    /// <summary>Whether one query output field holds a list: the query outputs a list by that name.</summary>
    /// <param name="query">The query use case record, or null when the slot names none the model holds.</param>
    /// <param name="field">The metric field name.</param>
    /// <returns>True when the field names a list output.</returns>
    internal static bool IsListField(Record? query, string field) =>
        ListOutputsOf(query).Any(candidate => string.Equals(candidate.Name, field, StringComparison.Ordinal));

    /// <summary>Escapes an address literal for a Svelte template string.</summary>
    /// <param name="text">The address text.</param>
    /// <returns>The escaped text.</returns>
    internal static string EscapeTemplate(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("`", "\\`", StringComparison.Ordinal)
            .Replace("${", "\\${", StringComparison.Ordinal);

    /// <summary>Collects the output field names of a use case record: every unique key first, then every named field.</summary>
    /// <param name="node">The record node to search.</param>
    /// <param name="uniques">The unique keys found, in document order.</param>
    /// <param name="names">The field names found, in document order.</param>
    internal static void CollectOutputFields(JsonElement node, List<string> uniques, List<string> names)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in node.EnumerateObject())
            {
                if (property.NameEquals(RecordFields.Unique) && property.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var entry in property.Value.EnumerateArray())
                    {
                        if (entry.ValueKind == JsonValueKind.String
                            && entry.GetString() is { Length: > 0 } key
                            && !uniques.Contains(key, StringComparer.Ordinal))
                        {
                            uniques.Add(key);
                        }
                    }
                }
                else if (property.NameEquals(RecordFields.Name) && property.Value.ValueKind == JsonValueKind.String)
                {
                    if (property.Value.GetString() is { Length: > 0 } name
                        && !names.Contains(name, StringComparer.Ordinal))
                    {
                        names.Add(name);
                    }
                }

                CollectOutputFields(property.Value, uniques, names);
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in node.EnumerateArray())
            {
                CollectOutputFields(entry, uniques, names);
            }
        }
    }

    /// <summary>The outputs node of one use case record, or the default element when the record states none.</summary>
    /// <param name="query">The use case record, or null when the slot names none the model holds.</param>
    /// <returns>The outputs node.</returns>
    internal static JsonElement OutputsNodeOf(Record? query) =>
        query?.Raw.ValueKind == JsonValueKind.Object
            && query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            ? outputs
            : default;

    /// <summary>The inputs array of one use case record, or the default element when the record states none.</summary>
    /// <param name="command">The use case record, or null when the slot names none the model holds.</param>
    /// <returns>The inputs array.</returns>
    internal static JsonElement InputsNodeOf(Record? command) =>
        command?.Raw.ValueKind == JsonValueKind.Object
            && command.Raw.TryGetProperty(RecordFields.Inputs, out var inputs)
            ? inputs
            : default;

    /// <summary>Throws when a slot binds a value inside an object group, which the generated route cannot type: a screen binds the group itself, never one value inside it.</summary>
    /// <param name="screen">The screen record holding the page type slots, for the failure message.</param>
    /// <param name="slot">The slot holding the bound field, for the failure message.</param>
    /// <param name="bound">The field names the slot binds.</param>
    /// <param name="roots">The contract nodes holding the object fields.</param>
    internal static void FailOnObjectInner(Record screen, string slot, IEnumerable<string> bound, params JsonElement[] roots)
    {
        var top = new HashSet<string>(StringComparer.Ordinal);
        var inner = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var root in roots)
        {
            CollectBindingNames(root, top, inner);
        }

        foreach (var field in bound)
        {
            var dot = field.IndexOf('.');
            var head = dot >= 0 ? field[..dot] : null;
            var name = dot >= 0 ? field[(dot + 1)..] : field;

            if (name.Length > 0
                && inner.TryGetValue(name, out var owner)
                && (head is null || string.Equals(head, owner, StringComparison.Ordinal))
                && !top.Contains(field)
                && !top.Contains(name))
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' binds '{field}' in slot '{slot}', which is a value inside object field '{owner}'; show the object field itself instead.");
            }
        }
    }

    /// <summary>Collects the bindable names of one contract node: every top-level field and list row name, with each object group field mapped to its object field.</summary>
    /// <param name="node">The contract node to search.</param>
    /// <param name="top">The top-level and row names found so far.</param>
    /// <param name="inner">The group field names with their object field, found so far.</param>
    static void CollectBindingNames(JsonElement node, HashSet<string> top, Dictionary<string, string> inner)
    {
        if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in node.EnumerateArray())
            {
                CollectBindingNames(entry, top, inner);
            }

            return;
        }

        if (node.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (TextOf(node, RecordFields.Name) is { Length: > 0 } name
            && TextOf(node, RecordFields.Type) is { Length: > 0 } type)
        {
            if (type == "object"
                && node.TryGetProperty(RecordFields.Fields, out var owned)
                && owned.ValueKind == JsonValueKind.Array)
            {
                top.Add(name);

                foreach (var field in owned.EnumerateArray())
                {
                    if (field.ValueKind == JsonValueKind.Object
                        && TextOf(field, RecordFields.Name) is { Length: > 0 } innerName)
                    {
                        inner.TryAdd(innerName, name);
                    }
                }

                return;
            }

            top.Add(name);

            if (type == "list"
                && node.TryGetProperty(RecordFields.Items, out var shape)
                && shape.ValueKind == JsonValueKind.Object
                && shape.TryGetProperty(RecordFields.Fields, out var rows)
                && rows.ValueKind == JsonValueKind.Array)
            {
                foreach (var row in rows.EnumerateArray())
                {
                    if (row.ValueKind != JsonValueKind.Object
                        || TextOf(row, RecordFields.Name) is not { Length: > 0 } rowName)
                    {
                        continue;
                    }

                    top.Add(rowName);

                    if (TextOf(row, RecordFields.Type) == "object"
                        && row.TryGetProperty(RecordFields.Fields, out var group)
                        && group.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var field in group.EnumerateArray())
                        {
                            if (field.ValueKind == JsonValueKind.Object
                                && TextOf(field, RecordFields.Name) is { Length: > 0 } innerName)
                            {
                                inner.TryAdd(innerName, rowName);
                            }
                        }
                    }
                }
            }

            return;
        }

        foreach (var property in node.EnumerateObject())
        {
            CollectBindingNames(property.Value, top, inner);
        }
    }

    /// <summary>The lower-first form of a PascalCase name, for the camelCase module helpers.</summary>
    /// <param name="name">The PascalCase name.</param>
    /// <returns>The name with its first letter lowered.</returns>
    internal static string Camel(string name) =>
        name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);

    /// <summary>The camelCase form of a kebab-case group key, for the per-query result and derived names.</summary>
    /// <param name="name">The kebab-case key.</param>
    /// <returns>The name in camelCase.</returns>
    internal static string ToCamel(string name)
    {
        var parts = name.Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
        {
            return name;
        }

        var built = new System.Text.StringBuilder(parts[0].ToLowerInvariant());

        for (var index = 1; index < parts.Length; index++)
        {
            built.Append(char.ToUpperInvariant(parts[index][0]));
            built.Append(parts[index].AsSpan(1));
        }

        return built.ToString();
    }

    /// <summary>The list outputs of one query: each list field name with the row fields of its items, in document order.</summary>
    /// <param name="query">The query use case record, or null when the slot names none the model holds.</param>
    /// <returns>Each list name with its row fields.</returns>
    internal static List<(string Name, List<string> RowFields)> ListOutputsOf(Record? query)
    {
        var lists = new List<(string Name, List<string> RowFields)>();

        if (query?.Raw.ValueKind != JsonValueKind.Object
            || !query.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            return lists;
        }

        CollectLists(outputs, lists);

        return lists;
    }

    /// <summary>Collects the list outputs of one outputs node: every entry with a name, a list type and item fields.</summary>
    /// <param name="node">The outputs node or one of its children.</param>
    /// <param name="lists">The lists found so far, appended in place.</param>
    static void CollectLists(JsonElement node, List<(string Name, List<string> RowFields)> lists)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (TextOf(node, RecordFields.Name) is { Length: > 0 } name
                && string.Equals(TextOf(node, RecordFields.Type), "list", StringComparison.Ordinal)
                && node.TryGetProperty(RecordFields.Items, out var items)
                && items.ValueKind == JsonValueKind.Object
                && items.TryGetProperty(RecordFields.Fields, out var fields)
                && fields.ValueKind == JsonValueKind.Array)
            {
                var rowFields = new List<string>();

                foreach (var field in fields.EnumerateArray())
                {
                    if (field.ValueKind == JsonValueKind.Object
                        && TextOf(field, RecordFields.Name) is { Length: > 0 } rowName
                        && !rowFields.Contains(rowName, StringComparer.Ordinal))
                    {
                        rowFields.Add(rowName);
                    }
                }

                if (!lists.Any(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal)))
                {
                    lists.Add((name, rowFields));
                }
            }

            foreach (var property in node.EnumerateObject())
            {
                CollectLists(property.Value, lists);
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in node.EnumerateArray())
            {
                CollectLists(entry, lists);
            }
        }
    }

    /// <summary>The row fields of one choice lookup: the named list output, or the only list output of the query.</summary>
    /// <param name="query">The query use case record, or null when the slot names none the model holds.</param>
    /// <param name="list">The named list output, or null for the only list output.</param>
    /// <returns>The row fields, or null when the query outputs no matching list.</returns>
    internal static List<string>? ChoiceRowFieldsOf(Record? query, string? list)
    {
        var lists = ListOutputsOf(query);

        if (list is { Length: > 0 } named)
        {
            return lists.FirstOrDefault(candidate => string.Equals(candidate.Name, named, StringComparison.Ordinal)).RowFields;
        }

        return lists.Count == 1 ? lists[0].RowFields : null;
    }

    /// <summary>The items collection and row mapper one choice lookup reads: the named list, or the query's only list.</summary>
    /// <param name="query">The query use case record, or null when the slot names none the model holds.</param>
    /// <param name="list">The named list output, or null for the only list output.</param>
    /// <returns>The PascalCase items field with the row mapper name, or nulls when the query outputs no matching list.</returns>
    internal static (string Items, string RowMapper) ChoiceNamesOf(Record? query, string? list)
    {
        var lists = ListOutputsOf(query);
        string? useCaseName = null;

        if (query is not null && Identifiers.TrySplit(query.Id, out _, out _, out var named) && named.Length > 0)
        {
            useCaseName = Naming.Pascal(named);
        }

        if (list is { Length: > 0 } wanted)
        {
            if (!lists.Any(candidate => string.Equals(candidate.Name, wanted, StringComparison.Ordinal)))
            {
                return ("", "");
            }

            var rowName = (useCaseName ?? "") + Naming.Pascal(wanted);
            return (Naming.Pascal(wanted), "to" + rowName + "Rows");
        }

        if (lists.Count != 1 || useCaseName is null)
        {
            return ("", "");
        }

        var (_, _, _, _, _, aggregate, items) = QueryNamesOf(query?.Id, query);
        return (items, "to" + useCaseName + "Rows");
    }

    /// <summary>The required caller inputs of one query: every caller input the query does not mark optional, in input order.</summary>
    /// <param name="query">The query use case record, or null when the slot names none the model holds.</param>
    /// <returns>The required input names.</returns>
    internal static List<string> RequiredCallerInputsOf(Record? query)
    {
        var required = new List<string>();

        if (query?.Raw.ValueKind != JsonValueKind.Object
            || !query.Raw.TryGetProperty(RecordFields.Inputs, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return required;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || TextOf(entry, RecordFields.Name) is not { Length: > 0 } name
                || !string.Equals(TextOf(entry, "origin"), "caller", StringComparison.Ordinal))
            {
                continue;
            }

            if (entry.TryGetProperty("required", out var flag)
                && flag.ValueKind == JsonValueKind.False)
            {
                continue;
            }

            required.Add(name);
        }

        return required;
    }

    /// <summary>The input names one command use case accepts: every named input, in input order without repeats.</summary>
    /// <param name="command">The command use case record, or null when the slot names none the model holds.</param>
    /// <returns>The input names.</returns>
    internal static List<string> CommandInputNamesOf(Record? command)
    {
        var names = new List<string>();

        if (command?.Raw.ValueKind != JsonValueKind.Object
            || !command.Raw.TryGetProperty(RecordFields.Inputs, out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return names;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object
                && TextOf(entry, RecordFields.Name) is { Length: > 0 } name
                && !names.Contains(name, StringComparer.Ordinal))
            {
                names.Add(name);
            }
        }

        return names;
    }
}
