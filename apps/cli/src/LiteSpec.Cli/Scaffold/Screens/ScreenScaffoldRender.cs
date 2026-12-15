using LiteSpec.Cli.Scaffold.Screens.Templates;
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
        context.Contract.Archetype switch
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

    /// <summary>Renders the slice view: the screen mark, its display states, and its starting view.</summary>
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
            "import type { LiteSpecMark } from \"#lib/app/litespec-records.ts\";",
            "",
            $"export const litespec = {{ implements: {TemplateRoute.Str(context.Screen.Id)} }} as const satisfies LiteSpecMark;",
            "",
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

    /// <summary>Renders the slice state: the runes state the route drives through the view.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The state file text with LF line endings.</returns>
    internal static string RenderState(RouteContext context)
    {
        var folder = FolderOf(context.Screen.Id);
        var pascal = Naming.Pascal(folder);
        var lines = new List<string>
        {
            $"import type {{ {pascal}State, {pascal}View }} from \"./view.ts\";",
            "",
            $"export class {pascal}ScreenState {{",
            $"  state = $state<{pascal}State>(\"ready\");",
            $"  title = $state({TemplateRoute.Str(context.Screen.Title)});",
            "",
            $"  view(): {pascal}View {{",
            "    return { title: this.title, state: this.state };",
            "  }",
            "}",
            "",
        };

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
