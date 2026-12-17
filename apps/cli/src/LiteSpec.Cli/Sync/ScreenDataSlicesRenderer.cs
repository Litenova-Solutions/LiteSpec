using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Cli.Scaffold.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the continuous screen data slices a screen record declares: per screen one
///     <c>queries.generated.ts</c> with a typed query-options builder per offered query calling the
///     generated HeyAPI options directly, the screen permission tuple and the hook contract
///     re-exports; one <c>commands.generated.ts</c> with a mutation-options builder per offered
///     command spreading the generated HeyAPI mutation, explicit invalidations of the queries it
///     writes through, and an exhaustive refusal copy switch per command; one
///     <c>prefetch.generated.ts</c> warming every offered query; and the route loader
///     <c>+page.ts</c> beside the screen page. A screen with <c>slices: custom</c> is left out. A
///     <c>server-session</c> or offline-capable screen keeps only the typed route parameter helpers
///     and the permission tuple, so its BFF cookie-session routes and offline queue stay hand-owned.
///     A static-audience frontend emits no query builders and no loader, and a screen of such a
///     frontend that offers an HTTP query is a sync error.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenDataSlicesRenderer
{
    /// <summary>One caller input of a query, with the TypeScript type its record type gives and whether the HTTP route binds it.</summary>
    /// <param name="Name">The input name as written.</param>
    /// <param name="TsType">The TypeScript type text.</param>
    /// <param name="Required">Whether the record marks the input required.</param>
    /// <param name="IsRoute">Whether the use-case HTTP route binds the input as a path parameter.</param>
    /// <param name="Choices">The choices of a choice input, or null otherwise.</param>
    public sealed record ParamField(string Name, string TsType, bool Required, bool IsRoute, IReadOnlyList<string>? Choices = null);

    /// <summary>One offered query of a screen, with everything its slice binds.</summary>
    /// <param name="UseCaseId">The use-case record identifier.</param>
    /// <param name="Camel">The camelCase export base of the use case.</param>
    /// <param name="Pascal">The PascalCase export base of the use case.</param>
    /// <param name="OperationCamel">The camelCase base of the HeyAPI operation.</param>
    /// <param name="Params">The caller inputs of the query in record order.</param>
    /// <param name="Refusals">The declared refusal codes in identifier order.</param>
    public sealed record QuerySlice(
        string UseCaseId,
        string Camel,
        string Pascal,
        string OperationCamel,
        IReadOnlyList<ParamField> Params,
        IReadOnlyList<string> Refusals);

    /// <summary>One query a command invalidates, named by its use-case export base.</summary>
    /// <param name="UseCaseId">The use-case record identifier.</param>
    /// <param name="Camel">The camelCase export base of the query.</param>
    public sealed record InvalidatedQuery(string UseCaseId, string Camel);

    /// <summary>One offered command of a screen, with everything its slice binds.</summary>
    /// <param name="UseCaseId">The use-case record identifier.</param>
    /// <param name="Camel">The camelCase export base of the use case.</param>
    /// <param name="Pascal">The PascalCase export base of the use case.</param>
    /// <param name="OperationCamel">The camelCase base of the HeyAPI operation.</param>
    /// <param name="Refusals">The declared refusal codes in identifier order.</param>
    /// <param name="Invalidates">The queries the command invalidates, in identifier order.</param>
    /// <param name="RefusalCopy">The display copy of each refusal code, in identifier order.</param>
    public sealed record CommandSlice(
        string UseCaseId,
        string Camel,
        string Pascal,
        string OperationCamel,
        IReadOnlyList<string> Refusals,
        IReadOnlyList<InvalidatedQuery> Invalidates,
        IReadOnlyList<KeyValuePair<string, string>> RefusalCopy);

    /// <summary>
    ///     Collects the generated screen slices of the screen-data-slices target: for every Svelte
    ///     frontend the target serves, one slice folder per included screen contract from
    ///     <see cref="SyncPlan.ScreenContracts" />. A serving frontend without a
    ///     svelte-use-case-hooks target or without a declared API client reports a sync error
    ///     naming the frontend and renders nothing.
    /// </summary>
    /// <param name="model">The built project model holding the screen and use-case records.</param>
    /// <param name="target">The validated screen-data-slices sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    public static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files, List<string> errors)
    {
        var names = GlobalNamesOf(model);
        var hooksPresent = model.Config.Sync.Any(candidate =>
            candidate.Kind == "svelte-use-case-hooks" && candidate.Stack == "svelte");

        foreach (var frontend in ServingFrontendsOf(model, target))
        {
            var frontendName = frontend.Name.Length > 0 ? frontend.Name : frontend.Path;
            var client = frontend.Client;
            var ready = true;

            if (!hooksPresent)
            {
                errors.Add($"Screen data slices for frontend '{frontendName}' require a 'svelte-use-case-hooks' sync target.");
                ready = false;
            }

            if (client is null || client.Contract.Length == 0 || client.Generated.Length == 0)
            {
                errors.Add($"Screen data slices for frontend '{frontendName}' require a declared API client contract and generated folder.");
                ready = false;
            }

            var contractErrors = new List<string>();
            var contracts = SyncPlan.ScreenContracts(model, frontend, contractErrors);
            errors.AddRange(contractErrors.Where(error => !errors.Contains(error, StringComparer.Ordinal)));

            var included = contracts
                .Where(contract => !string.Equals(SlicesOf(model, contract.Id), "custom", StringComparison.Ordinal))
                .ToList();

            if (!ready || included.Count == 0)
            {
                continue;
            }

            var audience = NormalizeAudience(frontend.Audience);
            var svelteQueryFile = Path.GetFullPath(Path.Combine(client!.Generated, "@tanstack", "svelte-query.gen.ts"));
            var hooksFile = HooksFileOf(model, frontend);
            var index = SvelteHooksRenderer.OperationsIndexOf(model);

            foreach (var contract in included)
            {
                var queries = QuerySlicesOf(model, contract, names);
                var commands = CommandSlicesOf(model, contract, names, index);
                var restricted = ScreenContractsRenderer.TransportOf(contract.Transport) == "server-session"
                    || contract.OfflineCapable;
                var isStatic = audience == "static";
                var queryBuilders = !restricted && !isStatic;

                if (isStatic && queries.Count > 0)
                {
                    errors.Add($"Screen '{contract.Id}' on static frontend '{frontendName}' offers an HTTP query; static frontends emit no query builders or route loader.");
                }

                var sliceFolder = SliceFolderOf(model, target, contract.Id);
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(sliceFolder, "queries.generated.ts"),
                    RenderQueries(contract, audience, queries, queryBuilders, sliceFolder, hooksFile, svelteQueryFile)));

                if (!restricted && commands.Count > 0)
                {
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(sliceFolder, "commands.generated.ts"),
                        RenderCommands(contract, commands, sliceFolder, hooksFile, svelteQueryFile)));
                }

                if (queryBuilders && queries.Count > 0)
                {
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(sliceFolder, "prefetch.generated.ts"),
                        RenderPrefetch(contract, audience, queries)));
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(RouteFolderOf(frontend, contract.Route), "+page.ts"),
                        RenderLoader(contract, audience, queries, sliceFolder, RouteFolderOf(frontend, contract.Route))));
                }
            }
        }
    }

    /// <summary>Renders one <c>queries.generated.ts</c>: the permission tuple of the screen and, when query builders are emitted, one typed options builder per offered query calling the HeyAPI options directly, with the hook contract, key factory and refusal code of each query re-exported.</summary>
    /// <param name="contract">The screen contract.</param>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <param name="queries">Every offered query of the screen, in contract order.</param>
    /// <param name="queryBuilders">Whether direct HeyAPI query builders are emitted; false keeps only the route parameter helpers and the permission tuple.</param>
    /// <param name="sliceFolder">The absolute slice folder of the screen.</param>
    /// <param name="hooksFile">The absolute path of the generated use-case hooks file.</param>
    /// <param name="svelteQueryFile">The absolute path of the HeyAPI generated TanStack Svelte Query file.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderQueries(
        ScreenContractsRenderer.ScreenContract contract,
        string audience,
        List<QuerySlice> queries,
        bool queryBuilders,
        string sliceFolder,
        string hooksFile,
        string svelteQueryFile)
    {
        var folder = ScreenScaffoldRender.FolderOf(contract.Id);
        var screenCamel = SyncNaming.Camel(folder);
        var lines = HeaderLines();

        if (!queryBuilders)
        {
            lines.AddRange(RouteHelperLines(contract));
        }
        else if (queries.Count > 0)
        {
            var svelteQueryImport = RelativeImport(sliceFolder, svelteQueryFile);
            var hooksImport = RelativeImport(sliceFolder, hooksFile);
            lines.Add("import {");

            foreach (var query in queries)
            {
                lines.Add($"  {query.OperationCamel}Options,");
            }

            lines.Add("} from \"" + SyncNaming.EscapeLiteral(svelteQueryImport) + "\";");

            foreach (var query in queries)
            {
                lines.Add($"import {{ {query.Camel}Contract, {query.Camel}Keys }} from \"{SyncNaming.EscapeLiteral(hooksImport)}\";");
                lines.Add($"import type {{ {query.Pascal}RefusalCode }} from \"{SyncNaming.EscapeLiteral(hooksImport)}\";");
            }
        }

        lines.Add("");
        lines.Add($"export const {screenCamel}Permissions = [{StringList(contract.Permissions)}] as const;");

        if (queryBuilders)
        {
            foreach (var query in queries)
            {
                lines.AddRange(QueryFunctionLines(query, audience));
            }
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The lines of one query section of <c>queries.generated.ts</c>: its typed parameter interface, its options builder calling the HeyAPI options directly, and its hook re-exports.</summary>
    /// <param name="query">The offered query.</param>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <returns>The section lines, opening with a blank line.</returns>
    private static List<string> QueryFunctionLines(QuerySlice query, string audience)
    {
        var lines = new List<string> { "" };

        if (query.Params.Count == 0)
        {
            lines.Add($"export type {query.Pascal}Params = Record<string, never>;");
        }
        else
        {
            lines.Add($"export interface {query.Pascal}Params {{");

            foreach (var field in query.Params)
            {
                lines.Add($"  {SyncNaming.Camel(field.Name)}{(field.Required ? "" : "?")}: {field.TsType};");
            }

            lines.Add("}");
        }

        var paramName = query.Params.Count == 0 ? "_params" : "params";
        var hasRequiredParams = query.Params.Any(field => field.Required);
        var paramsArg = hasRequiredParams
            ? $"{paramName}: {query.Pascal}Params"
            : $"{paramName}: {query.Pascal}Params = {{}}";
        lines.Add($"export function {query.Camel}QueryOptions({paramsArg}, auth?: {AuthTypeOf(audience)}) {{");
        var entries = QueryArgEntries(query, audience);

        if (entries.Count == 0)
        {
            lines.Add($"  return {query.OperationCamel}Options();");
        }
        else if (query.Params.Count == 0)
        {
            lines.Add("  if (auth) {");
            lines.Add($"    return {query.OperationCamel}Options({{");

            foreach (var entry in entries)
            {
                lines.Add("  " + entry);
            }

            lines.Add("    });");
            lines.Add("  }");
            lines.Add($"  return {query.OperationCamel}Options();");
        }
        else
        {
            lines.Add($"  return {query.OperationCamel}Options({{");
            lines.AddRange(entries);
            lines.Add("  });");
        }

        lines.Add("}");
        lines.Add($"export {{ {query.Camel}Contract, {query.Camel}Keys }};");
        lines.Add($"export type {{ {query.Pascal}RefusalCode }};");
        return lines;
    }

    /// <summary>The argument entries of one HeyAPI options call: route-bound inputs as path, the remaining inputs as query, and the audience auth entry.</summary>
    /// <param name="query">The offered query.</param>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <returns>The entry lines at call indentation.</returns>
    private static List<string> QueryArgEntries(QuerySlice query, string audience)
    {
        var lines = new List<string>();
        var pathFields = query.Params.Where(field => field.IsRoute).ToList();
        var queryFields = query.Params.Where(field => !field.IsRoute).ToList();

        if (pathFields.Count > 0)
        {
            lines.Add($"    path: {{ {string.Join(", ", pathFields.Select(field => $"{SyncNaming.Camel(field.Name)}: params.{SyncNaming.Camel(field.Name)}"))} }},");
        }

        if (queryFields.Count > 0 && queryFields.Count == query.Params.Count)
        {
            lines.Add("    query: params,");
        }
        else if (queryFields.Count > 0)
        {
            lines.Add($"    query: {{ {string.Join(", ", queryFields.Select(field => $"{SyncNaming.Camel(field.Name)}: params.{SyncNaming.Camel(field.Name)}"))} }},");
        }

        lines.AddRange(AuthEntryLines(audience));
        return lines;
    }

    /// <summary>The auth argument entry of one HeyAPI options call for the audience: the forwarded fetch for a session audience, a bearer authorization header for a capability token, or a device-key header for a device key.</summary>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <returns>The entry lines, or none for an audience that forwards no auth.</returns>
    private static List<string> AuthEntryLines(string audience) =>
        audience switch
        {
            "capability-token" => ["    headers: auth?.secret ? { Authorization: \"Bearer \" + auth.secret } : undefined,"],
            "device-key" => ["    headers: auth?.secret ? { \"X-Device-Key\": auth.secret } : undefined,"],
            "static" => [],
            _ => ["    fetch: auth?.fetch,"],
        };

    /// <summary>The auth parameter type of one audience: a forwarded fetch for a session audience, a secret for a token or device-key audience.</summary>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <returns>The TypeScript object type text.</returns>
    private static string AuthTypeOf(string audience) =>
        audience is "capability-token" or "device-key" or "static"
            ? "{ secret?: string }"
            : "{ fetch?: typeof fetch }";

    /// <summary>The typed route parameter helpers of a screen that emits no query builders: one interface field per route parameter and the parameter name tuple.</summary>
    /// <param name="contract">The screen contract.</param>
    /// <returns>The helper lines, or none when the route names no parameter.</returns>
    private static List<string> RouteHelperLines(ScreenContractsRenderer.ScreenContract contract)
    {
        var tokens = ScreenContractsRenderer.ParseRouteParameterTokens(contract.Route);
        var lines = new List<string>();

        if (tokens.Count == 0)
        {
            return lines;
        }

        var folder = ScreenScaffoldRender.FolderOf(contract.Id);
        var screenPascal = SyncNaming.Pascal(folder);
        var screenCamel = SyncNaming.Camel(folder);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var names = new List<string>();

        lines.Add("");
        lines.Add($"export interface {screenPascal}RouteParams {{");

        foreach (var token in tokens)
        {
            var camel = SyncNaming.Camel(token.Name);

            if (!seen.Add(camel))
            {
                continue;
            }

            names.Add(camel);
            lines.Add($"  {camel}{(token.Optional ? "?" : "")}: string;");
        }

        lines.Add("}");
        lines.Add("");
        lines.Add($"export const {screenCamel}RouteParams = [{StringList(names)}] as const;");
        return lines;
    }

    /// <summary>Renders one <c>commands.generated.ts</c>: the mutation facet marks of the offered commands, one mutation-options builder per command spreading the HeyAPI mutation and invalidating every listed query explicitly, and the refusal code reader and exhaustive refusal copy of each command.</summary>
    /// <param name="contract">The screen contract.</param>
    /// <param name="commands">Every offered command of the screen, in contract order.</param>
    /// <param name="sliceFolder">The absolute slice folder of the screen.</param>
    /// <param name="hooksFile">The absolute path of the generated use-case hooks file.</param>
    /// <param name="svelteQueryFile">The absolute path of the HeyAPI generated TanStack Svelte Query file.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderCommands(
        ScreenContractsRenderer.ScreenContract contract,
        IReadOnlyList<CommandSlice> commands,
        string sliceFolder,
        string hooksFile,
        string svelteQueryFile)
    {
        var svelteQueryImport = RelativeImport(sliceFolder, svelteQueryFile);
        var hooksImport = RelativeImport(sliceFolder, hooksFile);
        var lines = HeaderLines();
        lines.Add("import type { QueryClient } from \"@tanstack/svelte-query\";");
        lines.Add("import {");

        foreach (var command in commands)
        {
            lines.Add($"  {command.OperationCamel}Mutation,");
        }

        lines.Add("} from \"" + SyncNaming.EscapeLiteral(svelteQueryImport) + "\";");

        var invalidated = commands
            .SelectMany(command => command.Invalidates)
            .GroupBy(query => query.Camel, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(query => query.UseCaseId, StringComparer.Ordinal)
            .ToList();

        foreach (var query in invalidated)
        {
            lines.Add($"import {{ {query.Camel}Keys }} from \"{SyncNaming.EscapeLiteral(hooksImport)}\";");
        }

        foreach (var command in commands)
        {
            lines.Add($"import type {{ {command.Pascal}RefusalCode }} from \"{SyncNaming.EscapeLiteral(hooksImport)}\";");
        }

        var marks = commands.Select(command => $"\"{SyncNaming.EscapeLiteral(command.UseCaseId)}#mutation\"");
        lines.Add("");
        lines.Add($"export const litespec = {{ implements: [{string.Join(", ", marks)}] }} as const;");

        foreach (var command in commands)
        {
            lines.AddRange(CommandFunctionLines(command));
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The lines of one command section of <c>commands.generated.ts</c>: its mutation-options builder, its refusal code reader, and its exhaustive refusal copy switch.</summary>
    /// <param name="command">The offered command.</param>
    /// <returns>The section lines, opening with a blank line.</returns>
    private static List<string> CommandFunctionLines(CommandSlice command)
    {
        var lines = new List<string> { "" };
        lines.Add($"export function {command.Camel}MutationOptions(queryClient: QueryClient) {{");
        lines.Add("  return {");
        lines.Add($"    ...{command.OperationCamel}Mutation(),");

        if (command.Invalidates.Count > 0)
        {
            lines.Add("    onSuccess: async () => {");

            foreach (var query in command.Invalidates)
            {
                lines.Add($"      await queryClient.invalidateQueries({{ queryKey: {query.Camel}Keys.all }});");
            }

            lines.Add("    },");
        }

        lines.Add("  };");
        lines.Add("}");
        lines.Add($"export function refusalCodeOf{command.Pascal}(error: unknown): {command.Pascal}RefusalCode {{");
        lines.Add("  const raw: unknown = (error as { code?: unknown } | null | undefined)?.code;");
        lines.Add($"  return raw as {command.Pascal}RefusalCode;");
        lines.Add("}");
        lines.Add($"export function refusalCopyFor{command.Pascal}(code: {command.Pascal}RefusalCode): string {{");
        lines.Add("  switch (code) {");

        foreach (var pair in command.RefusalCopy)
        {
            lines.Add($"    case \"{SyncNaming.EscapeLiteral(pair.Key)}\":");
            lines.Add($"      return \"{SyncNaming.EscapeLiteral(pair.Value)}\";");
        }

        lines.Add("    default: {");
        lines.Add("      const exhaustive: never = code;");
        lines.Add("      return exhaustive;");
        lines.Add("    }");
        lines.Add("  }");
        lines.Add("}");
        return lines;
    }

    /// <summary>Renders one <c>prefetch.generated.ts</c>: one function warming every offered query of the screen in order, each prefetch caught on its own.</summary>
    /// <param name="contract">The screen contract.</param>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <param name="queries">Every offered query of the screen, in contract order.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderPrefetch(
        ScreenContractsRenderer.ScreenContract contract,
        string audience,
        List<QuerySlice> queries)
    {
        var folder = ScreenScaffoldRender.FolderOf(contract.Id);
        var screenPascal = SyncNaming.Pascal(folder);
        var paramsType = string.Join(" & ", queries.Select(query => $"{query.Pascal}Params"));
        var lines = HeaderLines();
        lines.Add("import type { QueryClient } from \"@tanstack/svelte-query\";");

        foreach (var query in queries)
        {
            lines.Add($"import {{ {query.Camel}QueryOptions }} from \"./queries.generated.ts\";");
            lines.Add($"import type {{ {query.Pascal}Params }} from \"./queries.generated.ts\";");
        }

        lines.Add("");
        lines.Add($"export async function prefetch{screenPascal}(queryClient: QueryClient, params: {paramsType}, auth?: {AuthTypeOf(audience)}): Promise<void> {{");

        foreach (var query in queries)
        {
            lines.Add($"  await queryClient.prefetchQuery({query.Camel}QueryOptions(params, auth)).catch(() => undefined);");
        }

        lines.Add("}");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the route loader <c>+page.ts</c> of one screen: it validates the UUID route parameters, parses the declared search parameters with their defaults, and prefetches every offered query through its generated options builder, forwarding the audience auth the contract names.</summary>
    /// <param name="contract">The screen contract.</param>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <param name="queries">Every offered query of the screen, in contract order.</param>
    /// <param name="sliceFolder">The absolute slice folder of the screen.</param>
    /// <param name="routeFolder">The absolute route folder of the screen.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderLoader(
        ScreenContractsRenderer.ScreenContract contract,
        string audience,
        List<QuerySlice> queries,
        string sliceFolder,
        string routeFolder)
    {
        var routeParams = RouteParamNames(contract.Route);
        var searchParameters = contract.SearchParameters ?? [];
        var lines = HeaderLines();

        if (audience == "device-key")
        {
            lines.Add("import { browser } from \"$app/environment\";");
        }

        if (routeParams.Count > 0)
        {
            lines.Add("import { error } from \"@sveltejs/kit\";");
        }

        lines.Add("import type { PageLoad } from \"./$types\";");

        var queriesImport = RelativeImport(routeFolder, Path.Combine(sliceFolder, "queries.generated.ts"));

        foreach (var query in queries)
        {
            lines.Add($"import {{ {query.Camel}QueryOptions }} from \"{SyncNaming.EscapeLiteral(queriesImport)}\";");
        }

        var destructured = new List<string> { "parent" };

        if (routeParams.Count > 0)
        {
            destructured.Add("params");
        }

        if (searchParameters.Count > 0)
        {
            destructured.Add("url");
        }

        if (audience is not ("capability-token" or "device-key"))
        {
            destructured.Add("fetch");
        }

        lines.Add("");
        lines.Add($"export const load: PageLoad = async ({{ {string.Join(", ", destructured)} }}) => {{");

        switch (audience)
        {
            case "capability-token":
                lines.Add("  const { queryClient, capabilityToken } = await parent();");
                lines.Add("  const auth = capabilityToken ? { secret: capabilityToken } : undefined;");
                break;
            case "device-key":
                lines.Add("  const { queryClient, deviceKey } = await parent();");
                lines.Add("  const auth = deviceKey ? { secret: deviceKey } : undefined;");
                break;
            default:
                lines.Add("  const { queryClient } = await parent();");
                break;
        }

        foreach (var param in routeParams)
        {
            lines.Add($"  if (!/^[0-9a-f]{{8}}-[0-9a-f]{{4}}-[0-9a-f]{{4}}-[0-9a-f]{{4}}-[0-9a-f]{{12}}$/i.test(params.{param} ?? \"\")) {{");
            lines.Add("    error(404, \"Not found\");");
            lines.Add("  }");
        }

        lines.AddRange(SearchParameterLines(searchParameters));

        var entries = new List<string>();

        foreach (var param in routeParams)
        {
            entries.Add($"{SyncNaming.Camel(param)}: params.{param}");
        }

        foreach (var parameter in searchParameters)
        {
            entries.Add(SyncNaming.Camel(parameter.Name));
        }

        lines.Add($"  const prefetchParams = {{ {string.Join(", ", entries)} }};");
        var authArg = audience == "session" ? "{ fetch }" : "auth";
        var prefetchLines = queries
            .Select(query => $"await queryClient.prefetchQuery({query.Camel}QueryOptions(prefetchParams, {authArg})).catch(() => undefined);")
            .ToList();

        if (audience == "device-key")
        {
            lines.Add("  if (browser) {");

            foreach (var line in prefetchLines)
            {
                lines.Add("    " + line);
            }

            lines.Add("  }");
        }
        else
        {
            foreach (var line in prefetchLines)
            {
                lines.Add("  " + line);
            }
        }

        lines.Add("  return {};");
        lines.Add("};");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The lines parsing the declared search parameters of one screen from the request URL, each with its declared default.</summary>
    /// <param name="parameters">The declared search parameters in record order.</param>
    /// <returns>The parsing lines at loader indentation.</returns>
    private static List<string> SearchParameterLines(IReadOnlyList<ScreenContractsRenderer.ScreenSearchParameter> parameters)
    {
        var lines = new List<string>();

        foreach (var parameter in parameters)
        {
            var camel = SyncNaming.Camel(parameter.Name);
            var quotedName = SyncNaming.EscapeLiteral(parameter.Name);

            switch (parameter.Type)
            {
                case "integer":
                    var defaultInt = int.TryParse(parameter.Default, out var parsed) ? parsed.ToString(System.Globalization.CultureInfo.InvariantCulture) : "0";
                    lines.Add($"  const {camel} = Number.parseInt(url.searchParams.get(\"{quotedName}\") ?? \"{defaultInt}\", 10);");
                    break;
                case "boolean":
                    var defaultBool = string.Equals(parameter.Default, "true", StringComparison.Ordinal) ? "true" : "false";
                    lines.Add($"  const {camel} = (url.searchParams.get(\"{quotedName}\") ?? \"{defaultBool}\") === \"true\";");
                    break;
                case "choice" when parameter.Choices is { Count: > 0 } choices:
                    var fallback = choices.Contains(parameter.Default ?? "", StringComparer.Ordinal)
                        ? parameter.Default!
                        : choices[0];
                    var conditions = string.Join(" || ", choices.Select(choice => $"{camel}Raw === \"{SyncNaming.EscapeLiteral(choice)}\""));
                    lines.Add($"  const {camel}Raw = url.searchParams.get(\"{quotedName}\");");
                    lines.Add($"  const {camel} = {conditions} ? {camel}Raw : \"{SyncNaming.EscapeLiteral(fallback)}\";");
                    break;
                default:
                    lines.Add($"  const {camel} = url.searchParams.get(\"{quotedName}\") ?? \"{SyncNaming.EscapeLiteral(parameter.Default ?? "")}\";");
                    break;
            }
        }

        return lines;
    }

    /// <summary>The offered queries of one screen contract, in contract order, each with its caller inputs and refusal codes.</summary>
    /// <param name="model">The built project model holding the use-case records.</param>
    /// <param name="contract">The screen contract.</param>
    /// <param name="names">The global use-case export names by identifier.</param>
    /// <returns>The query slices.</returns>
    private static List<QuerySlice> QuerySlicesOf(
        ProjectModel model,
        ScreenContractsRenderer.ScreenContract contract,
        Dictionary<string, (string Camel, string Pascal)> names)
    {
        var queries = new List<QuerySlice>();

        foreach (var operation in OperationsOf(model, contract).Where(operation => operation.Kind == "query"))
        {
            var (camel, pascal) = NamesOf(operation.UseCaseId, names);
            queries.Add(new QuerySlice(
                operation.UseCaseId,
                camel,
                pascal,
                OperationCamelOf(operation),
                ParamsOf(model, operation.UseCaseId),
                operation.Refusals.Distinct(StringComparer.Ordinal).OrderBy(code => code, StringComparer.Ordinal).ToList()));
        }

        return queries;
    }

    /// <summary>The offered commands of one screen contract, in contract order, each with its invalidations and refusal copy.</summary>
    /// <param name="model">The built project model holding the use-case records.</param>
    /// <param name="contract">The screen contract.</param>
    /// <param name="names">The global use-case export names by identifier.</param>
    /// <param name="index">The merged OpenAPI operation index of the declared client contracts.</param>
    /// <returns>The command slices.</returns>
    private static List<CommandSlice> CommandSlicesOf(
        ProjectModel model,
        ScreenContractsRenderer.ScreenContract contract,
        Dictionary<string, (string Camel, string Pascal)> names,
        OpenApiMetadataIndex index)
    {
        var commands = new List<CommandSlice>();

        foreach (var operation in OperationsOf(model, contract).Where(operation => operation.Kind == "command"))
        {
            var (camel, pascal) = NamesOf(operation.UseCaseId, names);
            var refusals = RefusalsOf(model, operation);
            commands.Add(new CommandSlice(
                operation.UseCaseId,
                camel,
                pascal,
                OperationCamelOf(operation),
                refusals,
                InvalidatesOf(model, operation.UseCaseId, names, index),
                RefusalCopyOf(model, operation.UseCaseId, refusals)));
        }

        return commands;
    }

    /// <summary>The declared and derived refusal codes of one offered operation, in identifier order.</summary>
    /// <param name="model">The built project model holding derived refusals and configured standard codes.</param>
    /// <param name="operation">The offered operation metadata.</param>
    /// <returns>The deduplicated refusal codes in ordinal order.</returns>
    private static List<string> RefusalsOf(ProjectModel model, ScreenContractsRenderer.OfferedOperation operation)
    {
        var codes = new SortedSet<string>(operation.Refusals, StringComparer.Ordinal);

        if (model.DerivedRefusals.TryGetValue(operation.UseCaseId, out var derived))
        {
            foreach (var code in derived)
            {
                codes.Add(code switch
                {
                    "forbidden" => model.Config.ForbiddenCode,
                    "invalid-input" => model.Config.InvalidInputCode,
                    _ => code,
                });
            }
        }

        return [.. codes];
    }

    /// <summary>The offered operations of one screen contract: its explicit operation metadata when the contract carries it, else derived from its offers and the use-case records.</summary>
    /// <param name="model">The built project model holding the use-case records.</param>
    /// <param name="contract">The screen contract.</param>
    /// <returns>The offered operations in contract order.</returns>
    private static List<ScreenContractsRenderer.OfferedOperation> OperationsOf(ProjectModel model, ScreenContractsRenderer.ScreenContract contract)
    {
        if (contract.Operations is { Count: > 0 } operations)
        {
            return operations.ToList();
        }

        var inferred = new List<ScreenContractsRenderer.OfferedOperation>();

        foreach (var offer in contract.Offers.Distinct(StringComparer.Ordinal))
        {
            if (!model.ById.TryGetValue(offer, out var record))
            {
                continue;
            }

            var kind = record.Field(RecordFields.Kind) ?? "";

            if (kind is not ("query" or "command"))
            {
                continue;
            }

            inferred.Add(new ScreenContractsRenderer.OfferedOperation(
                offer,
                SyncNaming.SanitizeConstName(StemOf(offer)),
                kind,
                []));
        }

        return inferred;
    }

    /// <summary>The caller inputs of one query in record order, each marked route-bound when its HTTP route names it as a path parameter.</summary>
    /// <param name="model">The built project model holding the use-case records.</param>
    /// <param name="useCaseId">The query use-case identifier.</param>
    /// <returns>The parameter fields.</returns>
    private static List<ParamField> ParamsOf(ProjectModel model, string useCaseId)
    {
        if (!model.ById.TryGetValue(useCaseId, out var record))
        {
            return [];
        }

        var routeParams = RouteParamsOf(HttpRouteOf(record));
        var fields = new List<ParamField>();

        foreach (var entry in record.Objects(RecordFields.Inputs))
        {
            var origin = TextOf(entry, RecordFields.Origin) ?? "caller";

            if (origin != "caller")
            {
                continue;
            }

            var name = TextOf(entry, RecordFields.Name);

            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var type = TextOf(entry, RecordFields.Type) ?? "text";
            var choices = StringsOf(entry, RecordFields.Choices);
            var required = entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty(RecordFields.Required, out var requiredNode)
                && requiredNode.ValueKind == JsonValueKind.True;
            var isRoute = routeParams.Contains(name, StringComparer.Ordinal)
                || routeParams.Contains(SyncNaming.Camel(name), StringComparer.Ordinal);
            fields.Add(new ParamField(name, TypeOfField(type, choices), required, isRoute, choices.Count > 0 ? choices : null));
        }

        return fields;
    }

    /// <summary>The TypeScript type of one record input: a choice input as its string-literal union, numbers and booleans by kind, lists and objects by shape, every other type as its wire string.</summary>
    /// <param name="type">The record field type.</param>
    /// <param name="choices">The choices of a choice input, or none.</param>
    /// <returns>The TypeScript type text.</returns>
    private static string TypeOfField(string type, List<string> choices) =>
        type switch
        {
            "choice" when choices.Count > 0 => string.Join(" | ", choices.Select(choice => $"\"{SyncNaming.EscapeLiteral(choice)}\"")),
            "integer" or "decimal" => "number",
            "boolean" => "boolean",
            "list" => "unknown[]",
            "object" => "Record<string, unknown>",
            _ => "string",
        };

    /// <summary>The queries one command invalidates, in identifier order: the invalidations its OpenAPI operation declares plus every HTTP query that reads an aggregate the command writes, with each read model resolved to the aggregate it is keyed by.</summary>
    /// <param name="model">The built project model holding the use-case records.</param>
    /// <param name="commandId">The command use-case identifier.</param>
    /// <param name="names">The global use-case export names by identifier.</param>
    /// <param name="index">The merged OpenAPI operation index.</param>
    /// <returns>The invalidated queries.</returns>
    private static List<InvalidatedQuery> InvalidatesOf(
        ProjectModel model,
        string commandId,
        Dictionary<string, (string Camel, string Pascal)> names,
        OpenApiMetadataIndex index)
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);

        if (index.OperationsByUseCase.TryGetValue(commandId, out var operation))
        {
            foreach (var invalidated in operation.Invalidates)
            {
                ids.Add(invalidated);
            }
        }

        if (model.ById.TryGetValue(commandId, out var command))
        {
            var writes = new HashSet<string>(command.Ids(RecordFields.Writes), StringComparer.Ordinal);

            foreach (var candidate in model.Records.Where(record =>
                record.Type == RecordTypes.UseCase
                && !record.Derived
                && record.Field(RecordFields.Kind) == "query"
                && IsHttpReachable(model, record)))
            {
                if (ReadsOf(model, candidate).Overlaps(writes))
                {
                    ids.Add(candidate.Id);
                }
            }
        }

        var invalidatedQueries = new List<InvalidatedQuery>();

        foreach (var id in ids)
        {
            if (!model.ById.ContainsKey(id))
            {
                continue;
            }

            invalidatedQueries.Add(new InvalidatedQuery(id, NamesOf(id, names).Camel));
        }

        return invalidatedQueries;
    }

    /// <summary>The display copy of each refusal code of one command: the message its refusal result states, else the code itself.</summary>
    /// <param name="model">The built project model holding the result records.</param>
    /// <param name="commandId">The command use-case identifier.</param>
    /// <param name="refusals">The declared refusal codes in identifier order.</param>
    /// <returns>One code and copy pair per refusal code.</returns>
    private static List<KeyValuePair<string, string>> RefusalCopyOf(
        ProjectModel model,
        string commandId,
        IReadOnlyList<string> refusals)
    {
        var copy = new Dictionary<string, string>(StringComparer.Ordinal);

        if (model.ById.TryGetValue(commandId, out var command))
        {
            foreach (var entry in command.Objects(RecordFields.Results))
            {
                if (TextOf(entry, RecordFields.Outcome) != "refusal")
                {
                    continue;
                }

                var code = RefusalCode.CodeOf(TextOf(entry, RecordFields.Refusal) ?? TextOf(entry, RecordFields.Code));

                if (code is { Length: > 0 } && TextOf(entry, RecordFields.Message) is { Length: > 0 } message)
                {
                    copy.TryAdd(code, message);
                }
            }
        }

        foreach (var result in model.Records.Where(record =>
            record.Type == RecordTypes.Result && string.Equals(record.PageId, commandId, StringComparison.Ordinal)))
        {
            if (RefusalCode.Of(result) is { Length: > 0 } code
                && result.Field(RecordFields.Message) is { Length: > 0 } message)
            {
                copy.TryAdd(code, message);
            }
        }

        return refusals
            .Select(code => new KeyValuePair<string, string>(code, copy.TryGetValue(code, out var text) ? text : code))
            .ToList();
    }

    /// <summary>The aggregates one use case reads: its reads field and every reads list its output groups declare, with each read model resolved to the aggregate it is keyed by.</summary>
    /// <param name="model">The built project model holding the read-model records.</param>
    /// <param name="record">The use-case record.</param>
    /// <returns>The read record identifiers.</returns>
    private static HashSet<string> ReadsOf(ProjectModel model, Record record)
    {
        var reads = new HashSet<string>(record.Ids(RecordFields.Reads), StringComparer.Ordinal);

        if (record.Raw.ValueKind == JsonValueKind.Object)
        {
            CollectReads(record.Raw, reads);
        }

        var pending = new Queue<string>(reads);
        var seen = new HashSet<string>(reads, StringComparer.Ordinal);

        while (pending.Count > 0)
        {
            var id = pending.Dequeue();

            if (model.ById.TryGetValue(id, out var read)
                && read.Type == RecordTypes.ReadModel
                && read.Field(RecordFields.KeyedBy) is { Length: > 0 } keyedBy)
            {
                reads.Add(keyedBy);

                if (seen.Add(keyedBy))
                {
                    pending.Enqueue(keyedBy);
                }
            }
        }

        return reads;
    }

    /// <summary>Adds every string of every reads list under one JSON node to the set.</summary>
    /// <param name="node">The node to walk.</param>
    /// <param name="reads">The read identifiers so far, appended in place.</param>
    private static void CollectReads(JsonElement node, HashSet<string> reads)
    {
        switch (node.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in node.EnumerateObject())
                {
                    if (property.NameEquals(RecordFields.Reads) && property.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var entry in property.Value.EnumerateArray())
                        {
                            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } id)
                            {
                                reads.Add(id);
                            }
                        }
                    }

                    CollectReads(property.Value, reads);
                }

                break;
            case JsonValueKind.Array:
                foreach (var entry in node.EnumerateArray())
                {
                    CollectReads(entry, reads);
                }

                break;
        }
    }

    /// <summary>The global export names of the HTTP use cases the hook file covers: the screen-offered ones when any screen offers one, else every HTTP use case, ordered by module then identifier with a numeric suffix on a repeated name.</summary>
    /// <param name="model">The built project model holding the use-case and screen records.</param>
    /// <returns>The camelCase and PascalCase export bases by use-case identifier.</returns>
    private static Dictionary<string, (string Camel, string Pascal)> GlobalNamesOf(ProjectModel model)
    {
        var httpUseCases = model.Records
            .Where(record => record.Type == RecordTypes.UseCase && !record.Derived)
            .Where(record => record.Field(RecordFields.Kind) is "query" or "command")
            .Where(record => IsHttpReachable(model, record))
            .OrderBy(record => record.Module ?? "", StringComparer.Ordinal)
            .ThenBy(record => record.Id, StringComparer.Ordinal)
            .ToList();
        var offered = new HashSet<string>(
            model.Records
                .Where(record => record.Type == RecordTypes.Screen && !record.Derived)
                .SelectMany(record => record.Ids(RecordFields.Offers)),
            StringComparer.Ordinal);
        var selected = httpUseCases.Where(record => offered.Contains(record.Id)).ToList();
        var covered = selected.Count > 0 ? selected : httpUseCases;
        var names = new Dictionary<string, (string Camel, string Pascal)>(StringComparer.Ordinal);
        var takenCamel = new HashSet<string>(StringComparer.Ordinal);
        var takenPascal = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in covered)
        {
            var stem = StemOf(record.Id);
            names[record.Id] = (
                SyncNaming.UniqueName(SyncNaming.Camel(SanitizeStem(stem)), takenCamel),
                SyncNaming.UniqueName(SyncNaming.SanitizeConstName(stem), takenPascal));
        }

        return names;
    }

    /// <summary>The export names of one use case: its global hook names when the hook file covers it, else the stem-derived names.</summary>
    /// <param name="useCaseId">The use-case identifier.</param>
    /// <param name="names">The global use-case export names by identifier.</param>
    /// <returns>The camelCase and PascalCase export bases.</returns>
    private static (string Camel, string Pascal) NamesOf(string useCaseId, Dictionary<string, (string Camel, string Pascal)> names) =>
        names.TryGetValue(useCaseId, out var known)
            ? known
            : (SyncNaming.Camel(SanitizeStem(StemOf(useCaseId))), SyncNaming.SanitizeConstName(StemOf(useCaseId)));

    /// <summary>The camelCase HeyAPI operation base of one offered operation.</summary>
    /// <param name="operation">The offered operation.</param>
    /// <returns>The camelCase operation base.</returns>
    private static string OperationCamelOf(ScreenContractsRenderer.OfferedOperation operation) =>
        SyncNaming.Camel(SyncNaming.SanitizeConstName(
            operation.OperationId.Length > 0 ? operation.OperationId : StemOf(operation.UseCaseId)));

    /// <summary>The kebab-case stem of one identifier, after its last slash and dot.</summary>
    /// <param name="id">The record identifier.</param>
    /// <returns>The stem, such as list-check-ins.</returns>
    private static string StemOf(string id)
    {
        var name = Identifiers.TrySplit(id, out _, out _, out var tail) && tail.Length > 0 ? tail : id;
        var dot = name.LastIndexOf('.');
        return dot >= 0 ? name[(dot + 1)..] : name;
    }

    /// <summary>The stem in the separator spelling the camelCase conversion reads as one word per segment.</summary>
    /// <param name="stem">The kebab-case stem.</param>
    /// <returns>The stem ready for camelCase conversion.</returns>
    private static string SanitizeStem(string stem) =>
        SyncNaming.SanitizeConstName(stem).Length > 0 ? stem : "Value";

    /// <summary>Whether the use case is reachable over HTTP: it declares an http block, or a web entry point reaches it through its via links.</summary>
    /// <param name="model">The built project model holding the entry-point records.</param>
    /// <param name="record">The use-case record.</param>
    /// <returns>True when an http block or a web entry point reaches the use case.</returns>
    private static bool IsHttpReachable(ProjectModel model, Record record)
    {
        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Http, out var http)
            && http.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        foreach (var target in record.Ids(RecordFields.Via))
        {
            if (model.ById.TryGetValue(target, out var point)
                && point.Type == RecordTypes.EntryPoint
                && ScaffoldNaming.WebKinds.Contains(point.Field(RecordFields.Kind) ?? ""))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The Svelte frontends the target serves: the one frontend whose folder holds the target root when one does, else every Svelte frontend.</summary>
    /// <param name="model">The built project model holding the frontends.</param>
    /// <param name="target">The screen-data-slices sync target.</param>
    /// <returns>The serving frontends in declaration order.</returns>
    private static List<FrontendConfig> ServingFrontendsOf(ProjectModel model, SyncTarget target)
    {
        var frontends = model.Config.Frontends
            .Where(frontend => frontend.Platform == "svelte")
            .ToList();
        var root = TargetRootOf(model, target);
        var containing = frontends
            .Where(frontend => IsInside(root, Path.GetFullPath(frontend.Path)))
            .OrderByDescending(frontend => Path.GetFullPath(frontend.Path).Length)
            .FirstOrDefault();

        return containing is null ? frontends : [containing];
    }

    /// <summary>Whether one absolute path sits at or under another absolute folder.</summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="folder">The absolute folder.</param>
    /// <returns>True when the path equals or sits under the folder.</returns>
    private static bool IsInside(string path, string folder) =>
        string.Equals(path, folder, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>The absolute folder the target root resolves in: the path before the {screen} placeholder, or the whole path.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="target">The screen-data-slices sync target.</param>
    /// <returns>The absolute target root folder.</returns>
    private static string TargetRootOf(ProjectModel model, SyncTarget target)
    {
        var index = target.Path.IndexOf("{screen}", StringComparison.Ordinal);
        var relative = index >= 0 ? target.Path[..index] : target.Path;
        return FolderOf(model.Config.Root, relative.TrimEnd('/', '\\'));
    }

    /// <summary>The absolute slice folder of one screen under the target path.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="target">The screen-data-slices sync target.</param>
    /// <param name="screenId">The screen record identifier.</param>
    /// <returns>The absolute slice folder.</returns>
    private static string SliceFolderOf(ProjectModel model, SyncTarget target, string screenId) =>
        FolderOf(model.Config.Root, target.Path.Replace("{screen}", ScreenScaffoldRender.FolderOf(screenId), StringComparison.Ordinal));

    /// <summary>The absolute route folder of one screen under the frontend routes root, with each route parameter segment in SvelteKit bracket spelling.</summary>
    /// <param name="frontend">The serving frontend.</param>
    /// <param name="route">The screen route.</param>
    /// <returns>The absolute route folder.</returns>
    private static string RouteFolderOf(FrontendConfig frontend, string route)
    {
        var parts = new List<string> { frontend.Path, "src", "routes" };

        foreach (var segment in route.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            parts.Add(segment.Replace('{', '[').Replace('}', ']'));
        }

        return Path.GetFullPath(Path.Combine([.. parts]));
    }

    /// <summary>The absolute path of the generated use-case hooks file of one frontend: the workspace API client litespec folder when configured, else the frontend client litespec folder, else the API client src litespec folder, else the hooks target folder.</summary>
    /// <param name="model">The built project model holding the API client configuration.</param>
    /// <param name="frontend">The serving frontend.</param>
    /// <returns>The absolute hooks file path.</returns>
    private static string HooksFileOf(ProjectModel model, FrontendConfig frontend)
    {
        string? folder = SyncPlan.WorkspaceClientLitespecFolder(model);

        if (folder is null && frontend.Client is { } client)
        {
            folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(client.Generated)) ?? "", "litespec");
        }

        if (folder is null && model.Config.ApiClientSrc.Length > 0)
        {
            folder = Path.Combine(model.Config.ApiClientSrc, "litespec");
        }

        if (folder is null && model.Config.Sync.FirstOrDefault(candidate => candidate.Kind == "svelte-use-case-hooks") is { } hooksTarget)
        {
            folder = FolderOf(model.Config.Root, hooksTarget.Path);
        }

        return Path.Combine(folder ?? model.Config.Root, "use-case-hooks.generated.ts");
    }

    /// <summary>The closed audience profile of a declared value, session when it names none of the four.</summary>
    /// <param name="audience">The declared audience text, or null.</param>
    /// <returns>The audience profile name.</returns>
    private static string NormalizeAudience(string? audience) =>
        (audience?.Trim().ToLowerInvariant() ?? "") switch
        {
            "capability-token" => "capability-token",
            "device-key" => "device-key",
            "static" => "static",
            _ => "session",
        };

    /// <summary>The slices setting of one screen record, or null when it declares none or names no record.</summary>
    /// <param name="model">The built project model holding the screen records.</param>
    /// <param name="screenId">The screen record identifier.</param>
    /// <returns>The slices setting text.</returns>
    private static string? SlicesOf(ProjectModel model, string screenId) =>
        model.ById.TryGetValue(screenId, out var screen) ? screen.Field("slices") : null;

    /// <summary>The distinct route parameter names of one screen route, in route order.</summary>
    /// <param name="route">The screen route.</param>
    /// <returns>The parameter names.</returns>
    private static List<string> RouteParamNames(string route)
    {
        var names = new List<string>();

        foreach (var token in ScreenContractsRenderer.ParseRouteParameterTokens(route))
        {
            if (!names.Contains(token.Name, StringComparer.Ordinal))
            {
                names.Add(token.Name);
            }
        }

        return names;
    }

    /// <summary>The route parameters of one HTTP route template, in template order.</summary>
    /// <param name="route">The HTTP route template, or null.</param>
    /// <returns>The parameter names inside braces.</returns>
    private static List<string> RouteParamsOf(string? route)
    {
        var parameters = new List<string>();

        if (string.IsNullOrWhiteSpace(route))
        {
            return parameters;
        }

        var at = 0;

        while (at < route.Length)
        {
            var open = route.IndexOf('{', at);

            if (open < 0)
            {
                break;
            }

            var close = route.IndexOf('}', open + 1);

            if (close < 0)
            {
                break;
            }

            var name = route[(open + 1)..close].Trim();

            if (name.Length > 0)
            {
                parameters.Add(name);
            }

            at = close + 1;
        }

        return parameters;
    }

    /// <summary>The HTTP route one use case declares, or null when its record declares none.</summary>
    /// <param name="record">The use-case record.</param>
    /// <returns>The route template text.</returns>
    private static string? HttpRouteOf(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Http, out var http)
        && http.ValueKind == JsonValueKind.Object
        ? TextOf(http, RecordFields.Route)
        : null;

    /// <summary>The header lines every generated slice file opens with.</summary>
    /// <returns>The two header lines.</returns>
    private static List<string> HeaderLines() =>
        [SyncNaming.HeaderLine, "// Auto-generated by litespec sync. Do not edit."];

    /// <summary>The comma-separated double-quoted literals of a string list, in the order given.</summary>
    /// <param name="values">The values to quote.</param>
    /// <returns>The list body without brackets.</returns>
    private static string StringList(IReadOnlyList<string> values) =>
        string.Join(", ", values.Select(value => $"\"{SyncNaming.EscapeLiteral(value)}\""));

    /// <summary>Reads one string member of a JSON object, or null when it is missing or not a string.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>The string entries of one array member of a JSON object, in order.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string values, or none when the member is absent or not an array.</returns>
    private static List<string> StringsOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var array)
        && array.ValueKind == JsonValueKind.Array
            ? array.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!)
                .ToList()
            : [];

    /// <summary>The POSIX import specifier of one file seen from one folder: the relative path with forward slashes, dot-prefixed when it sits below the folder.</summary>
    /// <param name="fromDirectory">The absolute folder the import is written in.</param>
    /// <param name="toFile">The absolute file the import names.</param>
    /// <returns>The import specifier text.</returns>
    private static string RelativeImport(string fromDirectory, string toFile)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(fromDirectory), Path.GetFullPath(toFile))
            .Replace('\\', '/');
        return relative.StartsWith("./", StringComparison.Ordinal) || relative.StartsWith("../", StringComparison.Ordinal)
            ? relative
            : "./" + relative;
    }

    /// <summary>Combines a root with a forward-slash relative target path into an absolute folder.</summary>
    /// <param name="root">The absolute root.</param>
    /// <param name="relative">The relative path, written with forward slashes.</param>
    /// <returns>The absolute combined folder.</returns>
    private static string FolderOf(string root, string relative) =>
        Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
}

#pragma warning disable SA1402
/// <summary>Collects generated screen data slices when linked.</summary>
static partial class SyncPlan
{
    /// <summary>Collects generated screen data slices when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectScreenDataSlices(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        ScreenDataSlicesRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
