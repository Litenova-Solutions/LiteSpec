using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The screen slot checks: every slot key names a region of the screen's page type, every
///     required region holds a value, every use case, field and screen a slot names resolves
///     against an offered use case, its contract or an existing screen, every region stays
///     within its declared entry, field group and minimum limits, and no screen fills two
///     regions its page type never holds together.
/// </summary>
/// <follows>litespec/core/ui-page-types#fill-only-regions-the-page-type-defines</follows>
/// <follows>litespec/core/ui-page-types#fill-every-required-region</follows>
/// <follows>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</follows>
/// <follows>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</follows>
internal static class UiSlotChecks
{
    /// <summary>The field holding the query a slot entry reads.</summary>
    private const string QueryField = "query";

    /// <summary>The use case kinds an export region accepts: a query the reader saves, or a command that records the export.</summary>
    private static readonly string[] ExportKinds = ["query", "command"];

    /// <summary>The field holding the regions of an inline custom layout.</summary>
    private const string RegionsField = "regions";

    /// <summary>Reports screen-slot-unknown, screen-slot-missing, screen-slot-unresolved, screen-slot-limit and record-invalid for the slots of every screen: record-invalid names two regions the page type never holds together.</summary>
    /// <param name="model">The loaded project model that holds every screen, use case and configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var types = PageTypeCatalog.ForProject(model.Config);

