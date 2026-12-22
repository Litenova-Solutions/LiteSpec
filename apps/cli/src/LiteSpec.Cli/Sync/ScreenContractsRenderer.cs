namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders one typed contract per screen as TypeScript: the screen id, route, advisory
///     archetype and its default page template, the typed href builder of the route, the offered
///     use-case ids, the required permission ids, and the typed href builder of each screen
///     the screen leads to, so a changed route parameter fails svelte-check. The file also exports
///     RowFor and FilterFor with one named row, filter, detail and form-field type per screen that carries
///     them, so a misspelled column, filter, fact or field key fails svelte-check at the route.
///     Every generated file opens with the standardized trace marker of each screen it carries:
///     <c>@implements</c> on the per-screen file, and one marker per screen on the shared module,
///     the barrel and the combined render.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenContractsRenderer
{
    /// <summary>One screen reached in one step: its id with the route its builder opens.</summary>
    /// <param name="Id">The target screen record id.</param>
    /// <param name="Route">The target screen route, or null when the target names no route.</param>
    public sealed record LeadsToTarget(string Id, string? Route);

    /// <summary>One column of a list screen: a field of the list query's rows and the table column kind its record type gives.</summary>
    /// <param name="Name">The output field name.</param>
    /// <param name="Kind">The column kind, one of the kinds the table helper accepts.</param>
    public sealed record ScreenColumn(string Name, string Kind);

    /// <summary>One filter of a list screen: a choice input of its list query and the choices it offers.</summary>
    /// <param name="Name">The input name.</param>
    /// <param name="Choices">The choices in record order.</param>
    public sealed record ScreenFilter(string Name, IReadOnlyList<string> Choices);

    /// <summary>The list facts of a list screen, read from its list query and its paging.</summary>
    /// <param name="Filters">The choice inputs of the query the caller sets, in record order.</param>
    /// <param name="Inputs">All caller inputs of the list query as form fields, in record order, or null when the query states none.</param>
    /// <param name="Identity">The output field that names a row, such as the expense identifier.</param>
    /// <param name="RowOpens">The detail screen a row opens, or null when no detail screen takes the identity as its route parameter.</param>
    /// <param name="DefaultLimit">The default page size of the query, or null when the query is not paged and the list shows every row it returns.</param>
    public sealed record ScreenList(
        IReadOnlyList<ScreenFilter> Filters,
        string Identity,
        string? RowOpens,
        int? DefaultLimit,
        IReadOnlyList<ScreenFormField>? Inputs = null);

    /// <summary>One fact of a detail screen: a scalar field of its read query and the kind its record type gives.</summary>
    /// <param name="Name">The output field name.</param>
    /// <param name="Kind">The fact kind, one of the kinds the table helper accepts.</param>
    public sealed record ScreenFact(string Name, string Kind);

    /// <summary>The detail facts of a detail screen, read from the query that reads the record.</summary>
    /// <param name="Read">The use-case id of the read query.</param>
    /// <param name="Identity">The route parameter that names the record.</param>
    /// <param name="Facts">The scalar output fields of the read query in record order.</param>
    public sealed record ScreenDetail(string Read, string Identity, IReadOnlyList<ScreenFact> Facts);

    /// <summary>One field of a form: a caller input of its command, with the control facts its record type states.</summary>
    /// <param name="Name">The input name.</param>
    /// <param name="Kind">The record type of the input, verbatim.</param>
    /// <param name="Required">Whether the command requires the input.</param>
    /// <param name="Choices">The choices of a choice field, in record order.</param>
    /// <param name="Identifies">The aggregate an id field references.</param>
    /// <param name="ContentTypes">The media types a file field accepts.</param>
    /// <param name="MaxSize">The largest file in bytes.</param>
    /// <param name="Fields">The fields of an object field, in record order.</param>
    /// <param name="Item">The item shape of a list field.</param>
    /// <param name="FromRoute">The route parameter that supplies a route-bound id field, or null when the caller sets it.</param>
    public sealed record ScreenFormField(
        string Name,
        string Kind,
        bool Required,
        IReadOnlyList<string>? Choices = null,
        string? Identifies = null,
        IReadOnlyList<string>? ContentTypes = null,
        long? MaxSize = null,
        IReadOnlyList<ScreenFormField>? Fields = null,
        ScreenFormField? Item = null,
        string? FromRoute = null);

    /// <summary>One command a screen offers, with the caller inputs it takes.</summary>
    /// <param name="Command">The use-case id of the command.</param>
    /// <param name="Fields">The caller inputs of the command in record order, without the identity the app mints.</param>
    public sealed record ScreenCommand(string Command, IReadOnlyList<ScreenFormField> Fields);

    /// <summary>The settings of a settings screen: one section for each command the screen offers, in record order.</summary>
    /// <param name="Sections">The commands with their fields, in record order.</param>
    public sealed record ScreenSettings(IReadOnlyList<ScreenCommand> Sections);

    /// <summary>The report of a report screen: the query it shows, its parameters and columns, and the commands it exports through.</summary>
    /// <param name="Query">The use-case id of the report query.</param>
    /// <param name="Parameters">The caller inputs of the query as form fields, in record order.</param>
    /// <param name="Columns">The columns of the query's list output in output order.</param>
    /// <param name="Exports">The offered command use-case ids in record order.</param>
    public sealed record ScreenReport(
        string Query,
        IReadOnlyList<ScreenFormField> Parameters,
        IReadOnlyList<ScreenColumn> Columns,
        IReadOnlyList<string> Exports);

    /// <summary>One decision branch of a workbench screen: its name, its display label and the use cases it offers.</summary>
    /// <param name="Name">The mode name.</param>
    /// <param name="Label">The mode display label.</param>
    /// <param name="Offers">The use-case ids the mode offers, in record order.</param>
    public sealed record ScreenMode(string Name, string Label, IReadOnlyList<string> Offers);

    /// <summary>The workbench of a workbench screen: the facts of the record it reads, and one decision for each command the screen offers.</summary>
    /// <param name="Detail">The detail facts of the read query and its route parameter, or null when the screen offers no read of one record.</param>
    /// <param name="Decisions">The offered commands in record order, each with its fields.</param>
    /// <param name="Modes">The decision branches the screen declares, in record order, or null when it declares none.</param>
    public sealed record ScreenWorkbench(
        ScreenDetail? Detail,
        IReadOnlyList<ScreenCommand> Decisions,
        IReadOnlyList<ScreenMode>? Modes = null);

    /// <summary>The entry point formats a frontend renders its tables with.</summary>
    /// <param name="Money">The money pattern name the entry point declares.</param>
    /// <param name="Moment">The moment pattern name the entry point declares.</param>
    public sealed record EntryPointFormats(string Money, string Moment);

    /// <summary>One rendered screen-contract file: its path relative to the frontend frame root and its TypeScript content.</summary>
    /// <param name="RelativePath">The POSIX path relative to the frame root, such as <c>screen-contracts/shared.generated.ts</c>.</param>
    /// <param name="Content">The file text with LF line endings.</param>
    public sealed record RenderedContractFile(string RelativePath, string Content);

    /// <summary>One use case offered by a screen, with its operation id, kind, refusal codes, and optional query key.</summary>
    /// <param name="UseCaseId">The use-case record identifier, such as use-case/lending.list-loans.</param>
    /// <param name="OperationId">The PascalCase OpenAPI operationId, such as ListLoans.</param>
    /// <param name="Kind">The use-case kind: query or command, or empty when inferred without model lookup.</param>
    /// <param name="Refusals">The declared refusal codes in identifier order.</param>
    /// <param name="QueryKey">The query key tuple segments for a query, or null for commands or when omitted.</param>
    public sealed record OfferedOperation(
        string UseCaseId,
        string OperationId,
        string Kind,
        IReadOnlyList<string> Refusals,
        IReadOnlyList<string>? QueryKey = null);

    /// <summary>One typed URL search parameter declared on a screen for generated route loaders.</summary>
    /// <param name="Name">The URL query parameter name.</param>
    /// <param name="Type">The parameter value type: <c>string</c>, <c>integer</c>, <c>boolean</c>, or <c>choice</c>.</param>
    /// <param name="Choices">The allowed choices when <c>Type</c> is <c>choice</c>, in record order, or null otherwise.</param>
    /// <param name="Default">The optional default value text when the parameter is absent from the URL, or null.</param>
    public sealed record ScreenSearchParameter(
        string Name,
        string Type,
        IReadOnlyList<string>? Choices = null,
        string? Default = null);

    /// <summary>One route parameter token parsed from a screen route template.</summary>
    /// <param name="Start">The zero-based start index of the token in the route string.</param>
    /// <param name="Length">The character length of the token in the route string.</param>
    /// <param name="Name">The extracted parameter name without brackets, braces, spread, or matcher.</param>
    /// <param name="Optional">True when the token is a SvelteKit optional <c>[[param]]</c> segment.</param>
    internal readonly record struct RouteParameterToken(int Start, int Length, string Name, bool Optional);

    /// <summary>One screen the contract file covers, with everything its contract binds.</summary>
    /// <param name="Id">The screen record id.</param>
    /// <param name="Route">The screen route, with {parameter} segments.</param>
    /// <param name="Archetype">The advisory intent family, or empty when the screen names none.</param>
    /// <param name="Template">The component name of the default page template the archetype maps to in the UI Registry.</param>
    /// <param name="Offers">The offered use-case ids in identifier order.</param>
    /// <param name="Permissions">The required permission ids in identifier order.</param>
    /// <param name="LeadsTo">The screens reached in one step with their routes, in identifier order.</param>
    /// <param name="States">The display states the screen declares besides its ready state, in record order.</param>
    /// <param name="Columns">The columns of the screen's list query in output order; null for a screen that is not a list.</param>
    /// <param name="List">The list facts of a list screen; null when the screen is not a list or its query names no row identity.</param>
    /// <param name="Detail">The detail facts of a detail screen; null when the screen is not a detail or offers no read query.</param>
    /// <param name="Form">The submitted command of a form or wizard screen; null when the screen is not one or offers no command.</param>
    /// <param name="Settings">The sections of a settings screen; null when the screen is not a settings screen.</param>
    /// <param name="Report">The report of a report screen; null when the screen is not a report or offers no query that is not a read of one record.</param>
    /// <param name="Workbench">The read facts and decisions of a workbench screen; null when the screen is not a workbench or offers no command, read or mode.</param>
    /// <param name="Forms">Every submitted command of a form or wizard screen in record order; null when the screen is not one or offers no command. Its first entry is also the form.</param>
    /// <param name="Reports">Every qualifying report query of a report screen in record order; null when the screen is not a report or offers none. Its first entry is also the report.</param>
    /// <param name="Operations">Per-offered-use-case operation metadata (operationId, kind, refusals, query key), or null when derived from offers alone.</param>
    /// <param name="Shell">The shell setting from the screen record, kept for call-site compatibility; shell emission no longer reads it.</param>
    /// <param name="Transport">The client data transport mode (<c>api-client</c> or <c>server-session</c>), or null for the default <c>api-client</c>.</param>
    /// <param name="OfflineCapable">True when the screen keeps an offline queue and hand-owned loader; otherwise false.</param>
    /// <param name="SearchParameters">The typed URL search parameters declared on the screen, in record order, or null when none.</param>
    public sealed record ScreenContract(
        string Id,
        string Route,
        string Archetype,
        string Template,
        IReadOnlyList<string> Offers,
        IReadOnlyList<string> Permissions,
        IReadOnlyList<LeadsToTarget> LeadsTo,
        IReadOnlyList<string> States,
        IReadOnlyList<ScreenColumn>? Columns = null,
        ScreenList? List = null,
        ScreenDetail? Detail = null,
        ScreenCommand? Form = null,
        ScreenSettings? Settings = null,
        ScreenReport? Report = null,
        ScreenWorkbench? Workbench = null,
        IReadOnlyList<ScreenCommand>? Forms = null,
        IReadOnlyList<ScreenReport>? Reports = null,
        IReadOnlyList<OfferedOperation>? Operations = null,
        string? Shell = null,
        string? Transport = null,
        bool OfflineCapable = false,
        IReadOnlyList<ScreenSearchParameter>? SearchParameters = null);

    /// <summary>
    ///     Maps a screen's archetype to the generated Svelte shell component name, returning a component
    ///     name when <paramref name="archetype"/> is one of <c>list</c>, <c>detail</c>, <c>form</c>, or
    ///     <c>settings</c>. Shells are generated by default for those archetypes; the
    ///     <paramref name="shell"/> setting no longer opts a screen in or out and is kept only for
    ///     existing call sites.
    /// </summary>
    /// <param name="archetype">The screen archetype.</param>
    /// <param name="shell">The raw <c>shell</c> setting from the screen record; ignored.</param>
    /// <returns>The generated shell component name, or null.</returns>
    public static string? ShellComponentOf(string? archetype, string? shell)
    {
        _ = shell;
        return archetype switch
        {
            "list" => "ListScreenShell",
            "detail" => "DetailScreenShell",
            "form" => "FormScreenShell",
            "settings" => "SettingsScreenShell",
            _ => null,
        };
    }

    /// <summary>Normalizes a screen's client data transport mode to <c>api-client</c> (default) or <c>server-session</c>.</summary>
    /// <param name="transport">The raw <c>transport</c> setting from the screen record, or null.</param>
    /// <returns><c>server-session</c> when specified; otherwise <c>api-client</c>.</returns>
    public static string TransportOf(string? transport) =>
        string.Equals(transport, "server-session", StringComparison.Ordinal)
            ? "server-session"
            : "api-client";

    /// <summary>
    ///     Maps the type of one record field to the table column kind a list shows it with. This is the only
    ///     place the mapping lives: money to money; decimal and integer to quantity; date, date-time and id to
    ///     themselves; a boolean and a choice that is the lifecycle state of the aggregate a query reads to
    ///     status; every other type, including duration, to text.
    /// </summary>
    /// <param name="recordType">The record field type, such as money or date-time.</param>
    /// <param name="isLifecycleState">Whether a choice field holds the lifecycle state of the aggregate the query reads.</param>
    /// <returns>The column kind text.</returns>
    public static string ColumnKindOf(string? recordType, bool isLifecycleState) =>
        recordType switch
        {
            "money" => "money",
            "decimal" or "integer" => "quantity",
            "date" => "date",
            "date-time" => "date-time",
            "id" => "id",
            "boolean" => "status",
            "choice" when isLifecycleState => "status",
            _ => "text",
        };

    /// <summary>
    ///     Renders every screen contract as TypeScript: one contract object per screen
    ///     under its record id, with a typed href builder per route, the columns of each
    ///     list screen, per-offered-use-case operation metadata, and the entry point formats of the frontend.
    /// </summary>
    /// <param name="screens">Every screen contract in route then identifier order.</param>
    /// <param name="formats">The entry point formats of the frontend, or null when its entry point declares none.</param>
    /// <param name="moneyWireAmount">Optional JSON wire format of money amounts: <c>string</c> (default) or <c>number</c>.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderTypeScript(
        IReadOnlyList<ScreenContract> screens,
        EntryPointFormats? formats = null,
        string? moneyWireAmount = null)
    {
        var amountType = string.Equals(moneyWireAmount, "number", StringComparison.OrdinalIgnoreCase)
            ? "number"
            : "string";
        var moneyType = $"{{ amount: {amountType}; currency: string }}";
        var ordered = screens
            .OrderBy(screen => screen.Route, StringComparer.Ordinal)
            .ThenBy(screen => screen.Id, StringComparer.Ordinal)
            .ToList();
        var lines = new List<string> { SyncNaming.HeaderLine };
        lines.AddRange(TraceLinesFor(ordered));

        if (formats is not null)
        {
            lines.Add("export const entryPointFormats = {");
            lines.Add($"  money: \"{SyncNaming.EscapeLiteral(formats.Money)}\",");
            lines.Add($"  moment: \"{SyncNaming.EscapeLiteral(formats.Moment)}\",");
            lines.Add("} as const;");
        }

        lines.Add("export const screens = {");

        foreach (var screen in ordered)
        {
            lines.Add($"  \"{SyncNaming.EscapeLiteral(screen.Id)}\": {{");
            lines.AddRange(ScreenBodyLines(screen));
            lines.Add("  },");
        }

        lines.Add("} as const;");
        lines.AddRange(SharedTypeLines(moneyType));
        lines.AddRange(TypedScreenTypeLines(ordered));

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The trace fallback marker id of a screen contract file that covers no screen: the provision the render follows.</summary>
    private const string TraceFallbackId = "litespec/core/model#sync-record-determined-code-from-the-records";

    /// <summary>The standardized top-of-file trace marker lines of one generated screen contract file: one <c>@implements</c> marker per screen the file carries or assembles, in contract order, or the single fallback marker when the file covers no screen.</summary>
    /// <param name="screens">Every screen contract the file covers, in contract order.</param>
    /// <returns>The marker lines.</returns>
    private static List<string> TraceLinesFor(IReadOnlyList<ScreenContract> screens)
    {
        var ids = screens
            .Select(screen => screen.Id)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return ids.Count == 0
            ? [$"/** @implements {TraceFallbackId} */"]
            : ids.Select(id => $"/** @implements {id} */").ToList();
    }

    /// <summary>The properties of one screen contract object, at the indentation of an object literal nested in the screens map.</summary>
    /// <param name="screen">The screen contract.</param>
    /// <returns>The property lines of the contract object, without its key or closing brace.</returns>
    private static List<string> ScreenBodyLines(ScreenContract screen)
    {
        var lines = new List<string>();
        var shellComponent = ShellComponentOf(screen.Archetype, screen.Shell);
        lines.Add($"    id: \"{SyncNaming.EscapeLiteral(screen.Id)}\",");
        lines.Add($"    route: \"{SyncNaming.EscapeLiteral(screen.Route)}\",");
        lines.Add($"    archetype: \"{SyncNaming.EscapeLiteral(screen.Archetype)}\",");
        lines.Add($"    template: \"{SyncNaming.EscapeLiteral(screen.Template)}\",");
        lines.Add(shellComponent is null
            ? "    shell: null,"
            : $"    shell: \"{SyncNaming.EscapeLiteral(shellComponent)}\",");
        lines.Add($"    transport: \"{TransportOf(screen.Transport)}\",");
        lines.Add($"    offlineCapable: {(screen.OfflineCapable ? "true" : "false")},");
        lines.AddRange(SearchParametersLines(screen.SearchParameters));
        lines.Add($"    href: {HrefBuilder(screen.Route)},");
        lines.Add($"    offers: [{OffersList(screen.Offers)}] as const,");
        lines.Add($"    permissions: [{OffersList(screen.Permissions)}] as const,");

        lines.Add($"    states: [{OffersList(screen.States)}] as const,");
        lines.AddRange(OperationsLines(OperationsOf(screen)));

        if (screen.Columns is not null)
        {
            lines.AddRange(ColumnsLines(screen.Columns));
        }

        if (screen.List is not null)
        {
            lines.AddRange(ListLines(screen.List));
        }

        if (screen.Detail is not null)
        {
            lines.AddRange(DetailLines(screen.Detail));
        }

        if (screen.Form is not null)
        {
            lines.AddRange(FormLines(screen.Form));
        }

        if (screen.Forms is { Count: > 0 } forms)
        {
            lines.AddRange(CommandListLines("forms", forms, "    "));
        }

        if (screen.Settings is not null)
        {
            lines.AddRange(SettingsLines(screen.Settings));
        }

        if (screen.Report is not null)
        {
            lines.AddRange(ReportLines(screen.Report));
        }

        if (screen.Reports is { Count: > 0 } reports)
        {
            lines.AddRange(ReportsLines(reports));
        }

        if (screen.Workbench is not null)
        {
            lines.AddRange(WorkbenchLines(screen.Workbench));
        }

        if (screen.LeadsTo.Count == 0)
        {
            lines.Add("    leadsTo: {} as const,");
        }
        else
        {
            lines.Add("    leadsTo: {");

            foreach (var target in screen.LeadsTo.OrderBy(entry => entry.Id, StringComparer.Ordinal))
            {
                lines.Add($"      \"{SyncNaming.EscapeLiteral(target.Id)}\": {HrefBuilder(target.Route)},");
            }

            lines.Add("    } as const,");
        }

        return lines;
    }

    /// <summary>The shared contract types every screen contract file carries: the screen id and contract types, the money and template values, and the row, filter and refusal helpers.</summary>
    /// <param name="moneyType">The TypeScript money value type text.</param>
    /// <returns>The shared type lines, in emission order.</returns>
    private static List<string> SharedTypeLines(string moneyType) =>
        [
            "export type ScreenId = keyof typeof screens;",
            "export type ScreenContract = (typeof screens)[ScreenId];",
            $"export type MoneyValue = {moneyType};",
            "export type TemplateValue = string | number | boolean | MoneyValue | null;",
            "export type ColumnValue<Kind extends string, Money = MoneyValue> =",
            "  Kind extends \"money\" ? Money | null :",
            "  Kind extends \"number\" ? number | null :",
            "  Kind extends \"quantity\" ? string | number | null :",
            "  Kind extends \"status\" ? string | boolean | null :",
            "  Kind extends \"id\" | \"date\" | \"date-time\" | \"text\" ? string | null :",
            "  TemplateValue;",
            "export type RowFor<",
            "  C extends { columns: readonly { name: string; kind: string }[] },",
            "  Money = MoneyValue",
            "> = {",
            "  [Col in C[\"columns\"][number] as Col[\"name\"]]: ColumnValue<Col[\"kind\"], Money>;",
            "};",
            "export type FilterFor<C extends { list: { filters: readonly { name: string }[] } }> =",
            "  C[\"list\"][\"filters\"][number][\"name\"];",
            "export type RefusalUnionFor<",
            "  C extends { operations: Record<string, { refusals: readonly string[] }> },",
            "  U extends keyof C[\"operations\"] = keyof C[\"operations\"]",
            "> = C[\"operations\"][U][\"refusals\"][number];",
        ];

    /// <summary>
    ///     Renders every screen contract as a split TypeScript file set, paths relative to the frontend
    ///     frame root: one module per screen holding its contract object and its named row, filter,
    ///     detail, form-field and refusal aliases, one shared module holding the entry point formats
    ///     and the shared contract types, and the thin compatibility barrel
    ///     <c>screen-contracts.generated.ts</c> assembling the <c>screens</c> map and re-exporting the
    ///     entry point formats and every shared and per-screen type, so existing imports keep working.
    ///     Every generated file carries the standardized <c>@implements</c> trace marker of each screen
    ///     it carries or assembles. The single-file monolith remains available from <see cref="RenderTypeScript" />.
    /// </summary>
    /// <param name="screens">Every screen contract in route then identifier order.</param>
    /// <param name="formats">The entry point formats of the frontend, or null when its entry point declares none.</param>
    /// <param name="moneyWireAmount">Optional JSON wire format of money amounts: <c>string</c> (default) or <c>number</c>.</param>
    /// <returns>The rendered files: the barrel first, then the shared module, then one module per screen in contract order.</returns>
    public static List<RenderedContractFile> RenderFiles(
        IReadOnlyList<ScreenContract> screens,
        EntryPointFormats? formats = null,
        string? moneyWireAmount = null)
    {
        var amountType = string.Equals(moneyWireAmount, "number", StringComparison.OrdinalIgnoreCase)
            ? "number"
            : "string";
        var moneyType = $"{{ amount: {amountType}; currency: string }}";
        var ordered = screens
            .OrderBy(screen => screen.Route, StringComparer.Ordinal)
            .ThenBy(screen => screen.Id, StringComparer.Ordinal)
            .ToList();
        var takenStems = new HashSet<string>(StringComparer.Ordinal);
        var takenVars = new HashSet<string>(StringComparer.Ordinal);
        var takenAliases = SharedAliasTaken();
        var perScreen = new List<(ScreenContract Screen, string Stem, string Var, List<string> AliasLines, List<string> AliasNames, HashSet<string> UsedShared)>();

        foreach (var screen in ordered)
        {
            var stem = SyncNaming.UniqueName(ScreenFileStem(screen.Id), takenStems);
            var variable = SyncNaming.UniqueName(SyncNaming.Camel(SyncNaming.SanitizeConstName(stem)) + "Contract", takenVars);
            var (aliasLines, aliasNames, usedShared) = AliasLinesFor(screen, $"typeof {variable}", takenAliases);
            perScreen.Add((screen, stem, variable, aliasLines, aliasNames, usedShared));
        }

        var files = new List<RenderedContractFile>
        {
            new("screen-contracts.generated.ts", BarrelText(perScreen, formats)),
            new("screen-contracts/shared.generated.ts", SharedText(ordered, formats, moneyType)),
        };

        foreach (var entry in perScreen)
        {
            files.Add(new($"screen-contracts/{entry.Stem}.generated.ts", PerScreenText(entry)));
        }

        return files;
    }

    /// <summary>The thin compatibility barrel of the split screen contracts: the screens map assembled from the per-screen contract objects, with the entry point formats and every shared and per-screen type re-exported.</summary>
    /// <param name="perScreen">Every screen with its file stem, contract variable, alias lines and alias names, in contract order.</param>
    /// <param name="formats">The entry point formats of the frontend, or null when its entry point declares none.</param>
    /// <returns>The barrel file text with LF line endings.</returns>
    private static string BarrelText(
        List<(ScreenContract Screen, string Stem, string Var, List<string> AliasLines, List<string> AliasNames, HashSet<string> UsedShared)> perScreen,
        EntryPointFormats? formats)
    {
        var lines = new List<string> { SyncNaming.HeaderLine };
        lines.AddRange(TraceLinesFor(perScreen.Select(entry => entry.Screen).ToList()));

        foreach (var entry in perScreen)
        {
            lines.Add($"import {{ {entry.Var} }} from \"./screen-contracts/{entry.Stem}.generated\";");
        }

        if (perScreen.Count > 0)
        {
            lines.Add("");
        }

        if (formats is not null)
        {
            lines.Add("export { entryPointFormats } from \"./screen-contracts/shared.generated\";");
        }

        lines.Add("export type { ColumnValue, FilterFor, MoneyValue, RefusalUnionFor, RowFor, ScreenContract, ScreenId, TemplateValue } from \"./screen-contracts/shared.generated\";");
        lines.Add("");
        lines.Add("export const screens = {");

        foreach (var entry in perScreen)
        {
            lines.Add($"  \"{SyncNaming.EscapeLiteral(entry.Screen.Id)}\": {entry.Var},");
        }

        lines.Add("} as const;");

        foreach (var entry in perScreen)
        {
            if (entry.AliasNames.Count > 0)
            {
                lines.Add("");
                lines.Add($"export type {{ {string.Join(", ", entry.AliasNames)} }} from \"./screen-contracts/{entry.Stem}.generated\";");
            }
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The shared module of the split screen contracts: the trace markers of every screen, a type-only import of the barrel screens map, the entry point formats when declared, and the shared contract types.</summary>
    /// <param name="screens">Every screen contract the shared types derive from, in contract order.</param>
    /// <param name="formats">The entry point formats of the frontend, or null when its entry point declares none.</param>
    /// <param name="moneyType">The TypeScript money value type text.</param>
    /// <returns>The shared module text with LF line endings.</returns>
    private static string SharedText(IReadOnlyList<ScreenContract> screens, EntryPointFormats? formats, string moneyType)
    {
        var lines = new List<string> { SyncNaming.HeaderLine };
        lines.AddRange(TraceLinesFor(screens));
        lines.Add("import type { screens } from \"../screen-contracts.generated\";");
        lines.Add("");

        if (formats is not null)
        {
            lines.Add("export const entryPointFormats = {");
            lines.Add($"  money: \"{SyncNaming.EscapeLiteral(formats.Money)}\",");
            lines.Add($"  moment: \"{SyncNaming.EscapeLiteral(formats.Moment)}\",");
            lines.Add("} as const;");
            lines.Add("");
        }

        lines.AddRange(SharedTypeLines(moneyType));

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The module of one screen of the split screen contracts: its contract object and its named aliases, importing the shared types its aliases use.</summary>
    /// <param name="entry">The screen with its file stem, contract variable, alias lines and alias names.</param>
    /// <returns>The per-screen module text with LF line endings.</returns>
    private static string PerScreenText(
        (ScreenContract Screen, string Stem, string Var, List<string> AliasLines, List<string> AliasNames, HashSet<string> UsedShared) entry)
    {
        var lines = new List<string> { SyncNaming.HeaderLine, $"/** @implements {entry.Screen.Id} */" };

        if (entry.UsedShared.Count > 0)
        {
            var sharedNames = entry.UsedShared.OrderBy(name => name, StringComparer.Ordinal);
            lines.Add($"import type {{ {string.Join(", ", sharedNames)} }} from \"./shared.generated\";");
            lines.Add("");
        }

        lines.Add($"export const {entry.Var} = {{");

        foreach (var line in ScreenBodyLines(entry.Screen))
        {
            lines.Add(line.StartsWith("  ", StringComparison.Ordinal) ? line[2..] : line);
        }

        lines.Add("} as const;");

        if (entry.AliasLines.Count > 0)
        {
            lines.Add("");
            lines.AddRange(entry.AliasLines);
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The file stem of one screen module: the record name after the screen prefix, lowercased with every non-alphanumeric character as a hyphen.</summary>
    /// <param name="screenId">The screen record id.</param>
    /// <returns>The file stem without extension.</returns>
    private static string ScreenFileStem(string screenId)
    {
        var tail = screenId.StartsWith("screen/", StringComparison.Ordinal)
            ? screenId["screen/".Length..]
            : screenId[(screenId.LastIndexOf('/') + 1)..];
        var built = new System.Text.StringBuilder(tail.Length);

        foreach (var character in tail)
        {
            built.Append(char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : '-');
        }

        var stem = built.ToString().Trim('-');

        return stem.Length == 0 ? "screen" : stem;
    }

    /// <summary>
    ///     The named row, filter, detail and form-field types of the screens: one alias per
    ///     fact kind a screen carries, derived from its contract entry, so a misspelled column,
    ///     filter, fact or field key fails svelte-check at the route that names it.
    /// </summary>
    /// <param name="screens">Every screen contract in route then identifier order.</param>
    /// <returns>The alias lines, in screen order.</returns>
    private static List<string> TypedScreenTypeLines(IReadOnlyList<ScreenContract> screens)
    {
        var taken = SharedAliasTaken();
        var lines = new List<string>();

        foreach (var screen in screens)
        {
            var contractOf = $"(typeof screens)[\"{SyncNaming.EscapeLiteral(screen.Id)}\"]";
            var (aliasLines, _, _) = AliasLinesFor(screen, contractOf, taken);
            lines.AddRange(aliasLines);
        }

        return lines;
    }

    /// <summary>The alias names the shared contract types already take, so a per-screen alias never shadows one.</summary>
    /// <returns>The seeded taken-name set.</returns>
    private static HashSet<string> SharedAliasTaken() =>
        new(StringComparer.Ordinal)
        {
            "MoneyValue",
            "TemplateValue",
            "ColumnValue",
            "RowFor",
            "FilterFor",
            "RefusalUnionFor",
            "ScreenId",
            "ScreenContract",
        };

    /// <summary>The named row, filter, detail, form-field and refusal aliases of one screen, derived from the given contract expression.</summary>
    /// <param name="screen">The screen contract.</param>
    /// <param name="contractOf">The TypeScript expression naming the screen contract type.</param>
    /// <param name="taken">The alias names already taken, appended in place.</param>
    /// <returns>The alias lines, the alias names in order, and the shared type names the aliases use.</returns>
    private static (List<string> Lines, List<string> Names, HashSet<string> UsedShared) AliasLinesFor(
        ScreenContract screen,
        string contractOf,
        HashSet<string> taken)
    {
        var lines = new List<string>();
        var names = new List<string>();
        var usedShared = new HashSet<string>(StringComparer.Ordinal);
        var baseName = ScreenTypeBaseName(screen.Id);

        if (screen.Columns is not null)
        {
            var rowName = SyncNaming.UniqueName(baseName + "Row", taken);
            names.Add(rowName);
            usedShared.Add("RowFor");
            lines.Add($"export type {rowName} = RowFor<{contractOf}>;");
        }

        if (screen.Report is not null)
        {
            var rowName = SyncNaming.UniqueName(baseName + "Row", taken);
            names.Add(rowName);
            usedShared.Add("RowFor");
            lines.Add($"export type {rowName} = RowFor<{contractOf}[\"report\"]>;");
        }

        if (screen.List is not null)
        {
            var filterName = SyncNaming.UniqueName(baseName + "Filter", taken);
            names.Add(filterName);
            usedShared.Add("FilterFor");
            lines.Add($"export type {filterName} = FilterFor<{contractOf}>;");
        }

        if (screen.Detail is not null)
        {
            var detailName = SyncNaming.UniqueName(baseName + "Detail", taken);
            names.Add(detailName);
            usedShared.Add("TemplateValue");
            lines.Add($"export type {detailName} = Record<{contractOf}[\"detail\"][\"facts\"][number][\"name\"], TemplateValue>;");
        }

        if (screen.Workbench?.Detail is not null)
        {
            var detailName = SyncNaming.UniqueName(baseName + "Detail", taken);
            names.Add(detailName);
            usedShared.Add("TemplateValue");
            lines.Add($"export type {detailName} = Record<{contractOf}[\"workbench\"][\"facts\"][number][\"name\"], TemplateValue>;");
        }

        if (screen.Form is not null)
        {
            var fieldName = SyncNaming.UniqueName(baseName + "FormField", taken);
            names.Add(fieldName);
            lines.Add($"export type {fieldName} = {contractOf}[\"form\"][\"fields\"][number][\"name\"];");
        }

        if ((screen.Operations?.Count ?? screen.Offers.Count) > 0)
        {
            var refusalName = SyncNaming.UniqueName(baseName + "Refusals", taken);
            names.Add(refusalName);
            usedShared.Add("RefusalUnionFor");
            lines.Add($"export type {refusalName} = RefusalUnionFor<{contractOf}>;");
        }

        return (lines, names, usedShared);
    }

    /// <summary>The PascalCase base of one screen's named types: the record name after the last dot of its id, or Screen when no word survives.</summary>
    /// <param name="screenId">The screen record id.</param>
    /// <returns>The type base name.</returns>
    private static string ScreenTypeBaseName(string screenId)
    {
        var dot = screenId.LastIndexOf('.');
        var name = dot >= 0 ? screenId[(dot + 1)..] : screenId[(screenId.LastIndexOf('/') + 1)..];
        var baseName = SyncNaming.SanitizeConstName(name);

        return baseName == "Value" ? "Screen" : baseName;
    }

    /// <summary>The route parameters one route names: each <c>{name}</c> or SvelteKit <c>[name]</c>, <c>[[name]]</c>, <c>[name=matcher]</c>, <c>[...rest]</c> parameter in first-use order.</summary>
    /// <param name="route">The screen route, or null when the target names no route.</param>
    /// <returns>The distinct parameter names in first-use order, or empty for a fixed route.</returns>
    internal static List<string> RouteParameters(string? route)
    {
        var parameters = new List<string>();

        if (route is null)
        {
            return parameters;
        }

        foreach (var token in ParseRouteParameterTokens(route))
        {
            if (!parameters.Contains(token.Name, StringComparer.Ordinal))
            {
                parameters.Add(token.Name);
            }
        }

        return parameters;
    }

    /// <summary>Parses every route parameter token (<c>{param}</c>, <c>[param]</c>, <c>[[param]]</c>, <c>[param=matcher]</c>, <c>[...rest]</c>) in left-to-right order.</summary>
    /// <param name="route">The route template text.</param>
    /// <returns>The parsed tokens in order of appearance.</returns>
    internal static List<RouteParameterToken> ParseRouteParameterTokens(string route)
    {
        var tokens = new List<RouteParameterToken>();
        var index = 0;

        while (index < route.Length)
        {
            if (route[index] == '{')
            {
                var close = route.IndexOf('}', index + 1);

                if (close > index + 1)
                {
                    var name = route[(index + 1)..close].Trim();

                    if (name.Length > 0)
                    {
                        tokens.Add(new RouteParameterToken(index, close - index + 1, name, Optional: false));
                        index = close + 1;
                        continue;
                    }
                }
            }
            else if (route[index] == '[')
            {
                if (index + 1 < route.Length && route[index + 1] == '[')
                {
                    var closeOptional = route.IndexOf("]]", index + 2, StringComparison.Ordinal);

                    if (closeOptional > index + 2)
                    {
                        var name = ExtractSvelteParameterName(route[(index + 2)..closeOptional]);

                        if (name.Length > 0)
                        {
                            tokens.Add(new RouteParameterToken(index, closeOptional + 2 - index, name, Optional: true));
                            index = closeOptional + 2;
                            continue;
                        }
                    }
                }
                else
                {
                    var close = route.IndexOf(']', index + 1);

                    if (close > index + 1)
                    {
                        var name = ExtractSvelteParameterName(route[(index + 1)..close]);

                        if (name.Length > 0)
                        {
                            tokens.Add(new RouteParameterToken(index, close + 1 - index, name, Optional: false));
                            index = close + 1;
                            continue;
                        }
                    }
                }
            }

            index++;
        }

        return tokens;
    }

    /// <summary>Extracts the parameter name from a SvelteKit parameter body, stripping leading <c>...</c> rest syntax and trailing <c>=matcher</c>.</summary>
    /// <param name="raw">The raw parameter body inside <c>[...]</c> or <c>[[...]]</c>.</param>
    /// <returns>The normalized parameter name, or empty when none survives.</returns>
    private static string ExtractSvelteParameterName(string raw)
    {
        var trimmed = raw.Trim();

        if (trimmed.StartsWith("...", StringComparison.Ordinal))
        {
            trimmed = trimmed[3..];
        }

        var equals = trimmed.IndexOf('=');

        if (equals >= 0)
        {
            trimmed = trimmed[..equals];
        }

        return trimmed.Trim();
    }

    /// <summary>The href builder expression of one route: a fixed string, or a params function.</summary>
    /// <param name="route">The route the builder opens, or null for an unresolvable target.</param>
    /// <returns>The TypeScript arrow function text.</returns>
    private static string HrefBuilder(string? route)
    {
        if (route is null)
        {
            return "(): string => \"\"";
        }

        var tokens = ParseRouteParameterTokens(route);

        if (tokens.Count == 0)
        {
            return $"(): string => \"{SyncNaming.EscapeLiteral(route)}\"";
        }

        var paramOptionality = new Dictionary<string, bool>(StringComparer.Ordinal);
        var paramOrder = new List<string>();

        foreach (var token in tokens)
        {
            var tsName = ParamName(token.Name);

            if (paramOptionality.TryGetValue(tsName, out var existingOptional))
            {
                paramOptionality[tsName] = existingOptional && token.Optional;
            }
            else
            {
                paramOptionality[tsName] = token.Optional;
                paramOrder.Add(tsName);
            }
        }

        var allOptional = paramOrder.All(name => paramOptionality[name]);
        var signature = string.Join(
            "; ",
            paramOrder.Select(name => $"{name}{(paramOptionality[name] ? "?" : "")}: string | number"));
        var paramDecl = allOptional
            ? $"params?: {{ {signature} }}"
            : $"params: {{ {signature} }}";
        var built = new System.Text.StringBuilder();
        var cursor = 0;

        foreach (var token in tokens)
        {
            var tsName = ParamName(token.Name);
            var optionalSegment = token.Optional
                && token.Start > cursor
                && route[token.Start - 1] == '/'
                && (token.Start + token.Length == route.Length || route[token.Start + token.Length] == '/');

            if (optionalSegment)
            {
                var fallback = cursor == 0 && token.Start == 1 && token.Start + token.Length == route.Length
                    ? "/"
                    : "";
                built.Append(EscapeTemplate(route[cursor..(token.Start - 1)]));
                built.Append("${params?.");
                built.Append(tsName);
                built.Append(" !== undefined && params.");
                built.Append(tsName);
                built.Append(" !== \"\" ? `/${params.");
                built.Append(tsName);
                built.Append("}` : \"");
                built.Append(fallback);
                built.Append("\"}");
            }
            else if (token.Optional)
            {
                built.Append(EscapeTemplate(route[cursor..token.Start]));
                built.Append("${params?.");
                built.Append(tsName);
                built.Append(" ?? \"\"}");
            }
            else
            {
                built.Append(EscapeTemplate(route[cursor..token.Start]));
                built.Append("${params.");
                built.Append(tsName);
                built.Append('}');
            }

            cursor = token.Start + token.Length;
        }

        built.Append(EscapeTemplate(route[cursor..]));
        return $"({paramDecl}): string => `{built}`";
    }

    /// <summary>Resolves the offered operations of a screen from explicit metadata or from its declared offers and blocks.</summary>
    /// <param name="screen">The screen contract.</param>
    /// <returns>The offered operations ordered by use-case id.</returns>
    private static List<OfferedOperation> OperationsOf(ScreenContract screen)
    {
        if (screen.Operations is not null)
        {
            var explicitOps = new List<OfferedOperation>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (var op in screen.Operations.OrderBy(entry => entry.UseCaseId, StringComparer.Ordinal))
            {
                if (seen.Add(op.UseCaseId))
                {
                    var refusals = op.Refusals
                        .Where(code => !string.IsNullOrWhiteSpace(code))
                        .Distinct(StringComparer.Ordinal)
                        .OrderBy(code => code, StringComparer.Ordinal)
                        .ToList();
                    explicitOps.Add(op with { Refusals = refusals });
                }
            }

            return explicitOps;
        }

        var queryIds = new HashSet<string>(StringComparer.Ordinal);
        var commandIds = new HashSet<string>(StringComparer.Ordinal);

        if (screen.Detail is not null)
        {
            queryIds.Add(screen.Detail.Read);
        }

        if (screen.Workbench?.Detail is not null)
        {
            queryIds.Add(screen.Workbench.Detail.Read);
        }

        if (screen.Report is not null)
        {
            queryIds.Add(screen.Report.Query);

            foreach (var exportId in screen.Report.Exports)
            {
                commandIds.Add(exportId);
            }
        }

        if (screen.Reports is not null)
        {
            foreach (var report in screen.Reports)
            {
                queryIds.Add(report.Query);

                foreach (var exportId in report.Exports)
                {
                    commandIds.Add(exportId);
                }
            }
        }

        if (screen.Form is not null)
        {
            commandIds.Add(screen.Form.Command);
        }

        if (screen.Forms is not null)
        {
            foreach (var form in screen.Forms)
            {
                commandIds.Add(form.Command);
            }
        }

        if (screen.Settings is not null)
        {
            foreach (var section in screen.Settings.Sections)
            {
                commandIds.Add(section.Command);
            }
        }

        if (screen.Workbench is not null)
        {
            foreach (var decision in screen.Workbench.Decisions)
            {
                commandIds.Add(decision.Command);
            }
        }

        var inferred = new List<OfferedOperation>();

        foreach (var offer in screen.Offers.Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal))
        {
            var kind = queryIds.Contains(offer)
                ? "query"
                : commandIds.Contains(offer)
                    ? "command"
                    : screen.List is not null && screen.Offers.Count == 1
                        ? "query"
                        : "";
            var (module, name) = SplitUseCaseId(offer);
            var operationId = SyncNaming.SanitizeConstName(name);
            IReadOnlyList<string>? queryKey = kind == "query" && module.Length > 0 && name.Length > 0
                ? [module, name]
                : null;

            inferred.Add(new OfferedOperation(offer, operationId, kind, [], queryKey));
        }

        return inferred;
    }

    /// <summary>Splits a use-case id (<c>use-case/module.name</c>) into module and name segments.</summary>
    /// <param name="useCaseId">The use-case identifier.</param>
    /// <returns>The module and name segments, or empty module and raw id when not structured.</returns>
    private static (string Module, string Name) SplitUseCaseId(string useCaseId)
    {
        if (LiteSpec.Model.Identifiers.TrySplit(useCaseId, out _, out var module, out var name)
            && name.Length > 0)
        {
            return (module ?? "", name);
        }

        var slash = useCaseId.LastIndexOf('/');
        var tail = slash >= 0 ? useCaseId[(slash + 1)..] : useCaseId;
        var dot = tail.IndexOf('.');

        return dot > 0
            ? (tail[..dot], tail[(dot + 1)..])
            : ("", tail);
    }

    /// <summary>Renders the <c>operations</c> map of one screen: per offered use case, its operationId, kind, refusals, and optional queryKey.</summary>
    /// <param name="operations">The offered operations ordered by use-case id.</param>
    /// <returns>The lines of the operations property.</returns>
    private static List<string> OperationsLines(List<OfferedOperation> operations)
    {
        if (operations.Count == 0)
        {
            return ["    operations: {} as const,"];
        }

        var lines = new List<string> { "    operations: {" };

        foreach (var op in operations)
        {
            lines.Add($"      \"{SyncNaming.EscapeLiteral(op.UseCaseId)}\": {{");
            lines.Add($"        operationId: \"{SyncNaming.EscapeLiteral(op.OperationId)}\",");

            if (op.Kind.Length > 0)
            {
                lines.Add($"        kind: \"{SyncNaming.EscapeLiteral(op.Kind)}\",");
            }

            lines.Add($"        refusals: [{OffersList(op.Refusals)}] as const,");

            if (op.QueryKey is { Count: > 0 } queryKey)
            {
                lines.Add($"        queryKey: [{OffersList(queryKey)}] as const,");
            }

            lines.Add("      },");
        }

        lines.Add("    } as const,");
        return lines;
    }

    /// <summary>The columns line block of one screen: one object per column in output order.</summary>
    /// <param name="columns">The columns in output order.</param>
    /// <param name="indent">The indentation of the property.</param>
    /// <returns>The lines of the columns property.</returns>
    private static List<string> ColumnsLines(IReadOnlyList<ScreenColumn> columns, string indent = "    ")
    {
        if (columns.Count == 0)
        {
            return [$"{indent}columns: [] as const,"];
        }

        var lines = new List<string> { $"{indent}columns: [" };

        foreach (var column in columns)
        {
            lines.Add($"{indent}  {{ name: \"{SyncNaming.EscapeLiteral(column.Name)}\", kind: \"{SyncNaming.EscapeLiteral(column.Kind)}\" }},");
        }

        lines.Add($"{indent}] as const,");
        return lines;
    }

    /// <summary>The list block of one list screen: its filters, its typed caller inputs, row identity, row target and default page size.</summary>
    /// <param name="list">The list facts of the screen.</param>
    /// <returns>The lines of the list property.</returns>
    private static List<string> ListLines(ScreenList list)
    {
        var lines = new List<string> { "    list: {" };

        if (list.Filters.Count == 0)
        {
            lines.Add("      filters: [] as const,");
        }
        else
        {
            lines.Add("      filters: [");

            foreach (var filter in list.Filters)
            {
                lines.Add($"        {{ name: \"{SyncNaming.EscapeLiteral(filter.Name)}\", choices: [{OffersList(filter.Choices)}] as const }},");
            }

            lines.Add("      ] as const,");
        }

        lines.AddRange(FieldsLines("inputs", list.Inputs ?? [], "      "));
        lines.Add($"      identity: \"{SyncNaming.EscapeLiteral(list.Identity)}\",");
        lines.Add(list.RowOpens is null
            ? "      rowOpens: null,"
            : $"      rowOpens: \"{SyncNaming.EscapeLiteral(list.RowOpens)}\",");
        lines.Add($"      defaultLimit: {(list.DefaultLimit is { } limit ? limit.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null")},");
        lines.Add("    } as const,");
        return lines;
    }

    /// <summary>The detail block of one detail screen: its read query, the route parameter that names the record, and its facts.</summary>
    /// <param name="detail">The detail facts of the screen.</param>
    /// <returns>The lines of the detail property.</returns>
    private static List<string> DetailLines(ScreenDetail detail)
    {
        var lines = new List<string> { "    detail: {" };
        lines.AddRange(DetailBodyLines(detail, "      "));
        lines.Add("    } as const,");
        return lines;
    }

    /// <summary>The read, identity and facts properties of a record read, shared by the detail and workbench blocks.</summary>
    /// <param name="detail">The detail facts of the screen.</param>
    /// <param name="indent">The indentation of the properties.</param>
    /// <returns>The lines of the properties.</returns>
    private static List<string> DetailBodyLines(ScreenDetail detail, string indent)
    {
        var lines = new List<string>
        {
            $"{indent}read: \"{SyncNaming.EscapeLiteral(detail.Read)}\",",
            $"{indent}identity: \"{SyncNaming.EscapeLiteral(detail.Identity)}\",",
        };

        if (detail.Facts.Count == 0)
        {
            lines.Add($"{indent}facts: [] as const,");
        }
        else
        {
            lines.Add($"{indent}facts: [");

            foreach (var fact in detail.Facts)
            {
                lines.Add($"{indent}  {{ name: \"{SyncNaming.EscapeLiteral(fact.Name)}\", kind: \"{SyncNaming.EscapeLiteral(fact.Kind)}\" }},");
            }

            lines.Add($"{indent}] as const,");
        }

        return lines;
    }

    /// <summary>The form block of one form or wizard screen: the command it submits and the fields the caller sets.</summary>
    /// <param name="form">The submitted command.</param>
    /// <returns>The lines of the form property.</returns>
    private static List<string> FormLines(ScreenCommand form)
    {
        var lines = new List<string> { "    form: {" };
        lines.AddRange(CommandBodyLines(form, "      "));
        lines.Add("    } as const,");
        return lines;
    }

    /// <summary>The settings block of one settings screen: one section for each command it offers.</summary>
    /// <param name="settings">The settings of the screen.</param>
    /// <returns>The lines of the settings property.</returns>
    private static List<string> SettingsLines(ScreenSettings settings)
    {
        var lines = new List<string> { "    settings: {" };
        lines.AddRange(CommandListLines("sections", settings.Sections, "      "));
        lines.Add("    } as const,");
        return lines;
    }

    /// <summary>The report block of one report screen: its query, parameters, columns and exports.</summary>
    /// <param name="report">The report of the screen.</param>
    /// <returns>The lines of the report property.</returns>
    private static List<string> ReportLines(ScreenReport report)
    {
        var lines = new List<string> { "    report: {" };
        lines.AddRange(ReportBodyLines(report, "      "));
        lines.Add("    } as const,");
        return lines;
    }

    /// <summary>Every report of one report screen in record order, each with its query, parameters, columns and exports.</summary>
    /// <param name="reports">The reports of the screen in record order.</param>
    /// <returns>The lines of the reports property.</returns>
    private static List<string> ReportsLines(IReadOnlyList<ScreenReport> reports)
    {
        if (reports.Count == 0)
        {
            return ["    reports: [] as const,"];
        }

        var lines = new List<string> { "    reports: [" };

        foreach (var report in reports)
        {
            lines.Add("      {");
            lines.AddRange(ReportBodyLines(report, "        "));
            lines.Add("      },");
        }

        lines.Add("    ] as const,");
        return lines;
    }

    /// <summary>The query, parameters, columns and exports properties of one report, at one indentation.</summary>
    /// <param name="report">The report.</param>
    /// <param name="indent">The indentation of the properties.</param>
    /// <returns>The lines of the properties.</returns>
    private static List<string> ReportBodyLines(ScreenReport report, string indent)
    {
        var lines = new List<string>
        {
            $"{indent}query: \"{SyncNaming.EscapeLiteral(report.Query)}\",",
        };
        lines.AddRange(FieldsLines("parameters", report.Parameters, indent));
        lines.AddRange(ColumnsLines(report.Columns, indent));
        lines.Add(report.Exports.Count == 0
            ? $"{indent}exports: [] as const,"
            : $"{indent}exports: [{OffersList(report.Exports)}] as const,");
        return lines;
    }

    /// <summary>The workbench block of one workbench screen: the facts of its read when it offers one, one decision for each command it offers, and its declared modes.</summary>
    /// <param name="workbench">The workbench of the screen.</param>
    /// <returns>The lines of the workbench property.</returns>
    private static List<string> WorkbenchLines(ScreenWorkbench workbench)
    {
        var lines = new List<string> { "    workbench: {" };

        if (workbench.Detail is not null)
        {
            lines.AddRange(DetailBodyLines(workbench.Detail, "      "));
        }

        lines.AddRange(CommandListLines("decisions", workbench.Decisions, "      "));

        if (workbench.Modes is { Count: > 0 } modes)
        {
            lines.AddRange(ModesLines(modes, "      "));
        }

        lines.Add("    } as const,");
        return lines;
    }

    /// <summary>The decision branches of one workbench screen: one object per mode with its name, label and offers.</summary>
    /// <param name="modes">The modes in record order.</param>
    /// <param name="indent">The indentation of the property.</param>
    /// <returns>The lines of the modes property.</returns>
    private static List<string> ModesLines(IReadOnlyList<ScreenMode> modes, string indent)
    {
        if (modes.Count == 0)
        {
            return [$"{indent}modes: [] as const,"];
        }

        var lines = new List<string> { $"{indent}modes: [" };

        foreach (var mode in modes)
        {
            lines.Add(
                $"{indent}  {{ name: \"{SyncNaming.EscapeLiteral(mode.Name)}\", label: \"{SyncNaming.EscapeLiteral(mode.Label)}\", offers: [{OffersList(mode.Offers)}] as const }},");
        }

        lines.Add($"{indent}] as const,");
        return lines;
    }

    /// <summary>The lines of a command's command and fields properties, at one indentation.</summary>
    /// <param name="command">The command with its fields.</param>
    /// <param name="indent">The indentation of the properties.</param>
    /// <returns>The lines of the properties.</returns>
    private static List<string> CommandBodyLines(ScreenCommand command, string indent)
    {
        var lines = new List<string> { $"{indent}command: \"{SyncNaming.EscapeLiteral(command.Command)}\"," };
        lines.AddRange(FieldsLines("fields", command.Fields, indent));
        return lines;
    }

    /// <summary>A named array of commands, each an object with its command and fields.</summary>
    /// <param name="key">The property name.</param>
    /// <param name="commands">The commands in record order.</param>
    /// <param name="indent">The indentation of the property.</param>
    /// <returns>The lines of the property.</returns>
    private static List<string> CommandListLines(string key, IReadOnlyList<ScreenCommand> commands, string indent)
    {
        if (commands.Count == 0)
        {
            return [$"{indent}{key}: [] as const,"];
        }

        var lines = new List<string> { $"{indent}{key}: [" };

        foreach (var command in commands)
        {
            lines.Add($"{indent}  {{");
            lines.AddRange(CommandBodyLines(command, indent + "    "));
            lines.Add($"{indent}  }},");
        }

        lines.Add($"{indent}] as const,");
        return lines;
    }

    /// <summary>A named array of form fields, one object literal per field.</summary>
    /// <param name="key">The property name.</param>
    /// <param name="fields">The fields in record order.</param>
    /// <param name="indent">The indentation of the property.</param>
    /// <returns>The lines of the property.</returns>
    private static List<string> FieldsLines(string key, IReadOnlyList<ScreenFormField> fields, string indent)
    {
        if (fields.Count == 0)
        {
            return [$"{indent}{key}: [] as const,"];
        }

        var lines = new List<string> { $"{indent}{key}: [" };

        foreach (var field in fields)
        {
            lines.Add($"{indent}  {FieldLiteral(field)},");
        }

        lines.Add($"{indent}] as const,");
        return lines;
    }

    /// <summary>One form field as a single TypeScript object literal, with the properties its record type states and nothing else.</summary>
    /// <param name="field">The form field.</param>
    /// <returns>The object literal text.</returns>
    private static string FieldLiteral(ScreenFormField field)
    {
        var parts = new List<string>
        {
            $"name: \"{SyncNaming.EscapeLiteral(field.Name)}\"",
            $"kind: \"{SyncNaming.EscapeLiteral(field.Kind)}\"",
            $"required: {(field.Required ? "true" : "false")}",
        };

        if (field.Choices is { Count: > 0 } choices)
        {
            parts.Add($"choices: [{OffersList(choices)}]");
        }

        if (field.Identifies is { Length: > 0 } identifies)
        {
            parts.Add($"identifies: \"{SyncNaming.EscapeLiteral(identifies)}\"");
        }

        if (field.ContentTypes is { Count: > 0 } contentTypes)
        {
            parts.Add($"contentTypes: [{OffersList(contentTypes)}]");
        }

        if (field.MaxSize is { } maxSize)
        {
            parts.Add($"maxSize: {maxSize.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        }

        if (field.Fields is { Count: > 0 } fields)
        {
            parts.Add($"fields: [{string.Join(", ", fields.Select(FieldLiteral))}]");
        }

        if (field.Item is { } item)
        {
            parts.Add($"item: {FieldLiteral(item)}");
        }

        if (field.FromRoute is { Length: > 0 } fromRoute)
        {
            parts.Add($"fromRoute: \"{SyncNaming.EscapeLiteral(fromRoute)}\"");
        }

        return "{ " + string.Join(", ", parts) + " }";
    }

    /// <summary>Renders the <c>searchParameters</c> array of one screen: empty tuple when absent, or one typed descriptor per declared parameter.</summary>
    /// <param name="parameters">The search parameters in record order, or null when none.</param>
    /// <returns>The lines of the searchParameters property.</returns>
    private static List<string> SearchParametersLines(IReadOnlyList<ScreenSearchParameter>? parameters)
    {
        if (parameters is not { Count: > 0 })
        {
            return ["    searchParameters: [] as const,"];
        }

        var lines = new List<string> { "    searchParameters: [" };

        foreach (var parameter in parameters)
        {
            lines.Add($"      {SearchParameterLiteral(parameter)},");
        }

        lines.Add("    ] as const,");
        return lines;
    }

    /// <summary>Formats one typed URL search parameter descriptor as a single TypeScript object literal.</summary>
    /// <param name="parameter">The search parameter descriptor.</param>
    /// <returns>The object literal text.</returns>
    private static string SearchParameterLiteral(ScreenSearchParameter parameter)
    {
        var type = string.IsNullOrWhiteSpace(parameter.Type) ? "string" : parameter.Type;
        var parts = new List<string>
        {
            $"name: \"{SyncNaming.EscapeLiteral(parameter.Name)}\"",
            $"type: \"{SyncNaming.EscapeLiteral(type)}\"",
        };

        if (string.Equals(type, "choice", StringComparison.Ordinal) && parameter.Choices is { Count: > 0 } choices)
        {
            parts.Add($"choices: [{OffersList(choices)}]");
        }

        if (parameter.Default is { Length: > 0 } defaultValue)
        {
            parts.Add($"default: \"{SyncNaming.EscapeLiteral(defaultValue)}\"");
        }

        return "{ " + string.Join(", ", parts) + " }";
    }

    /// <summary>
    ///     The size in bytes of one record file size limit such as "5 MB". The record writes the limit as a number
    ///     and a unit of B, KB, MB or GB; the contract carries bytes.
    /// </summary>
    /// <param name="text">The record limit text, or null when the field names none.</param>
    /// <returns>The limit in bytes, or null when the text is absent or not a limit.</returns>
    public static long? MaxSizeBytesOf(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var match = System.Text.RegularExpressions.Regex.Match(text, "^([0-9]+(?:\\.[0-9]+)?) (B|KB|MB|GB)$");

        if (!match.Success)
        {
            return null;
        }

        var multiplier = match.Groups[2].Value switch
        {
            "KB" => 1024m,
            "MB" => 1024m * 1024m,
            "GB" => 1024m * 1024m * 1024m,
            _ => 1m,
        };
        var bytes = decimal.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) * multiplier;

        return bytes > long.MaxValue ? null : (long)decimal.Truncate(bytes);
    }

    /// <summary>The quoted literal list of one identifier array.</summary>
    /// <param name="ids">The identifiers in order.</param>
    /// <returns>The comma-separated quoted literals.</returns>
    private static string OffersList(IReadOnlyList<string> ids) =>
        string.Join(", ", ids.Select(id => $"\"{SyncNaming.EscapeLiteral(id)}\""));

    /// <summary>The TypeScript parameter name of one route parameter: alphanumerics kept, the rest underscored.</summary>
    /// <param name="parameter">The raw {name} segment body.</param>
    /// <returns>A valid identifier for the params object.</returns>
    private static string ParamName(string parameter)
    {
        var built = new System.Text.StringBuilder(parameter.Length);

        foreach (var character in parameter)
        {
            built.Append(char.IsLetterOrDigit(character) || character is '_' or '$' ? character : '_');
        }

        var name = built.ToString();

        if (name.Length == 0)
        {
            return "param";
        }

        return char.IsDigit(name[0]) ? "_" + name : name;
    }

    /// <summary>Escapes fixed route text for a TypeScript template literal.</summary>
    /// <param name="text">The fixed route text.</param>
    /// <returns>The escaped template body.</returns>
    private static string EscapeTemplate(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("`", "\\`", StringComparison.Ordinal)
            .Replace("${", "\\${", StringComparison.Ordinal);
}
