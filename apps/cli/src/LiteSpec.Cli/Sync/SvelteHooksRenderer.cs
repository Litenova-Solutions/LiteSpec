using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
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
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class SvelteHooksRenderer
{
    /// <summary>One use case the hook file covers, with everything its contract binds.</summary>
    /// <param name="Module">The record module name, such as health.</param>
    /// <param name="Name">The use-case name in kebab-case, such as list-check-ins.</param>
    /// <param name="Id">The use-case record identifier.</param>
    /// <param name="Kind">The use-case kind: query or command.</param>
    /// <param name="Method">The HTTP method the use case declares, in uppercase.</param>
    /// <param name="Path">The HTTP route template the use case declares, or the synthesized module route when it declares none.</param>
    /// <param name="Refusals">The declared refusal codes, in identifier order.</param>
    /// <param name="Invalidates">For a command, the identifiers of the queries reading an aggregate it writes, in identifier order; empty for a query.</param>
    public sealed record UseCaseHook(
        string Module,
        string Name,
        string Id,
        string Kind,
        string Method,
        string Path,
        IReadOnlyList<string> Refusals,
        IReadOnlyList<string> Invalidates);

    /// <summary>
    ///     Collects the one generated hook file of the svelte-use-case-hooks target: every
    ///     HTTP-reachable use case a browser screen offers, ordered by module then use-case
    ///     identifier, or every HTTP-reachable use case when no screen offers one. A command
    ///     invalidates every HTTP query that reads an aggregate the command writes.
    /// </summary>
    /// <param name="model">The built project model holding the use case and screen records.</param>
    /// <param name="target">The validated svelte-use-case-hooks sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    public static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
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
        var selected = called.Count > 0 ? called : httpUseCases;
        var queries = httpUseCases
            .Where(record => record.Field(RecordFields.Kind) == "query")
            .Select(record => (record.Id, Reads: ReadsOf(model, record)))
            .ToList();
        var hooks = new List<UseCaseHook>();

        foreach (var record in selected)
        {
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

        files.Add(new SyncPlan.SyncedFile(
            Path.Combine(FolderOf(model.Config.Root, target.Path), "use-case-hooks.generated.ts"),
            RenderTypeScript(hooks)));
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
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
        };
        var takenCamel = new HashSet<string>(StringComparer.Ordinal);
        var takenPascal = new HashSet<string>(StringComparer.Ordinal);

        foreach (var hook in ordered)
        {
            var camel = SyncNaming.UniqueName(CamelName(hook.Name), takenCamel);
            var pascal = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(hook.Name), takenPascal);

            lines.Add("");

            if (hook.Kind == "query")
            {
                lines.Add($"export const {camel}Keys = {{");
                lines.Add($"  all: [\"{SyncNaming.EscapeLiteral(hook.Module)}\", \"{SyncNaming.EscapeLiteral(hook.Name)}\"] as const,");
                lines.Add($"  detail: (params?: Record<string, unknown>) => [\"{SyncNaming.EscapeLiteral(hook.Module)}\", \"{SyncNaming.EscapeLiteral(hook.Name)}\", params] as const,");
                lines.Add("};");
                lines.Add("");
            }

            lines.Add($"export type {pascal}RefusalCode = {(hook.Refusals.Count == 0 ? "never" : string.Join(" | ", hook.Refusals.OrderBy(code => code, StringComparer.Ordinal).Select(code => $"\"{SyncNaming.EscapeLiteral(code)}\"")))};");
            lines.Add("");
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

        return string.Join('\n', lines) + "\n";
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
