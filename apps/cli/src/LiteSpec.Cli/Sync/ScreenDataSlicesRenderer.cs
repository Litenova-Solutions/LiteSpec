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
///     <c>permissions.generated.ts</c> module holding the screen permission tuple when the screen
///     declares permissions, one <c>queries/{use-case}.generated.ts</c> module per offered query
///     with its typed query-options builder calling the generated HeyAPI options directly and its
///     hook contract re-exports, and the thin <c>queries.generated.ts</c> compatibility barrel
///     re-exporting them; one <c>commands/{use-case}.generated.ts</c> module per offered command
///     with its mutation-options builder spreading the generated HeyAPI mutation, explicit
///     invalidations of the queries it writes through, and its exhaustive refusal copy switch,
///     plus the thin <c>commands.generated.ts</c> compatibility barrel carrying the mutation
///     facet mark; one
///     <c>prefetch.generated.ts</c> warming every offered query; and the route loader
///     <c>+page.ts</c> beside the screen page. The slice files import the generated HeyAPI
///     options and the use-case hook contracts directly in single import blocks, so no
///     intermediate wrapper layer is needed, and when more than one screen maps to one
///     route loader path sync records an error and emits no loader there instead of
///     overwriting it. Every screen contract is included; the <c>slices</c> setting no longer
///     opts a screen out. A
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
    /// <param name="RequiredPathParams">Required path parameter names from OpenAPI and the use-case record.</param>
    /// <param name="RequiredQueryParams">Required query parameter names from OpenAPI and the use-case record.</param>
    /// <param name="AllPathParams">All declared path parameter names from OpenAPI and the use-case record.</param>
    /// <param name="AllQueryParams">All declared query parameter names from OpenAPI and the use-case record.</param>
    public sealed record QuerySlice(
        string UseCaseId,
        string Camel,
        string Pascal,
        string OperationCamel,
        IReadOnlyList<ParamField> Params,
        IReadOnlyList<string> Refusals,
        IReadOnlyList<string>? RequiredPathParams = null,
        IReadOnlyList<string>? RequiredQueryParams = null,
        IReadOnlyList<string>? AllPathParams = null,
        IReadOnlyList<string>? AllQueryParams = null);

    /// <summary>Required and optional path/query parameter names extracted from an OpenAPI operation.</summary>
    private sealed record OpenApiOperationParams(
        IReadOnlyList<string> RequiredPath,
        IReadOnlyList<string> RequiredQuery,
        IReadOnlyList<string> AllPath,
        IReadOnlyList<string> AllQuery);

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
        var (names, emittedQueryKeys) = GlobalNamesAndQueryKeysOf(model);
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

            var included = contracts;

            if (!ready || included.Count == 0)
            {
                continue;
            }

            var audience = NormalizeAudience(frontend.Audience);
            var svelteQueryFile = Path.GetFullPath(Path.Combine(client!.Generated, "@tanstack", "svelte-query.gen.ts"));
            var tanStackExports = SvelteHooksRenderer.ReadExportedSymbols(svelteQueryFile);
            var openApiParams = ReadOpenApiParameters(client.Contract);
            var hooksFile = HooksFileOf(model, frontend);
            var index = SvelteHooksRenderer.OperationsIndexOf(model);

            var plannedQueries = included
                .Select(contract => QuerySlicesOf(model, contract, names, openApiParams))
                .ToList();
            var blockedLoaderPaths = BlockedLoaderPathsOf(model, frontend, included, plannedQueries, audience, errors);

            for (var contractIndex = 0; contractIndex < included.Count; contractIndex++)
            {
                var contract = included[contractIndex];
                var queries = plannedQueries[contractIndex];
                var commands = CommandSlicesOf(model, contract, names, index, emittedQueryKeys);
                var restricted = ScreenContractsRenderer.TransportOf(contract.Transport) == "server-session"
                    || contract.OfflineCapable;
                var isStatic = audience == "static";
                var queryBuilders = !restricted && !isStatic;

                if (isStatic && queries.Count > 0)
                {
                    errors.Add($"Screen '{contract.Id}' on static frontend '{frontendName}' offers an HTTP query; static frontends emit no query builders or route loader.");
                }

                var sliceFolder = SliceFolderOf(model, target, contract.Id);
                AddQueryFiles(files, contract, audience, queries, queryBuilders, sliceFolder, hooksFile, svelteQueryFile, tanStackExports);

                if (!restricted && commands.Count > 0)
                {
                    AddCommandFiles(files, commands, sliceFolder, hooksFile, svelteQueryFile, tanStackExports);
                }

                if (queryBuilders && queries.Count > 0)
                {
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(sliceFolder, "prefetch.generated.ts"),
                        RenderPrefetch(contract, audience, queries, tanStackExports)));
                    var routeFolder = RouteFolderOf(frontend, contract.Route);
                    var loaderPath = Path.Combine(routeFolder, "+page.ts");

                    if (!blockedLoaderPaths.Contains(loaderPath) && !IsHandWrittenRouteLoader(loaderPath))
                    {
                        files.Add(new SyncPlan.SyncedFile(
                            loaderPath,
                            RenderLoader(model, contract, audience, queries, sliceFolder, routeFolder, tanStackExports)));
                    }
                }
            }
        }
    }

    /// <summary>Finds route loader paths that more than one included screen maps to, so sync records an error and emits no loader there instead of overwriting one screen loader with another.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="frontend">The serving frontend.</param>
    /// <param name="included">The included screen contracts in contract order.</param>
    /// <param name="plannedQueries">The query slices planned per included contract, in the same order.</param>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <param name="errors">The target error list.</param>
    /// <returns>The blocked absolute loader paths.</returns>
    private static HashSet<string> BlockedLoaderPathsOf(
        ProjectModel model,
        FrontendConfig frontend,
        List<ScreenContractsRenderer.ScreenContract> included,
        List<List<QuerySlice>> plannedQueries,
        string audience,
        List<string> errors)
    {
        var blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var reported = new HashSet<string>(StringComparer.Ordinal);
        var byLoaderPath = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        var byScreenId = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        for (var index = 0; index < included.Count; index++)
        {
            var contract = included[index];
            var restricted = ScreenContractsRenderer.TransportOf(contract.Transport) == "server-session"
                || contract.OfflineCapable;

            if (restricted || audience == "static" || plannedQueries[index].Count == 0)
            {
                continue;
            }

            var loaderPath = Path.Combine(RouteFolderOf(frontend, contract.Route), "+page.ts");

            if (!byLoaderPath.TryGetValue(loaderPath, out var pathGroup))
            {
                pathGroup = [];
                byLoaderPath.Add(loaderPath, pathGroup);
            }

            pathGroup.Add(index);

            if (!byScreenId.TryGetValue(contract.Id, out var idGroup))
            {
                idGroup = [];
                byScreenId.Add(contract.Id, idGroup);
            }

            idGroup.Add(index);
        }

        foreach (var (loaderPath, group) in byLoaderPath)
        {
            var screenIds = group
                .Select(index => included[index].Id)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
            var routes = group
                .Select(index => included[index].Route)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(route => route, StringComparer.Ordinal)
                .ToList();

            if (screenIds.Count <= 1 && routes.Count <= 1)
            {
                continue;
            }

            blocked.Add(loaderPath);
            var relative = Path.GetRelativePath(model.Config.Root, loaderPath).Replace('\\', '/');

            if (screenIds.Count > 1)
            {
                foreach (var screenId in screenIds)
                {
                    reported.Add(screenId);
                }

                errors.Add(
                    $"Screens '{string.Join("', '", screenIds)}' map to more than one route path at '{relative}'; sync will not overwrite '+page.ts' for a multi-route screen.");
            }
            else if (reported.Add(screenIds[0]))
            {
                errors.Add(
                    $"Screen '{screenIds[0]}' maps to more than one route path ({string.Join(", ", routes)}) at '{relative}'; sync will not overwrite '+page.ts' for a multi-route screen.");
            }
        }

        foreach (var (screenId, group) in byScreenId)
        {
            var routes = group
                .Select(index => included[index].Route)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(route => route, StringComparer.Ordinal)
                .ToList();

            if (routes.Count <= 1)
            {
                continue;
            }

            foreach (var index in group)
            {
                blocked.Add(Path.Combine(RouteFolderOf(frontend, included[index].Route), "+page.ts"));
            }

            if (reported.Add(screenId))
            {
                var relative = Path.GetRelativePath(model.Config.Root, Path.Combine(RouteFolderOf(frontend, routes[0]), "+page.ts")).Replace('\\', '/');
                errors.Add(
                    $"Screen '{screenId}' maps to more than one route path ({string.Join(", ", routes)}) at '{relative}'; sync will not overwrite '+page.ts' for a multi-route screen.");
            }
        }

        return blocked;
    }

    /// <summary>Adds the split query files of one screen: the permission tuple module when the screen declares permissions, one module per offered query under <c>queries/</c> when query builders are emitted, and the thin <c>queries.generated.ts</c> compatibility barrel re-exporting them (or, when no query builders are emitted, the route parameter helpers beside the permissions re-export).</summary>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="contract">The screen contract.</param>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <param name="queries">Every offered query of the screen, in contract order.</param>
    /// <param name="queryBuilders">Whether direct HeyAPI query builders are emitted; false keeps only the route parameter helpers and the permission tuple.</param>
    /// <param name="sliceFolder">The absolute slice folder of the screen.</param>
    /// <param name="hooksFile">The absolute path of the generated use-case hooks file.</param>
    /// <param name="svelteQueryFile">The absolute path of the HeyAPI generated TanStack Svelte Query file.</param>
    /// <param name="tanStackExports">Exported symbol names from <c>@tanstack/svelte-query.gen.ts</c>, or null when absent on disk.</param>
    private static void AddQueryFiles(
        List<SyncPlan.SyncedFile> files,
        ScreenContractsRenderer.ScreenContract contract,
        string audience,
        List<QuerySlice> queries,
        bool queryBuilders,
        string sliceFolder,
        string hooksFile,
        string svelteQueryFile,
        IReadOnlySet<string>? tanStackExports)
    {
        var hasPermissions = contract.Permissions.Count > 0;

        if (hasPermissions)
        {
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(sliceFolder, "permissions.generated.ts"),
                RenderPermissions(contract)));
        }

        if (!queryBuilders)
        {
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(sliceFolder, "queries.generated.ts"),
                RenderRestrictedQueries(contract, hasPermissions)));
            return;
        }

        var queryFolder = Path.Combine(sliceFolder, "queries");
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var stems = new List<string>(queries.Count);

        foreach (var query in queries)
        {
            var stem = UniqueFileStem(query.Camel, taken);
            stems.Add(stem);
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(queryFolder, stem + ".generated.ts"),
                RenderQuerySlice(query, audience, queryFolder, hooksFile, svelteQueryFile, HasQueryOptions(query, tanStackExports))));
        }

        files.Add(new SyncPlan.SyncedFile(
            Path.Combine(sliceFolder, "queries.generated.ts"),
            RenderQueriesBarrel(contract, queries, stems)));
    }

    /// <summary>Renders <c>permissions.generated.ts</c>: the permission tuple of one screen.</summary>
    /// <param name="contract">The screen contract.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderPermissions(ScreenContractsRenderer.ScreenContract contract)
    {
        var folder = ScreenScaffoldRender.FolderOf(contract.Id);
        var screenCamel = SyncNaming.Camel(folder);
        var lines = HeaderLines([contract.Id]);
        lines.Add("");
        lines.Add($"export const {screenCamel}Permissions = [{StringList(contract.Permissions)}] as const;");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders one per-query module under <c>queries/</c>: its typed parameter interface, its options builder typed from HeyAPI <c>Parameters&lt;typeof *Options&gt;[0]</c> (or fallback key factory when absent), and its hook re-exports.</summary>
    /// <param name="query">The offered query.</param>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <param name="queryFolder">The absolute <c>queries/</c> folder of the screen slice.</param>
    /// <param name="hooksFile">The absolute path of the generated use-case hooks file.</param>
    /// <param name="svelteQueryFile">The absolute path of the HeyAPI generated TanStack Svelte Query file.</param>
    /// <param name="hasOptions">Whether <c>{op}Options</c> exists in <c>@tanstack/svelte-query.gen.ts</c>.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderQuerySlice(
        QuerySlice query,
        string audience,
        string queryFolder,
        string hooksFile,
        string svelteQueryFile,
        bool hasOptions)
    {
        var lines = HeaderLines([query.UseCaseId]);

        if (hasOptions)
        {
            lines.Add("import {");
            lines.Add($"  {query.OperationCamel}Options,");
            lines.Add("} from \"" + SyncNaming.EscapeLiteral(RelativeImport(queryFolder, svelteQueryFile)) + "\";");
        }

        var hooksImport = RelativeImport(queryFolder, hooksFile);
        lines.Add("import {");
        lines.Add($"  {query.Camel}Contract,");
        lines.Add($"  {query.Camel}Keys,");
        lines.Add($"}} from \"{SyncNaming.EscapeLiteral(hooksImport)}\";");
        lines.Add("import type {");
        lines.Add($"  {query.Pascal}RefusalCode,");
        lines.Add($"}} from \"{SyncNaming.EscapeLiteral(hooksImport)}\";");
        lines.AddRange(QueryFunctionLines(query, audience, hasOptions));
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the thin <c>queries.generated.ts</c> compatibility barrel: re-exports of the permission tuple module and every per-query module, in contract order.</summary>
    /// <param name="contract">The screen contract.</param>
    /// <param name="queries">Every offered query of the screen, in contract order.</param>
    /// <param name="stems">The file stems of the per-query modules, in contract order.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderQueriesBarrel(
        ScreenContractsRenderer.ScreenContract contract,
        List<QuerySlice> queries,
        List<string> stems)
    {
        var hasPermissions = contract.Permissions.Count > 0;
        var lines = HeaderLines([contract.Id, .. queries.Select(query => query.UseCaseId)]);
        var exports = new List<string>();

        if (hasPermissions)
        {
            exports.Add("export * from \"./permissions.generated\";");
        }

        foreach (var stem in stems)
        {
            exports.Add($"export * from \"./queries/{stem}.generated\";");
        }

        if (exports.Count > 0)
        {
            lines.Add("");
            lines.AddRange(exports);
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders <c>queries.generated.ts</c> for a screen that emits no query builders: the typed route parameter helpers and, when the screen declares permissions, the re-export of its permission tuple module.</summary>
    /// <param name="contract">The screen contract.</param>
    /// <param name="hasPermissions">Whether a permissions module was emitted for the screen.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderRestrictedQueries(ScreenContractsRenderer.ScreenContract contract, bool hasPermissions)
    {
        var lines = HeaderLines([contract.Id]);
        lines.AddRange(RouteHelperLines(contract));

        if (hasPermissions)
        {
            lines.Add("");
            lines.Add("export * from \"./permissions.generated\";");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The unique kebab-case file stem of one use-case export base within one split folder: the kebab form of the camelCase base, or the base with the lowest free numeric suffix when another module already took it.</summary>
    /// <param name="camel">The camelCase export base of the use case.</param>
    /// <param name="taken">The file stems already used in the folder, appended in place.</param>
    /// <returns>The unique file stem.</returns>
    private static string UniqueFileStem(string camel, HashSet<string> taken)
    {
        var stem = SyncNaming.Kebab(camel);
        return SyncNaming.UniqueName(stem.Length > 0 ? stem : "value", taken);
    }

    /// <summary>Whether <c>@tanstack/svelte-query.gen.ts</c> exports <c>{op}Options</c> for <paramref name="query" /> (always true when the file is absent on disk).</summary>
    /// <param name="query">The offered query slice.</param>
    /// <param name="tanStackExports">Exported symbol names from <c>@tanstack/svelte-query.gen.ts</c>, or null when absent.</param>
    /// <returns>True when the options factory may be imported.</returns>
    private static bool HasQueryOptions(QuerySlice query, IReadOnlySet<string>? tanStackExports) =>
        tanStackExports is null || tanStackExports.Contains(query.OperationCamel + "Options");

    /// <summary>Whether <c>@tanstack/svelte-query.gen.ts</c> exports <c>{op}Mutation</c> for <paramref name="command" /> (always true when the file is absent on disk).</summary>
    /// <param name="command">The offered command slice.</param>
    /// <param name="tanStackExports">Exported symbol names from <c>@tanstack/svelte-query.gen.ts</c>, or null when absent.</param>
    /// <returns>True when the mutation factory may be imported.</returns>
    private static bool HasCommandMutation(CommandSlice command, IReadOnlySet<string>? tanStackExports) =>
        tanStackExports is null || tanStackExports.Contains(command.OperationCamel + "Mutation");

    /// <summary>The lines of one query section of <c>queries.generated.ts</c>: its typed parameter interface, its options builder typed from HeyAPI <c>Parameters&lt;typeof *Options&gt;[0]</c> (or fallback key factory when absent), and its hook re-exports.</summary>
    /// <param name="query">The offered query.</param>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <param name="hasOptions">Whether <c>{op}Options</c> exists in <c>@tanstack/svelte-query.gen.ts</c>.</param>
    /// <returns>The section lines, opening with a blank line.</returns>
    private static List<string> QueryFunctionLines(QuerySlice query, string audience, bool hasOptions)
    {
        var lines = new List<string> { "" };

        if (query.Params.Count == 0)
        {
            lines.Add($"export interface {query.Pascal}Params {{");
            lines.Add("}");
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

        if (!hasOptions)
        {
            lines.Add($"export function {query.Camel}QueryOptions(");
            lines.Add("  params?: Record<string, unknown>,");
            lines.Add($"  _auth?: {AuthTypeOf(audience)},");
            lines.Add(") {");
            lines.Add("  return {");
            lines.Add($"    queryKey: {query.Camel}Keys.detail(params),");
            lines.Add("    queryFn: async () => undefined as unknown,");
            lines.Add("  };");
            lines.Add("}");
        }
        else
        {
            var optionsFn = query.OperationCamel + "Options";
            var authParam = audience == "static" ? "_auth" : "auth";
            lines.Add($"export function {query.Camel}QueryOptions(");
            lines.Add($"  options?: Parameters<typeof {optionsFn}>[0],");
            lines.Add($"  {authParam}?: {AuthTypeOf(audience)},");
            lines.Add(") {");

            switch (audience)
            {
                case "capability-token":
                    lines.Add($"  return {optionsFn}(");
                    lines.Add("    (options || auth?.secret");
                    lines.Add("      ? { ...options, ...(auth?.secret ? { headers: { Authorization: \"Bearer \" + auth.secret } } : {}) }");
                    lines.Add($"      : undefined) as Parameters<typeof {optionsFn}>[0],");
                    lines.Add("  );");
                    break;
                case "device-key":
                    lines.Add($"  return {optionsFn}(");
                    lines.Add("    (options || auth?.secret");
                    lines.Add("      ? { ...options, ...(auth?.secret ? { headers: { \"X-Device-Key\": auth.secret } } : {}) }");
                    lines.Add($"      : undefined) as Parameters<typeof {optionsFn}>[0],");
                    lines.Add("  );");
                    break;
                case "static":
                    lines.Add($"  return {optionsFn}(options as Parameters<typeof {optionsFn}>[0]);");
                    break;
                default:
                    lines.Add($"  return {optionsFn}(");
                    lines.Add("    (options || auth?.fetch");
                    lines.Add("      ? { ...options, ...(auth?.fetch ? { fetch: auth.fetch } : {}) }");
                    lines.Add($"      : undefined) as Parameters<typeof {optionsFn}>[0],");
                    lines.Add("  );");
                    break;
            }

            lines.Add("}");
        }

        lines.Add($"export {{ {query.Camel}Contract, {query.Camel}Keys }};");
        lines.Add($"export type {{ {query.Pascal}RefusalCode }};");
        return lines;
    }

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

    /// <summary>Adds the split command files of one screen: one module per offered command under <c>commands/</c> and the thin <c>commands.generated.ts</c> compatibility barrel carrying the mutation facet mark and re-exporting every per-command module.</summary>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="commands">Every offered command of the screen, in contract order.</param>
    /// <param name="sliceFolder">The absolute slice folder of the screen.</param>
    /// <param name="hooksFile">The absolute path of the generated use-case hooks file.</param>
    /// <param name="svelteQueryFile">The absolute path of the HeyAPI generated TanStack Svelte Query file.</param>
    /// <param name="tanStackExports">Exported symbol names from <c>@tanstack/svelte-query.gen.ts</c>, or null when absent on disk.</param>
    private static void AddCommandFiles(
        List<SyncPlan.SyncedFile> files,
        List<CommandSlice> commands,
        string sliceFolder,
        string hooksFile,
        string svelteQueryFile,
        IReadOnlySet<string>? tanStackExports)
    {
        var commandFolder = Path.Combine(sliceFolder, "commands");
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var stems = new List<string>(commands.Count);

        foreach (var command in commands)
        {
            var stem = UniqueFileStem(command.Camel, taken);
            stems.Add(stem);
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(commandFolder, stem + ".generated.ts"),
                RenderCommandSlice(command, commandFolder, hooksFile, svelteQueryFile, HasCommandMutation(command, tanStackExports))));
        }

        files.Add(new SyncPlan.SyncedFile(
            Path.Combine(sliceFolder, "commands.generated.ts"),
            RenderCommandsBarrel(commands, stems)));
    }

    /// <summary>Renders one per-command module under <c>commands/</c>: its mutation-options builder spreading the HeyAPI mutation when present and invalidating every listed query explicitly, its refusal code reader, and its exhaustive refusal copy switch.</summary>
    /// <param name="command">The offered command.</param>
    /// <param name="commandFolder">The absolute <c>commands/</c> folder of the screen slice.</param>
    /// <param name="hooksFile">The absolute path of the generated use-case hooks file.</param>
    /// <param name="svelteQueryFile">The absolute path of the HeyAPI generated TanStack Svelte Query file.</param>
    /// <param name="hasMutation">Whether <c>{op}Mutation</c> exists in <c>@tanstack/svelte-query.gen.ts</c>.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderCommandSlice(
        CommandSlice command,
        string commandFolder,
        string hooksFile,
        string svelteQueryFile,
        bool hasMutation)
    {
        var lines = HeaderLines([command.UseCaseId + "#mutation"]);
        lines.Add("import type { QueryClient } from \"@tanstack/svelte-query\";");

        if (hasMutation)
        {
            lines.Add("import {");
            lines.Add($"  {command.OperationCamel}Mutation,");
            lines.Add("} from \"" + SyncNaming.EscapeLiteral(RelativeImport(commandFolder, svelteQueryFile)) + "\";");
        }

        var hooksImport = RelativeImport(commandFolder, hooksFile);

        if (command.Invalidates.Count > 0)
        {
            lines.Add("import {");
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (var query in command.Invalidates)
            {
                if (seen.Add(query.Camel))
                {
                    lines.Add($"  {query.Camel}Keys,");
                }
            }

            lines.Add($"}} from \"{SyncNaming.EscapeLiteral(hooksImport)}\";");
        }

        lines.Add("import type {");
        lines.Add($"  {command.Pascal}RefusalCode,");
        lines.Add($"}} from \"{SyncNaming.EscapeLiteral(hooksImport)}\";");
        lines.AddRange(CommandFunctionLines(command, hasMutation));
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the thin <c>commands.generated.ts</c> compatibility barrel: the mutation facet mark of the offered commands and one re-export per per-command module, in contract order.</summary>
    /// <param name="commands">Every offered command of the screen, in contract order.</param>
    /// <param name="stems">The file stems of the per-command modules, in contract order.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderCommandsBarrel(List<CommandSlice> commands, List<string> stems)
    {
        var lines = HeaderLines(commands.Select(command => command.UseCaseId + "#mutation"));
        var marks = commands.Select(command => $"\"{SyncNaming.EscapeLiteral(command.UseCaseId)}#mutation\"");
        lines.Add("");
        lines.Add($"export const litespec = {{ implements: [{string.Join(", ", marks)}] }} as const;");
        lines.Add("");

        foreach (var stem in stems)
        {
            lines.Add($"export * from \"./commands/{stem}.generated\";");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The lines of one command section of <c>commands.generated.ts</c>: its mutation-options builder, its refusal code reader, and its exhaustive refusal copy switch.</summary>
    /// <param name="command">The offered command.</param>
    /// <param name="hasMutation">Whether <c>{op}Mutation</c> exists in <c>@tanstack/svelte-query.gen.ts</c>.</param>
    /// <returns>The section lines, opening with a blank line.</returns>
    private static List<string> CommandFunctionLines(CommandSlice command, bool hasMutation)
    {
        var lines = new List<string> { "" };
        var clientParam = command.Invalidates.Count > 0 ? "queryClient: QueryClient" : "_queryClient: QueryClient";
        lines.Add($"export function {command.Camel}MutationOptions({clientParam}) {{");
        lines.Add("  return {");

        if (hasMutation)
        {
            lines.Add($"    ...{command.OperationCamel}Mutation(),");
        }
        else
        {
            lines.Add("    mutationFn: async (_variables?: Record<string, unknown>) => undefined as unknown,");
        }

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
    /// <param name="tanStackExports">Exported symbol names from <c>@tanstack/svelte-query.gen.ts</c>, or null when absent on disk.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderPrefetch(
        ScreenContractsRenderer.ScreenContract contract,
        string audience,
        List<QuerySlice> queries,
        IReadOnlySet<string>? tanStackExports)
    {
        var folder = ScreenScaffoldRender.FolderOf(contract.Id);
        var screenPascal = SyncNaming.Pascal(folder);
        var activeQueries = queries.Where(query => HasQueryOptions(query, tanStackExports)).ToList();
        var lines = HeaderLines([contract.Id]);
        lines.Add("import type { QueryClient } from \"@tanstack/svelte-query\";");

        if (activeQueries.Count > 0)
        {
            lines.Add("import {");

            foreach (var query in activeQueries)
            {
                lines.Add($"  {query.Camel}QueryOptions,");
            }

            lines.Add("} from \"./queries.generated\";");
        }

        lines.Add("");

        if (activeQueries.Count == 0)
        {
            lines.Add($"export async function prefetch{screenPascal}(_queryClient: QueryClient, _params: Record<string, unknown> = {{}}, _auth?: {AuthTypeOf(audience)}): Promise<void> {{");
            lines.Add("}");
            return string.Join('\n', lines) + "\n";
        }

        lines.Add($"export async function prefetch{screenPascal}(queryClient: QueryClient, params: Record<string, unknown> = {{}}, auth?: {AuthTypeOf(audience)}): Promise<void> {{");

        foreach (var query in activeQueries)
        {
            lines.Add($"  await queryClient.prefetchQuery({query.Camel}QueryOptions(params as unknown as Parameters<typeof {query.Camel}QueryOptions>[0], auth)).catch(() => undefined);");
        }

        lines.Add("}");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the route loader <c>+page.ts</c> of one screen: it validates the UUID route parameters, parses the declared search parameters with their defaults, prefetches every offered query whose required path and query parameters are covered by the route and search parameters, and returns the route and search parameters for the page.</summary>
    /// <param name="model">The built project model holding offered use-case input types.</param>
    /// <param name="contract">The screen contract.</param>
    /// <param name="audience">The serving frontend audience profile.</param>
    /// <param name="queries">Every offered query of the screen, in contract order.</param>
    /// <param name="sliceFolder">The absolute slice folder of the screen.</param>
    /// <param name="routeFolder">The absolute route folder of the screen.</param>
    /// <param name="tanStackExports">Exported symbol names from <c>@tanstack/svelte-query.gen.ts</c>, or null when absent on disk.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderLoader(
        ProjectModel model,
        ScreenContractsRenderer.ScreenContract contract,
        string audience,
        List<QuerySlice> queries,
        string sliceFolder,
        string routeFolder,
        IReadOnlySet<string>? tanStackExports)
    {
        var routeParams = RouteParamNames(contract.Route);
        var uuidRouteParams = UuidRouteParamsOf(model, contract, routeParams);
        var searchParameters = contract.SearchParameters ?? [];
        var availableExprByName = BuildAvailableParamExpressions(routeParams, searchParameters);
        var authArg = audience == "session" ? "{ fetch }" : "auth";

        var prefetchTargets = new List<(QuerySlice Query, string CallLine)>();

        foreach (var query in queries)
        {
            if (!HasQueryOptions(query, tanStackExports))
            {
                continue;
            }

            if (!TryBuildLoaderQueryOptionsArg(query, availableExprByName, out var optionsArg))
            {
                continue;
            }

            var callLine = $"await queryClient.prefetchQuery({query.Camel}QueryOptions({optionsArg}, {authArg})).catch(() => undefined);";
            prefetchTargets.Add((query, callLine));
        }

        var lines = HeaderLines([contract.Id]);

        if (audience == "device-key" && prefetchTargets.Count > 0)
        {
            lines.Add("import { browser } from \"$app/environment\";");
        }

        if (uuidRouteParams.Count > 0)
        {
            lines.Add("import { error } from \"@sveltejs/kit\";");
        }

        lines.Add("import type { PageLoad } from \"./$types\";");

        var queriesImport = RelativeImport(routeFolder, Path.Combine(sliceFolder, "queries.generated.ts"));

        if (prefetchTargets.Count > 0)
        {
            lines.Add("import {");

            foreach (var (query, _) in prefetchTargets)
            {
                lines.Add($"  {query.Camel}QueryOptions,");
            }

            lines.Add($"}} from \"{SyncNaming.EscapeLiteral(queriesImport)}\";");
        }

        var destructured = new List<string>();

        if (prefetchTargets.Count > 0)
        {
            destructured.Add("parent");
        }

        if (routeParams.Count > 0)
        {
            destructured.Add("params");
        }

        if (searchParameters.Count > 0)
        {
            destructured.Add("url");
        }

        if (prefetchTargets.Count > 0 && audience is not ("capability-token" or "device-key"))
        {
            destructured.Add("fetch");
        }

        lines.Add("");
        var loadParam = destructured.Count > 0 ? $"{{ {string.Join(", ", destructured)} }}" : "";
        lines.Add($"export const load: PageLoad = async ({loadParam}) => {{");

        if (prefetchTargets.Count > 0)
        {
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
        }

        foreach (var param in uuidRouteParams)
        {
            lines.Add($"  if (!/^[0-9a-f]{{8}}-[0-9a-f]{{4}}-[0-9a-f]{{4}}-[0-9a-f]{{4}}-[0-9a-f]{{12}}$/i.test(params.{param} ?? \"\")) {{");
            lines.Add("    error(404, { code: \"not-found\", message: \"Not found\" } as unknown as App.Error);");
            lines.Add("  }");
        }

        lines.AddRange(SearchParameterLines(searchParameters));

        if (prefetchTargets.Count > 0)
        {
            if (audience == "device-key")
            {
                lines.Add("  if (browser) {");

                foreach (var (_, callLine) in prefetchTargets)
                {
                    lines.Add("    " + callLine);
                }

                lines.Add("  }");
            }
            else
            {
                foreach (var (_, callLine) in prefetchTargets)
                {
                    lines.Add("  " + callLine);
                }
            }
        }

        var returnEntries = new List<string>();

        if (routeParams.Count > 0)
        {
            returnEntries.Add("...params");
        }

        foreach (var parameter in searchParameters)
        {
            returnEntries.Add(SyncNaming.Camel(parameter.Name));
        }

        lines.Add(returnEntries.Count == 0
            ? "  return {};"
            : $"  return {{ {string.Join(", ", returnEntries)} }};");
        lines.Add("};");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Builds a lookup mapping each screen route and search parameter name (and camelCase alias) to its TypeScript expression in <c>+page.ts</c>.</summary>
    /// <param name="routeParams">Route parameter names from the screen route.</param>
    /// <param name="searchParameters">Declared search parameters of the screen.</param>
    /// <returns>The parameter expression dictionary.</returns>
    private static Dictionary<string, string> BuildAvailableParamExpressions(
        IReadOnlyList<string> routeParams,
        IReadOnlyList<ScreenContractsRenderer.ScreenSearchParameter> searchParameters)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var param in routeParams)
        {
            var expr = $"params.{param}";
            map.TryAdd(param, expr);
            map.TryAdd(SyncNaming.Camel(param), expr);
        }

        foreach (var parameter in searchParameters)
        {
            var localVar = SyncNaming.Camel(parameter.Name);
            map.TryAdd(parameter.Name, localVar);
            map.TryAdd(localVar, localVar);
        }

        return map;
    }

    /// <summary>Attempts to build the HeyAPI options argument for a query in <c>+page.ts</c>, returning false when any required path or query parameter is missing from the screen's route or search parameters.</summary>
    /// <param name="query">The offered query slice.</param>
    /// <param name="availableExprByName">Available route and search parameter expressions.</param>
    /// <param name="optionsArg">The formatted TypeScript options argument expression.</param>
    /// <returns>True when all required parameters are covered; otherwise false.</returns>
    private static bool TryBuildLoaderQueryOptionsArg(
        QuerySlice query,
        IReadOnlyDictionary<string, string> availableExprByName,
        out string optionsArg)
    {
        optionsArg = "undefined";
        var requiredPath = query.RequiredPathParams ?? [];
        var requiredQuery = query.RequiredQueryParams ?? [];

        foreach (var required in requiredPath.Concat(requiredQuery))
        {
            if (!TryResolveParamExpression(required, availableExprByName, out _))
            {
                return false;
            }
        }

        var pathEntries = BuildLoaderParamEntries(query.AllPathParams ?? [], availableExprByName);
        var queryEntries = BuildLoaderParamEntries(query.AllQueryParams ?? [], availableExprByName);

        if (pathEntries.Count == 0 && queryEntries.Count == 0)
        {
            return true;
        }

        var parts = new List<string>();

        if (pathEntries.Count > 0)
        {
            parts.Add($"path: {{ {string.Join(", ", pathEntries)} }}");
        }

        if (queryEntries.Count > 0)
        {
            parts.Add($"query: {{ {string.Join(", ", queryEntries)} }}");
        }

        optionsArg = $"{{ {string.Join(", ", parts)} }} as unknown as Parameters<typeof {query.Camel}QueryOptions>[0]";
        return true;
    }

    /// <summary>Formats key-value entries for parameters of a query that exist in the screen's available route or search parameters.</summary>
    /// <param name="paramNames">The declared parameter names of the query.</param>
    /// <param name="availableExprByName">Available route and search parameter expressions.</param>
    /// <returns>The formatted TypeScript object property assignments.</returns>
    private static List<string> BuildLoaderParamEntries(
        IReadOnlyList<string> paramNames,
        IReadOnlyDictionary<string, string> availableExprByName)
    {
        var entries = new List<string>();
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var name in paramNames)
        {
            if (!TryResolveParamExpression(name, availableExprByName, out var expr))
            {
                continue;
            }

            var key = name.Contains('-', StringComparison.Ordinal) ? SyncNaming.Camel(name) : name;

            if (seenKeys.Add(key))
            {
                entries.Add(string.Equals(key, expr, StringComparison.Ordinal) ? key : $"{key}: {expr}");
            }
        }

        return entries;
    }

    /// <summary>Resolves a parameter name (or its camelCase alias) to its TypeScript expression in <c>+page.ts</c>.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="availableExprByName">Available route and search parameter expressions.</param>
    /// <param name="expr">The resolved TypeScript expression.</param>
    /// <returns>True when found; otherwise false.</returns>
    private static bool TryResolveParamExpression(
        string name,
        IReadOnlyDictionary<string, string> availableExprByName,
        out string expr) =>
        availableExprByName.TryGetValue(name, out expr!)
        || availableExprByName.TryGetValue(SyncNaming.Camel(name), out expr!);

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

    /// <summary>The offered queries of one screen contract, in contract order, each with its caller inputs, OpenAPI parameter metadata and refusal codes.</summary>
    /// <param name="model">The built project model holding the use-case records.</param>
    /// <param name="contract">The screen contract.</param>
    /// <param name="names">The global use-case export names by identifier.</param>
    /// <param name="openApiParams">Path and query parameter metadata keyed by use-case identifier.</param>
    /// <returns>The query slices.</returns>
    private static List<QuerySlice> QuerySlicesOf(
        ProjectModel model,
        ScreenContractsRenderer.ScreenContract contract,
        Dictionary<string, (string Camel, string Pascal)> names,
        IReadOnlyDictionary<string, OpenApiOperationParams> openApiParams)
    {
        var queries = new List<QuerySlice>();

        foreach (var operation in OperationsOf(model, contract).Where(operation => operation.Kind == "query"))
        {
            var (camel, pascal) = NamesOf(operation.UseCaseId, names);
            var paramsList = ParamsOf(model, operation.UseCaseId);
            var recordRouteParams = model.ById.TryGetValue(operation.UseCaseId, out var ucRecord)
                ? RouteParamsOf(HttpRouteOf(ucRecord))
                : [];
            openApiParams.TryGetValue(operation.UseCaseId, out var oaParams);

            var requiredPath = MergeDistinctNames(
                recordRouteParams,
                oaParams?.RequiredPath,
                paramsList.Where(field => field.IsRoute && field.Required).Select(field => field.Name));
            var requiredQuery = MergeDistinctNames(
                oaParams?.RequiredQuery,
                paramsList.Where(field => !field.IsRoute && field.Required).Select(field => field.Name));
            var allPath = MergeDistinctNames(
                recordRouteParams,
                oaParams?.AllPath,
                paramsList.Where(field => field.IsRoute).Select(field => field.Name));
            var allQuery = MergeDistinctNames(
                oaParams?.AllQuery,
                paramsList.Where(field => !field.IsRoute).Select(field => field.Name));

            queries.Add(new QuerySlice(
                operation.UseCaseId,
                camel,
                pascal,
                OperationCamelOf(operation),
                paramsList,
                operation.Refusals.Distinct(StringComparer.Ordinal).OrderBy(code => code, StringComparer.Ordinal).ToList(),
                requiredPath,
                requiredQuery,
                allPath,
                allQuery));
        }

        return queries;
    }

    /// <summary>Merges parameter name sequences in order, removing duplicates while preserving the first occurrence.</summary>
    /// <param name="sources">Sequences of parameter names.</param>
    /// <returns>The deduplicated list.</returns>
    private static List<string> MergeDistinctNames(params IEnumerable<string>?[] sources)
    {
        var merged = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var source in sources)
        {
            if (source is null)
            {
                continue;
            }

            foreach (var name in source)
            {
                if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                {
                    merged.Add(name);
                }
            }
        }

        return merged;
    }

    /// <summary>Reads path and query parameter metadata per <c>x-litespec-use-case</c> from an OpenAPI JSON file on disk.</summary>
    /// <param name="contractPath">The path to the OpenAPI JSON file.</param>
    /// <returns>A dictionary keyed by use-case identifier, or empty when absent or unreadable.</returns>
    private static Dictionary<string, OpenApiOperationParams> ReadOpenApiParameters(string? contractPath)
    {
        var result = new Dictionary<string, OpenApiOperationParams>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(contractPath) || !File.Exists(contractPath))
        {
            return result;
        }

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(File.ReadAllText(contractPath));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return result;
        }

        using (document)
        {
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("paths", out var paths)
                || paths.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            JsonElement? componentParams = root.TryGetProperty("components", out var comps)
                && comps.ValueKind == JsonValueKind.Object
                && comps.TryGetProperty("parameters", out var compParamsNode)
                && compParamsNode.ValueKind == JsonValueKind.Object
                    ? compParamsNode
                    : null;

            foreach (var pathEntry in paths.EnumerateObject())
            {
                if (pathEntry.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var routeParams = RouteParamsOf(pathEntry.Name);
                var pathItemParams = ReadParameterArray(pathEntry.Value, componentParams);

                foreach (var methodEntry in pathEntry.Value.EnumerateObject())
                {
                    if (!IsHttpMethod(methodEntry.Name) || methodEntry.Value.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var useCaseId = TextOf(methodEntry.Value, LiteSpecOpenApiExtensions.UseCase);

                    if (string.IsNullOrWhiteSpace(useCaseId) || result.ContainsKey(useCaseId))
                    {
                        continue;
                    }

                    var opParams = ReadParameterArray(methodEntry.Value, componentParams);
                    var combined = MergeOperationParameters(pathItemParams, opParams);

                    var requiredPath = new List<string>(routeParams);
                    var allPath = new List<string>(routeParams);
                    var requiredQuery = new List<string>();
                    var allQuery = new List<string>();

                    foreach (var (name, location, required) in combined)
                    {
                        if (string.Equals(location, "path", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!allPath.Contains(name, StringComparer.Ordinal))
                            {
                                allPath.Add(name);
                            }

                            if (!requiredPath.Contains(name, StringComparer.Ordinal))
                            {
                                requiredPath.Add(name);
                            }
                        }
                        else if (string.Equals(location, "query", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!allQuery.Contains(name, StringComparer.Ordinal))
                            {
                                allQuery.Add(name);
                            }

                            if (required && !requiredQuery.Contains(name, StringComparer.Ordinal))
                            {
                                requiredQuery.Add(name);
                            }
                        }
                    }

                    result[useCaseId] = new OpenApiOperationParams(requiredPath, requiredQuery, allPath, allQuery);
                }
            }
        }

        return result;
    }

    /// <summary>Extracts <c>(name, in, required)</c> entries from an OpenAPI path item or operation <c>parameters</c> array.</summary>
    /// <param name="holder">The JSON object holding a <c>parameters</c> property.</param>
    /// <param name="componentParams">Optional <c>components.parameters</c> object for <c>$ref</c> lookup.</param>
    /// <returns>The parsed parameter tuples.</returns>
    private static List<(string Name, string In, bool Required)> ReadParameterArray(
        JsonElement holder,
        JsonElement? componentParams)
    {
        var list = new List<(string Name, string In, bool Required)>();

        if (!holder.TryGetProperty("parameters", out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return list;
        }

        foreach (var raw in array.EnumerateArray())
        {
            var item = raw;

            if (item.ValueKind == JsonValueKind.Object
                && TextOf(item, "$ref") is { Length: > 0 } reference
                && reference.StartsWith("#/components/parameters/", StringComparison.Ordinal)
                && componentParams is { } comps
                && comps.TryGetProperty(reference["#/components/parameters/".Length..], out var resolved))
            {
                item = resolved;
            }

            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var name = TextOf(item, "name");
            var location = TextOf(item, "in");

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(location))
            {
                continue;
            }

            var required = item.TryGetProperty("required", out var reqNode)
                && reqNode.ValueKind == JsonValueKind.True;
            list.Add((name, location, required));
        }

        return list;
    }

    /// <summary>Merges path-item and operation parameter lists so operation definitions override matching <c>(name, in)</c> entries.</summary>
    /// <param name="pathItemParams">Path-item parameters.</param>
    /// <param name="opParams">Operation parameters.</param>
    /// <returns>The merged parameter list.</returns>
    private static List<(string Name, string In, bool Required)> MergeOperationParameters(
        List<(string Name, string In, bool Required)> pathItemParams,
        List<(string Name, string In, bool Required)> opParams)
    {
        var merged = new List<(string Name, string In, bool Required)>(pathItemParams);

        foreach (var entry in opParams)
        {
            var existing = merged.FindIndex(candidate =>
                string.Equals(candidate.Name, entry.Name, StringComparison.Ordinal)
                && string.Equals(candidate.In, entry.In, StringComparison.OrdinalIgnoreCase));

            if (existing >= 0)
            {
                merged[existing] = entry;
            }
            else
            {
                merged.Add(entry);
            }
        }

        return merged;
    }

    /// <summary>Whether an OpenAPI path-item key names an HTTP method.</summary>
    /// <param name="method">The JSON property name.</param>
    /// <returns>True when it is an HTTP method.</returns>
    private static bool IsHttpMethod(string method) =>
        method.Equals("get", StringComparison.OrdinalIgnoreCase)
        || method.Equals("post", StringComparison.OrdinalIgnoreCase)
        || method.Equals("put", StringComparison.OrdinalIgnoreCase)
        || method.Equals("patch", StringComparison.OrdinalIgnoreCase)
        || method.Equals("delete", StringComparison.OrdinalIgnoreCase)
        || method.Equals("head", StringComparison.OrdinalIgnoreCase)
        || method.Equals("options", StringComparison.OrdinalIgnoreCase);

    /// <summary>The offered commands of one screen contract, in contract order, each with its invalidations and refusal copy.</summary>
    /// <param name="model">The built project model holding the use-case records.</param>
    /// <param name="contract">The screen contract.</param>
    /// <param name="names">The global use-case export names by identifier.</param>
    /// <param name="index">The merged OpenAPI operation index of the declared client contracts.</param>
    /// <param name="emittedQueryKeys">The query identifiers for which <see cref="SvelteHooksRenderer"/> emits key factories.</param>
    /// <returns>The command slices.</returns>
    private static List<CommandSlice> CommandSlicesOf(
        ProjectModel model,
        ScreenContractsRenderer.ScreenContract contract,
        Dictionary<string, (string Camel, string Pascal)> names,
        OpenApiMetadataIndex index,
        IReadOnlySet<string> emittedQueryKeys)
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
                InvalidatesOf(model, operation.UseCaseId, names, index, emittedQueryKeys),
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

    /// <summary>The queries one command invalidates, in identifier order, restricted to HTTP queries whose key factory <see cref="SvelteHooksRenderer"/> emits: the invalidations its OpenAPI operation declares plus every HTTP query that reads an aggregate the command writes, with each read model resolved to the aggregate it is keyed by.</summary>
    /// <param name="model">The built project model holding the use-case records.</param>
    /// <param name="commandId">The command use-case identifier.</param>
    /// <param name="names">The global use-case export names by identifier.</param>
    /// <param name="index">The merged OpenAPI operation index.</param>
    /// <param name="emittedQueryKeys">The query identifiers for which <see cref="SvelteHooksRenderer"/> emits key factories.</param>
    /// <returns>The invalidated queries.</returns>
    private static List<InvalidatedQuery> InvalidatesOf(
        ProjectModel model,
        string commandId,
        Dictionary<string, (string Camel, string Pascal)> names,
        OpenApiMetadataIndex index,
        IReadOnlySet<string> emittedQueryKeys)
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
            if (!emittedQueryKeys.Contains(id) || !model.ById.ContainsKey(id))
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

    /// <summary>
    ///     The global export names of the HTTP use cases <see cref="SvelteHooksRenderer"/> covers
    ///     and the query identifiers for which it emits <c>*Keys</c> factories, matching
    ///     <see cref="SvelteHooksRenderer.SelectedHookRecordsOf"/> ordering and disambiguation.
    /// </summary>
    /// <param name="model">The built project model holding the use-case and screen records.</param>
    /// <returns>The camelCase and PascalCase export bases by use-case identifier, and the emitted query key identifiers.</returns>
    private static (Dictionary<string, (string Camel, string Pascal)> Names, HashSet<string> EmittedQueryKeys) GlobalNamesAndQueryKeysOf(ProjectModel model)
    {
        var (selected, _) = SvelteHooksRenderer.SelectedHookRecordsOf(model);
        var covered = selected
            .OrderBy(record => ModuleOf(record), StringComparer.Ordinal)
            .ThenBy(record => record.Id, StringComparer.Ordinal)
            .ToList();
        var names = new Dictionary<string, (string Camel, string Pascal)>(StringComparer.Ordinal);
        var emittedQueryKeys = new HashSet<string>(StringComparer.Ordinal);
        var takenCamel = new HashSet<string>(StringComparer.Ordinal);
        var takenPascal = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in covered)
        {
            var stem = StemOf(record.Id);
            names[record.Id] = (
                SyncNaming.UniqueName(SyncNaming.Camel(SanitizeStem(stem)), takenCamel),
                SyncNaming.UniqueName(SyncNaming.SanitizeConstName(stem), takenPascal));

            if (record.Field(RecordFields.Kind) == "query")
            {
                emittedQueryKeys.Add(record.Id);
            }
        }

        return (names, emittedQueryKeys);
    }

    /// <summary>Resolves the module segment of a use-case record for deterministic global name ordering.</summary>
    /// <param name="record">The use-case record.</param>
    /// <returns>The module name, or empty when undeclared.</returns>
    private static string ModuleOf(Record record)
    {
        if (!string.IsNullOrEmpty(record.Module))
        {
            return record.Module;
        }

        return Identifiers.TrySplit(record.Id, out _, out var home, out _) && home is { Length: > 0 }
            ? home
            : "";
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

    /// <summary>The absolute route folder of one screen under the frontend routes root, resolving an existing SvelteKit <c>(group)</c> owner when one holds <c>+page.svelte</c> for that route, with each route parameter segment in SvelteKit bracket spelling.</summary>
    /// <param name="frontend">The serving frontend.</param>
    /// <param name="route">The screen route.</param>
    /// <returns>The absolute route folder.</returns>
    private static string RouteFolderOf(FrontendConfig frontend, string route)
    {
        var routesRoot = Path.GetFullPath(Path.Combine(frontend.Path, "src", "routes"));
        var segments = route
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(segment => segment.Replace('{', '[').Replace('}', ']'))
            .ToArray();
        var defaultFolder = Path.GetFullPath(Path.Combine([routesRoot, .. segments]));

        if (!File.Exists(Path.Combine(defaultFolder, "+page.svelte")) && Directory.Exists(routesRoot))
        {
            string[] immediateGroups;

            try
            {
                immediateGroups = Directory.GetDirectories(routesRoot);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                immediateGroups = [];
            }

            foreach (var groupDir in immediateGroups.OrderBy(path => path, StringComparer.Ordinal))
            {
                var groupName = Path.GetFileName(groupDir);

                if (groupName.Length <= 2 || !groupName.StartsWith('(') || !groupName.EndsWith(')'))
                {
                    continue;
                }

                var candidate = Path.GetFullPath(Path.Combine([groupDir, .. segments]));

                if (File.Exists(Path.Combine(candidate, "+page.svelte")))
                {
                    return candidate;
                }
            }
        }

        return defaultFolder;
    }

    /// <summary>Whether an existing <c>+page.ts</c> on disk is hand-written rather than written by <c>litespec sync</c>.</summary>
    /// <param name="loaderPath">The absolute <c>+page.ts</c> path.</param>
    /// <returns>True when a hand-written loader exists at <paramref name="loaderPath" />.</returns>
    private static bool IsHandWrittenRouteLoader(string loaderPath)
    {
        if (!File.Exists(loaderPath))
        {
            return false;
        }

        try
        {
            var existing = File.ReadAllText(loaderPath);
            return !existing.Contains(SyncNaming.HeaderText, StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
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

    /// <summary>The route parameters that identify UUID records: parameters whose name ends with <c>Id</c> or matches an offered use-case input typed <c>id</c>.</summary>
    /// <param name="model">The built project model holding offered use-case records.</param>
    /// <param name="contract">The screen contract.</param>
    /// <param name="routeParams">The route parameter names in template order.</param>
    /// <returns>The subset of route parameters that must match a UUID.</returns>
    private static List<string> UuidRouteParamsOf(
        ProjectModel model,
        ScreenContractsRenderer.ScreenContract contract,
        List<string> routeParams)
    {
        if (routeParams.Count == 0)
        {
            return [];
        }

        var idInputNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var nonIdInputNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var offerId in contract.Offers)
        {
            if (!model.ById.TryGetValue(offerId, out var useCase))
            {
                continue;
            }

            foreach (var input in useCase.Objects(RecordFields.Inputs))
            {
                if (TextOf(input, RecordFields.Name) is not { Length: > 0 } name)
                {
                    continue;
                }

                if (string.Equals(TextOf(input, RecordFields.Type), "id", StringComparison.Ordinal))
                {
                    idInputNames.Add(name);
                    idInputNames.Add(name + "Id");
                }
                else
                {
                    nonIdInputNames.Add(name);
                }
            }
        }

        var result = new List<string>();

        foreach (var param in routeParams)
        {
            if (nonIdInputNames.Contains(param) && !idInputNames.Contains(param))
            {
                continue;
            }

            if (param.EndsWith("Id", StringComparison.Ordinal) || idInputNames.Contains(param))
            {
                result.Add(param);
            }
        }

        return result;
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

    /// <summary>The header lines every generated slice file opens with: the two written-by lines and one top-of-file trace comment per record identifier the file covers.</summary>
    /// <param name="ids">The record identifiers the file covers, in file order.</param>
    /// <returns>The header lines.</returns>
    private static List<string> HeaderLines(IEnumerable<string> ids) =>
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            .. ids.Distinct(StringComparer.Ordinal)
                .Select(id => $"/** @implements {SyncNaming.EscapeLiteral(id)} */"),
        ];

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
        if (relative.EndsWith(".ts", StringComparison.Ordinal))
        {
            relative = relative[..^3];
        }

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
