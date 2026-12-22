using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the Svelte use-case hook contracts the records declare: one TypeScript file
///     holding, per HTTP-reachable use case a browser screen offers, a query key factory
///     for each query, the typed refusal code union of each use case, and one contract
///     descriptor per use case naming its identifier, kind, HTTP method and path and its
///     refusal codes. A command descriptor also lists the query use cases to invalidate
///     after it runs: every HTTP query that reads an aggregate the command writes, so a
///     mutation refreshes each cached reading of the data it changed, including a query
///     that reads a read model keyed by that aggregate. A use case is HTTP-reachable when
///     it declares an http block or a web entry point reaches it through its via links,
///     and a use case with no declared route takes the synthesized module route. When no
///     screen offers any use case yet, the file covers every HTTP-reachable use case instead.
///     When a frontend declares an OpenAPI client contract and the contract index carries
///     an operation for a selected use case, the file is instead a HeyAPI composition
///     module in the workspace API client's litespec folder: it imports the generated SDK
///     functions, options, mutation and query-key factories and Zod schemas by operation,
///     keeps the legacy contract descriptor beside a per-use-case hook wrapper, parses
///     requests and responses with Zod at the edge, brands typed identifiers, mints
///     idempotency request identifiers for keyed commands, narrows failures to a
///     per-use-case ApiProblem, and invalidates every listed query through the generated
///     query-key factories. With no matching OpenAPI operation the legacy standalone
///     descriptor file remains the day-one fallback.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class SvelteHooksRenderer
{
    /// <summary>The provision identifier the transport module implements when the composition covers no hook.</summary>
    private const string TransportTraceId = "litespec/core/model#sync-record-determined-code-from-the-records";

    /// <summary>One use case the hook file covers, with everything its contract binds.</summary>
    /// <param name="Module">The record module name, such as health.</param>
    /// <param name="Name">The use-case name in kebab-case, such as list-check-ins.</param>
    /// <param name="Id">The use-case record identifier.</param>
    /// <param name="Kind">The use-case kind: query or command.</param>
    /// <param name="Method">The HTTP method the use case declares, in uppercase.</param>
    /// <param name="Path">The HTTP route template the use case declares, or the synthesized module route when it declares none.</param>
    /// <param name="Refusals">The declared refusal codes, in identifier order.</param>
    /// <param name="Invalidates">For a command, the identifiers of the queries reading an aggregate it writes, in identifier order; empty for a query.</param>
    /// <param name="OperationId">The OpenAPI operationId of the use case in composition mode, or empty in the legacy fallback.</param>
    /// <param name="Audience">The transport audience profile of the hook in composition mode: session, capability-token, device-key, or static.</param>
    /// <param name="Keyed">Whether a command declares keyed idempotency, so its wrapper mints a request identifier.</param>
    /// <param name="HasRequiredArgs">Whether the operation declares required path, query, or body arguments.</param>
    public sealed record UseCaseHook(
        string Module,
        string Name,
        string Id,
        string Kind,
        string Method,
        string Path,
        IReadOnlyList<string> Refusals,
        IReadOnlyList<string> Invalidates,
        string OperationId = "",
        string Audience = "session",
        bool Keyed = false,
        bool HasRequiredArgs = false);

    /// <summary>One rendered use-case hook file: its path relative to the hooks folder and its TypeScript content.</summary>
    /// <param name="RelativePath">The POSIX path relative to the hooks folder, such as <c>hooks/transport.generated.ts</c>.</param>
    /// <param name="Content">The file text with LF line endings.</param>
    public sealed record RenderedHookFile(string RelativePath, string Content);

    /// <summary>
    ///     Collects the generated hook files of the svelte-use-case-hooks target: the thin barrel
    ///     <c>use-case-hooks.generated.ts</c> re-exporting everything, one module per use case under
    ///     <c>hooks/</c>, and in composition mode the shared transport module and, when any exist, the
    ///     branded typed-identifier module. The target covers every
    ///     HTTP-reachable use case a browser screen offers, ordered by module then use-case
    ///     identifier, or every HTTP-reachable use case when no screen offers one. A command
    ///     invalidates every HTTP query that reads an aggregate the command writes. When the
    ///     OpenAPI index of a declared client contract carries an operation for a selected
    ///     use case, the collected file is the HeyAPI composition module of those use cases;
    ///     otherwise it is the legacy standalone descriptor file. Both forms go in the shared
    ///     API client package litespec folder when the project configures a workspace API client
    ///     package (a declared <c>paths.apiClient</c> package or a frontend client), so frontends
    ///     sharing one client package receive the file once there instead of a copy in every
    ///     frontend folder; with no shared client package configured, the file stays in the
    ///     sync target folder.
    /// </summary>
    /// <param name="model">The built project model holding the use case and screen records.</param>
    /// <param name="target">The validated svelte-use-case-hooks sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    public static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
        var (selected, queries) = SelectedHookRecordsOf(model);
        var hooks = new List<UseCaseHook>();
        var recordById = new Dictionary<string, Record>(StringComparer.Ordinal);

        foreach (var record in selected)
        {
            recordById[record.Id] = record;
            Identifiers.TrySplit(record.Id, out _, out var module, out var name);
            var kind = record.Field(RecordFields.Kind)!;
            var method = MethodOf(record, kind);
            var writes = new HashSet<string>(record.Ids(RecordFields.Writes), StringComparer.Ordinal);
            var invalidates = kind == "command"
                ? queries
                    .Where(query => query.Reads.Overlaps(writes))
                    .Select(query => query.Id)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToList()
                : new List<string>();

            hooks.Add(new UseCaseHook(
                module!,
                name,
                record.Id,
                kind,
                method,
                PathOf(record, module!, name),
                RefusalsOf(model, record),
                invalidates));
        }

        var index = OperationsIndexOf(model);
        var resolved = new List<UseCaseHook>(hooks.Count);
        var hasComposed = false;

        foreach (var hook in hooks)
        {
            if (!index.OperationsByUseCase.TryGetValue(hook.Id, out var operation))
            {
                resolved.Add(hook);
                continue;
            }

            hasComposed = true;
            var record = recordById[hook.Id];
            var refusals = hook.Refusals
                .Concat(operation.Refusals.Select(refusal => refusal.Code))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(code => code, StringComparer.Ordinal)
                .ToList();
            var invalidates = hook.Invalidates
                .Concat(operation.Invalidates)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();

            var method = operation.Method.Length > 0 ? operation.Method : hook.Method;
            var path = operation.Path.Length > 0 ? operation.Path : hook.Path;
            var hasRequiredArgs = RouteParamsOf(path).Count > 0
                || HasRequiredCallerInputs(record)
                || (hook.Kind == "command" && method is "POST" or "PUT" or "PATCH");

            resolved.Add(new UseCaseHook(
                hook.Module,
                hook.Name,
                hook.Id,
                hook.Kind,
                method,
                path,
                refusals,
                invalidates,
                operation.OperationId.Length > 0 ? operation.OperationId : SyncNaming.SanitizeConstName(hook.Name),
                AudienceOf(model, record),
                IsKeyedIdempotency(record),
                hasRequiredArgs));
        }

        var hooksFolder = HooksFolderOf(model, target);

        if (!hasComposed)
        {
            foreach (var file in RenderLegacyFiles(hooks))
            {
                AddHookFile(files, Path.Combine(hooksFolder, file.RelativePath.Replace('/', Path.DirectorySeparatorChar)), file.Content);
            }

            return;
        }

        var generatedDir = GeneratedImportDir(model, hooksFolder);
        var generatedDiskDir = GeneratedDiskFolderOf(model);
        var sdkExports = generatedDiskDir is null ? null : ReadExportedSymbols(Path.Combine(generatedDiskDir, "sdk.gen.ts"));
        var tanStackExports = generatedDiskDir is null ? null : ReadExportedSymbols(Path.Combine(generatedDiskDir, "@tanstack", "svelte-query.gen.ts"));
        var zodExports = generatedDiskDir is null ? null : ReadExportedSymbols(Path.Combine(generatedDiskDir, "zod.gen.ts"));

        foreach (var file in RenderCompositionFiles(resolved, index.TypedIdSchemas, generatedDir, sdkExports, tanStackExports, zodExports))
        {
            AddHookFile(files, Path.Combine(hooksFolder, file.RelativePath.Replace('/', Path.DirectorySeparatorChar)), file.Content);
        }
    }

    /// <summary>
    ///     Selects the HTTP-reachable use-case records covered by <c>use-case-hooks.generated.ts</c>
    ///     (screen-offered HTTP use cases plus HTTP queries reading any aggregate written by a selected
    ///     command, or every HTTP use case when no screen offers one), along with all HTTP queries and
    ///     their resolved read sets.
    /// </summary>
    /// <param name="model">The built project model holding use-case and screen records.</param>
    /// <returns>The selected hook records and all HTTP queries with their read sets.</returns>
    internal static (List<Record> Selected, List<(Record Record, string Id, HashSet<string> Reads)> Queries) SelectedHookRecordsOf(ProjectModel model)
    {
        var httpUseCases = model.Records
            .Where(record => record.Type == RecordTypes.UseCase && !record.Derived)
            .Where(record => record.Field(RecordFields.Kind) is "query" or "command")
            .Where(record =>
                Identifiers.TrySplit(record.Id, out var prefix, out var home, out var name)
                && prefix == "use-case"
                && home is { Length: > 0 }
                && name.Length > 0)
            .Where(record => IsHttpReachable(model, record))
            .ToList();
        var offered = new HashSet<string>(
            model.Records
                .Where(record => record.Type == RecordTypes.Screen && !record.Derived)
                .SelectMany(record => record.Ids(RecordFields.Offers)),
            StringComparer.Ordinal);
        var called = httpUseCases.Where(record => offered.Contains(record.Id)).ToList();
        var queries = httpUseCases
            .Where(record => record.Field(RecordFields.Kind) == "query")
            .Select(record => (Record: record, Id: record.Id, Reads: ReadsOf(model, record)))
            .ToList();
        var selected = called.Count > 0 ? called : httpUseCases;

        if (called.Count > 0)
        {
            var selectedIds = new HashSet<string>(selected.Select(record => record.Id), StringComparer.Ordinal);
            var writtenBySelected = new HashSet<string>(
                selected
                    .Where(record => record.Field(RecordFields.Kind) == "command")
                    .SelectMany(record => record.Ids(RecordFields.Writes)),
                StringComparer.Ordinal);

            foreach (var query in queries)
            {
                if (query.Reads.Overlaps(writtenBySelected) && selectedIds.Add(query.Id))
                {
                    selected.Add(query.Record);
                }
            }
        }

        return (selected, queries);
    }

    /// <summary>
    ///     Renders every use-case hook as TypeScript: per query a key factory, per use case
    ///     its refusal code union, and per use case its contract descriptor, in module then
    ///     use-case identifier order. Export names derive from the use-case name, with a
    ///     numeric suffix when two modules declare the same name.
    /// </summary>
    /// <param name="hooks">Every use-case hook the file covers.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderTypeScript(IReadOnlyList<UseCaseHook> hooks)
    {
        var ordered = hooks
            .OrderBy(hook => hook.Module, StringComparer.Ordinal)
            .ThenBy(hook => hook.Id, StringComparer.Ordinal)
            .ToList();
        List<string> lines =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(ordered.Select(hook => hook.Id)),
        ];
        var takenCamel = new HashSet<string>(StringComparer.Ordinal);
        var takenPascal = new HashSet<string>(StringComparer.Ordinal);

        foreach (var hook in ordered)
        {
            var camel = SyncNaming.UniqueName(CamelName(hook.Name), takenCamel);
            var pascal = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(hook.Name), takenPascal);

            lines.Add("");

            if (hook.Kind == "query")
            {
                AddLegacyQueryKeys(lines, hook, camel);
                lines.Add("");
            }

            AddRefusalCodeType(lines, hook, pascal);
            lines.Add("");
            AddContract(lines, hook, camel);
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders the HeyAPI composition module: the generated SDK, options, mutation and
    ///     query-key imports and the Zod schemas of every composed operation, the branded
    ///     typed identifiers the contract declares, the shared transport and ApiProblem
    ///     helpers, then per use case its refusal code union, its ApiProblem alias, the
    ///     legacy contract descriptor, and its hook wrapper. Export names derive from the
    ///     use-case name, with a numeric suffix when two modules declare the same name;
    ///     generated names derive from the operationId the contract index names.
    /// </summary>
    /// <param name="hooks">Every use-case hook the composition covers, each carrying its operationId and audience.</param>
    /// <param name="typedIdSchemas">Component schema names mapped to their typed identifier names, keyed by schema name.</param>
    /// <param name="generatedDir">The relative import directory for HeyAPI generated client files.</param>
    /// <param name="sdkExports">Exported symbol names read from <c>sdk.gen.ts</c> on disk, or null when absent.</param>
    /// <param name="tanStackExports">Exported symbol names read from <c>@tanstack/svelte-query.gen.ts</c> on disk, or null when absent.</param>
    /// <param name="zodExports">Exported symbol names read from <c>zod.gen.ts</c> on disk, or null when absent.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCompositionTypeScript(
        IReadOnlyList<UseCaseHook> hooks,
        IReadOnlyDictionary<string, string> typedIdSchemas,
        string generatedDir = "../generated",
        IReadOnlySet<string>? sdkExports = null,
        IReadOnlySet<string>? tanStackExports = null,
        IReadOnlySet<string>? zodExports = null)
    {
        var ordered = hooks
            .OrderBy(hook => hook.Module, StringComparer.Ordinal)
            .ThenBy(hook => hook.Id, StringComparer.Ordinal)
            .ToList();
        var activeComposed = ordered
            .Where(hook => IsActiveComposedHook(hook, sdkExports, tanStackExports))
            .ToList();
        var typedIds = TypedIdsOf(typedIdSchemas);
        List<string> lines =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(ordered.Select(hook => hook.Id)),
            "",
        ];

        if (activeComposed.Any(hook => hook.Kind == "command"))
        {
            lines.Add("import type { QueryClient } from \"@tanstack/svelte-query\";");
        }

        AddSdkImports(lines, activeComposed, generatedDir);
        AddTanStackImports(lines, activeComposed, generatedDir);
        AddZodImports(lines, activeComposed, generatedDir, zodExports);
        AddBrandedIds(lines, typedIds);
        lines.AddRange(SharedHelpers.Split('\n'));

        var namesById = HookNamesOf(ordered);

        var activeComposedById = activeComposed.ToDictionary(hook => hook.Id, StringComparer.Ordinal);
        var fallbackQueriesById = ordered
            .Where(hook => !activeComposedById.ContainsKey(hook.Id) && hook.Kind == "query")
            .ToDictionary(hook => hook.Id, StringComparer.Ordinal);

        foreach (var hook in ordered)
        {
            var (camel, pascal) = namesById[hook.Id];
            lines.Add("");

            if (!activeComposedById.ContainsKey(hook.Id))
            {
                AddFallbackBody(lines, hook, camel, pascal);
                continue;
            }

            var invalidates = ComposedInvalidatesOf(hook, activeComposedById);
            var legacyInvalidates = hook.Invalidates
                .Where(id => fallbackQueriesById.ContainsKey(id))
                .Select(id => namesById[id].Camel)
                .ToList();

            AddActiveComposedBody(lines, hook, camel, pascal, invalidates, legacyInvalidates, typedIds, zodExports);
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders every use-case hook as a split legacy TypeScript file set, paths relative to the
    ///     hooks folder: one module per use case under <c>hooks/</c> holding its key factory, refusal
    ///     code union and contract descriptor, and the thin compatibility barrel
    ///     <c>use-case-hooks.generated.ts</c> re-exporting every module, so existing imports keep
    ///     working. The single-file form remains available from <see cref="RenderTypeScript" />.
    /// </summary>
    /// <param name="hooks">Every use-case hook the file set covers.</param>
    /// <returns>The rendered files: one module per use case in module then identifier order, then the barrel last.</returns>
    public static List<RenderedHookFile> RenderLegacyFiles(IReadOnlyList<UseCaseHook> hooks)
    {
        var ordered = hooks
            .OrderBy(hook => hook.Module, StringComparer.Ordinal)
            .ThenBy(hook => hook.Id, StringComparer.Ordinal)
            .ToList();
        var namesById = HookNamesOf(ordered);
        var stemsById = HookStemsOf(ordered, namesById);
        var files = new List<RenderedHookFile>();

        foreach (var hook in ordered)
        {
            var (camel, pascal) = namesById[hook.Id];
            List<string> lines =
            [
                SyncNaming.HeaderLine,
                "// Auto-generated by litespec sync. Do not edit.",
                ..TraceLinesOf([hook.Id]),
                "",
            ];

            if (hook.Kind == "query")
            {
                AddLegacyQueryKeys(lines, hook, camel);
                lines.Add("");
            }

            AddRefusalCodeType(lines, hook, pascal);
            lines.Add("");
            AddContract(lines, hook, camel);
            files.Add(new($"hooks/{stemsById[hook.Id]}.generated.ts", string.Join('\n', lines) + "\n"));
        }

        List<string> barrel =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(ordered.Select(hook => hook.Id)),
        ];

        foreach (var hook in ordered)
        {
            barrel.Add($"export * from \"./hooks/{stemsById[hook.Id]}.generated\";");
        }

        files.Add(new("use-case-hooks.generated.ts", string.Join('\n', barrel) + "\n"));

        return files;
    }

    /// <summary>The top-of-file trace comment lines naming every record a generated hooks file covers, in order, without duplicates.</summary>
    /// <param name="ids">The record identifiers the file covers.</param>
    /// <returns>The trace comment lines.</returns>
    private static string[] TraceLinesOf(IEnumerable<string> ids) =>
        ids.Distinct(StringComparer.Ordinal)
            .Select(id => $"/** @implements {SyncNaming.EscapeLiteral(id)} */")
            .ToArray();

    /// <summary>The camelCase and PascalCase export bases of every hook, with a numeric suffix when two modules declare the same use-case name.</summary>
    /// <param name="ordered">Every use-case hook in file order.</param>
    /// <returns>The export bases keyed by use-case identifier.</returns>
    private static Dictionary<string, (string Camel, string Pascal)> HookNamesOf(IReadOnlyList<UseCaseHook> ordered)
    {
        var takenCamel = new HashSet<string>(StringComparer.Ordinal);
        var takenPascal = new HashSet<string>(StringComparer.Ordinal);
        var namesById = new Dictionary<string, (string Camel, string Pascal)>(StringComparer.Ordinal);

        foreach (var hook in ordered)
        {
            var camel = SyncNaming.UniqueName(CamelName(hook.Name), takenCamel);
            var pascal = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(hook.Name), takenPascal);
            namesById[hook.Id] = (camel, pascal);
        }

        return namesById;
    }

    /// <summary>Adds the body of one actively composed hook: its hook arguments type, query keys for a query, its refusal code union and ApiProblem alias, its contract descriptor and its hook wrapper.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="hook">The composed use-case hook.</param>
    /// <param name="camel">The camelCase export base of the hook.</param>
    /// <param name="pascal">The PascalCase export base of the hook.</param>
    /// <param name="invalidates">The composed query hooks the command invalidates, in identifier order.</param>
    /// <param name="legacyInvalidates">The camelCase export bases of uncomposed or fallback query hooks in the same file set that the command invalidates.</param>
    /// <param name="typedIds">Every distinct typed identifier name, in identifier order.</param>
    /// <param name="zodExports">Exported symbol names read from <c>zod.gen.ts</c> on disk, or null when absent.</param>
    private static void AddActiveComposedBody(
        List<string> lines,
        UseCaseHook hook,
        string camel,
        string pascal,
        List<UseCaseHook> invalidates,
        List<string> legacyInvalidates,
        IReadOnlyList<string> typedIds,
        IReadOnlySet<string>? zodExports)
    {
        lines.Add($"export type {pascal}HookArgs = Omit<NonNullable<Parameters<typeof {OperationCamelOf(hook)}>[0]>, \"signal\"> & {{ signal?: AbortSignal | undefined; timeoutMs?: number; secret?: string; contentType?: string }};");

        if (hook.Kind == "query")
        {
            AddComposedQueryKeys(lines, hook, camel);
            lines.Add("");
        }

        AddRefusalCodeType(lines, hook, pascal);
        lines.Add("");
        lines.Add($"export type {pascal}ApiProblem = ApiProblem<{pascal}RefusalCode>;");
        AddContract(lines, hook, camel);
        lines.Add("");

        if (hook.Kind == "query")
        {
            AddQueryHook(lines, hook, camel, pascal, typedIds, zodExports);
        }
        else
        {
            AddCommandHook(lines, hook, camel, pascal, invalidates, legacyInvalidates, typedIds, zodExports);
        }
    }

    /// <summary>Adds the body of one hook without an active composition wrapper: its query keys for a query, its refusal code union and its contract descriptor.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="hook">The use-case hook.</param>
    /// <param name="camel">The camelCase export base of the hook.</param>
    /// <param name="pascal">The PascalCase export base of the hook.</param>
    private static void AddFallbackBody(List<string> lines, UseCaseHook hook, string camel, string pascal)
    {
        if (hook.Kind == "query")
        {
            if (hook.OperationId.Length > 0)
            {
                AddFallbackComposedQueryKeys(lines, hook, camel);
            }
            else
            {
                AddLegacyQueryKeys(lines, hook, camel);
            }

            lines.Add("");
        }

        AddRefusalCodeType(lines, hook, pascal);
        lines.Add("");
        AddContract(lines, hook, camel);
    }

    /// <summary>
    ///     Renders the HeyAPI composition hooks as a split TypeScript file set, paths relative to the
    ///     hooks folder: the shared transport module, the branded typed-identifier module when any
    ///     typed identifiers exist, one module per use case under <c>hooks/</c> holding its imports,
    ///     key factory, refusal code union, contract descriptor and hook wrapper, and the thin
    ///     compatibility barrel <c>use-case-hooks.generated.ts</c> re-exporting every module, so
    ///     existing imports keep working. The single-file form remains available from
    ///     <see cref="RenderCompositionTypeScript" />.
    /// </summary>
    /// <param name="hooks">Every use-case hook the composition covers, each carrying its operationId and audience.</param>
    /// <param name="typedIdSchemas">Component schema names mapped to their typed identifier names, keyed by schema name.</param>
    /// <param name="generatedDir">The relative import directory for HeyAPI generated client files, as seen from the hooks folder.</param>
    /// <param name="sdkExports">Exported symbol names read from <c>sdk.gen.ts</c> on disk, or null when absent.</param>
    /// <param name="tanStackExports">Exported symbol names read from <c>@tanstack/svelte-query.gen.ts</c> on disk, or null when absent.</param>
    /// <param name="zodExports">Exported symbol names read from <c>zod.gen.ts</c> on disk, or null when absent.</param>
    /// <returns>The rendered files: the transport module, the typed-identifier module when any exist, one module per use case in module then identifier order, then the barrel last.</returns>
    public static List<RenderedHookFile> RenderCompositionFiles(
        IReadOnlyList<UseCaseHook> hooks,
        IReadOnlyDictionary<string, string> typedIdSchemas,
        string generatedDir = "../generated",
        IReadOnlySet<string>? sdkExports = null,
        IReadOnlySet<string>? tanStackExports = null,
        IReadOnlySet<string>? zodExports = null)
    {
        var ordered = hooks
            .OrderBy(hook => hook.Module, StringComparer.Ordinal)
            .ThenBy(hook => hook.Id, StringComparer.Ordinal)
            .ToList();
        var activeComposed = ordered
            .Where(hook => IsActiveComposedHook(hook, sdkExports, tanStackExports))
            .ToList();
        var typedIds = TypedIdsOf(typedIdSchemas);
        var namesById = HookNamesOf(ordered);
        var stemsById = HookStemsOf(ordered, namesById);
        var activeComposedById = activeComposed.ToDictionary(hook => hook.Id, StringComparer.Ordinal);
        var fallbackQueriesById = ordered
            .Where(hook => !activeComposedById.ContainsKey(hook.Id) && hook.Kind == "query")
            .ToDictionary(hook => hook.Id, StringComparer.Ordinal);
        var subDir = ChildImportDir(generatedDir);
        var files = new List<RenderedHookFile>
        {
            new("hooks/transport.generated.ts", TransportText(ordered.Select(hook => hook.Id).ToList())),
        };

        if (typedIds.Count > 0)
        {
            files.Add(new("hooks/typed-ids.generated.ts", TypedIdsText(typedIds, ordered.Select(hook => hook.Id).ToList())));
        }

        foreach (var hook in ordered)
        {
            var (camel, pascal) = namesById[hook.Id];
            List<string> lines =
            [
                SyncNaming.HeaderLine,
                "// Auto-generated by litespec sync. Do not edit.",
                ..TraceLinesOf([hook.Id]),
                "",
            ];
            var legacyInvalidates = hook.Invalidates
                .Where(id => fallbackQueriesById.ContainsKey(id))
                .Select(id => namesById[id].Camel)
                .ToList();
            var importsAdded = false;
            var invalidates = activeComposedById.ContainsKey(hook.Id)
                ? ComposedInvalidatesOf(hook, activeComposedById)
                : [];

            if (activeComposedById.ContainsKey(hook.Id))
            {
                if (hook.Kind == "command")
                {
                    lines.Add("import type { QueryClient } from \"@tanstack/svelte-query\";");
                    importsAdded = true;
                }

                var beforeSdk = lines.Count;
                AddSdkImports(lines, [hook], subDir);
                AddTanStackImports(lines, [hook], subDir);

                // A command module also imports the query-key factories of the composed queries it
                // invalidates, which the single-module form held in its file-global imports.
                var invalidateKeyNames = hook.Kind == "command"
                    ? invalidates.Select(target => OperationCamelOf(target) + "QueryKey").Distinct(StringComparer.Ordinal).ToList()
                    : [];

                if (invalidateKeyNames.Count > 0)
                {
                    lines.Add("import {");

                    foreach (var keyName in invalidateKeyNames)
                    {
                        lines.Add($"  {keyName},");
                    }

                    lines.Add($"}} from \"{SyncNaming.EscapeLiteral(subDir)}/@tanstack/svelte-query.gen\";");
                }

                AddZodImports(lines, [hook], subDir, zodExports);
                importsAdded = importsAdded || lines.Count > beforeSdk;
                lines.Add("import { asProblem, transportHeaders, transportProfiles, transportSignal, type ApiProblem } from \"./transport.generated\";");
                importsAdded = true;

                var branded = BrandedParamsOf(hook, typedIds)
                    .Select(pair => pair.TypedId)
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                if (branded.Count > 0)
                {
                    lines.Add($"import {{ {string.Join(", ", branded.Select(name => "brand" + name))} }} from \"./typed-ids.generated\";");
                }

                foreach (var targetId in hook.Invalidates.Where(id => fallbackQueriesById.ContainsKey(id)))
                {
                    lines.Add($"import {{ {namesById[targetId].Camel}Keys }} from \"./{stemsById[targetId]}.generated\";");
                }
            }

            if (importsAdded)
            {
                lines.Add("");
            }

            if (!activeComposedById.ContainsKey(hook.Id))
            {
                AddFallbackBody(lines, hook, camel, pascal);
            }
            else
            {
                AddActiveComposedBody(lines, hook, camel, pascal, invalidates, legacyInvalidates, typedIds, zodExports);
            }

            files.Add(new($"hooks/{stemsById[hook.Id]}.generated.ts", string.Join('\n', lines) + "\n"));
        }

        List<string> barrel =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(ordered.Select(hook => hook.Id)),
            "",
            "export * from \"./hooks/transport.generated\";",
        ];

        if (typedIds.Count > 0)
        {
            barrel.Add("export * from \"./hooks/typed-ids.generated\";");
        }

        foreach (var hook in ordered)
        {
            barrel.Add($"export * from \"./hooks/{stemsById[hook.Id]}.generated\";");
        }

        files.Add(new("use-case-hooks.generated.ts", string.Join('\n', barrel) + "\n"));

        return files;
    }

    /// <summary>The shared transport module text: the transport profiles, signal and header helpers and the ApiProblem narrowing helpers every composed hook wrapper uses.</summary>
    /// <param name="ids">The record identifiers of every hook the composition covers, in order, or empty when it covers none; the provision identifier is traced instead so the file always carries a trace comment.</param>
    /// <returns>The transport module text with LF line endings.</returns>
    private static string TransportText(List<string> ids)
    {
        List<string> lines =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(ids.Count > 0 ? ids : [TransportTraceId]),
            "",
        ];
        lines.AddRange(SharedHelpers.Split('\n'));

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The branded typed-identifier module text: one branded type and its branding function per distinct typed identifier the contract declares.</summary>
    /// <param name="typedIds">Every distinct typed identifier name, in identifier order.</param>
    /// <param name="ids">The record identifiers of the hooks whose contract declares the typed identifiers.</param>
    /// <returns>The typed-identifier module text with LF line endings.</returns>
    private static string TypedIdsText(IReadOnlyList<string> typedIds, IReadOnlyList<string> ids)
    {
        List<string> lines =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(ids),
        ];
        AddBrandedIds(lines, typedIds);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The file stems of the per-use-case hook modules, derived from the uniquified export bases so a repeated use-case name takes a numeric suffix.</summary>
    /// <param name="ordered">Every use-case hook in file order.</param>
    /// <param name="namesById">The export bases keyed by use-case identifier.</param>
    /// <returns>The file stem of each hook, keyed by use-case identifier.</returns>
    private static Dictionary<string, string> HookStemsOf(
        IReadOnlyList<UseCaseHook> ordered,
        Dictionary<string, (string Camel, string Pascal)> namesById)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var stemsById = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var hook in ordered)
        {
            stemsById[hook.Id] = SyncNaming.UniqueName(HookFileStem(namesById[hook.Id].Camel), taken);
        }

        return stemsById;
    }

    /// <summary>The kebab-case file stem of one camelCase export base, such as list-check-ins for listCheckIns.</summary>
    /// <param name="camel">The camelCase export base.</param>
    /// <returns>The file stem without extension.</returns>
    private static string HookFileStem(string camel)
    {
        var built = new System.Text.StringBuilder(camel.Length + 4);

        foreach (var character in camel)
        {
            if (char.IsUpper(character) && built.Length > 0)
            {
                built.Append('-');
                built.Append(char.ToLowerInvariant(character));
            }
            else
            {
                built.Append(char.ToLowerInvariant(character));
            }
        }

        return built.Length == 0 ? "hook" : built.ToString();
    }

    /// <summary>The relative import directory for HeyAPI generated client files as seen from a module one folder below the hooks folder: the hooks-folder directory with one more parent step.</summary>
    /// <param name="generatedDir">The relative import directory for HeyAPI generated client files, as seen from the hooks folder.</param>
    /// <returns>The relative import directory from the per-use-case module folder.</returns>
    private static string ChildImportDir(string generatedDir)
    {
        if (string.Equals(generatedDir, ".", StringComparison.Ordinal))
        {
            return "..";
        }

        var dir = generatedDir.StartsWith("./", StringComparison.Ordinal) ? generatedDir[2..] : generatedDir;

        return "../" + dir;
    }

    /// <summary>The shared transport and problem helpers every composition module carries once.</summary>
    private const string SharedHelpers = """
        export type AudienceProfile = "session" | "capability-token" | "device-key" | "static";

        export interface TransportProfile {
          audience: AudienceProfile;
          credentials: "include" | "omit";
          authorization?: "bearer" | "device-key";
        }

        export const transportProfiles = {
          session: { audience: "session", credentials: "include" },
          "capability-token": { audience: "capability-token", credentials: "include", authorization: "bearer" },
          "device-key": { audience: "device-key", credentials: "include", authorization: "device-key" },
          static: { audience: "static", credentials: "omit" },
        } as const satisfies Record<AudienceProfile, TransportProfile>;

        export interface TransportCallOptions {
          signal?: AbortSignal | undefined;
          timeoutMs?: number;
          contentType?: string;
        }

        export function transportSignal(options: TransportCallOptions): AbortSignal | undefined {
          const isStream = options.contentType?.includes("text/event-stream") ?? false;
          const isBlob = options.contentType?.includes("blob") ?? false;
          if (!options.timeoutMs || options.timeoutMs <= 0 || isStream || isBlob) {
            return options.signal;
          }
          const timeout = AbortSignal.timeout(options.timeoutMs);
          return options.signal ? AbortSignal.any([options.signal, timeout]) : timeout;
        }

        export function transportHeaders(profile: TransportProfile, secret?: string): Record<string, string> {
          if (!secret) {
            return {};
          }
          if (profile.authorization === "bearer") {
            return { Authorization: `Bearer ${secret}` };
          }
          if (profile.authorization === "device-key") {
            return { "X-Device-Key": secret };
          }
          return {};
        }

        export interface ApiProblem<Code extends string = string> {
          status: number;
          code: Code;
          title: string;
          detail?: string;
          traceId?: string;
        }

        const apiProblemRegistryKey = Symbol.for("litespec.apiProblem");

        interface ApiProblemRegistry {
          readonly version: 1;
        }

        function apiProblemRegistry(): ApiProblemRegistry {
          const host = globalThis as unknown as Record<symbol, unknown>;
          const existing = host[apiProblemRegistryKey] as ApiProblemRegistry | undefined;
          if (existing?.version === 1) {
            return existing;
          }
          const created: ApiProblemRegistry = { version: 1 };
          host[apiProblemRegistryKey] = created;
          return created;
        }

        export function isApiProblem(value: unknown): value is ApiProblem {
          if (value === null || typeof value !== "object") {
            return false;
          }
          const candidate = value as Record<string, unknown>;
          return typeof candidate.status === "number" && typeof candidate.code === "string" && typeof candidate.title === "string";
        }

        export function asProblem<Code extends string = string>(value: unknown): ApiProblem<Code> {
          void apiProblemRegistry();
          if (isApiProblem(value)) {
            return value as ApiProblem<Code>;
          }
          if (value instanceof Error) {
            return { status: 0, code: "unknown" as Code, title: value.message };
          }
          return { status: 0, code: "unknown" as Code, title: "The request failed." };
        }
        """;

    /// <summary>Adds the composed query-key factory of one composed query hook, backed by the HeyAPI query-key helper.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="hook">The query use-case hook.</param>
    /// <param name="camel">The camelCase export base of the hook.</param>
    private static void AddComposedQueryKeys(List<string> lines, UseCaseHook hook, string camel)
    {
        var operation = OperationCamelOf(hook);
        var paramSignature = HasRequiredArgs(hook)
            ? $"args: Parameters<typeof {operation}QueryKey>[0]"
            : $"args?: Parameters<typeof {operation}QueryKey>[0]";
        lines.Add($"export const {camel}Keys = {{");
        lines.Add($"  all: [{{ _id: \"{SyncNaming.EscapeLiteral(operation)}\" }}] as const,");
        lines.Add($"  detail: ({paramSignature}) => {operation}QueryKey(args),");
        lines.Add("} as const;");
    }

    /// <summary>Adds the fallback query-key factory of a query whose OpenAPI operation lacks TanStack query exports on disk (such as a POST query or renamed duplicate).</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="hook">The query use-case hook.</param>
    /// <param name="camel">The camelCase export base of the hook.</param>
    private static void AddFallbackComposedQueryKeys(List<string> lines, UseCaseHook hook, string camel)
    {
        var operation = OperationCamelOf(hook);
        lines.Add($"export const {camel}Keys = {{");
        lines.Add($"  all: [{{ _id: \"{SyncNaming.EscapeLiteral(operation)}\" }}] as const,");
        lines.Add($"  detail: (params?: Record<string, unknown>) => [{{ _id: \"{SyncNaming.EscapeLiteral(operation)}\", params }}] as const,");
        lines.Add("} as const;");
    }

    /// <summary>Adds the legacy query-key factory of one uncomposed query hook.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="hook">The query use-case hook.</param>
    /// <param name="camel">The camelCase export base of the hook.</param>
    private static void AddLegacyQueryKeys(List<string> lines, UseCaseHook hook, string camel)
    {
        lines.Add($"export const {camel}Keys = {{");
        lines.Add($"  all: [\"{SyncNaming.EscapeLiteral(hook.Module)}\", \"{SyncNaming.EscapeLiteral(hook.Name)}\"] as const,");
        lines.Add($"  detail: (params?: Record<string, unknown>) => [\"{SyncNaming.EscapeLiteral(hook.Module)}\", \"{SyncNaming.EscapeLiteral(hook.Name)}\", params] as const,");
        lines.Add("};");
    }

    /// <summary>Adds the refusal code union type line of one hook.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="hook">The use-case hook.</param>
    /// <param name="pascal">The PascalCase export base of the hook.</param>
    private static void AddRefusalCodeType(List<string> lines, UseCaseHook hook, string pascal) =>
        lines.Add($"export type {pascal}RefusalCode = {(hook.Refusals.Count == 0 ? "never" : string.Join(" | ", hook.Refusals.OrderBy(code => code, StringComparer.Ordinal).Select(code => $"\"{SyncNaming.EscapeLiteral(code)}\"")))};");

    /// <summary>Adds the legacy contract descriptor of one hook: its identifier, kind, method, path, invalidates and refusals.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="hook">The use-case hook.</param>
    /// <param name="camel">The camelCase export base of the hook.</param>
    private static void AddContract(List<string> lines, UseCaseHook hook, string camel)
    {
        lines.Add($"export const {camel}Contract = {{");
        lines.Add($"  id: \"{SyncNaming.EscapeLiteral(hook.Id)}\",");
        lines.Add($"  kind: \"{SyncNaming.EscapeLiteral(hook.Kind)}\",");
        lines.Add($"  method: \"{SyncNaming.EscapeLiteral(hook.Method)}\",");
        lines.Add($"  path: \"{SyncNaming.EscapeLiteral(hook.Path)}\",");

        if (hook.Kind == "command")
        {
            lines.Add($"  invalidates: [{StringList(hook.Invalidates)}] as const,");
        }

        lines.Add($"  refusals: [{StringList(hook.Refusals)}] as const,");
        lines.Add("} as const;");
    }

    /// <summary>Adds the generated SDK import of the composition module: the operation function of every composed operation.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="ordered">Every composed hook in file order.</param>
    /// <param name="generatedDir">The relative import directory for HeyAPI generated client files.</param>
    private static void AddSdkImports(List<string> lines, IReadOnlyList<UseCaseHook> ordered, string generatedDir)
    {
        var names = ordered
            .Select(OperationCamelOf)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (names.Count == 0)
        {
            return;
        }

        lines.Add("import {");

        foreach (var name in names)
        {
            lines.Add($"  {name},");
        }

        lines.Add($"}} from \"{SyncNaming.EscapeLiteral(generatedDir)}/sdk.gen\";");
    }

    /// <summary>Adds the generated TanStack Svelte Query import of the composition module: per query its options and query-key factories, per command its mutation factory.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="ordered">Every composed hook in file order.</param>
    /// <param name="generatedDir">The relative import directory for HeyAPI generated client files.</param>
    private static void AddTanStackImports(List<string> lines, IReadOnlyList<UseCaseHook> ordered, string generatedDir)
    {
        var names = new List<string>();

        foreach (var hook in ordered)
        {
            var operation = OperationCamelOf(hook);
            names.Add(hook.Kind == "query" ? operation + "Options" : operation + "Mutation");

            if (hook.Kind == "query")
            {
                names.Add(operation + "QueryKey");
            }
        }

        var distinct = names.Distinct(StringComparer.Ordinal).ToList();

        if (distinct.Count == 0)
        {
            return;
        }

        lines.Add("import {");

        foreach (var name in distinct)
        {
            lines.Add($"  {name},");
        }

        lines.Add($"}} from \"{SyncNaming.EscapeLiteral(generatedDir)}/@tanstack/svelte-query.gen\";");
    }

    /// <summary>Adds the generated Zod import of the composition module: the response schema of every operation and the request schema of every body-carrying command.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="ordered">Every composed hook in file order.</param>
    /// <param name="generatedDir">The relative import directory for HeyAPI generated client files.</param>
    /// <param name="zodExports">Exported symbol names read from <c>zod.gen.ts</c> on disk, or null when absent.</param>
    private static void AddZodImports(
        List<string> lines,
        IReadOnlyList<UseCaseHook> ordered,
        string generatedDir,
        IReadOnlySet<string>? zodExports)
    {
        var names = new List<string>();

        foreach (var hook in ordered)
        {
            if (RequestZodNameOf(hook, zodExports) is { } requestZod)
            {
                names.Add(requestZod);
            }

            if (ResponseZodNameOf(hook, zodExports) is { } responseZod)
            {
                names.Add(responseZod);
            }
        }

        var distinct = names.Distinct(StringComparer.Ordinal).ToList();

        if (distinct.Count == 0)
        {
            return;
        }

        lines.Add("import {");

        foreach (var name in distinct)
        {
            lines.Add($"  {name},");
        }

        lines.Add($"}} from \"{SyncNaming.EscapeLiteral(generatedDir)}/zod.gen\";");
    }

    /// <summary>Adds one branded type and its branding function per distinct typed identifier the contract declares.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="typedIds">Every distinct typed identifier name, in identifier order.</param>
    private static void AddBrandedIds(List<string> lines, IReadOnlyList<string> typedIds)
    {
        foreach (var typedId in typedIds)
        {
            lines.Add("");
            lines.Add($"export type {typedId} = string & {{ readonly __litespecId: \"{SyncNaming.EscapeLiteral(typedId)}\" }};");
            lines.Add($"export function brand{typedId}(value: string): {typedId} {{");
            lines.Add($"  return value as {typedId};");
            lines.Add("}");
        }
    }

    /// <summary>Adds the hook object header shared by a query and a command wrapper.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="hook">The use-case hook.</param>
    /// <param name="camel">The camelCase export base of the hook.</param>
    private static void AddHookHeader(List<string> lines, UseCaseHook hook, string camel)
    {
        lines.Add($"export const {camel}Hook = {{");
        lines.Add($"  useCase: \"{SyncNaming.EscapeLiteral(hook.Id)}\",");
        lines.Add($"  operationId: \"{SyncNaming.EscapeLiteral(hook.OperationId)}\",");
        lines.Add($"  kind: \"{SyncNaming.EscapeLiteral(hook.Kind)}\",");
        lines.Add($"  method: \"{SyncNaming.EscapeLiteral(hook.Method)}\",");
        lines.Add($"  path: \"{SyncNaming.EscapeLiteral(hook.Path)}\",");
        lines.Add($"  audience: \"{SyncNaming.EscapeLiteral(hook.Audience)}\",");
        lines.Add($"  transport: transportProfiles{AudienceKeyOf(hook.Audience)},");
        lines.Add($"  refusals: [{StringList(hook.Refusals)}] as const,");
    }

    /// <summary>The transportProfiles member key of one audience: the bare name except capability-token and device-key, which stay quoted.</summary>
    /// <param name="audience">The audience profile.</param>
    /// <returns>The member access text.</returns>
    private static string AudienceKeyOf(string audience) => audience switch
    {
        "capability-token" => "[\"capability-token\"]",
        "device-key" => "[\"device-key\"]",
        _ => "." + audience,
    };

    /// <summary>Adds the query wrapper of one hook: generated options extended with a query function that brands path identifiers, applies the transport signal and headers, calls the SDK function, parses the response with Zod when present, and narrows failures to the hook ApiProblem.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="hook">The use-case hook.</param>
    /// <param name="camel">The camelCase export base of the hook.</param>
    /// <param name="pascal">The PascalCase export base of the hook.</param>
    /// <param name="typedIds">Every distinct typed identifier name, in identifier order.</param>
    /// <param name="zodExports">Exported symbol names read from <c>zod.gen.ts</c> on disk, or null when absent.</param>
    private static void AddQueryHook(
        List<string> lines,
        UseCaseHook hook,
        string camel,
        string pascal,
        IReadOnlyList<string> typedIds,
        IReadOnlySet<string>? zodExports)
    {
        var operation = OperationCamelOf(hook);
        var branded = BrandedParamsOf(hook, typedIds);
        var responseZod = ResponseZodNameOf(hook, zodExports);

        var argsParam = HasRequiredArgs(hook)
            ? $"args: {pascal}HookArgs"
            : $"args: {pascal}HookArgs = {{}}";

        AddHookHeader(lines, hook, camel);
        lines.Add("  invalidateKeys: [] as const,");
        lines.Add("  invalidates: [] as const,");
        lines.Add($"  queryKey: {operation}QueryKey,");
        lines.Add($"  queryOptions: ({argsParam}) => ({{");
        lines.Add($"    ...{operation}Options(args),");
        lines.Add("    queryFn: async ({ signal }: { signal?: AbortSignal | undefined }) => {");
        lines.Add("      try {");

        if (branded.Count > 0)
        {
            lines.Add($"        const path = args.path === undefined ? args.path : {{ ...args.path, {string.Join(", ", branded.Select(pair => $"{pair.Param}: brand{pair.TypedId}(args.path.{pair.Param})"))} }};");
        }

        lines.Add($"        const result = await {operation}({{");
        lines.Add("          ...args,");

        if (branded.Count > 0)
        {
            lines.Add("          path,");
        }

        lines.Add("          signal: transportSignal({ signal: args.signal ?? signal ?? undefined, timeoutMs: args.timeoutMs, contentType: args.contentType }),");
        lines.Add($"          headers: {{ ...args.headers, ...transportHeaders(transportProfiles{AudienceKeyOf(hook.Audience)}, args.secret) }},");
        lines.Add("          throwOnError: true,");
        lines.Add("        });");
        lines.Add(responseZod is not null ? $"        return {responseZod}.parse(result);" : "        return result;");
        lines.Add("      } catch (error) {");
        lines.Add($"        throw asProblem<{pascal}RefusalCode>(error);");
        lines.Add("      }");
        lines.Add("    },");
        lines.Add("  }),");
        lines.Add("} as const;");
    }

    /// <summary>Adds the command wrapper of one hook: generated mutation extended with a mutation function that parses the body with Zod when the command carries one, brands path identifiers, mints an idempotency request identifier for a keyed command, calls the SDK function, parses the response with Zod when present, narrows failures to the hook ApiProblem, and invalidates every listed query on success through the generated query-key factories or legacy keys for uncomposed queries.</summary>
    /// <param name="lines">The file lines so far, appended in place.</param>
    /// <param name="hook">The use-case hook.</param>
    /// <param name="camel">The camelCase export base of the hook.</param>
    /// <param name="pascal">The PascalCase export base of the hook.</param>
    /// <param name="invalidates">The composed query hooks the command invalidates, in identifier order.</param>
    /// <param name="legacyInvalidates">The camelCase export bases of uncomposed or fallback query hooks in the same file that the command invalidates.</param>
    /// <param name="typedIds">Every distinct typed identifier name, in identifier order.</param>
    /// <param name="zodExports">Exported symbol names read from <c>zod.gen.ts</c> on disk, or null when absent.</param>
    private static void AddCommandHook(
        List<string> lines,
        UseCaseHook hook,
        string camel,
        string pascal,
        List<UseCaseHook> invalidates,
        List<string> legacyInvalidates,
        IReadOnlyList<string> typedIds,
        IReadOnlySet<string>? zodExports)
    {
        var operation = OperationCamelOf(hook);
        var branded = BrandedParamsOf(hook, typedIds);
        var requestZod = RequestZodNameOf(hook, zodExports);
        var responseZod = ResponseZodNameOf(hook, zodExports);
        var keyFns = invalidates.Select(target => OperationCamelOf(target) + "QueryKey").ToList();

        var hasInvalidations = invalidates.Count > 0 || legacyInvalidates.Count > 0;
        var queryClientParam = hasInvalidations ? "queryClient" : "_queryClient";

        AddHookHeader(lines, hook, camel);
        lines.Add($"  invalidateKeys: [{string.Join(", ", keyFns)}] as const,");
        lines.Add($"  invalidates: [{string.Join(", ", keyFns)}] as const,");
        lines.Add($"  mutationOptions: ({queryClientParam}: QueryClient, args: Partial<{pascal}HookArgs> = {{}}) => ({{");
        lines.Add($"    ...{operation}Mutation(),");
        lines.Add($"    mutationFn: async (variables: {pascal}HookArgs) => {{");
        lines.Add("      try {");

        if (requestZod is not null)
        {
            lines.Add($"        const body = {requestZod}.parse(variables.body);");
        }

        if (branded.Count > 0)
        {
            lines.Add($"        const path = variables.path === undefined ? variables.path : {{ ...variables.path, {string.Join(", ", branded.Select(pair => $"{pair.Param}: brand{pair.TypedId}(variables.path.{pair.Param})"))} }};");
        }

        lines.Add($"        const result = await {operation}({{");
        lines.Add("          ...variables,");

        if (requestZod is not null)
        {
            lines.Add("          body: body as unknown as typeof variables.body,");
        }

        if (branded.Count > 0)
        {
            lines.Add("          path,");
        }

        lines.Add("          signal: transportSignal({ signal: variables.signal ?? args.signal ?? undefined, timeoutMs: args.timeoutMs ?? variables.timeoutMs, contentType: args.contentType ?? variables.contentType }),");

        var headers = $"          headers: {{ ...variables.headers, ...transportHeaders(transportProfiles{AudienceKeyOf(hook.Audience)}, args.secret)";
        headers += hook.Keyed ? ", \"Idempotency-Key\": crypto.randomUUID() }," : " },";
        lines.Add(headers);
        lines.Add("          throwOnError: true,");
        lines.Add("        });");
        lines.Add(responseZod is not null ? $"        return {responseZod}.parse(result);" : "        return result;");
        lines.Add("      } catch (error) {");
        lines.Add($"        throw asProblem<{pascal}RefusalCode>(error);");
        lines.Add("      }");
        lines.Add("    },");
        lines.Add("    onSuccess: async () => {");

        if (invalidates.Count == 0 && legacyInvalidates.Count == 0)
        {
            lines.Add("      await Promise.all([]);");
        }
        else
        {
            lines.Add("      await Promise.all([");

            foreach (var target in invalidates)
            {
                lines.Add($"        queryClient.invalidateQueries({{ predicate: (q) => (q.queryKey[0] as {{ _id?: string }} | undefined)?._id === \"{SyncNaming.EscapeLiteral(OperationCamelOf(target))}\" }}),");
            }

            foreach (var targetCamel in legacyInvalidates)
            {
                lines.Add($"        queryClient.invalidateQueries({{ queryKey: {targetCamel}Keys.all }}),");
            }

            lines.Add("      ]);");
        }

        lines.Add("    },");
        lines.Add("  }),");
        lines.Add("} as const;");
    }

    /// <summary>Matches top-level <c>export const/function/type/...</c> declarations in a generated TypeScript file.</summary>
    private static readonly Regex ExportDeclarationPattern = new(
        @"^\s*export\s+(?:async\s+)?(?:const|let|var|function|type|interface|class|enum)\s+(?<name>[A-Za-z_$][A-Za-z0-9_$]*)",
        RegexOptions.Multiline | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Matches top-level <c>export { ... }</c> re-export lists in a generated TypeScript file.</summary>
    private static readonly Regex ExportListPattern = new(
        @"^\s*export\s+(?:type\s+)?\{(?<items>[^}]*)\}",
        RegexOptions.Multiline | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    ///     Reads the exported symbol names from a generated TypeScript file on disk, returning
    ///     <see langword="null" /> when the file does not exist so callers can fall back to heuristics.
    /// </summary>
    /// <param name="filePath">The full path to the generated TypeScript file.</param>
    /// <returns>The set of exported identifiers, or <see langword="null" /> when absent or unreadable.</returns>
    internal static HashSet<string>? ReadExportedSymbols(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return null;
        }

        string text;

        try
        {
            text = File.ReadAllText(filePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var symbols = new HashSet<string>(StringComparer.Ordinal);

        foreach (Match match in ExportDeclarationPattern.Matches(text))
        {
            symbols.Add(match.Groups["name"].Value);
        }

        foreach (Match match in ExportListPattern.Matches(text))
        {
            foreach (var rawPart in match.Groups["items"].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var asIndex = rawPart.IndexOf(" as ", StringComparison.Ordinal);
                var exported = asIndex >= 0 ? rawPart[(asIndex + 4)..].Trim() : rawPart.Trim();

                if (exported.StartsWith("type ", StringComparison.Ordinal))
                {
                    exported = exported[5..].Trim();
                }

                if (exported.Length > 0)
                {
                    symbols.Add(exported);
                }
            }
        }

        return symbols;
    }

    /// <summary>Determines whether a hook carries all required HeyAPI SDK and TanStack Query exports to emit a composed wrapper.</summary>
    /// <param name="hook">The candidate use-case hook.</param>
    /// <param name="sdkExports">Exported symbol names from <c>sdk.gen.ts</c>, or null when absent.</param>
    /// <param name="tanStackExports">Exported symbol names from <c>@tanstack/svelte-query.gen.ts</c>, or null when absent.</param>
    /// <returns>True when the composed hook wrapper can be emitted cleanly without importing missing symbols.</returns>
    private static bool IsActiveComposedHook(
        UseCaseHook hook,
        IReadOnlySet<string>? sdkExports,
        IReadOnlySet<string>? tanStackExports)
    {
        if (hook.OperationId.Length == 0)
        {
            return false;
        }

        var operation = OperationCamelOf(hook);

        if (sdkExports is not null && !sdkExports.Contains(operation))
        {
            return false;
        }

        if (tanStackExports is null)
        {
            return true;
        }

        return hook.Kind == "query"
            ? tanStackExports.Contains(operation + "Options") && tanStackExports.Contains(operation + "QueryKey")
            : tanStackExports.Contains(operation + "Mutation");
    }

    /// <summary>Resolves the Zod request or body schema export name for a body-carrying command, verifying existence when <c>zod.gen.ts</c> is present.</summary>
    /// <param name="hook">The use-case hook.</param>
    /// <param name="zodExports">Exported symbol names from <c>zod.gen.ts</c>, or null when absent.</param>
    /// <returns>The Zod schema identifier, or null when no body schema applies or exists.</returns>
    private static string? RequestZodNameOf(UseCaseHook hook, IReadOnlySet<string>? zodExports)
    {
        if (hook.Kind != "command" || !HasBodyOf(hook))
        {
            return null;
        }

        var opPascal = OperationPascalOf(hook);
        var requestName = "z" + opPascal + "Request";
        var bodyName = "z" + opPascal + "Body";

        if (zodExports is null || zodExports.Contains(requestName))
        {
            return requestName;
        }

        return zodExports.Contains(bodyName) ? bodyName : null;
    }

    /// <summary>Resolves the Zod response schema export name for a hook, verifying existence when <c>zod.gen.ts</c> is present.</summary>
    /// <param name="hook">The use-case hook.</param>
    /// <param name="zodExports">Exported symbol names from <c>zod.gen.ts</c>, or null when absent.</param>
    /// <returns>The Zod response schema identifier, or null when absent from <c>zod.gen.ts</c>.</returns>
    private static string? ResponseZodNameOf(UseCaseHook hook, IReadOnlySet<string>? zodExports)
    {
        var responseName = "z" + OperationPascalOf(hook) + "Response";
        return zodExports is null || zodExports.Contains(responseName) ? responseName : null;
    }

    /// <summary>The PascalCase generated base of one hook operation, such as RecordCheckIn for RecordCheckIn.</summary>
    /// <param name="hook">The use-case hook.</param>
    /// <returns>The PascalCase operation base.</returns>
    private static string OperationPascalOf(UseCaseHook hook) =>
        SyncNaming.SanitizeConstName(hook.OperationId.Length > 0 ? hook.OperationId : hook.Name);

    /// <summary>The camelCase generated base of one hook operation, such as recordCheckIn for RecordCheckIn.</summary>
    /// <param name="hook">The use-case hook.</param>
    /// <returns>The camelCase operation base.</returns>
    private static string OperationCamelOf(UseCaseHook hook) => SyncNaming.Camel(OperationPascalOf(hook));

    /// <summary>Whether a command carries a request body under its HTTP method: POST, PUT or PATCH.</summary>
    /// <param name="hook">The use-case hook.</param>
    /// <returns>True for a body-carrying method.</returns>
    private static bool HasBodyOf(UseCaseHook hook) =>
        HasBodyOf(hook.Method);

    /// <summary>Whether an HTTP method carries a request body: POST, PUT or PATCH.</summary>
    /// <param name="method">The uppercase HTTP method.</param>
    /// <returns>True for a body-carrying method.</returns>
    private static bool HasBodyOf(string method) =>
        method is "POST" or "PUT" or "PATCH";

    /// <summary>Whether a hook operation requires at least one argument (path parameter, required caller input, or request body).</summary>
    /// <param name="hook">The use-case hook.</param>
    /// <returns>True when arguments are required.</returns>
    private static bool HasRequiredArgs(UseCaseHook hook) =>
        hook.HasRequiredArgs || RouteParamsOf(hook.Path).Count > 0 || HasBodyOf(hook);

    /// <summary>Whether a use-case record declares any required caller input.</summary>
    /// <param name="record">The use-case record.</param>
    /// <returns>True when at least one caller input is required.</returns>
    private static bool HasRequiredCallerInputs(Record record) =>
        record.Objects(RecordFields.Inputs).Any(entry =>
            (TextOf(entry, RecordFields.Origin) ?? "caller") == "caller"
            && entry.ValueKind == JsonValueKind.Object
            && entry.TryGetProperty(RecordFields.Required, out var requiredNode)
            && requiredNode.ValueKind == JsonValueKind.True);

    /// <summary>The distinct typed identifier type names of the contract index, in identifier order.</summary>
    /// <param name="typedIdSchemas">Component schema names mapped to their typed identifier names.</param>
    /// <returns>The distinct typed identifier names.</returns>
    private static List<string> TypedIdsOf(IReadOnlyDictionary<string, string> typedIdSchemas) =>
        typedIdSchemas.Values
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => SyncNaming.SanitizeConstName(name))
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

    /// <summary>The query hooks one command invalidates that the composition itself carries, in the command invalidates order.</summary>
    /// <param name="hook">The use-case hook.</param>
    /// <param name="composedById">Every composed hook by use-case identifier.</param>
    /// <returns>The composed query hooks to invalidate.</returns>
    private static List<UseCaseHook> ComposedInvalidatesOf(UseCaseHook hook, Dictionary<string, UseCaseHook> composedById) =>
        hook.Invalidates
            .Where(id => composedById.TryGetValue(id, out var target) && target.Kind == "query")
            .Select(id => composedById[id])
            .ToList();

    /// <summary>The route parameters of one hook path that name a typed identifier of the contract, in path order.</summary>
    /// <param name="hook">The use-case hook.</param>
    /// <param name="typedIds">Every distinct typed identifier name, in identifier order.</param>
    /// <returns>The branded route parameters, each with its typed identifier name.</returns>
    private static List<(string Param, string TypedId)> BrandedParamsOf(UseCaseHook hook, IReadOnlyList<string> typedIds)
    {
        var branded = new List<(string Param, string TypedId)>();

        foreach (var param in RouteParamsOf(hook.Path))
        {
            var pascal = SyncNaming.SanitizeConstName(param);
            var match = typedIds.FirstOrDefault(name => string.Equals(name, pascal, StringComparison.Ordinal));

            if (match is not null)
            {
                branded.Add((param, match));
            }
        }

        return branded;
    }

    /// <summary>The route parameter names of one route template, in template order.</summary>
    /// <param name="path">The route template.</param>
    /// <returns>The parameter names inside braces.</returns>
    private static List<string> RouteParamsOf(string path)
    {
        var parameters = new List<string>();
        var at = 0;

        while (at < path.Length)
        {
            var open = path.IndexOf('{', at);

            if (open < 0)
            {
                break;
            }

            var close = path.IndexOf('}', open + 1);

            if (close < 0)
            {
                break;
            }

            var name = path[(open + 1)..close].Trim();

            if (name.Length > 0)
            {
                parameters.Add(name);
            }

            at = close + 1;
        }

        return parameters;
    }

    /// <summary>The transport audience of one use case: the frontend serving its web entry point when its via names one, else the first client frontend audience, normalized to the closed profile set and session when undeclared or unknown.</summary>
    /// <param name="model">The built project model holding the declared frontends.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The audience profile name.</returns>
    private static string AudienceOf(ProjectModel model, Record record)
    {
        foreach (var target in record.Ids(RecordFields.Via))
        {
            var frontend = model.Config.Frontends.FirstOrDefault(candidate =>
                candidate.Client is not null
                && string.Equals(candidate.EntryPoint, target, StringComparison.Ordinal));

            if (frontend is not null)
            {
                return NormalizeAudience(frontend.Audience);
            }
        }

        var first = model.Config.Frontends.FirstOrDefault(candidate => candidate.Client is not null);

        return first is null ? "session" : NormalizeAudience(first.Audience);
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

    /// <summary>Whether a command record declares keyed idempotency (mode: key).</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>True when the command declares keyed idempotency.</returns>
    private static bool IsKeyedIdempotency(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Idempotency, out var idempotency)
        && idempotency.ValueKind == JsonValueKind.Object
        && idempotency.TryGetProperty(RecordFields.Mode, out var mode)
        && mode.ValueKind == JsonValueKind.String
        && mode.GetString() == "key";

    /// <summary>The merged OpenAPI index of every declared client contract and the declared contract path, first operation per use case wins in frontend declaration order.</summary>
    /// <param name="model">The built project model holding the declared frontends.</param>
    /// <returns>The merged operation index, empty when no contract declares an operation.</returns>
    internal static OpenApiMetadataIndex OperationsIndexOf(ProjectModel model)
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var frontend in model.Config.Frontends)
        {
            if (frontend.Client is { } client && seen.Add(Path.GetFullPath(client.Contract)))
            {
                paths.Add(client.Contract);
            }
        }

        if (model.Config.ContractPath is { Length: > 0 } contractPath && seen.Add(Path.GetFullPath(contractPath)))
        {
            paths.Add(contractPath);
        }

        if (paths.Count == 0)
        {
            return OpenApiMetadataIndex.Empty;
        }

        var operations = new List<OpenApiOperationMetadata>();
        var byUseCase = new Dictionary<string, OpenApiOperationMetadata>(StringComparer.Ordinal);
        var byOperationId = new Dictionary<string, OpenApiOperationMetadata>(StringComparer.OrdinalIgnoreCase);
        var typedIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var closedSets = new Dictionary<string, OpenApiClosedSetMetadata>(StringComparer.Ordinal);
        var records = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var path in paths)
        {
            var index = OpenApiMetadataReader.ForContract(model, path);
            operations.AddRange(index.Operations);

            foreach (var entry in index.OperationsByUseCase)
            {
                byUseCase.TryAdd(entry.Key, entry.Value);
            }

            foreach (var entry in index.OperationsByOperationId)
            {
                byOperationId.TryAdd(entry.Key, entry.Value);
            }

            foreach (var entry in index.TypedIdSchemas)
            {
                typedIds.TryAdd(entry.Key, entry.Value);
            }

            foreach (var entry in index.ClosedSetSchemas)
            {
                closedSets.TryAdd(entry.Key, entry.Value);
            }

            foreach (var entry in index.RecordSchemas)
            {
                records.TryAdd(entry.Key, entry.Value);
            }
        }

        return new OpenApiMetadataIndex(operations, byUseCase, byOperationId, typedIds, closedSets, records);
    }

    /// <summary>The folder the generated hook file goes in: the workspace API client package litespec folder when the project configures a shared client package (a declared <c>paths.apiClient</c> package or a frontend client), else the sync target folder.</summary>
    /// <param name="model">The built project model holding the API client configuration.</param>
    /// <param name="target">The validated svelte-use-case-hooks sync target.</param>
    /// <returns>The absolute litespec folder.</returns>
    private static string HooksFolderOf(ProjectModel model, SyncTarget target) =>
        SyncPlan.WorkspaceClientLitespecFolder(model) ?? FolderOf(model.Config.Root, target.Path);

    /// <summary>Adds the generated hook file, skipping an identical file already collected for the shared folder.</summary>
    /// <param name="files">The output list to append the generated file to.</param>
    /// <param name="path">The absolute output path.</param>
    /// <param name="content">The generated file text.</param>
    private static void AddHookFile(List<SyncPlan.SyncedFile> files, string path, string content)
    {
        if (files.Any(file => string.Equals(file.AbsolutePath, path, StringComparison.OrdinalIgnoreCase)
            && string.Equals(file.Content, content, StringComparison.Ordinal)))
        {
            return;
        }

        files.Add(new SyncPlan.SyncedFile(path, content));
    }

    /// <summary>Resolves the full HeyAPI generated client folder on disk for the first configured client, or null when unconfigured.</summary>
    /// <param name="model">The built project model holding client configurations.</param>
    /// <returns>The normalized full folder path, or null.</returns>
    private static string? GeneratedDiskFolderOf(ProjectModel model)
    {
        var generatedFolder = model.Config.Frontends
            .FirstOrDefault(candidate => candidate.Client is not null)
            ?.Client?.Generated;

        if (string.IsNullOrWhiteSpace(generatedFolder) && model.Config.ApiClientSrc.Length > 0)
        {
            generatedFolder = Path.Combine(model.Config.ApiClientSrc, "generated");
        }

        if (string.IsNullOrWhiteSpace(generatedFolder))
        {
            return null;
        }

        return Path.GetFullPath(Path.IsPathRooted(generatedFolder)
            ? generatedFolder
            : Path.Combine(model.Config.Root, generatedFolder));
    }

    /// <summary>Computes the POSIX relative import folder from <paramref name="compositionFolder" /> to the generated HeyAPI directory.</summary>
    /// <param name="model">The built project model holding client configurations.</param>
    /// <param name="compositionFolder">The absolute composition module folder.</param>
    /// <returns>The relative import folder without a trailing slash.</returns>
    private static string GeneratedImportDir(ProjectModel model, string compositionFolder)
    {
        var generatedFolder = GeneratedDiskFolderOf(model);

        if (generatedFolder is null)
        {
            return "../generated";
        }

        var relative = Path.GetRelativePath(Path.GetFullPath(compositionFolder), generatedFolder)
            .Replace('\\', '/')
            .TrimEnd('/');

        if (relative.Length == 0 || relative == ".")
        {
            return ".";
        }

        return relative.StartsWith("./", StringComparison.Ordinal) || relative.StartsWith("../", StringComparison.Ordinal)
            ? relative
            : "./" + relative;
    }

    /// <summary>The camelCase export base of one use-case name, such as listCheckIns for list-check-ins.</summary>
    /// <param name="name">The use-case name in kebab-case.</param>
    /// <returns>The camelCase base name.</returns>
    private static string CamelName(string name)
    {
        var pascal = SyncNaming.SanitizeConstName(name);

        return pascal.Length > 0 && pascal[0] != '_'
            ? char.ToLowerInvariant(pascal[0]) + pascal[1..]
            : pascal;
    }

    /// <summary>The comma-separated double-quoted literals of a string list, in identifier order.</summary>
    /// <param name="values">The values to quote.</param>
    /// <returns>The list body without brackets.</returns>
    private static string StringList(IReadOnlyList<string> values) =>
        string.Join(", ", values
            .Distinct(StringComparer.Ordinal)
            .OrderBy(value => value, StringComparer.Ordinal)
            .Select(value => $"\"{SyncNaming.EscapeLiteral(value)}\""));

    /// <summary>The http object of one use case, or null when the record declares none.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The http object, or null.</returns>
    private static JsonElement? HttpOf(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Http, out var http)
        && http.ValueKind == JsonValueKind.Object
            ? http
            : null;

    /// <summary>Whether the use case is reachable over HTTP: it declares an http block, or a web entry point reaches it through its via links.</summary>
    /// <param name="model">The built project model holding the entry point records.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>True when an http block or a web entry point reaches the use case.</returns>
    private static bool IsHttpReachable(ProjectModel model, Record record)
    {
        if (HttpOf(record) is not null)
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

    /// <summary>The HTTP method of the use case: the method its http block states, else POST for a command and GET for a query.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <returns>The HTTP method in upper case.</returns>
    private static string MethodOf(Record record, string kind)
    {
        var method = HttpOf(record) is { } http ? TextOf(http, RecordFields.Method) : null;

        if (string.IsNullOrWhiteSpace(method))
        {
            method = kind == "command" ? "POST" : "GET";
        }

        return method.Trim().ToUpperInvariant();
    }

    /// <summary>The HTTP route of the use case: the route its http block states, else the synthesized module route.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="module">The record module name.</param>
    /// <param name="name">The name part of the use case id.</param>
    /// <returns>The route template.</returns>
    private static string PathOf(Record record, string module, string name)
    {
        var route = HttpOf(record) is { } http ? TextOf(http, RecordFields.Route) : null;

        return string.IsNullOrWhiteSpace(route) ? $"/api/{module}/{name}" : route.Trim();
    }

    /// <summary>The aggregates one use case reads: its reads field and every reads list its output groups declare, with each read model resolved to the aggregate it is keyed by.</summary>
    /// <param name="model">The built project model holding the read model records.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The read record identifiers, including every resolved keyed-by aggregate.</returns>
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

    /// <summary>The refusal codes one use case declares: its refusal results, read from its results list and from its result entry records.</summary>
    /// <param name="model">The built project model holding the result entry records.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The refusal codes in identifier order.</returns>
    private static List<string> RefusalsOf(ProjectModel model, Record record)
    {
        var codes = new SortedSet<string>(StringComparer.Ordinal);
        var named = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in record.Objects(RecordFields.Results))
        {
            if (TextOf(entry, RecordFields.Id) is { Length: > 0 } resultId)
            {
                named.Add(resultId);
            }

            if (TextOf(entry, RecordFields.Outcome) == "refusal"
                && (RefusalCode.CodeOf(TextOf(entry, RecordFields.Refusal)) ?? TextOf(entry, RecordFields.Code)) is { Length: > 0 } code)
            {
                codes.Add(code);
            }
        }

        foreach (var result in model.Records.Where(candidate =>
            candidate.Type == RecordTypes.Result
            && candidate.Field(RecordFields.Outcome) == "refusal"
            && (string.Equals(candidate.PageId, record.Id, StringComparison.Ordinal) || named.Contains(candidate.Id))))
        {
            if (RefusalCode.Of(result) is { Length: > 0 } code)
            {
                codes.Add(code);
            }
        }

        if (model.DerivedRefusals.TryGetValue(record.Id, out var derived))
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

    /// <summary>Combines a root with a forward-slash relative target path into an absolute folder.</summary>
    /// <param name="root">The absolute root.</param>
    /// <param name="relative">The relative path, written with forward slashes.</param>
    /// <returns>The absolute combined folder.</returns>
    private static string FolderOf(string root, string relative) =>
        Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
}

#pragma warning disable SA1402
/// <summary>Collects generated Svelte use-case hook contracts when linked.</summary>
static partial class SyncPlan
{
    /// <summary>Collects generated Svelte use-case hook contracts when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectSvelteUseCaseHooks(ProjectModel model, SyncTarget target, List<SyncedFile> files) =>
        SvelteHooksRenderer.Collect(model, target, files);
}
#pragma warning restore SA1402
