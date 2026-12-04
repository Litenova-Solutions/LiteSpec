using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The FormPage route renderer: the page file and the load file of a form screen. A
///     create form holds its field values in local state and sends them through the
///     command of its module entry point; an edit form reads its record through the
///     load query first and sends the edited values through the same command. Every
///     label reads through the dictionary, and the route passes one form region per
///     FormPage prop. Section titles and field labels come from the dictionary
///     under the sections region.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed class FormPageRouteRenderer : IScreenRouteRenderer
{
    /// <summary>Gets the page type name the renderer writes.</summary>
    public string PageType => "FormPage";

    /// <summary>Renders the route of one form screen from its record and the built model.</summary>
    /// <param name="screen">The screen record holding the page type slots.</param>
    /// <param name="model">The built project model holding the use cases and screens the slots name.</param>
    /// <param name="type">The page type definition the screen follows.</param>
    /// <param name="frontend">The frontend paths the route reads.</param>
    /// <returns>The two rendered files with their frontend-relative paths.</returns>
    public GeneratedRoute Render(Record screen, ProjectModel model, PageTypeDefinition type, FrontendInfo frontend) =>
        Render(FormSlots.From(screen, model), type, frontend);

    /// <summary>Renders the route of one form screen: its page file and its load file.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="type">The page type definition the screen follows.</param>
    /// <param name="frontend">The frontend paths the route reads.</param>
    /// <returns>The two rendered files with their frontend-relative paths.</returns>
    public static GeneratedRoute Render(FormSlots screen, PageTypeDefinition type, FrontendInfo frontend)
    {
        if (screen.CommandModule.Length == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' fills FormPage without a command use case in its slots.");
        }

        var svelte = string.Join('\n', SvelteLines(screen)) + "\n";
        var typescript = string.Join('\n', TypeScriptLines(screen)) + "\n";

        return new GeneratedRoute(
            ScreenRouteRenderers.RouteFile(screen.Route, "+page.svelte"), svelte,
            ScreenRouteRenderers.RouteFile(screen.Route, "+page.ts"), typescript);
    }

    /// <summary>Whether the screen edits through its load query, rather than creating from blank fields.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>True when the load region names a query use case.</returns>
    static bool HasLoad(FormSlots screen) => screen.QueryModule.Length > 0;

    /// <summary>Whether the screen fills a field from a lookup query: choices, a proposal or line choices.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>True when the screen names an options or suggestedBy lookup.</returns>
    static bool HasLookups(FormSlots screen) =>
        (screen.Choices ?? []).Count > 0 || (screen.Proposals ?? []).Count > 0 || (screen.LineChoices ?? []).Count > 0;

    /// <summary>One distinct lookup query of a form screen: the options helper with the inputs the route passes.</summary>
    /// <param name="Module">The module the query lives in.</param>
    /// <param name="Options">The query options helper name.</param>
    /// <param name="Inputs">The query inputs with their value source, in input order.</param>
    sealed record LookupQuery(string Module, string Options, IReadOnlyList<ScreenSlotLookup.SlotLookupInput> Inputs);

    /// <summary>The distinct lookup queries one form screen reads: each options and suggestion query once, in first-use order.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The lookup queries with their inputs.</returns>
    static List<LookupQuery> DistinctLookups(FormSlots screen)
    {
        var lookups = new List<LookupQuery>();

        void Add(string module, string options, IReadOnlyList<ScreenSlotLookup.SlotLookupInput> inputs)
        {
            if (lookups.All(candidate => !string.Equals(candidate.Options, options, StringComparison.Ordinal)))
            {
                lookups.Add(new LookupQuery(module, options, inputs));
            }
        }

        foreach (var choice in screen.Choices ?? [])
        {
            Add(choice.QueryModule, choice.QueryOptions, choice.Inputs);
        }

        foreach (var proposal in screen.Proposals ?? [])
        {
            Add(proposal.QueryModule, proposal.QueryOptions, proposal.Inputs);
        }

        foreach (var line in screen.LineChoices ?? [])
        {
            Add(line.QueryModule, line.QueryOptions, line.Inputs);
        }

        return lookups;
    }

    /// <summary>The query base name behind query options: the options name without its QueryOptions suffix.</summary>
    /// <param name="options">The query options helper name.</param>
    /// <returns>The base name.</returns>
    static string QueryBase(string options) =>
        options.EndsWith("QueryOptions", StringComparison.Ordinal)
            ? options.Substring(0, options.Length - "QueryOptions".Length)
            : options;

    /// <summary>The query result name of one lookup: the camelCase base the derived rows and proposals read.</summary>
    /// <param name="queryBase">The query base name.</param>
    /// <returns>The result name.</returns>
    static string LookupResult(string queryBase) => Camel(queryBase);

    /// <summary>The rows name of one lookup: the camelCase base with a Rows suffix.</summary>
    /// <param name="queryBase">The query base name.</param>
    /// <returns>The rows name.</returns>
    static string LookupRows(string queryBase) => Camel(queryBase) + "Rows";

    /// <summary>The value expression of one lookup input: the route const, the loaded record field, or the form field.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="input">The lookup input with its value source.</param>
    /// <returns>The Svelte expression reading the input value.</returns>
    static string LookupInputValue(FormSlots screen, ScreenSlotLookup.SlotLookupInput input) =>
        input.Source switch
        {
            "route" => Camel(input.Reference),
            "loaded" => HasLoad(screen) ? $"record.data?.{input.Reference} ?? \"\"" : "\"\"",
            _ => input.Reference,
        };

    /// <summary>The choices expression of one field: the lookup rows mapped to the value the command receives with the label the reader reads.</summary>
    /// <param name="choice">The resolved field choice.</param>
    /// <returns>The Svelte expression reading the choice options.</returns>
    static string ChoicesExpression(ScreenSlotLookup.SlotFieldChoice choice) =>
        $"{LookupRows(QueryBase(choice.QueryOptions))}.map((row) => ({{ value: String(row.{choice.Value} ?? \"\"), label: String(row.{choice.Label} ?? \"\") }}))";

    /// <summary>The choices expression of one line column: the lookup rows mapped to the value the command receives with the label the reader reads.</summary>
    /// <param name="choice">The resolved line choice.</param>
    /// <returns>The Svelte expression reading the choice options.</returns>
    static string LineChoicesExpression(ScreenSlotLookup.SlotLineChoice choice) =>
        $"{LookupRows(QueryBase(choice.QueryOptions))}.map((row) => ({{ value: String(row.{choice.Value} ?? \"\"), label: String(row.{choice.Label} ?? \"\") }}))";

    /// <summary>The field choice of one section field, or null when the field holds no options lookup.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="field">The section field name.</param>
    /// <returns>The resolved choice, or null.</returns>
    static ScreenSlotLookup.SlotFieldChoice? ChoiceOf(FormSlots screen, string field) =>
        (screen.Choices ?? []).FirstOrDefault(choice => string.Equals(choice.Field, field, StringComparison.Ordinal));

    /// <summary>Whether one section field fills from a proposal query until the reader edits it.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="field">The section field name.</param>
    /// <returns>True for a field a suggestion query proposes.</returns>
    static bool HasProposal(FormSlots screen, string field) =>
        (screen.Proposals ?? []).Any(proposal => string.Equals(proposal.Field, field, StringComparison.Ordinal));

    /// <summary>The proposal of one section field, or null when the field holds no suggestion lookup.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="field">The section field name.</param>
    /// <returns>The resolved proposal, or null.</returns>
    static ScreenSlotLookup.SlotFieldProposal? ProposalOf(FormSlots screen, string field) =>
        (screen.Proposals ?? []).FirstOrDefault(proposal => string.Equals(proposal.Field, field, StringComparison.Ordinal));

    /// <summary>The line choice of one lines column, or null when the column holds no options lookup.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="linesField">The collection field holding the lines.</param>
    /// <param name="column">The item input field.</param>
    /// <returns>The resolved line choice, or null.</returns>
    static ScreenSlotLookup.SlotLineChoice? LineChoiceOf(FormSlots screen, string linesField, string column) =>
        (screen.LineChoices ?? []).FirstOrDefault(choice =>
            string.Equals(choice.LinesField, linesField, StringComparison.Ordinal)
            && string.Equals(choice.Column, column, StringComparison.Ordinal));

    /// <summary>Whether a lookup query reads the page address: an input filled from a route parameter.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>True when a lookup input fills from the route.</returns>
    static bool LookupUsesRoute(FormSlots screen) =>
        DistinctLookups(screen).Any(lookup => lookup.Inputs.Any(input => string.Equals(input.Source, "route", StringComparison.Ordinal)));

    /// <summary>The lookup lines of one form screen: each options and suggestion query with its rows, proposals and fill effects.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The script lines reading the lookup queries.</returns>
    static List<string> LookupLines(FormSlots screen)
    {
        var lines = new List<string>();

        foreach (var lookup in DistinctLookups(screen))
        {
            var queryBase = QueryBase(lookup.Options);
            var result = LookupResult(queryBase);
            var argument = lookup.Inputs.Count == 0
                ? ""
                : "{ " + string.Join(", ", lookup.Inputs.Select(input => $"{input.Name}: {LookupInputValue(screen, input)}")) + " }";

            lines.Add($"  const {result} = createQuery(() => {lookup.Options}({argument}));");
        }

        foreach (var lookup in DistinctLookups(screen))
        {
            var queryBase = QueryBase(lookup.Options);
            var result = LookupResult(queryBase);

            var rowMapper = (screen.Choices ?? [])
                .Where(choice => string.Equals(choice.QueryOptions, lookup.Options, StringComparison.Ordinal))
                .Select(choice => choice.RowMapper)
                .FirstOrDefault(mapper => mapper.Length > 0)
                ?? (screen.LineChoices ?? [])
                    .Where(choice => string.Equals(choice.QueryOptions, lookup.Options, StringComparison.Ordinal))
                    .Select(choice => choice.RowMapper)
                    .FirstOrDefault(mapper => mapper.Length > 0)
                ?? "";

            if (rowMapper.Length == 0)
            {
                continue;
            }

            var items = (screen.Choices ?? [])
                .Where(choice => string.Equals(choice.QueryOptions, lookup.Options, StringComparison.Ordinal))
                .Select(choice => choice.Items)
                .FirstOrDefault(items => items.Length > 0)
                ?? (screen.LineChoices ?? [])
                    .Where(choice => string.Equals(choice.QueryOptions, lookup.Options, StringComparison.Ordinal))
                    .Select(choice => choice.Items)
                    .FirstOrDefault(items => items.Length > 0)
                ?? "";

            if (items.Length == 0)
            {
                continue;
            }

            lines.Add($"  const {LookupRows(queryBase)} = $derived({rowMapper}({result}.data?.{Camel(items)} ?? []));");
        }

        foreach (var proposal in screen.Proposals ?? [])
        {
            var queryBase = QueryBase(proposal.QueryOptions);
            var result = LookupResult(queryBase);

            lines.Add($"  const {proposal.Field}Proposal = $derived(String({result}.data?.{proposal.ProposalField} ?? \"\"));");
        }

        if ((screen.Proposals ?? []).Count > 0)
        {
            lines.Add("");
        }

        foreach (var proposal in screen.Proposals ?? [])
        {
            if (HasLoad(screen))
            {
                lines.Add($"  $effect(() => {{ if (draft.{proposal.Field} === undefined && {proposal.Field}Proposal !== \"\") draft.{proposal.Field} = {proposal.Field}Proposal; }});");
            }
            else
            {
                lines.Add($"  let {proposal.Field}Touched = $state(false);");
                lines.Add($"  $effect(() => {{ if (!{proposal.Field}Touched && {proposal.Field}Proposal !== \"\") {proposal.Field} = {proposal.Field}Proposal; }});");
            }
        }

        if ((screen.Proposals ?? []).Count > 0)
        {
            lines.Add("");
        }

        return lines;
    }

    /// <summary>The page file lines of one form screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The page file lines.</returns>
    static List<string> SvelteLines(FormSlots screen)
    {
        var cancel = ScreenRouteRenderers.PageAddress(screen.Id, screen.Route, screen.CancelHref);
        var lines = new List<string>
        {
            $"<!-- Generated by litespec sync from {screen.Id}. Edit the screen record, not this file. -->",
            "<script lang=\"ts\">",
            "  import { goto } from \"$app/navigation\";",
            "  import { resolve } from \"$app/paths\";",
            "  import { FormPage } from \"@litespec/ui-svelte\";",
        };

        lines.InsertRange(1, ScreenRouteMark.Lines(screen.Id));

        if (NeedsPage(screen, cancel))
        {
            lines.Add("  import { page } from \"$app/state\";");
        }

        if (HasLoad(screen))
        {
            lines.Add("  import { createQuery, useQueryClient } from \"@tanstack/svelte-query\";");
        }
        else if (HasLookups(screen))
        {
            lines.Add("  import { createQuery } from \"@tanstack/svelte-query\";");
        }

        lines.AddRange(ModuleImportLines(screen));
        lines.Add("  import { readerWords } from \"#lib/app/i18n/reader-words.svelte.ts\";");
        lines.Add("");
        lines.Add("  const words = readerWords();");
        lines.Add($"  const screen = $derived(words.current.screens[\"{screen.ScreenName}\"]);");
        lines.Add("");

        if (HasLoad(screen))
        {
            if (LoadParamLine(screen) is { } paramLine)
            {
                lines.Add(paramLine);
            }

            lines.Add($"  const loadOptions = {screen.QueryOptions}({LoadArgument(screen)});");
            lines.Add("  const queryClient = useQueryClient();");
            lines.Add("  const record = createQuery(() => loadOptions);");

            if (FieldVars(screen).Count > 0)
            {
                lines.Add("");
                lines.Add("  let draft = $state<Record<string, string>>({});");
            }
        }
        else if (HasLookups(screen) && LookupUsesRoute(screen))
        {
            if (LoadParamLine(screen) is { } lookupParamLine)
            {
                lines.Add(lookupParamLine);
            }
        }

        foreach (var field in FieldVars(screen))
        {
            var loaded = HasLoad(screen) && screen.LoadedFields.Contains(field, StringComparer.Ordinal);

            lines.Add((HasLoad(screen), loaded, IsBoolean(screen, field)) switch
            {
                (true, true, true) => $"  const {field} = $derived(draft.{field} === undefined ? Boolean(record.data?.{field}) : draft.{field} === \"true\");",
                (true, true, false) => $"  const {field} = $derived(draft.{field} ?? String(record.data?.{field} ?? \"\"));",
                (true, false, true) => $"  const {field} = $derived(draft.{field} === \"true\");",
                (true, false, false) => $"  const {field} = $derived(draft.{field} ?? \"\");",
                (false, _, true) => $"  let {field} = $state(false);",
                (false, _, false) => $"  let {field} = $state(\"\");",
            });
        }

        if (FieldVars(screen).Count > 0)
        {
            lines.Add("");
        }

        lines.AddRange(LookupLines(screen));

        if (screen.Lines is not null)
        {
            lines.Add("  let lineRows = $state<Record<string, string | null>[]>([]);");
            lines.Add("");
        }

        if (screen.Variants.Count > 0)
        {
            lines.Add("  let chosenVariant = $state<string | null>(null);");
            lines.Add("");
        }

        lines.Add("  let failed = $state(false);");
        lines.Add("  let submitting = $state(false);");
        lines.Add("");

        lines.AddRange(SubmitLines(screen, screen.CommandMethod, screen.CommandInputs, "submit"));

        foreach (var variant in screen.Variants)
        {
            lines.AddRange(SubmitLines(screen, variant.CommandMethod, variant.CommandInputs, Camel(variant.Value)));
        }

        lines.Add("</script>");
        lines.Add("");
        lines.Add("<svelte:head>");
        lines.Add("  <title>{screen.title}</title>");
        lines.Add("  <meta name=\"robots\" content=\"noindex\" />");
        lines.Add("</svelte:head>");
        lines.Add("");
        lines.Add("<FormPage");
        lines.Add("  title={screen.title}");
        lines.Add("  command={{ label: screen.command, onSelect: () => void submit(), disabled: submitting }}");
        lines.Add($"  cancelTo={{{{ label: screen.cancelTo, href: {cancel} }}}}");
        lines.Add("  sections={[");
        lines.AddRange(SectionLines(screen, screen.Sections));
        lines.Add("  ]}");

        if (screen.Lines is not null)
        {
            lines.AddRange(FormLinesLines(screen, screen.Lines));
        }

        if (screen.Variants.Count > 0)
        {
            lines.AddRange(VariantsLines(screen));
        }

        lines.Add(StateLine(screen));
        lines.Add("  errorText={screen.failed}");
        lines.AddRange(OnRetryLines(screen));
        lines.Add("/>");

        return lines;
    }

    /// <summary>The load file lines of one form screen: the detail prefetch through the parent cache for an edit form, or an empty load for a create form.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The load file lines.</returns>
    static List<string> TypeScriptLines(FormSlots screen)
    {
        if (!HasLoad(screen))
        {
            return
            [
                $"// Generated by litespec sync from {screen.Id}. Edit the screen record, not this file.",
                "import type { PageLoad } from \"./$types\";",
                "",
                "export const load: PageLoad = async () => {",
                "  return {};",
                "};",
            ];
        }

        return
        [
            $"// Generated by litespec sync from {screen.Id}. Edit the screen record, not this file.",
            "import { noop } from \"@tanstack/svelte-query\";",
            $"import {{ {screen.QueryOptions} }} from \"#lib/modules/{screen.QueryModule}/index.ts\";",
            "import type { PageLoad } from \"./$types\";",
            "",
            ScreenRouteRenderers.RouteParameters(screen.Route).Count > 0
                ? "export const load: PageLoad = async ({ params, parent }) => {"
                : "export const load: PageLoad = async ({ parent }) => {",
            "  const { queryClient } = await parent();",
            $"  const options = {screen.QueryOptions}({LoadParamsArgument(screen)});",
            "  await queryClient.query({ queryKey: options.queryKey, queryFn: options.queryFn }).catch(noop);",
            "  return {};",
            "};",
        ];
    }

    /// <summary>The module import lines one form page reads: the command of the base kind and of each variant, with the load query options of an edit form, grouped by module.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The import lines.</returns>
    static List<string> ModuleImportLines(FormSlots screen)
    {
        var helpers = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        AddHelper(helpers, screen.CommandModule, screen.CommandMethod);

        foreach (var variant in screen.Variants)
        {
            AddHelper(helpers, variant.CommandModule, variant.CommandMethod);
        }

        if (HasLoad(screen))
        {
            AddHelper(helpers, screen.QueryModule, screen.QueryOptions);
        }

        foreach (var lookup in DistinctLookups(screen))
        {
            AddHelper(helpers, lookup.Module, lookup.Options);
        }

        foreach (var choice in screen.Choices ?? [])
        {
            if (choice.RowMapper.Length > 0)
            {
                AddHelper(helpers, choice.QueryModule, choice.RowMapper);
            }
        }

        foreach (var line in screen.LineChoices ?? [])
        {
            if (line.RowMapper.Length > 0)
            {
                AddHelper(helpers, line.QueryModule, line.RowMapper);
            }
        }

        var lines = new List<string>();

        foreach (var (module, names) in helpers)
        {
            lines.Add("  import {");

            foreach (var name in names)
            {
                lines.Add($"    {name},");
            }

            lines.Add($"  }} from \"#lib/modules/{module}/index.ts\";");
        }

        return lines;
    }

    /// <summary>Records one module helper in its module group.</summary>
    /// <param name="helpers">The helper names by module.</param>
    /// <param name="module">The module the helper reads.</param>
    /// <param name="name">The helper name.</param>
    static void AddHelper(SortedDictionary<string, SortedSet<string>> helpers, string module, string name)
    {
        if (!helpers.TryGetValue(module, out var names))
        {
            names = new SortedSet<string>(StringComparer.Ordinal);
            helpers[module] = names;
        }

        names.Add(name);
    }

    /// <summary>The route parameter lines of an edit form: one const per address parameter the load query reads, or null with a fixed address.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The parameter lines, or null.</returns>
    static string? LoadParamLine(FormSlots screen)
    {
        var parameters = ScreenRouteRenderers.RouteParameters(screen.Route);

        if (parameters.Count == 0)
        {
            return null;
        }

        return string.Join(
            '\n',
            parameters.Select(parameter => $"  const {Camel(parameter)} = page.params.{parameter} ?? \"\";"));
    }

    /// <summary>The load query argument of an edit form: each address parameter keyed by input name, or nothing with a fixed address.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The argument expression.</returns>
    static string LoadArgument(FormSlots screen)
    {
        var parameters = ScreenRouteRenderers.RouteParameters(screen.Route);

        return parameters.Count > 0
            ? "{ " + string.Join(", ", parameters.Select(Camel)) + " }"
            : "";
    }

    /// <summary>The load query argument of an edit form loader: each address parameter read from the load params, or nothing with a fixed address.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The argument expression.</returns>
    static string LoadParamsArgument(FormSlots screen)
    {
        var parameters = ScreenRouteRenderers.RouteParameters(screen.Route);

        return parameters.Count > 0
            ? "{ " + string.Join(", ", parameters.Select(parameter => $"{Camel(parameter)}: params.{parameter}")) + " }"
            : "";
    }

    /// <summary>Whether the page reads its address parameters: the cancel target or a supplied input fills from the current page.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="cancel">The cancel target address expression.</param>
    /// <returns>True when the page script reads the page parameters.</returns>
    static bool NeedsPage(FormSlots screen, string cancel) =>
        cancel.Contains("page.params", StringComparison.Ordinal)
        || (HasLoad(screen) && ScreenRouteRenderers.RouteParameters(screen.Route).Count > 0)
        || ((screen.Choices ?? []).Count + (screen.Proposals ?? []).Count + (screen.LineChoices ?? []).Count > 0 && ScreenRouteRenderers.RouteParameters(screen.Route).Count > 0)
        || screen.CommandInputs.Any(input => input.PageParam is not null)
        || screen.Variants.Any(variant => variant.CommandInputs.Any(input => input.PageParam is not null));

    /// <summary>The supplied input names of one form screen: every identifier the address parameters supply.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The supplied input names.</returns>
    static HashSet<string> SuppliedNames(FormSlots screen)
    {
        var supplied = new HashSet<string>(StringComparer.Ordinal);

        foreach (var input in screen.CommandInputs)
        {
            if (input.PageParam is not null)
            {
                supplied.Add(input.Name);
            }
        }

        foreach (var variant in screen.Variants)
        {
            foreach (var input in variant.CommandInputs)
            {
                if (input.PageParam is not null)
                {
                    supplied.Add(input.Name);
                }
            }
        }

        return supplied;
    }

    /// <summary>The field state names of one form screen: the typed section fields of the base kind and of each variant, in slot order without repeats.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The field names.</returns>
    static List<string> FieldVars(FormSlots screen)
    {
        var supplied = SuppliedNames(screen);
        var fields = new List<string>();

        foreach (var section in screen.Sections)
        {
            AddFields(fields, section.Fields, supplied);
        }

        foreach (var variant in screen.Variants)
        {
            foreach (var section in variant.Sections)
            {
                AddFields(fields, section.Fields, supplied);
            }
        }

        return fields;
    }

    /// <summary>Records the typed field names a section reads that no earlier section read.</summary>
    /// <param name="fields">The field names read so far.</param>
    /// <param name="listed">The section field names.</param>
    /// <param name="supplied">The identifier inputs the address supplies, which get no text field.</param>
    static void AddFields(List<string> fields, IReadOnlyList<string> listed, HashSet<string> supplied)
    {
        foreach (var field in listed)
        {
            if (!supplied.Contains(field) && !fields.Contains(field, StringComparer.Ordinal))
            {
                fields.Add(field);
            }
        }
    }

    /// <summary>Whether a form field fills a boolean command input, which the form draws as a checkbox holding a boolean.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="field">The section field name.</param>
    /// <returns>True for a boolean input.</returns>
    static bool IsBoolean(FormSlots screen, string field) =>
        screen.FieldTypes.TryGetValue(field, out var type) && string.Equals(type, "boolean", StringComparison.Ordinal);

    /// <summary>The FormPage field kind of one section field: a select for a field with choices, a checkbox for a boolean input, a date field for a date input, and a text field for any other.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="field">The section field name.</param>
    /// <returns>The field kind.</returns>
    static string FieldKind(FormSlots screen, string field) =>
        ChoiceOf(screen, field) is not null
            ? "select"
            : screen.FieldTypes.TryGetValue(field, out var type)
                ? type switch
                {
                    "boolean" => "checkbox",
                    "date" => "date",
                    _ => "text",
                }
                : "text";

    /// <summary>The sections prop entries of one section list: the dictionary title with one text input per field, omitting a section whose fields the route supplies.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="sections">The slot sections.</param>
    /// <returns>The entry lines.</returns>
    static List<string> SectionLines(FormSlots screen, IReadOnlyList<ScreenSlotLookup.SlotSection> sections)
    {
        var supplied = SuppliedNames(screen);
        var lines = new List<string>();

        foreach (var section in sections)
        {
            var key = SectionKey(section.Title);
            var visible = section.Fields.Where(field => !supplied.Contains(field)).ToList();

            if (visible.Count == 0)
            {
                continue;
            }

            lines.Add("    {");
            lines.Add($"      title: screen.sections.{key}.title,");
            lines.Add("      fields: [");

            foreach (var field in visible)
            {
                lines.Add("        {");
                lines.Add($"          kind: \"{FieldKind(screen, field)}\",");
                lines.Add($"          id: \"{SyncNaming.EscapeLiteral(field)}\",");
                lines.Add($"          label: screen.sections.{key}.{field},");

                if (ChoiceOf(screen, field) is { } choice)
                {
                    lines.Add($"          value: {field},");
                    lines.Add($"          options: {ChoicesExpression(choice)},");
                    lines.Add(HasLoad(screen)
                        ? $"          onSelect: (value: string | null) => (draft.{field} = value ?? \"\"),"
                        : HasProposal(screen, field)
                            ? $"          onSelect: (value: string | null) => {{ {field} = value ?? \"\"; {field}Touched = true; }},"
                            : $"          onSelect: (value: string | null) => ({field} = value ?? \"\"),");
                }
                else if (IsBoolean(screen, field))
                {
                    lines.Add($"          checked: {field},");
                    lines.Add(HasLoad(screen)
                        ? $"          onChange: (checked: boolean) => (draft.{field} = String(checked)),"
                        : $"          onChange: (checked: boolean) => ({field} = checked),");
                }
                else
                {
                    lines.Add($"          value: {field},");
                    lines.Add(HasLoad(screen)
                        ? $"          onInput: (value: string) => (draft.{field} = value),"
                        : HasProposal(screen, field)
                            ? $"          onInput: (value: string) => {{ {field} = value; {field}Touched = true; }},"
                            : $"          onInput: (value: string) => ({field} = value),");
                }

                lines.Add("        },");
            }

            lines.Add("      ],");
            lines.Add("    },");
        }

        return lines;
    }

    /// <summary>The dictionary key of one form section: the camelCase of the authored title.</summary>
    /// <param name="title">The authored section title.</param>
    /// <returns>The section key.</returns>
    static string SectionKey(string title) =>
        ScreenSlotLookup.ToCamel(Naming.Kebab(title));

    /// <summary>The lines prop of one form screen: the collection title with one text, date or select input per column.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="lines">The slot collection input field with its columns.</param>
    /// <returns>The prop lines.</returns>
    static List<string> FormLinesLines(FormSlots screen, ScreenSlotLookup.SlotLines lines)
    {
        var rendered = new List<string>
        {
            "  lines={{",
            $"    title: screen.lines.{lines.Field}.title,",
            "    columns: [",
        };

        foreach (var column in lines.Columns)
        {
            if (LineChoiceOf(screen, lines.Field, column.Field) is { } lineChoice)
            {
                rendered.Add($"      {{ key: \"{SyncNaming.EscapeLiteral(column.Field)}\", label: screen.lines.{lines.Field}.columns.{column.Field}, kind: \"select\", options: {LineChoicesExpression(lineChoice)} }},");
                continue;
            }

            var kind = column.As == "date" ? "date" : "text";
            rendered.Add($"      {{ key: \"{SyncNaming.EscapeLiteral(column.Field)}\", label: screen.lines.{lines.Field}.columns.{column.Field}, kind: \"{kind}\" }},");
        }

        rendered.Add("    ],");
        rendered.Add("    rows: lineRows,");
        rendered.Add($"    addLabel: screen.lines.{lines.Field}.add,");
        rendered.Add($"    removeLabel: screen.lines.{lines.Field}.remove,");
        rendered.Add("    onAdd: () => (lineRows = [...lineRows, {}]),");
        rendered.Add("    onRemove: (index: number) => (lineRows = lineRows.filter((_, position) => position !== index)),");
        rendered.Add("    onInput: (index: number, key: string, value: string | null) => {");
        rendered.Add("      const next = lineRows.slice();");
        rendered.Add("      next[index] = { ...next[index], [key]: value };");
        rendered.Add("      lineRows = next;");
        rendered.Add("    },");
        rendered.Add("  }}");

        return rendered;
    }

    /// <summary>The variants prop of one form screen: the kind switcher with one option per variant command, each label reading the dictionary.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The prop lines.</returns>
    static List<string> VariantsLines(FormSlots screen)
    {
        var lines = new List<string>
        {
            "  variants={{",
            "    label: screen.variants.label,",
            "    baseLabel: screen.variants.base,",
            "    value: chosenVariant,",
            "    onSelect: (value: string | null) => (chosenVariant = value),",
            "    options: [",
        };

        foreach (var variant in screen.Variants)
        {
            var key = ScreenSlotLookup.Camel(variant.Value);
            lines.Add("      {");
            lines.Add($"        value: \"{SyncNaming.EscapeLiteral(variant.Value)}\",");
            lines.Add($"        label: screen.variants.{key}.label,");
            lines.Add($"        command: {{ label: screen.variants.{key}.command, onSelect: () => void {Camel(variant.Value)}() }},");
            lines.Add("        sections: [");
            lines.AddRange(SectionLines(screen, variant.Sections).Select(entry => "  " + entry));
            lines.Add("        ],");
            lines.Add("      },");
        }

        lines.Add("    ],");
        lines.Add("  }}");

        return lines;
    }

    /// <summary>One submit function of a form screen: the command call with its input values, the load invalidation of an edit form, and the return to the cancel target.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="method">The module command the function calls.</param>
    /// <param name="inputs">The command inputs the function sends.</param>
    /// <param name="name">The function name.</param>
    /// <returns>The function lines.</returns>
    static List<string> SubmitLines(FormSlots screen, string method, IReadOnlyList<ScreenSlotLookup.SlotCommandInput> inputs, string name)
    {
        var cancel = ScreenRouteRenderers.ResolvedPageAddress(screen.Id, screen.Route, screen.CancelHref);
        var lines = new List<string>
        {
            $"  async function {name}(): Promise<void> {{",
            "    submitting = true;",
            "    failed = false;",
            "    try {",
            $"      await {method}({SubmitInput(screen, inputs)});",
        };

        if (HasLoad(screen))
        {
            lines.Add("      await queryClient.invalidateQueries({ queryKey: loadOptions.queryKey });");
        }

        lines.Add($"      await goto({cancel});");
        lines.Add("    } catch {");
        lines.Add("      failed = true;");
        lines.Add("    } finally {");
        lines.Add("      submitting = false;");
        lines.Add("    }");
        lines.Add("  }");
        lines.Add("");

        return lines;
    }

    /// <summary>The submit input object of one command call: supplied inputs read from the page parameters, created key inputs from the random source and collection lines from the line rows.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <param name="inputs">The command inputs the call sends.</param>
    /// <returns>The input object expression, or an empty object with no inputs.</returns>
    static string SubmitInput(FormSlots screen, IReadOnlyList<ScreenSlotLookup.SlotCommandInput> inputs)
    {
        if (inputs.Count == 0)
        {
            return "{}";
        }

        var entries = inputs.Select(input =>
            input.PageParam is not null
                ? $"{input.Name}: page.params.{input.PageParam} ?? \"\""
                : input.Mint
                    ? $"{input.Name}: crypto.randomUUID()"
                    : screen.Lines is not null && string.Equals(input.Name, screen.Lines.Field, StringComparison.Ordinal)
                        ? $"{input.Name}: lineRows"
                        : input.Name);

        return "{ " + string.Join(", ", entries) + " }";
    }

    /// <summary>The state prop line of one form screen: the submit failure, then the load state of an edit form.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The prop line.</returns>
    static string StateLine(FormSlots screen) =>
        HasLoad(screen)
            ? "  state={failed ? \"error\" : record.isPending ? \"loading\" : record.isError ? \"error\" : \"ready\"}"
            : "  state={failed ? \"error\" : \"ready\"}";

    /// <summary>The retry prop lines of one form screen: back to the form, reloading the record of an edit form.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The prop lines.</returns>
    static List<string> OnRetryLines(FormSlots screen) =>
        HasLoad(screen)
            ?
            [
                "  onRetry={() => {",
                "    failed = false;",
                "    void record.refetch();",
                "  }}",
            ]
            : ["  onRetry={() => (failed = false)}"];

    /// <summary>The lower-first form of a PascalCase or kebab-case name, for the camelCase route names.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The name with its first letter lowered.</returns>
    static string Camel(string name) =>
        name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);
}