        foreach (var screen in ScreenRecords(model).OrderBy(screen => screen.Id, StringComparer.Ordinal))
        {
            CheckScreen(model, screen, types, findings);
        }
    }

    /// <summary>Reports the four slot findings for one screen against its page type definition.</summary>
    /// <param name="model">The loaded project model that holds every use case and screen.</param>
    /// <param name="screen">The screen record whose slots are read.</param>
    /// <param name="types">The LiteSpec page types with the project's custom page types added.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckScreen(
        ProjectModel model,
        Record screen,
        IReadOnlyDictionary<string, PageTypeDefinition> types,
        List<Finding> findings)
    {
        if (screen.Field(RecordFields.PageType) is not { Length: > 0 } pageType)
        {
            return;
        }

        if (DefinitionOf(screen, pageType, types) is not { } definition)
        {
            return;
        }

        var slots = SlotsOf(screen);

        CheckUnknown(screen, definition, slots, findings);
        CheckMissing(screen, definition, slots, findings);
        CheckExcludes(screen, definition, slots, findings);

        foreach (var region in definition.Regions)
        {
            if (slots is not { } filled || !filled.TryGetProperty(region.Name, out var value))
            {
                continue;
            }

            CheckLimits(screen, definition, region, value, findings);
            CheckResolved(model, screen, definition, region, value, filled, findings);
        }
    }

    /// <summary>The page type definition one screen is checked against: the named LiteSpec or project page type, or the inline custom layout.</summary>
    /// <param name="screen">The screen record whose page type is read.</param>
    /// <param name="pageType">The page type the screen names.</param>
    /// <param name="types">The LiteSpec page types with the project's custom page types added.</param>
    /// <returns>The definition, or null when the page type is unknown or the custom layout states no regions.</returns>
    private static PageTypeDefinition? DefinitionOf(
        Record screen,
        string pageType,
        IReadOnlyDictionary<string, PageTypeDefinition> types)
    {
        if (string.Equals(pageType, "custom", StringComparison.Ordinal))
        {
            return CustomDefinition(screen);
        }

        return types.TryGetValue(pageType, out var definition) ? definition : null;
    }

    /// <summary>The page type definition of a screen with an inline custom layout, read from its custom regions.</summary>
    /// <param name="screen">The screen record whose custom block is read.</param>
    /// <returns>The definition with no required regions or limits, or null when the screen states no custom regions.</returns>
    private static PageTypeDefinition? CustomDefinition(Record screen)
    {
        if (screen.Raw.ValueKind != JsonValueKind.Object
            || !screen.Raw.TryGetProperty(RecordFields.Custom, out var custom)
            || custom.ValueKind != JsonValueKind.Object
            || !custom.TryGetProperty(RegionsField, out var regions)
            || regions.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var listed = regions.EnumerateArray()
            .Where(entry => entry.ValueKind == JsonValueKind.Object
                && Str(entry, RecordFields.Name) is { Length: > 0 })
            .Select(entry => new PageTypeRegion(
                Str(entry, RecordFields.Name)!,
                Str(entry, RecordFields.Holds) ?? "",
                false, null, null, null, null, null, []))
            .ToList();

        return listed.Count == 0
            ? null
            : new PageTypeDefinition(
                "custom", false, false,
                Str(custom, "width") ?? "wide", 3, "",
                listed, null);
    }

    /// <summary>The slots object of one screen, or null when the screen holds no slots object.</summary>
    /// <param name="screen">The screen record whose slots are read.</param>
    /// <returns>The slots object, or null.</returns>
    private static JsonElement? SlotsOf(Record screen) =>
        screen.Raw.ValueKind == JsonValueKind.Object
        && screen.Raw.TryGetProperty(RecordFields.Slots, out var slots)
        && slots.ValueKind == JsonValueKind.Object
            ? slots
            : null;

    /// <summary>Reports each slot key the page type defines no region for.</summary>
    /// <param name="screen">The screen record whose slot keys are read.</param>
    /// <param name="definition">The page type definition holding the known region names.</param>
    /// <param name="slots">The slots object, or null when the screen holds none.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUnknown(
        Record screen,
        PageTypeDefinition definition,
        JsonElement? slots,
        List<Finding> findings)
    {
        if (slots is not { } filled)
        {
            return;
        }

        foreach (var slot in filled.EnumerateObject().OrderBy(slot => slot.Name, StringComparer.Ordinal))
        {
            if (definition.Region(slot.Name) is null)
            {
                findings.Add(new Finding(
                    "screen-slot-unknown",
                    $"Screen '{screen.Id}' fills slot '{slot.Name}', which page type '{definition.Name}' does not define.",
                    screen.File, screen.Line, SubjectOf(screen)));
            }
        }
    }

    /// <summary>Reports each required region of the page type that holds no value.</summary>
    /// <param name="screen">The screen record whose slots are read.</param>
    /// <param name="definition">The page type definition holding the required regions.</param>
    /// <param name="slots">The slots object, or null when the screen holds none.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMissing(
        Record screen,
        PageTypeDefinition definition,
        JsonElement? slots,
        List<Finding> findings)
    {
        foreach (var region in definition.Regions)
        {
            if (!region.Required)
            {
                continue;
            }

            if (slots is not { } filled
                || !filled.TryGetProperty(region.Name, out var value)
                || !HasValue(value))
            {
                findings.Add(new Finding(
                    "screen-slot-missing",
                    $"Screen '{screen.Id}' fills no value for required region '{region.Name}' of page type '{definition.Name}'.",
                    screen.File, screen.Line, SubjectOf(screen)));
            }
        }
    }

    /// <summary>Whether a slot value counts as filled: a non-blank string, a non-empty array, or a present object.</summary>
    /// <param name="value">The slot value to test.</param>
    /// <returns>True when the value fills its region; otherwise false.</returns>
    private static bool HasValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() is { } text && text.Trim().Length > 0,
        JsonValueKind.Array => value.GetArrayLength() > 0,
        JsonValueKind.Null or JsonValueKind.Undefined => false,
        _ => true,
    };

    /// <summary>Reports two regions the screen fills that its page type never holds together.</summary>
    /// <param name="screen">The screen record whose slots are read.</param>
    /// <param name="definition">The page type definition holding the region excludes.</param>
    /// <param name="slots">The slots object, or null when the screen holds none.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckExcludes(
        Record screen,
        PageTypeDefinition definition,
        JsonElement? slots,
        List<Finding> findings)
    {
        if (slots is not { } filled)
        {
            return;
        }

        var present = new HashSet<string>(
            filled.EnumerateObject().Select(slot => slot.Name),
            StringComparer.Ordinal);

        foreach (var region in definition.Regions.OrderBy(region => region.Name, StringComparer.Ordinal))
        {
            if (!present.Contains(region.Name))
            {
                continue;
            }

            foreach (var other in region.Excludes.Order(StringComparer.Ordinal))
            {
                if (present.Contains(other)
                    && string.Compare(region.Name, other, StringComparison.Ordinal) < 0
                    && definition.Region(other) is not null)
                {
                    findings.Add(new Finding(
                        "record-invalid",
                        $"Screen '{screen.Id}' fills both '{region.Name}' and '{other}', which page type '{definition.Name}' never holds together.",
                        screen.File, screen.Line, SubjectOf(screen)));
                }
            }
        }
    }

    /// <summary>Reports a region over its entry limit, under its entry minimum, or with a field group over its field limit.</summary>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="definition">The page type definition holding the region.</param>
    /// <param name="region">The region whose slot value is read.</param>
    /// <param name="value">The slot value.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckLimits(
        Record screen,
        PageTypeDefinition definition,
        PageTypeRegion region,
        JsonElement value,
        List<Finding> findings)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            var count = value.GetArrayLength();

            if (region.Max.HasValue && count > region.Max.Value)
            {
                findings.Add(new Finding(
                    "screen-slot-limit",
                    $"Screen '{screen.Id}' fills slot '{region.Name}' with {count} entries, more than the limit of {region.Max.Value} for page type '{definition.Name}'.",
                    screen.File, screen.Line, SubjectOf(screen)));
            }

            if (region.Min.HasValue && count < region.Min.Value)
            {
                findings.Add(new Finding(
                    "screen-slot-limit",
                    $"Screen '{screen.Id}' fills slot '{region.Name}' with {count} entries, fewer than the minimum of {region.Min.Value} for page type '{definition.Name}'.",
                    screen.File, screen.Line, SubjectOf(screen)));
            }
        }

        var groupLimit = region.MaxFields ?? 6;

        foreach (var size in GroupFieldCounts(region.Holds, value))
        {
            if (size > groupLimit)
            {
                findings.Add(new Finding(
                    "screen-slot-limit",
                    $"Screen '{screen.Id}' fills slot '{region.Name}' with a group of {size} fields, more than the limit of {groupLimit} fields per group.",
                    screen.File, screen.Line, SubjectOf(screen)));
            }
        }
    }

    /// <summary>The field counts of the field groups nested in one slot value: direct groups, or the groups under the sections or fields of each entry.</summary>
    /// <param name="holds">What the region holds.</param>
    /// <param name="value">The slot value.</param>
    /// <returns>Each nested group field count, in slot order.</returns>
    private static List<int> GroupFieldCounts(string holds, JsonElement value) => holds switch
    {
        "fieldGroups" => value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().Select(FieldsOf).Where(count => count.HasValue).Select(count => count!.Value)]
            : [],
        "tabs" or "steps" or "variants" => value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().SelectMany(entry => SectionsOf(entry).Select(FieldsOf)).Where(count => count.HasValue).Select(count => count!.Value)]
            : [],
        "settingGroups" => value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().SelectMany(SettingGroupCounts)]
            : [],
        "context" => value.ValueKind == JsonValueKind.Object
            ? [.. SectionsOf(value).Select(FieldsOf).Where(count => count.HasValue).Select(count => count!.Value)]
            : [],
        _ => [],
    };

    /// <summary>The sections of one tab, step, variant, setting group or context entry.</summary>
    /// <param name="entry">The entry object whose sections or fields are read.</param>
    /// <returns>Each section object with a fields array, or the entry itself when it carries the fields array.</returns>
    private static List<JsonElement> SectionsOf(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        if (entry.TryGetProperty("sections", out var sections) && sections.ValueKind == JsonValueKind.Array)
        {
            return [.. sections.EnumerateArray().Where(section => section.ValueKind == JsonValueKind.Object)];
        }

        return entry.TryGetProperty(RecordFields.Fields, out var fields) && fields.ValueKind == JsonValueKind.Array
            ? [entry]
            : [];
    }

    /// <summary>The field count of one field group, or null when the entry holds no fields array.</summary>
    /// <param name="entry">The group object whose fields are read.</param>
    /// <returns>The number of field entries, or null.</returns>
    private static int? FieldsOf(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(RecordFields.Fields, out var fields)
        && fields.ValueKind == JsonValueKind.Array
            ? fields.GetArrayLength()
            : null;

    /// <summary>The field counts of the field groups nested in one settings group: the groups its fields array holds.</summary>
    /// <param name="entry">The settings group entry whose nested groups are read.</param>
    /// <returns>Each nested group field count, in group order.</returns>
    private static List<int> SettingGroupCounts(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object
            || !entry.TryGetProperty(RecordFields.Fields, out var groups)
            || groups.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return
        [
            .. groups.EnumerateArray()
                .Select(FieldsOf)
                .Where(count => count.HasValue)
                .Select(count => count!.Value),
        ];
    }

    /// <summary>Reports the use cases, fields and screens one slot names that do not resolve against their source.</summary>
    /// <param name="model">The loaded project model that holds every use case and screen.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="definition">The page type definition holding the region.</param>
    /// <param name="region">The region whose slot value is read.</param>
    /// <param name="value">The slot value.</param>
    /// <param name="slots">The slots object holding the sibling regions a field source reads.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckResolved(
        ProjectModel model,
        Record screen,
        PageTypeDefinition definition,
        PageTypeRegion region,
        JsonElement value,
        JsonElement slots,
        List<Finding> findings)
    {
        switch (region.Holds)
        {
            case "listQuery":
            case "detailQuery":
            case "query":
                CheckUseCase(model, screen, region, StringOf(value), "query", findings);
                break;
            case "command":
                CheckUseCase(model, screen, region, StringOf(value), "command", findings);
                CheckListPrimaryReached(model, screen, definition, region, StringOf(value), findings);
                break;
            case "export":
                CheckUseCase(model, screen, region, StringOf(value), ExportKinds, findings);
                break;
            case "commands":
                foreach (var id in StringsOf(value))
                {
                    CheckUseCase(model, screen, region, id, "command", findings);
                }

                break;
            case "field":
                CheckSlotField(model, screen, region, slots, value, inputs: false, findings);
                break;
            case "inputField":
                CheckSlotField(model, screen, region, slots, value, inputs: true, findings);
                break;
            case "outputFields":
                CheckSlotField(model, screen, region, slots, value, inputs: false, findings);
                break;
            case "inputFields":
                CheckSlotField(model, screen, region, slots, value, inputs: true, findings);
                break;
            case "fieldGroups":
                CheckSlotField(model, screen, region, slots, value, inputs: null, findings);
                break;
            case "lines":
                CheckSlotField(model, screen, region, slots, value, inputs: null, findings);
                break;
            case "screen":
                CheckSlotScreen(model, screen, region, StringOf(value), findings);
                break;
            case "screens":
                foreach (var id in StringsOf(value))
                {
                    CheckSlotScreenOrEntryPoint(model, screen, region, id, findings);
                }

                break;
            case "entryPoints":
                foreach (var id in StringsOf(value))
                {
                    CheckSlotEntryPoint(model, screen, region, id, findings);
                }

                break;
            case "sentence":
            case "views":
            case "facet":
            case "drawing":
                break;
            case "modes":
                CheckModes(model, screen, region, value, findings);
                break;
            case "tabs":
            case "steps":
            case "variants":
            case "context":
                CheckSlotField(model, screen, region, slots, value, inputs: null, findings);
                break;
            case "settingGroups":
                CheckSlotField(model, screen, region, slots, value, inputs: null, findings);
                CheckSettingGroupRowOpens(model, screen, region, value, findings);
                break;
            case "metrics":
            case "workLists":
            case "chart":
            case "onboarding":
                CheckComposite(model, screen, region, value, findings);
                break;
            default:
                CheckCustomFields(model, screen, region, slots, value, findings);
                break;
        }
    }

    /// <summary>
    ///     Reports the primary command of a generated list page that no screen the page leads to offers: the generated
    ///     route opens that command on the screen offering it, so without one the route has nowhere to go.
    /// </summary>
    /// <param name="model">The loaded project model that holds the screens the page leads to.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="definition">The page type the screen fills.</param>
    /// <param name="region">The region whose slot names the command.</param>
    /// <param name="command">The command use case identifier the slot names, or null when the slot holds none.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckListPrimaryReached(
        ProjectModel model,
        Record screen,
        PageTypeDefinition definition,
        PageTypeRegion region,
        string? command,
        List<Finding> findings)
    {
        if (command is not { Length: > 0 }
            || !definition.Generated
            || !string.Equals(definition.Name, ListPageRouteRenderer.Name, StringComparison.Ordinal)
            || !string.Equals(region.Name, "primary", StringComparison.Ordinal)
            || !model.ById.ContainsKey(command)
            || !screen.Ids(RecordFields.Offers).Contains(command, StringComparer.Ordinal)
            || ScreenSlotLookup.CommandHrefOf(screen, command, model) is not null)
        {
            return;
        }

        findings.Add(new Finding(
            "screen-slot-unresolved",
            $"Screen '{screen.Id}' names command '{command}' in slot 'primary', which no screen it leads to offers. Lead to the screen that offers the command.",
            screen.File, screen.Line, SubjectOf(screen)));
    }

    /// <summary>Reports one slot use case that resolves to no offered use case of the expected kind.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The region whose slot names the use case.</param>
    /// <param name="id">The use case identifier the slot names, or null when the slot holds none.</param>
    /// <param name="expected">The expected use case kind: query or command.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUseCase(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        string? id,
        string expected,
        List<Finding> findings) =>
        CheckUseCase(model, screen, region, id, [expected], findings);

    /// <summary>Reports one slot use case that resolves to no offered use case of one of the expected kinds.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The region whose slot names the use case.</param>
    /// <param name="id">The use case identifier the slot names, or null when the slot holds none.</param>
    /// <param name="expected">The use case kinds the region accepts, in the order the finding names them.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUseCase(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        string? id,
        IReadOnlyList<string> expected,
        List<Finding> findings)
    {
        if (id is not { Length: > 0 })
        {
            return;
        }

        if (!model.ById.TryGetValue(id, out var useCase))
        {
            findings.Add(new Finding(
                "screen-slot-unresolved",
                $"Screen '{screen.Id}' names use case '{id}' in slot '{region.Name}', which no record holds.",
                screen.File, screen.Line, SubjectOf(screen)));
            return;
        }

        if (useCase.Type != RecordTypes.UseCase)
        {
            findings.Add(new Finding(
                "screen-slot-unresolved",
                $"Screen '{screen.Id}' names '{id}' in slot '{region.Name}', which is a {useCase.Type}, not a use case.",
                screen.File, screen.Line, SubjectOf(screen)));
            return;
        }

        if (!screen.Ids(RecordFields.Offers).Contains(id, StringComparer.Ordinal))
        {
            findings.Add(new Finding(
                "screen-slot-unresolved",
                $"Screen '{screen.Id}' names use case '{id}' in slot '{region.Name}', which the screen does not offer.",
                screen.File, screen.Line, SubjectOf(screen)));
            return;
        }

        if (useCase.Field(RecordFields.Kind) is { Length: > 0 } kind
            && !expected.Contains(kind, StringComparer.Ordinal))
        {
            findings.Add(new Finding(
                "screen-slot-unresolved",
                $"Screen '{screen.Id}' names use case '{id}' in slot '{region.Name}', which is a {kind} use case, not a {string.Join(" or ", expected)} one.",
                screen.File, screen.Line, SubjectOf(screen)));
        }
    }

    /// <summary>Reports the fields one slot names that the source use case contract does not carry.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The region whose slot names the fields.</param>
    /// <param name="slots">The slots object holding the sibling regions a field source reads.</param>
    /// <param name="value">The slot value.</param>
    /// <param name="inputs">True for input fields, false for output fields, null for the union of both.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSlotField(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        JsonElement slots,
        JsonElement value,
        bool? inputs,
        List<Finding> findings)
    {
        foreach (var field in SlotFields(value))
        {
            CheckField(model, screen, region, slots, entry: null, field, inputs, findings);
        }
    }

    /// <summary>Reports one slot field the source use case contract does not carry.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The region whose slot names the field.</param>
    /// <param name="slots">The slots object holding the sibling regions a field source reads, or null for a composite entry carrying its own query.</param>
    /// <param name="entry">The composite entry holding its own query or command, or null.</param>
    /// <param name="field">The field name the slot writes.</param>
    /// <param name="inputs">True for input fields, false for output fields, null for the union of both.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckField(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        JsonElement? slots,
        JsonElement? entry,
        string field,
        bool? inputs,
        List<Finding> findings)
    {
        if (SourceUseCaseId(screen, region, slots, entry) is not { Length: > 0 } source)
        {
            return;
        }

        if (!model.ById.TryGetValue(source, out var useCase) || useCase.Type != RecordTypes.UseCase)
        {
            return;
        }

        var names = inputs switch
        {
            true => InputNamesOf(useCase),
            false => OutputNamesOf(useCase),
            null => UnionNamesOf(useCase),
        };

        if (!names.Contains(field))
        {
            var relation = inputs switch
            {
                true => "does not accept",
                false => "does not output",
                null => "neither outputs nor accepts",
            };

            findings.Add(new Finding(
                "screen-slot-unresolved",
                $"Screen '{screen.Id}' names field '{field}' in slot '{region.Name}', which use case '{source}' {relation}.",
                screen.File, screen.Line, SubjectOf(screen)));
        }
    }

    /// <summary>The use case identifier the fields of one slot resolve against: the entry's own query or command, the sibling region the definition names, or the custom region source.</summary>
    /// <param name="screen">The screen record whose slots and custom block are read.</param>
    /// <param name="region">The region whose slot names the fields.</param>
    /// <param name="slots">The slots object holding the sibling regions, or null for a composite entry carrying its own query.</param>
    /// <param name="entry">The composite entry holding its own query or command, or null.</param>
    /// <returns>The source use case identifier, or null when no source names one.</returns>
    private static string? SourceUseCaseId(
        Record screen,
        PageTypeRegion region,
        JsonElement? slots,
        JsonElement? entry)
    {
        if (entry is { } filled)
        {
            if (Str(filled, "command") is { Length: > 0 } command)
            {
                return command;
            }

            if (Str(filled, QueryField) is { Length: > 0 } query)
            {
                return query;
            }
        }

        if (region.Of is { Length: > 0 } source
            && slots is { } filledSlots
            && filledSlots.TryGetProperty(source, out var sibling))
        {
            return StringOf(sibling);
        }

        return CustomFromOf(screen, region.Name);
    }

    /// <summary>The source use case one inline custom region names in from, or null.</summary>
    /// <param name="screen">The screen record whose custom block is read.</param>
    /// <param name="region">The custom region name.</param>
    /// <returns>The from use case identifier, or null.</returns>
    private static string? CustomFromOf(Record screen, string region)
    {
        if (screen.Raw.ValueKind != JsonValueKind.Object
            || !screen.Raw.TryGetProperty(RecordFields.Custom, out var custom)
            || custom.ValueKind != JsonValueKind.Object
            || !custom.TryGetProperty(RegionsField, out var regions)
            || regions.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var entry in regions.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object
                && string.Equals(Str(entry, RecordFields.Name), region, StringComparison.Ordinal))
            {
                return Str(entry, RecordFields.From);
            }
        }

        return null;
    }

    /// <summary>The field names one slot value writes: plain names, output column fields, filter range bounds, group fields, line fields with their columns, and the fields under each entry's sections.</summary>
    /// <param name="value">The slot value.</param>
    /// <returns>Each field name the slot writes, in slot order.</returns>
    private static List<string> SlotFields(JsonElement value)
    {
        var fields = new List<string>();

        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                if (value.GetString() is { Length: > 0 } single)
                {
                    fields.Add(single);
                }

                break;
            case JsonValueKind.Array:
                foreach (var entry in value.EnumerateArray())
                {
                    CollectFields(entry, fields);
                }

                break;
            case JsonValueKind.Object:
                CollectFields(value, fields);
                break;
        }

        return fields;
    }

    /// <summary>Adds the field names one slot entry writes: its field, its columns, its range bounds, its group fields, its line columns, or the fields under its sections.</summary>
    /// <param name="entry">The slot entry to read.</param>
    /// <param name="fields">The field names collected so far, appended in place.</param>
    private static void CollectFields(JsonElement entry, List<string> fields)
    {
        switch (entry.ValueKind)
        {
            case JsonValueKind.String:
                if (entry.GetString() is { Length: > 0 } single)
                {
                    fields.Add(single);
                }

                return;
            case JsonValueKind.Object:
                break;
            default:
                return;
        }

        if (Str(entry, RecordFields.Field) is { Length: > 0 } field)
        {
            fields.Add(field);
        }

        if (entry.TryGetProperty("columns", out var columns) && columns.ValueKind == JsonValueKind.Array)
        {
            foreach (var column in columns.EnumerateArray())
            {
                if (column.ValueKind == JsonValueKind.String && column.GetString() is { Length: > 0 } name)
                {
                    fields.Add(name);
                }
                else if (Str(column, RecordFields.Field) is { Length: > 0 } columnField)
                {
                    fields.Add(columnField);
                }
            }
        }

        if (entry.TryGetProperty("range", out var range) && range.ValueKind == JsonValueKind.Object)
        {
            if (Str(range, RecordFields.From) is { Length: > 0 } from)
            {
                fields.Add(from);
            }

            if (Str(range, "to") is { Length: > 0 } to)
            {
                fields.Add(to);
            }
        }

        if (entry.TryGetProperty(RecordFields.Fields, out var grouped) && grouped.ValueKind == JsonValueKind.Array)
        {
            foreach (var groupedField in grouped.EnumerateArray())
            {
                if (groupedField.ValueKind == JsonValueKind.String && groupedField.GetString() is { Length: > 0 } name)
                {
                    fields.Add(name);
                }
                else if (groupedField.ValueKind == JsonValueKind.Object
                    && Str(groupedField, RecordFields.Field) is { Length: > 0 } objectField)
                {
                    fields.Add(objectField);
                }
            }
        }

        if (entry.TryGetProperty("sections", out var sections) && sections.ValueKind == JsonValueKind.Array)
        {
            foreach (var section in sections.EnumerateArray())
            {
                if (section.ValueKind == JsonValueKind.Object
                    && section.TryGetProperty(RecordFields.Fields, out var sectionFields)
                    && sectionFields.ValueKind == JsonValueKind.Array)
                {
                    foreach (var sectionField in sectionFields.EnumerateArray())
                    {
                        if (sectionField.ValueKind == JsonValueKind.String && sectionField.GetString() is { Length: > 0 } name)
                        {
                            fields.Add(name);
                        }
                        else if (sectionField.ValueKind == JsonValueKind.Object
                            && Str(sectionField, RecordFields.Field) is { Length: > 0 } sectionObjectField)
                        {
                            fields.Add(sectionObjectField);
                        }
                    }
                }
            }
        }
    }

    /// <summary>Reports each mode offer that resolves to no offered command use case.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The modes region.</param>
    /// <param name="value">The slot value.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModes(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        JsonElement value,
        List<Finding> findings)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var mode in value.EnumerateArray())
        {
            if (mode.ValueKind != JsonValueKind.Object
                || !mode.TryGetProperty(RecordFields.Offers, out var offers)
                || offers.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var offer in offers.EnumerateArray())
            {
                if (offer.ValueKind == JsonValueKind.String && offer.GetString() is { Length: > 0 } id)
                {
                    CheckUseCase(model, screen, region, id, "command", findings);
                }
            }
        }
    }

    /// <summary>Reports each settings group row target that resolves to no existing screen, like a list row target.</summary>
    /// <param name="model">The loaded project model that holds every screen.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The region whose slot holds the groups.</param>
    /// <param name="value">The slot value.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSettingGroupRowOpens(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        JsonElement value,
        List<Finding> findings)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var entry in value.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object
                && Str(entry, "rowOpens") is { Length: > 0 } rowOpens)
            {
                CheckSlotScreen(model, screen, region, rowOpens, findings);
            }
        }
    }

    /// <summary>Reports the queries, fields and row targets the queried composites of one slot name that do not resolve.</summary>
    /// <param name="model">The loaded project model that holds every use case and screen.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The region whose slot is read.</param>
    /// <param name="value">The slot value.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckComposite(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        JsonElement value,
        List<Finding> findings)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in value.EnumerateArray())
            {
                CheckCompositeEntry(model, screen, region, entry, findings);
            }

            return;
        }

        if (value.ValueKind == JsonValueKind.Object)
        {
            CheckCompositeEntry(model, screen, region, value, findings);
        }
    }

    /// <summary>Reports the query, fields and row target one queried composite entry names that do not resolve.</summary>
    /// <param name="model">The loaded project model that holds every use case and screen.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The region whose slot holds the entry.</param>
    /// <param name="entry">The composite entry to read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckCompositeEntry(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        JsonElement entry,
        List<Finding> findings)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (Str(entry, QueryField) is { Length: > 0 } query)
        {
            CheckUseCase(model, screen, region, query, "query", findings);
        }

        if (Str(entry, "command") is { Length: > 0 } command)
        {
            CheckUseCase(model, screen, region, command, "command", findings);
        }

        if (Str(entry, RecordFields.Field) is { Length: > 0 } field)
        {
            CheckField(model, screen, region, slots: default, entry: entry, field, inputs: false, findings);
        }

        if (entry.TryGetProperty("columns", out var columns) && columns.ValueKind == JsonValueKind.Array)
        {
            foreach (var column in columns.EnumerateArray())
            {
                string? columnField = column.ValueKind switch
                {
                    JsonValueKind.String => column.GetString(),
                    JsonValueKind.Object => Str(column, RecordFields.Field),
                    _ => null,
                };

                if (columnField is { Length: > 0 })
                {
                    CheckField(model, screen, region, slots: default, entry: entry, columnField, inputs: false, findings);
                }
            }
        }

        if (entry.TryGetProperty("series", out var series) && series.ValueKind == JsonValueKind.Array)
        {
            foreach (var point in series.EnumerateArray())
            {
                if (point.ValueKind == JsonValueKind.Object
                    && Str(point, RecordFields.Field) is { Length: > 0 } seriesField)
                {
                    CheckField(model, screen, region, slots: default, entry: entry, seriesField, inputs: false, findings);
                }
            }
        }

        if (Str(entry, "rowOpens") is { Length: > 0 } rowOpens)
        {
            CheckSlotScreen(model, screen, region, rowOpens, findings);
        }

        if (entry.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array)
        {
            foreach (var step in steps.EnumerateArray())
            {
                if (step.ValueKind == JsonValueKind.String && step.GetString() is { Length: > 0 } stepId)
                {
                    CheckSlotScreen(model, screen, region, stepId, findings);
                }
            }
        }
    }

    /// <summary>Reports one slot screen that resolves to no screen of the expected page type.</summary>
    /// <param name="model">The loaded project model that holds every screen.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The region whose slot names the screen.</param>
    /// <param name="id">The screen identifier the slot names, or null when the slot holds none.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSlotScreen(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        string? id,
        List<Finding> findings)
    {
        if (id is not { Length: > 0 })
        {
            return;
        }

        if (!model.ById.TryGetValue(id, out var target))
        {
            findings.Add(new Finding(
                "screen-slot-unresolved",
                $"Screen '{screen.Id}' names screen '{id}' in slot '{region.Name}', which no record holds.",
                screen.File, screen.Line, SubjectOf(screen)));
            return;
        }

        if (target.Type != RecordTypes.Screen)
        {
            findings.Add(new Finding(
                "screen-slot-unresolved",
                $"Screen '{screen.Id}' names '{id}' in slot '{region.Name}', which is a {target.Type}, not a screen.",
                screen.File, screen.Line, SubjectOf(screen)));
            return;
        }

        if (region.PageType is { Length: > 0 } expected
            && target.Field(RecordFields.PageType) is { Length: > 0 } actual
            && !string.Equals(actual, expected, StringComparison.Ordinal))
        {
            findings.Add(new Finding(
                "screen-slot-unresolved",
                $"Screen '{screen.Id}' names screen '{id}' in slot '{region.Name}', which is a '{actual}' page, not a '{expected}' page.",
                screen.File, screen.Line, SubjectOf(screen)));
        }
    }

    /// <summary>Reports one slot entry point that resolves to neither an existing screen nor an existing entry point.</summary>
    /// <param name="model">The loaded project model that holds every screen and entry point.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The region whose slot names the entry point.</param>
    /// <param name="id">The identifier the slot names.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSlotScreenOrEntryPoint(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        string id,
        List<Finding> findings)
    {
        if (!model.ById.TryGetValue(id, out var target)
            || (target.Type != RecordTypes.Screen && target.Type != RecordTypes.EntryPoint))
        {
            findings.Add(new Finding(
                "screen-slot-unresolved",
                $"Screen '{screen.Id}' names screen '{id}' in slot '{region.Name}', which no screen or entry point holds.",
                screen.File, screen.Line, SubjectOf(screen)));
        }
    }

    /// <summary>Reports one slot entry point that resolves to no entry point record.</summary>
    /// <param name="model">The loaded project model that holds every entry point.</param>
    /// <param name="screen">The screen record whose slot names the entry point.</param>
    /// <param name="region">The region whose slot names the entry point.</param>
    /// <param name="id">The identifier the slot names.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSlotEntryPoint(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        string id,
        List<Finding> findings)
    {
        if (!model.ById.TryGetValue(id, out var target)
            || target.Type != RecordTypes.EntryPoint)
        {
            findings.Add(new Finding(
                "screen-slot-unresolved",
                $"Screen '{screen.Id}' names entry point '{id}' in slot '{region.Name}', which no entry point holds.",
                screen.File, screen.Line, SubjectOf(screen)));
        }
    }

    /// <summary>Reports the fields one custom region names that its from use case contract does not carry.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <param name="screen">The screen record whose slot is read.</param>
    /// <param name="region">The custom region whose slot is read.</param>
    /// <param name="slots">The slots object holding the sibling regions.</param>
    /// <param name="value">The slot value.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckCustomFields(
        ProjectModel model,
        Record screen,
        PageTypeRegion region,
        JsonElement slots,
        JsonElement value,
        List<Finding> findings)
    {
        foreach (var field in SlotFields(value))
        {
            CheckField(model, screen, region, slots, entry: null, field, inputs: null, findings);
        }
    }

    /// <summary>The string entries of one slot array, skipping entries of another shape.</summary>
    /// <param name="value">The slot value.</param>
    /// <returns>The string entries of the array, or an empty list.</returns>
    private static List<string> StringsOf(JsonElement value) =>
        value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => entry.GetString()!)
                .Where(text => text.Length > 0)]
            : [];

    /// <summary>One string slot value, or null when the slot holds no string.</summary>
    /// <param name="value">The slot value.</param>
    /// <returns>The string value, or null.</returns>
    private static string? StringOf(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : null;

    /// <summary>The input field names a use case accepts: its input names with the row names under each list shape.</summary>
    /// <param name="useCase">The use case record whose inputs are read.</param>
    /// <returns>Each input field name, with row names, without duplicates.</returns>
    private static HashSet<string> InputNamesOf(Record useCase)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if (useCase.Raw.ValueKind != JsonValueKind.Object)
        {
            return names;
        }

        if (useCase.Raw.TryGetProperty(RecordFields.Inputs, out var inputs) && inputs.ValueKind == JsonValueKind.Array)
        {
            foreach (var input in inputs.EnumerateArray())
            {
                AddFieldAndRows(input, names);
            }
        }

        return names;
    }

    /// <summary>The output field names a use case returns: its output names with the group and row names under each list shape.</summary>
    /// <param name="useCase">The use case record whose outputs are read.</param>
    /// <returns>Each output field name, with group and row names, without duplicates.</returns>
    private static HashSet<string> OutputNamesOf(Record useCase)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if (useCase.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Outputs, out var output))
        {
            return names;
        }

        if (output.ValueKind == JsonValueKind.Array)
        {
            foreach (var field in output.EnumerateArray())
            {
                AddFieldAndRows(field, names);
            }
        }
        else if (output.ValueKind == JsonValueKind.Object
            && output.TryGetProperty(RecordFields.Include, out var include)
            && include.ValueKind == JsonValueKind.Object)
        {
            foreach (var group in include.EnumerateObject())
            {
                if (group.Value.ValueKind == JsonValueKind.Object
                    && group.Value.TryGetProperty(RecordFields.Fields, out var fields)
                    && fields.ValueKind == JsonValueKind.Array)
                {
                    foreach (var field in fields.EnumerateArray())
                    {
                        AddFieldAndRows(field, names);
                    }
                }
            }
        }

        return names;
    }

    /// <summary>Every field name a use case accepts or returns: its input names with the output names added.</summary>
    /// <param name="useCase">The use case record whose inputs and outputs are read.</param>
    /// <returns>Each input and output field name, with row names, without duplicates.</returns>
    private static HashSet<string> UnionNamesOf(Record useCase)
    {
        var names = InputNamesOf(useCase);
        names.UnionWith(OutputNamesOf(useCase));
        return names;
    }

    /// <summary>Adds one contract field's name with the row names under its list shape and the group names under its object shape, when it carries them.</summary>
    /// <param name="field">The input or output field object whose names are read.</param>
    /// <param name="names">The names collected so far, appended in place.</param>
    private static void AddFieldAndRows(JsonElement field, HashSet<string> names)
    {
        if (Str(field, RecordFields.Name) is { Length: > 0 } name)
        {
            names.Add(name);
        }

        if (field.ValueKind == JsonValueKind.Object
            && field.TryGetProperty(RecordFields.Items, out var items)
            && items.ValueKind == JsonValueKind.Object
            && items.TryGetProperty(RecordFields.Fields, out var leaves)
            && leaves.ValueKind == JsonValueKind.Array)
        {
            foreach (var leaf in leaves.EnumerateArray())
            {
                AddRowAndGroup(leaf, names);
            }
        }

        if (field.ValueKind == JsonValueKind.Object
            && string.Equals(Str(field, RecordFields.Type), "object", StringComparison.Ordinal)
            && field.TryGetProperty(RecordFields.Fields, out var group)
            && group.ValueKind == JsonValueKind.Array)
        {
            foreach (var leaf in group.EnumerateArray())
            {
                if (Str(leaf, RecordFields.Name) is { Length: > 0 } leafName)
                {
                    names.Add(leafName);
                }
            }
        }
    }

    /// <summary>Adds one list row's name with the group names under its object shape, when it carries one.</summary>
    /// <param name="row">The list row object whose names are read.</param>
    /// <param name="names">The names collected so far, appended in place.</param>
    private static void AddRowAndGroup(JsonElement row, HashSet<string> names)
    {
        if (Str(row, RecordFields.Name) is { Length: > 0 } leafName)
        {
            names.Add(leafName);
        }

        if (row.ValueKind == JsonValueKind.Object
            && string.Equals(Str(row, RecordFields.Type), "object", StringComparison.Ordinal)
            && row.TryGetProperty(RecordFields.Fields, out var group)
            && group.ValueKind == JsonValueKind.Array)
        {
            foreach (var leaf in group.EnumerateArray())
            {
                if (Str(leaf, RecordFields.Name) is { Length: > 0 } innerName)
                {
                    names.Add(innerName);
                }
            }
        }
    }
}
