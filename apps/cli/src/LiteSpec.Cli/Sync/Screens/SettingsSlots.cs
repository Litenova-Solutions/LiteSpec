using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The resolved slot values of one settings screen that the route renderer reads: the facet
///     navigation from the entry point section the screen sits in, with one setting group per
///     group slot. A renderer stays pure string templating over this record; every record
///     lookup lives in <see cref="From" />.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed record SettingsSlots(
    string Id,
    string ScreenName,
    string Route,
    string FacetKey,
    IReadOnlyList<SettingsSlots.SlotFacet> Facets,
    IReadOnlyList<SettingsSlots.SlotGroup> Groups)
{
    /// <summary>One facet of the settings sub-navigation: its stable key, its address, and whether it is the screen being rendered.</summary>
    /// <param name="Key">The stable facet key, the section item label in camelCase.</param>
    /// <param name="Href">The facet address.</param>
    /// <param name="Active">True for the facet the screen renders.</param>
    public sealed record SlotFacet(string Key, string Href, bool Active);

    /// <summary>One setting group of a generated route: the query that fills it, the command that writes it, and either field groups or columns.</summary>
    /// <param name="Key">The stable group key, the group title in camelCase.</param>
    /// <param name="QueryModule">The module the query options import from.</param>
    /// <param name="QueryOptions">The query options helper.</param>
    /// <param name="Result">The query result name, from the group key.</param>
    /// <param name="RowType">The module row type, for a columns group.</param>
    /// <param name="Mapper">The module row mapper, for a columns group.</param>
    /// <param name="Items">The rows item the mapper reads, for a columns group.</param>
    /// <param name="HasCommand">Whether the group carries a writing command.</param>
    /// <param name="CommandHref">The command target address, or null when the route runs the command in place.</param>
    /// <param name="CommandModule">The module the in-place command helper imports from.</param>
    /// <param name="CommandMethod">The in-place command helper.</param>
    /// <param name="CommandInputs">The caller inputs of the in-place command, each supplied by an address parameter.</param>
    /// <param name="FieldGroups">The field groups, for a fields group.</param>
    /// <param name="Columns">The slot columns, for a columns group.</param>
    /// <param name="RowKey">The stable row key field, for a columns group.</param>
    /// <param name="RowHref">The row address expression, or null when the slot names no row target.</param>
    public sealed record SlotGroup(
        string Key,
        string QueryModule,
        string QueryOptions,
        string Result,
        string RowType,
        string Mapper,
        string Items,
        bool HasCommand,
        string? CommandHref,
        string CommandModule,
        string CommandMethod,
        IReadOnlyList<ScreenSlotLookup.SlotCommandInput> CommandInputs,
        IReadOnlyList<ScreenSlotLookup.SlotFieldGroup> FieldGroups,
        IReadOnlyList<ScreenSlotLookup.SlotColumn> Columns,
        string RowKey,
        string? RowHref);

    /// <summary>
    ///     Resolves the slot values of one settings screen against the built model: the facet
    ///     navigation from the entry point section holding the screen, with the sibling facets
    ///     beside it, and one group per group slot with the module and helper names from its
    ///     query use case and the command address from the screens the screen leads to.
    /// </summary>
    /// <param name="screen">The screen record holding the facet and groups slots.</param>
    /// <param name="model">The built project model holding the entry point, screens and use cases the slots name.</param>
    /// <returns>The resolved slot values the renderer reads.</returns>
    public static SettingsSlots From(Record screen, ProjectModel model)
    {
        var slots = ScreenSlotLookup.SlotsOf(screen);
        var facet = ScreenSlotLookup.TextOf(slots, "facet");
        var route = screen.Field(RecordFields.Route) ?? "";
        var items = SectionItemsOf(screen, model, facet);

        var facets = new List<SlotFacet>();

        foreach (var (label, id) in items)
        {
            if (!model.ById.TryGetValue(id, out var target))
            {
                continue;
            }

            var href = target.Field(RecordFields.Route) ?? (id == screen.Id ? route : null);

            if (href is not { Length: > 0 })
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' names target '{id}' in slot 'facets', which resolves to no routed screen.");
            }

            facets.Add(new SlotFacet(ScreenSlotLookup.ToCamel(Naming.Kebab(label)), href, id == screen.Id));
        }

        var groups = GroupsOf(slots, screen, model);

        if (groups.Count == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' fills SettingsPage without a group in its slots.");
        }

        return new SettingsSlots(
            screen.Id,
            ScreenSlotLookup.NameOf(screen.Id),
            route,
            facets.First(candidate => candidate.Active).Key,
            facets,
            groups);
    }

    /// <summary>The entry point fields that hold sections of navigation items, in the order a facet is looked up.</summary>
    static readonly string[] SectionFields = ["sections", "navigation"];

    /// <summary>
    ///     The entry point section holding the screen: the label and screen of each item in the
    ///     first entry point section naming the screen, read from <c>sections</c>, where a multi-facet
    ///     area keeps its sub-navigation, and then from the <c>navigation</c> groups. The facet slot
    ///     names the area, and the section item names the screen, so the section holding the
    ///     screen answers the facet.
    /// </summary>
    /// <param name="screen">The screen record whose section is wanted.</param>
    /// <param name="model">The built project model holding the entry point record.</param>
    /// <param name="facet">The facet slot value, for the failure message.</param>
    /// <returns>The section items in navigation order.</returns>
    static List<(string Label, string Screen)> SectionItemsOf(Record screen, ProjectModel model, string? facet)
    {
        if (FrontendRecords.EntryPointOf(screen) is { } point
            && model.ById.TryGetValue(point, out var entry)
            && entry.Raw.ValueKind == JsonValueKind.Object)
        {
            var sections = SectionFields
                .Where(name => entry.Raw.TryGetProperty(name, out var listed) && listed.ValueKind == JsonValueKind.Array)
                .SelectMany(name => entry.Raw.GetProperty(name).EnumerateArray());

            foreach (var section in sections)
            {
                if (section.ValueKind != JsonValueKind.Object
                    || !section.TryGetProperty("items", out var items)
                    || items.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                var listed = new List<(string Label, string Screen)>();

                foreach (var item in items.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object
                        || !item.TryGetProperty("label", out var label)
                        || label.ValueKind != JsonValueKind.String
                        || label.GetString() is not { Length: > 0 } text
                        || !item.TryGetProperty("screen", out var target)
                        || target.ValueKind != JsonValueKind.String
                        || target.GetString() is not { Length: > 0 } id)
                    {
                        continue;
                    }

                    listed.Add((text, id));
                }

                if (listed.Any(candidate => candidate.Screen == screen.Id))
                {
                    return listed;
                }
            }
        }

        throw new InvalidOperationException(
            $"Screen '{screen.Id}' fills SettingsPage with facet '{facet ?? ""}', which names no entry point section item holding the screen.");
    }

    /// <summary>The setting groups of the slots: one group per group slot, in slot order.</summary>
    /// <param name="slots">The slots object.</param>
    /// <param name="screen">The screen record holding the leads-to screens.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <returns>The groups in slot order.</returns>
    static List<SlotGroup> GroupsOf(JsonElement slots, Record screen, ProjectModel model)
    {
        var groups = new List<SlotGroup>();

        if (slots.ValueKind != JsonValueKind.Object
            || !slots.TryGetProperty("groups", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return groups;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || ScreenSlotLookup.TextOf(entry, "title") is not { Length: > 0 } title)
            {
                continue;
            }

            if (ScreenSlotLookup.TextOf(entry, "query") is not { Length: > 0 } query)
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' fills SettingsPage with group '{title}', which names no query use case to read.");
            }

            var fields = FieldGroupsOf(entry);
            var columns = ScreenSlotLookup.ColumnsOf(entry);

            foreach (var field in fields.SelectMany(group => group.Fields))
            {
                if (ScreenSlotLookup.IsCell(field.As))
                {
                    throw new InvalidOperationException(
                        $"Screen '{screen.Id}' fills SettingsPage with group '{title}' showing cell component '{ScreenSlotLookup.CellName(field.As!)}' in its field groups, which the generated route cannot type; show the field in the group's columns instead.");
                }
            }

            if (fields.Count > 0 && columns.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' fills SettingsPage with group '{title}', which shows both field groups and columns.");
            }

            if (fields.Count == 0 && columns.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' fills SettingsPage with group '{title}', which shows neither field groups nor columns.");
            }

            var key = ScreenSlotLookup.ToCamel(Naming.Kebab(title));
            var useCaseName = Identifiers.TrySplit(query, out _, out _, out var named) ? Naming.Pascal(named) : "";
            var module = Identifiers.TrySplit(query, out _, out var home, out _) && home is { Length: > 0 } ? home : "";

            if (module.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Screen '{screen.Id}' fills SettingsPage with group '{title}', which names no query module in its slots.");
            }

            var queryRecord = model.ById.TryGetValue(query, out var useCase) ? useCase : null;
            var aggregate = ScreenSlotLookup.AggregateOf(queryRecord);
            var list = ScreenSlotLookup.TextOf(entry, "list");
            JsonElement? listItems = null;

            if (list is not null)
            {
                if (columns.Count == 0)
                {
                    throw new InvalidOperationException(
                        $"Screen '{screen.Id}' fills SettingsPage with group '{title}', which names 'list' without columns; only a columns group reads one list output.");
                }

                listItems = ScreenSlotLookup.ListItemsOf(queryRecord, list)
                    ?? throw new InvalidOperationException(
                        $"Screen '{screen.Id}' fills SettingsPage with group '{title}', which names list '{list}' that '{query}' does not output.");
            }

            var rowName = list is null ? useCaseName : useCaseName + Naming.Pascal(list);
            var command = ScreenSlotLookup.TextOf(entry, "command");
            var routeParameters = ScreenRouteRenderers.RouteParameters(screen.Field(RecordFields.Route) ?? "");
            var queryInputs = ScreenSlotLookup.QueryInputsOf(queryRecord).Select(static input => input.Name).ToList();
            var (commandHref, commandModule, commandMethod, commandInputs) = ResolveCommand(screen, model, command, routeParameters, queryInputs);
            var rowTarget = ScreenSlotLookup.TextOf(entry, "rowOpens");
            var rowRoute = ScreenSlotLookup.RowOpensRouteOf(entry, model);
            string? rowHref = null;
            var rowKey = listItems is { } items ? ScreenSlotLookup.RowKeyOfItems(items) : ScreenSlotLookup.RowKeyOf(queryRecord);

            if (rowTarget is not null)
            {
                if (rowRoute is null)
                {
                    throw new InvalidOperationException(
                        $"Screen '{screen.Id}' names target '{rowTarget}' in slot 'groups.rowOpens', which resolves to no routed screen.");
                }

                var rowAddress = ScreenSlotLookup.RowAddressOf(rowRoute, queryRecord);
                rowHref = rowAddress.Href;
                rowKey = rowAddress.Key;
            }

            groups.Add(new SlotGroup(
                key,
                module,
                ScreenSlotLookup.Camel(useCaseName) + "QueryOptions",
                ScreenSlotLookup.Camel(key),
                rowName + "Row",
                "to" + rowName + "Rows",
                list is null ? ScreenSlotLookup.ItemsOf(queryRecord, aggregate) : Naming.Pascal(list),
                command is not null,
                commandHref,
                commandModule,
                commandMethod,
                commandInputs,
                fields,
                columns,
                rowKey,
                rowHref));
        }

        return groups;
    }

    /// <summary>Resolves one setting group command: a link to the first leads-to screen offering it, otherwise an in-place run with the supplied inputs.</summary>
    /// <param name="screen">The screen record holding the leads-to screens.</param>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="command">The command use case id the slot runs, or null when the group states none.</param>
    /// <param name="routeParameters">The screen route address parameters supplying the command inputs.</param>
    /// <param name="queryInputs">The caller inputs of the group query, which the module helper supplies.</param>
    /// <returns>The link target with the module helper and the supplied inputs for an in-place run.</returns>
    static (string? Href, string Module, string Method, IReadOnlyList<ScreenSlotLookup.SlotCommandInput> Inputs) ResolveCommand(
        Record screen,
        ProjectModel model,
        string? command,
        IReadOnlyList<string> routeParameters,
        IReadOnlyCollection<string> queryInputs)
    {
        if (command is null)
        {
            return (null, "", "", []);
        }

        var href = ScreenSlotLookup.CommandHrefOf(screen, command, model);

        if (href is not null)
        {
            var (linkedModule, linkedMethod) = ScreenSlotLookup.CommandOf(command);
            return (href, linkedModule, linkedMethod, []);
        }

        var (module, method) = ScreenSlotLookup.CommandOf(command);
        var commandRecord = ScreenSlotLookup.CommandRecordOf(command, model);
        var inputs = ScreenSlotLookup.CommandInputsOf(commandRecord, new ScreenSlotLookup.CommandInputSources(routeParameters, [], queryInputs, ScreenSlotLookup.SessionHeldOf(screen, model), []), screen.Id, command, "groups");

        return (null, module, method, inputs);
    }

    /// <summary>The field groups of one setting group slot: the literal title with the output fields it shows.</summary>
    /// <param name="group">The group slot object.</param>
    /// <returns>The field groups in slot order.</returns>
    static List<ScreenSlotLookup.SlotFieldGroup> FieldGroupsOf(JsonElement group)
    {
        var fieldGroups = new List<ScreenSlotLookup.SlotFieldGroup>();

        if (group.ValueKind != JsonValueKind.Object
            || !group.TryGetProperty("fields", out var listed)
            || listed.ValueKind != JsonValueKind.Array)
        {
            return fieldGroups;
        }

        foreach (var entry in listed.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || !entry.TryGetProperty("title", out var title)
                || title.ValueKind != JsonValueKind.String
                || title.GetString() is not { Length: > 0 } text)
            {
                continue;
            }

            fieldGroups.Add(new ScreenSlotLookup.SlotFieldGroup(text, ScreenSlotLookup.FieldsOf(entry)));
        }

        return fieldGroups;
    }
}
