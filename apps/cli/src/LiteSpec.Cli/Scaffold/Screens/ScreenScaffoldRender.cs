using LiteSpec.Cli.Scaffold.Screens.Templates;
using LiteSpec.Cli.Sync;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     Renders the starting route of a screen: a hand-owned page file that composes the page template its
///     archetype maps to, filled from the record, its prefetch loader, and the unprefixed screen slice
///     files wired to the generated use-case hooks. The files carry no generated header, so
///     <c>litespec sync</c> never owns them and never overwrites them.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenScaffoldRender
{
    /// <summary>Renders the page file of one screen with the renderer its archetype names.</summary>
    /// <param name="context">The route inputs: the screen, its contract and the template its archetype maps to.</param>
    /// <returns>The page file text with LF line endings.</returns>
    /// <exception cref="ScreenRouteException">The record holds too little to draw the screen's template.</exception>
    internal static string Render(RouteContext context) =>
        context.ShellComponent is not null
            ? ShellRoute.Render(context)
            : context.Contract.Archetype switch
            {
                "list" => ListRoute.Render(context),
                "home" => HomeRoute.Render(context),
                "detail" => DetailRoute.Render(context),
                "form" => FormRoute.Render(context),
                "wizard" => WizardRoute.Render(context),
                "settings" => SettingsRoute.Render(context),
                "workbench" => WorkbenchRoute.Render(context),
                "report" => ReportRoute.Render(context),
                "auth" => AuthRoute.Render(context),
                "outcome" => OutcomeRoute.Render(context),
                "landing" => LandingRoute.Render(context),
                _ => CustomRoute.Render(context),
            };

    /// <summary>The kebab-case slice folder of one screen: the name after its entry point, such as loan-list.</summary>
    /// <param name="screenId">The screen identifier.</param>
    /// <returns>The slice folder name.</returns>
    internal static string FolderOf(string screenId)
    {
        var name = Identifiers.TrySplit(screenId, out _, out _, out var tail) && tail.Length > 0 ? tail : screenId;
        var dot = name.LastIndexOf('.');

        return Naming.Kebab(dot >= 0 ? name[(dot + 1)..] : name);
    }

    /// <summary>Renders the prefetch loader beside the page: it warms the query cache and catches its failures.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The loader file text with LF line endings.</returns>
    internal static string RenderPageLoad(RouteContext context)
    {
        var folder = FolderOf(context.Screen.Id);
        var pascal = Naming.Pascal(folder);
        var route = context.Contract.Route;
        var hasParams = route.Contains('{', StringComparison.Ordinal);
        var lines = new List<string>
        {
            $"// The load behind the {context.Screen.Id} route: warms the query cache the page reads back,",
            "// so the first paint already has its rows. A failed prefetch is caught here;",
            "// the page shows its own problem state and retries.",
            $"import {{ prefetch{pascal} }} from \"#lib/screens/{folder}/prefetch.ts\";",
            "import type { PageLoad } from \"./$types\";",
            "",
            hasParams
                ? "export const load: PageLoad = async ({ parent, params }) => {"
                : "export const load: PageLoad = async ({ parent }) => {",
            "  const { queryClient } = await parent();",
            hasParams
                ? $"  await prefetch{pascal}(queryClient, params).catch(() => undefined);"
                : $"  await prefetch{pascal}(queryClient).catch(() => undefined);",
            "  return {};",
            "};",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the slice prefetch: one cached query per offered query, every failure caught.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The prefetch file text with LF line endings.</returns>
    internal static string RenderPrefetch(RouteContext context)
    {
        var folder = FolderOf(context.Screen.Id);
        var pascal = Naming.Pascal(folder);
        var queries = OfferedOf(context, "query");
        var lines = new List<string>
        {
            $"// The prefetch of the {context.Screen.Id} slice: warms every query the screen offers.",
            "import type { QueryClient } from \"@tanstack/svelte-query\";",
        };

        foreach (var query in queries)
        {
            lines.Add($"import {{ {Naming.Camel(StemOf(query))}QueryOptions }} from \"./queries.ts\";");
        }

        lines.Add("");
        lines.Add($"export async function prefetch{pascal}(queryClient: QueryClient, params: Record<string, string> = {{}}): Promise<void> {{");

        if (queries.Count == 0)
        {
            lines.Add("  await Promise.resolve();");
        }

        foreach (var query in queries)
        {
            var camel = Naming.Camel(StemOf(query));
            lines.Add($"  await queryClient.query({{ ...{camel}QueryOptions(params) }}).catch(() => undefined);");
        }

        lines.Add("}");
        lines.Add("");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the slice queries: one options builder per offered query, wired to its generated hook contract.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The queries file text with LF line endings.</returns>
    internal static string RenderQueries(RouteContext context)
    {
        var queries = OfferedOf(context, "query");
        var lines = new List<string>
        {
            $"// The queries of the {context.Screen.Id} slice: one key factory per offered query,",
            "// wired to the generated use-case hooks; each query function replaces the network call only.",
        };

        foreach (var query in queries)
        {
            var stem = StemOf(query);
            var camel = Naming.Camel(stem);
            var pascal = Naming.Pascal(stem);
            lines.Add($"import {{ {camel}Contract, {camel}Keys }} from \"{context.HooksModule}\";");
            lines.Add($"import type {{ {pascal}RefusalCode }} from \"{context.HooksModule}\";");
        }

        if (queries.Count > 0)
        {
            lines.Add("");
        }

        foreach (var query in queries)
        {
            var stem = StemOf(query);
            var camel = Naming.Camel(stem);
            var pascal = Naming.Pascal(stem);
            lines.Add($"export type {{ {pascal}RefusalCode }};");
            lines.Add($"export {{ {camel}Contract }};");
            lines.Add("");
            lines.Add($"export function {camel}QueryOptions(params?: Record<string, unknown>) {{");
            lines.Add($"  return {{");
            lines.Add($"    queryKey: {camel}Keys.detail(params),");
            lines.Add("    queryFn: async () => {");
            lines.Add($"      throw new Error(\"Wire the {query} query through the generated client.\");");
            lines.Add("    },");
            lines.Add("  };");
            lines.Add("}");
            lines.Add("");
        }

        if (queries.Count == 0)
        {
            lines.Add("export {};");
            lines.Add("");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the slice commands: one send function per offered command, wired to its generated hook contract.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The commands file text with LF line endings.</returns>
    internal static string RenderCommands(RouteContext context)
    {
        var commands = OfferedOf(context, "command");
        var lines = new List<string>
        {
            $"// The commands of the {context.Screen.Id} slice: one send function per offered command,",
            "// wired to the generated use-case hooks; each function replaces the network call only.",
        };

        foreach (var command in commands)
        {
            var camel = Naming.Camel(StemOf(command));
            lines.Add($"import {{ {camel}Contract }} from \"{context.HooksModule}\";");
        }

        if (commands.Count > 0)
        {
            lines.Add("");
        }

        foreach (var command in commands)
        {
            var stem = StemOf(command);
            var camel = Naming.Camel(stem);
            var pascal = Naming.Pascal(stem);
            var record = context.Model.ById[command];
            var inputs = ScaffoldPlan.ReadInputs(record).Where(input => input.Origin == "caller").ToList();
            lines.Add($"export interface {pascal}Input {{");

            foreach (var input in inputs)
            {
                var optional = input.Required ? "" : "?";
                lines.Add($"  {Naming.Camel(input.Name)}{optional}: {TypeScriptType(input)};");
            }

            lines.Add("}");
            lines.Add("");
            lines.Add($"export async function {camel}(input: {pascal}Input): Promise<void> {{");
            lines.Add($"  const request = {{ method: {camel}Contract.method, path: {camel}Contract.path, body: input }};");
            lines.Add($"  throw new Error(`Wire the ${{request.path}} call through the generated client.`);");
            lines.Add("}");
            lines.Add("");
        }

        if (commands.Count == 0)
        {
            lines.Add("export {};");
            lines.Add("");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the slice view: its display states and its starting view.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The view file text with LF line endings.</returns>
    internal static string RenderView(RouteContext context)
    {
        var folder = FolderOf(context.Screen.Id);
        var pascal = Naming.Pascal(folder);
        var camel = Naming.Camel(folder);
        var states = new List<string> { "ready" };

        foreach (var state in context.Contract.States)
        {
            if (!states.Contains(state, StringComparer.Ordinal))
            {
                states.Add(state);
            }
        }

        var union = string.Join(" | ", states.Select(state => TemplateRoute.Str(state)));
        var lines = new List<string>
        {
            $"export type {pascal}State = {union};",
            "",
            $"export interface {pascal}View {{",
            "  title: string;",
            $"  state: {pascal}State;",
            "}",
            "",
            $"export const {camel}View: {pascal}View = {{",
            $"  title: {TemplateRoute.Str(context.Screen.Title)},",
            "  state: \"ready\",",
            "};",
            "",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the slice state: the runes state, leave guard, form/command handlers, and generated slice bindings the route composes.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The state file text with LF line endings.</returns>
    internal static string RenderState(RouteContext context)
    {
        var folder = FolderOf(context.Screen.Id);
        var pascal = Naming.Pascal(folder);
        var folderCamel = Naming.Camel(folder);
        var archetype = context.Contract.Archetype;
        var shell = context.ShellComponent;
        var isBrowserClient = !string.Equals(context.Contract.Transport, "server-session", StringComparison.Ordinal)
            && !context.Contract.OfflineCapable;
        var queries = OfferedOf(context, "query");
        var commands = OfferedOf(context, "command");
        var formCommands = FormCommandsOf(context);
        var routeBound = RouteBoundCommandsOf(context);
        var hasLeaveGuard = archetype is "form" or "wizard" or "settings" or "workbench";
        var extraCommands = shell is not null ? ShellExtraCommandsOf(context, shell) : [];

        var lines = new List<string>
        {
            $"import type {{ {pascal}State, {pascal}View }} from \"./view.ts\";",
        };

        if (context.UsesDataSlices)
        {
            var queryImports = new List<string> { $"{folderCamel}Permissions" };

            if (isBrowserClient)
            {
                foreach (var query in queries)
                {
                    queryImports.Add($"{Naming.Camel(StemOf(query))}QueryOptions");
                }
            }

            lines.Add($"import {{ {string.Join(", ", queryImports.Distinct(StringComparer.Ordinal))} }} from \"./queries.generated.ts\";");

            if (commands.Count > 0 && isBrowserClient)
            {
                var commandImports = new List<string>();

                foreach (var command in commands)
                {
                    var stem = StemOf(command);
                    commandImports.Add($"{Naming.Camel(stem)}MutationOptions");
                    commandImports.Add($"refusalCopyFor{Naming.Pascal(stem)}");
                }

                lines.Add($"import {{ {string.Join(", ", commandImports.Distinct(StringComparer.Ordinal))} }} from \"./commands.generated.ts\";");
            }
        }

        if (context.UsesGeneratedForms && formCommands.Count > 0)
        {
            lines.Add("import { useQueryClient } from \"@tanstack/svelte-query\";");
            var formImports = formCommands
                .Select(cmd => $"create{Naming.Pascal(StemOf(cmd.Command))}Form")
                .Distinct(StringComparer.Ordinal);
            lines.Add($"import {{ {string.Join(", ", formImports)} }} from \"./forms.generated.svelte.ts\";");
        }

        if (routeBound.Count > 0)
        {
            lines.Add("import { page } from \"$app/state\";");
        }

        var helperTypes = new List<string>();

        if (archetype is "form" or "wizard" or "settings" or "workbench" or "auth" or "outcome" || shell is not null)
        {
            helperTypes.Add("TemplateState");
        }

        if (archetype is "form" or "wizard" or "settings" or "workbench" or "report" or "auth")
        {
            helperTypes.Add("FormValues");
        }

        if (archetype == "settings")
        {
            helperTypes.Add("FormValue");
        }

        if (extraCommands.Count > 0)
        {
            helperTypes.Add("TemplateCommand");
        }

        if (helperTypes.Count > 0)
        {
            lines.Add($"import type {{ {string.Join(", ", helperTypes.Distinct(StringComparer.Ordinal))} }} from \"{TemplateRoute.HelpersImport}\";");
        }

        AddShellOrBlockImports(lines, archetype, shell);
        lines.Add("");

        if (routeBound.Count > 0)
        {
            lines.Add("// The slice fills each route-bound field of a command from the address.");
            lines.Add("const fromRoute = {");

            foreach (var (command, fields) in routeBound)
            {
                var values = fields.Select(field => $"{TemplateRoute.Key(field.Name)}: page.params.{field.FromRoute}");
                lines.Add($"  {TemplateRoute.Str(command)}: {{ {string.Join(", ", values)} }},");
            }

            lines.Add("} satisfies Record<string, FormValues>;");
            lines.Add("");
        }

        lines.Add($"export class {pascal}ScreenState {{");
        lines.Add($"  state = $state<{pascal}State>(\"ready\");");
        lines.Add($"  title = $state({TemplateRoute.Str(context.Screen.Title)});");

        if (context.UsesDataSlices)
        {
            lines.Add($"  readonly permissions = {folderCamel}Permissions;");

            if (isBrowserClient)
            {
                foreach (var query in queries)
                {
                    var qCamel = Naming.Camel(StemOf(query));
                    lines.Add($"  readonly {qCamel}Query = {qCamel}QueryOptions;");
                }

                foreach (var command in commands)
                {
                    var stem = StemOf(command);
                    var cCamel = Naming.Camel(stem);
                    var cPascal = Naming.Pascal(stem);
                    lines.Add($"  readonly {cCamel}Mutation = {cCamel}MutationOptions;");
                    lines.Add($"  readonly {cCamel}RefusalCopy = refusalCopyFor{cPascal};");
                }
            }
        }

        if (context.UsesGeneratedForms && formCommands.Count > 0)
        {
            lines.Add("  private readonly queryClient = useQueryClient();");

            if (archetype is "form" or "wizard")
            {
                var cPascal = Naming.Pascal(StemOf(formCommands[0].Command));
                lines.Add($"  readonly form = create{cPascal}Form(this.queryClient);");
            }
            else if (archetype == "settings")
            {
                lines.Add("  readonly controllers = {");

                foreach (var section in formCommands)
                {
                    var cPascal = Naming.Pascal(StemOf(section.Command));
                    lines.Add($"    {TemplateRoute.Str(section.Command)}: create{cPascal}Form(this.queryClient),");
                }

                lines.Add("  };");
            }
        }

        if (archetype is "form" or "wizard" or "settings" or "auth" or "outcome")
        {
            lines.Add("  pageState = $state<TemplateState>(\"ready\");");
        }
        else if (archetype == "workbench")
        {
            lines.Add("  record = $state<WorkbenchRecord | null>(null);");
        }
        else if (archetype == "report")
        {
            lines.Add("  values = $state<FormValues>({});");
        }

        if (hasLeaveGuard)
        {
            lines.Add("  draftPage = $state<{ guard: (proceed: () => void) => void } | undefined>(undefined);");
            lines.Add("  private leaving = false;");
        }

        if (shell is not null)
        {
            AddShellStateProperties(lines, context, shell, extraCommands);
        }

        lines.Add("");
        lines.Add($"  view(): {pascal}View {{");
        lines.Add("    return { title: this.title, state: this.state };");
        lines.Add("  }");

        if (shell is not null)
        {
            var permissionsExpr = context.UsesDataSlices
                ? "this.permissions"
                : $"[{string.Join(", ", context.Contract.Permissions.Select(TemplateRoute.Str))}]";
            lines.Add("");
            lines.Add("  shellContext(): { canRender: boolean; pageState: TemplateState; permissions: readonly string[] } {");
            lines.Add("    return {");
            lines.Add("      canRender: true,");
            lines.Add("      pageState: this.pageState,");
            lines.Add($"      permissions: {permissionsExpr},");
            lines.Add("    };");
            lines.Add("  }");
        }

        if (archetype == "workbench")
        {
            lines.Add("");
            lines.Add("  get pageState(): TemplateState {");
            lines.Add("    return this.record === null ? \"loading\" : \"ready\";");
            lines.Add("  }");
        }
        else if (shell == "DetailScreenShell")
        {
            lines.Add("");
            lines.Add("  get pageState(): TemplateState {");
            lines.Add("    return this.record === null ? \"loading\" : \"ready\";");
            lines.Add("  }");
        }

        if (hasLeaveGuard)
        {
            lines.Add("");
            lines.Add("  guardLeave(");
            lines.Add("    navigation: { willUnload: boolean; to: { url: URL } | null; cancel: () => void },");
            lines.Add("    navigate: (url: URL) => Promise<void>,");
            lines.Add("  ): void {");
            lines.Add("    if (this.leaving || navigation.willUnload || navigation.to === null || !this.draftPage) return;");
            lines.Add("    const target = navigation.to.url;");
            lines.Add("    navigation.cancel();");
            lines.Add("    this.draftPage.guard(() => {");
            lines.Add("      this.leaving = true;");
            lines.Add("      void navigate(target).finally(() => {");
            lines.Add("        this.leaving = false;");
            lines.Add("      });");
            lines.Add("    });");
            lines.Add("  }");
        }

        AddArchetypeHandlers(lines, context, routeBound.Count > 0);
        lines.Add("}");
        lines.Add("");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the initial Vitest beside the view: it pins the starting state and title.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The test file text with LF line endings.</returns>
    internal static string RenderViewTest(RouteContext context)
    {
        var folder = FolderOf(context.Screen.Id);
        var camel = Naming.Camel(folder);
        var lines = new List<string>
        {
            "import { describe, expect, it } from \"vitest\";",
            "",
            $"import {{ {camel}View }} from \"./view.ts\";",
            "",
            $"describe(\"{camel}View\", () => {{",
            "  it(\"starts ready with the screen title\", () => {",
            $"    expect({camel}View.state).toBe(\"ready\");",
            $"    expect({camel}View.title).toBe({TemplateRoute.Str(context.Screen.Title)});",
            "  });",
            "});",
            "",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the initial Playwright route test: it visits the route and asserts its heading.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The test file text with LF line endings.</returns>
    internal static string RenderRouteTest(RouteContext context)
    {
        var sample = SampleRouteOf(context.Contract.Route);
        var lines = new List<string>
        {
            "import { test, expect } from \"@playwright/test\";",
            "",
            $"test({TemplateRoute.Str(context.Screen.Title + " renders its heading")}, async ({{ page }}) => {{",
            $"  await page.goto({TemplateRoute.Str(sample)});",
            $"  await expect(page.getByRole(\"heading\", {{ name: {TemplateRoute.Str(context.Screen.Title)} }})).toBeVisible();",
            "});",
            "",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The commands that generate headless form controllers when <c>screen-forms</c> is enabled.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The form or settings section commands.</returns>
    private static IReadOnlyList<ScreenContractsRenderer.ScreenCommand> FormCommandsOf(RouteContext context) =>
        context.Contract.Archetype switch
        {
            "form" or "wizard" when context.Contract.Form is { } form => [form],
            "settings" when context.Contract.Settings is { } settings => settings.Sections,
            _ => [],
        };

    /// <summary>The route-bound field mappings for the commands a route's slice handles.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>Each command paired with its route-bound fields.</returns>
    private static List<(string Command, List<ScreenContractsRenderer.ScreenFormField> Fields)> RouteBoundCommandsOf(RouteContext context) =>
        context.Contract.Archetype switch
        {
            "form" or "wizard" when context.Contract.Form is { } form => TemplateRoute.RouteBoundCommands([form]),
            "settings" when context.Contract.Settings is { } settings => TemplateRoute.RouteBoundCommands(settings.Sections),
            "workbench" when context.Contract.Workbench is { } workbench => TemplateRoute.RouteBoundCommands(workbench.Decisions),
            _ => [],
        };

    /// <summary>The extra commands a shell-composed page exposes outside its embedded form.</summary>
    /// <param name="context">The route inputs.</param>
    /// <param name="shell">The generated shell component name.</param>
    /// <returns>The extra command ids and titles.</returns>
    private static List<(string Id, string Title)> ShellExtraCommandsOf(RouteContext context, string shell)
    {
        var embedded = shell == "FormScreenShell" && context.Contract.Form is { } form
            ? new[] { form.Command }
            : [];
        return TemplateRoute.ExtraCommandsOf(context, embedded);
    }

    /// <summary>Adds type-only imports from block templates required by the slice state class.</summary>
    /// <param name="lines">The target line buffer.</param>
    /// <param name="archetype">The screen archetype.</param>
    /// <param name="shell">The generated shell component name, or null.</param>
    private static void AddShellOrBlockImports(List<string> lines, string archetype, string? shell)
    {
        switch (shell)
        {
            case "ListScreenShell":
                lines.Add($"import type {{ ListPageLabels, ListRow }} from \"{TemplateRoute.BlocksImport}ListPage.svelte\";");
                break;
            case "DetailScreenShell":
                lines.Add($"import type {{ DetailPageLabels, DetailRecord }} from \"{TemplateRoute.BlocksImport}DetailPage.svelte\";");
                break;
            case "FormScreenShell":
                lines.Add($"import type {{ FormPageLabels }} from \"{TemplateRoute.BlocksImport}FormPage.svelte\";");
                break;
            case "SettingsScreenShell":
                lines.Add($"import type {{ SettingsPageLabels }} from \"{TemplateRoute.BlocksImport}SettingsPage.svelte\";");
                break;
            default:
                if (archetype == "workbench")
                {
                    lines.Add($"import type {{ WorkbenchRecord }} from \"{TemplateRoute.BlocksImport}WorkbenchPage.svelte\";");
                }

                break;
        }
    }

    /// <summary>Appends reactive data, labels, and optional command properties needed by a shell-composed route.</summary>
    /// <param name="lines">The target line buffer.</param>
    /// <param name="context">The route inputs.</param>
    /// <param name="shell">The generated shell component name.</param>
    /// <param name="extraCommands">Any offered commands outside the embedded form.</param>
    private static void AddShellStateProperties(
        List<string> lines,
        RouteContext context,
        string shell,
        List<(string Id, string Title)> extraCommands)
    {
        switch (shell)
        {
            case "ListScreenShell":
                if (context.Contract.Columns is { } columns && context.Contract.List is { } list)
                {
                    var emptyToken = TemplateRoute.EmptyStateOf(context.Contract.States, "first-use", "no-results");
                    lines.Add("  rows: ListRow[] = [];");
                    lines.Add("  total = 0;");
                    lines.Add($"  pageState: TemplateState = {TemplateRoute.Str(emptyToken)};");
                    lines.Add($"  emptyMessage = {TemplateRoute.Str(TemplateRoute.StateSentence(emptyToken))};");
                    lines.Add("  readonly labels: ListPageLabels = {");
                    var labelLines = new List<string>();
                    ListRoute.AddLabelEntries(labelLines, context, columns, list);
                    lines.AddRange(labelLines.Select(line => "  " + line));
                    lines.Add("  };");
                }

                break;

            case "DetailScreenShell":
                if (context.Contract.Detail is { } detail)
                {
                    lines.Add("  record = $state<DetailRecord | null>(null);");
                    lines.Add("  readonly labels: DetailPageLabels = {");
                    var labelLines = new List<string>();
                    DetailRoute.AddLabelEntries(labelLines, context, detail);
                    lines.AddRange(labelLines.Select(line => "  " + line));
                    lines.Add("  };");
                }

                break;

            case "FormScreenShell":
                if (context.Contract.Form is { } form)
                {
                    lines.Add("  readonly labels: FormPageLabels = {");
                    var labelLines = new List<string>();
                    FormRoute.AddLabelEntries(labelLines, context, form);
                    lines.AddRange(labelLines.Select(line => "  " + line));
                    lines.Add("  };");
                }

                break;

            case "SettingsScreenShell":
                {
                    var sections = context.Contract.Settings?.Sections ?? [];
                    lines.Add("  readonly labels: SettingsPageLabels = {");
                    var labelLines = new List<string>();
                    SettingsRoute.AddLabelEntries(labelLines, context, sections);
                    lines.AddRange(labelLines.Select(line => "  " + line));
                    lines.Add("  };");
                }

                break;
        }

        if (extraCommands.Count > 0)
        {
            lines.Add("  readonly commands: TemplateCommand[] = [");

            for (var index = 0; index < extraCommands.Count; index++)
            {
                var (id, title) = extraCommands[index];
                var primary = index == 0 ? ", primary: true" : "";
                lines.Add($"    {{ id: {TemplateRoute.Str(id)}, label: {TemplateRoute.Str(title)}{primary} }},");
            }

            lines.Add("  ];");
        }
    }

    /// <summary>Appends submit, save, change, decide, or apply handlers onto the slice state class.</summary>
    /// <param name="lines">The target line buffer.</param>
    /// <param name="context">The route inputs.</param>
    /// <param name="bound">Whether any command binds route parameters via <c>fromRoute</c>.</param>
    private static void AddArchetypeHandlers(List<string> lines, RouteContext context, bool bound)
    {
        switch (context.Contract.Archetype)
        {
            case "form" or "wizard" when context.Contract.Form is { } form:
                lines.Add("");
                lines.Add("  submit = (submitted: FormValues): void => {");

                if (bound)
                {
                    lines.Add($"    const payload: FormValues = {{ ...submitted, ...fromRoute[{TemplateRoute.Str(form.Command)}] }};");
                    lines.Add("    void payload;");
                }
                else
                {
                    lines.Add("    void submitted;");
                }

                lines.Add("  };");
                break;

            case "settings":
                lines.Add("");
                lines.Add("  save = (sectionId: string, submitted: FormValues): void => {");

                if (bound)
                {
                    lines.Add("    const payload: FormValues = { ...submitted, ...((fromRoute as Record<string, FormValues>)[sectionId] ?? {}) };");
                    lines.Add("    void payload;");
                }
                else
                {
                    lines.Add("    void sectionId;");
                    lines.Add("    void submitted;");
                }

                lines.Add("  };");
                lines.Add("");
                lines.Add("  change = (sectionId: string, name: string, value: FormValue): void => {");
                lines.Add("    void sectionId;");
                lines.Add("    void name;");
                lines.Add("    void value;");
                lines.Add("  };");
                break;

            case "workbench":
                lines.Add("");
                lines.Add("  decide = (command: string, submitted: FormValues): void => {");

                if (bound)
                {
                    lines.Add("    const payload: FormValues = { ...submitted, ...((fromRoute as Record<string, FormValues>)[command] ?? {}) };");
                    lines.Add("    void payload;");
                }
                else
                {
                    lines.Add("    void command;");
                    lines.Add("    void submitted;");
                }

                lines.Add("  };");
                break;

            case "report":
                lines.Add("");
                lines.Add("  apply = (submitted: FormValues): void => {");
                lines.Add("    this.values = submitted;");
                lines.Add("  };");
                break;

            case "auth":
                lines.Add("");
                lines.Add("  submit = (submitted: FormValues): void => {");
                lines.Add("    void submitted;");
                lines.Add("  };");
                break;
        }
    }

    /// <summary>The route with each parameter filled by a missing sample value, for the first browser visit.</summary>
    /// <param name="route">The screen route with parameter segments.</param>
    /// <returns>The sample route.</returns>
    private static string SampleRouteOf(string route)
    {
        var built = new System.Text.StringBuilder();
        var index = 0;

        while (index < route.Length)
        {
            var open = route.IndexOf('{', index);

            if (open < 0)
            {
                built.Append(route[index..]);
                break;
            }

            var close = route.IndexOf('}', open + 1);

            if (close < 0)
            {
                built.Append(route[index..]);
                break;
            }

            built.Append(route[index..open]);
            built.Append("missing-");
            built.Append(Naming.Kebab(route[(open + 1)..close]));
            index = close + 1;
        }

        return built.ToString();
    }

    /// <summary>The offered use-case identifiers of one kind, in contract order.</summary>
    /// <param name="context">The route inputs.</param>
    /// <param name="kind">The use-case kind: command or query.</param>
    /// <returns>The offered identifiers of that kind.</returns>
    private static List<string> OfferedOf(RouteContext context, string kind) =>
        context.Contract.Offers
            .Where(id => context.Model.ById.TryGetValue(id, out var record)
                && !record.Derived
                && record.Field(RecordFields.Kind) == kind)
            .ToList();

    /// <summary>The kebab-case stem of one use-case identifier, after its last slash and dot.</summary>
    /// <param name="useCaseId">The use-case identifier.</param>
    /// <returns>The stem, such as list-loans.</returns>
    private static string StemOf(string useCaseId) => Naming.UseCaseStem(useCaseId);

    /// <summary>The TypeScript type of one record input.</summary>
    /// <param name="input">The input to type.</param>
    /// <returns>The TypeScript type text.</returns>
    private static string TypeScriptType(ScaffoldPlan.ScaffoldInput input) =>
        input.Type switch
        {
            "integer" or "decimal" => "number",
            "boolean" => "boolean",
            "list" => "unknown[]",
            "object" => "Record<string, unknown>",
            _ => "string",
        };
}
