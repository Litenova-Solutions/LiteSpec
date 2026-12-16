using System.Globalization;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Book.Output;

namespace LiteSpec.Cli.Book.Details;

/// <summary>
///     The implementation detail of one record: the code implementing it, the tests
///     proving it, what it expects, and what it lacks.
/// </summary>
/// <follows>litespec/core/model#show-only-computed-judgments-in-the-book</follows>
static class BookImplementationDetail
{
    /// <summary>Gets the record types that expect code.</summary>
    static HashSet<string> ImplExpected { get; } = new(StringComparer.Ordinal)
    {
        "aggregate", "reaction", "job", "external-system", "use-case", "screen", "read-model",
    };

    /// <summary>Gets the record types that expect proof.</summary>
    static HashSet<string> ProofExpected { get; } = new(StringComparer.Ordinal)
    {
        "scenario", "rule", "use-case",
    };

    /// <summary>
    ///     The code implementing one record: handler, endpoint and aggregate method
    ///     entries with their model lines, reaction and job entries with theirs, and
    ///     every other implements link with a null line at the file head. Every entry
    ///     kind is a member of <see cref="BookImplKinds"/>.
    /// </summary>
    /// <param name="index">The model index.</param>
    /// <param name="handlers">The handler entries per record id.</param>
    /// <param name="endpoints">The endpoint entries per record id.</param>
    /// <param name="methods">The aggregate method entries per record id.</param>
    /// <param name="runnersByPath">The runner entry per class path.</param>
    /// <param name="routeEntry">The screen's screens entry, or null.</param>
    /// <param name="id">The record id.</param>
    /// <param name="type">The record type.</param>
    /// <returns>The implementing code entries.</returns>
    public static JsonArray ImplFor(
        BookIndex index,
        Dictionary<string, List<JsonObject>> handlers,
        Dictionary<string, List<JsonObject>> endpoints,
        Dictionary<string, List<JsonObject>> methods,
        Dictionary<string, JsonObject> runnersByPath,
        JsonObject? routeEntry,
        string id,
        string type)
    {
        var impl = new JsonArray();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var paths = new HashSet<string>(StringComparer.Ordinal);
        void Add(string kind, string? path, int? line, string? facet = null)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            if (!seen.Add(kind + "\0" + path + "\0" + (line?.ToString(CultureInfo.InvariantCulture) ?? "null") + "\0" + (facet ?? "")))
            {
                return;
            }

            paths.Add(path);
            var entry = new JsonObject
            {
                ["kind"] = kind,
                ["path"] = path,
                ["line"] = BookDetailValues.IntNode(line),
            };

            if (facet is not null)
            {
                entry["facet"] = facet;
            }

            impl.Add((JsonNode)entry);
        }

        if (handlers.TryGetValue(id, out var ownHandlers))
        {
            foreach (var handler in ownHandlers)
            {
                Add(BookImplKinds.Handler, BookRender.StrProp(handler, "path"), BookDetailValues.IntProp(handler, "line"));
            }
        }

        if (endpoints.TryGetValue(id, out var ownEndpoints))
        {
            foreach (var endpoint in ownEndpoints)
            {
                Add(BookImplKinds.Endpoint, BookRender.StrProp(endpoint, "path"), BookDetailValues.IntProp(endpoint, "line"));
            }
        }

        if (methods.TryGetValue(id, out var ownMethods))
        {
            foreach (var method in ownMethods)
            {
                Add(BookImplKinds.AggregateMethod, BookRender.StrProp(method, "path"), BookDetailValues.IntProp(method, "line"));
            }
        }

        var links = index.ImplementsByTarget.TryGetValue(id, out var found) ? found : new List<JsonObject>();
        foreach (var link in links)
        {
            var path = BookRender.StrProp(link, "path");
            var kind = BookRender.StrProp(link, "kind") ?? "";
            var facet = BookRender.StrProp(link, "facet");
            if (string.IsNullOrEmpty(path) || paths.Contains(path))
            {
                continue;
            }

            if (kind is BookImplKinds.Automation or BookImplKinds.Reaction or BookImplKinds.Job && runnersByPath.TryGetValue(path, out var runner))
            {
                Add(kind, path, BookDetailValues.IntProp(runner, "line"), facet);
            }
            else
            {
                Add(kind.Length > 0 ? kind : BookImplKinds.Handler, path, null, facet);
            }
        }

        if (type == "screen" && routeEntry is not null)
        {
            var file = BookRender.StrProp(routeEntry, "file");
            if (!string.IsNullOrEmpty(file) && !paths.Contains(file))
            {
                Add(BookImplKinds.Route, file, 1);
            }
        }

        return impl;
    }

    /// <summary>The tests proving one record, in model order.</summary>
    /// <param name="tests">The record's tests.</param>
    /// <returns>The test list.</returns>
    public static JsonArray TestList(List<JsonObject> tests)
    {
        var list = new JsonArray();
        foreach (var test in tests)
        {
            list.Add((JsonNode)test);
        }

        return list;
    }

    /// <summary>Whether one record expects code, a test, or both.</summary>
    /// <param name="record">The record.</param>
    /// <param name="type">The record type.</param>
    /// <returns>The expectation.</returns>
    public static JsonObject ExpectFor(JsonObject record, string type)
    {
        var impl = ImplExpected.Contains(type);
        if (type == "use-case")
        {
            var fields = BookRender.Fields(record);
            var links = BookRender.Links(record);
            impl = (fields?["via"] as JsonArray)?.Count > 0
                || (links?["via"] as JsonArray)?.Count > 0;
        }

        return new JsonObject
        {
            ["impl"] = impl,
            ["proof"] = ProofExpected.Contains(type),
        };
    }

    /// <summary>
    ///     The computed completion of one record from its proof: whether it has code,
    ///     whether it has tests, and how many of its scenarios pass. Each value is
    ///     null when the record expects nothing there, so the client shows only
    ///     what applies.
    /// </summary>
    /// <param name="index">The model index.</param>
    /// <param name="tests">The tests per record id.</param>
    /// <param name="impl">The implementing code entries.</param>
    /// <param name="expect">The expectation.</param>
    /// <param name="id">The record id.</param>
    /// <param name="type">The record type.</param>
    /// <returns>The completion object with its code, tests and scenario proof.</returns>
    public static JsonObject CompletionFor(BookIndex index, Dictionary<string, List<JsonObject>> tests, JsonArray impl, JsonObject expect, string id, string type)
    {
        bool? hasCode = BookRender.IsTrue(expect["impl"]) ? impl.Count > 0 : null;
        bool? hasTests = null;
        JsonObject? scenarios = null;

        if (BookRender.IsTrue(expect["proof"]) && type is "use-case" or "reaction" or "job")
        {
            var children = BookModelQueries.UseCaseChildren(index, id);
            if (children.Scenarios.Count > 0)
            {
                var tested = true;
                var pass = 0;
                foreach (var scenario in children.Scenarios)
                {
                    var scenarioId = BookRender.StrProp(scenario, "id");
                    if (string.IsNullOrEmpty(scenarioId)
                        || !tests.TryGetValue(scenarioId, out var proved)
                        || proved.Count == 0)
                    {
                        tested = false;
                        continue;
                    }

                    if (BookProofDetail.State(index, scenarioId) == BookProofStates.Passing)
                    {
                        pass++;
                    }
                }

                hasTests = tested;
                scenarios = new JsonObject
                {
                    ["pass"] = pass,
                    ["of"] = children.Scenarios.Count,
                };
            }
            else if (BookRender.IsTrue(expect["proof"]))
            {
                hasTests = false;
            }
        }
        else if (BookRender.IsTrue(expect["proof"]))
        {
            hasTests = tests.TryGetValue(id, out var own) && own.Count > 0;
        }

        return new JsonObject
        {
            ["hasCode"] = hasCode.HasValue ? JsonValue.Create(hasCode.Value) : null,
            ["hasTests"] = hasTests.HasValue ? JsonValue.Create(hasTests.Value) : null,
            ["scenarios"] = scenarios,
        };
    }

    /// <summary>The missing marks of one record as a JSON array, possibly empty, never a string: not implemented, not tested, or scenarios not tested.</summary>
    /// <param name="index">The model index.</param>
    /// <param name="tests">The tests per record id.</param>
    /// <param name="impl">The implementing code entries.</param>
    /// <param name="expect">The expectation.</param>
    /// <param name="id">The record id.</param>
    /// <param name="type">The record type.</param>
    /// <returns>The missing marks.</returns>
    public static JsonArray LacksFor(BookIndex index, Dictionary<string, List<JsonObject>> tests, JsonArray impl, JsonObject expect, string id, string type)
    {
        var lacks = new JsonArray();
        if (BookRender.IsTrue(expect["impl"]) && impl.Count == 0)
        {
            lacks.Add((JsonNode)"not coded");
        }

        if (!BookRender.IsTrue(expect["proof"]))
        {
            return lacks;
        }

        if (type == "use-case")
        {
            var children = BookModelQueries.UseCaseChildren(index, id);
            var missing = children.Scenarios.Count == 0;
            if (!missing)
            {
                foreach (var scenario in children.Scenarios)
                {
                    var scenarioId = BookRender.StrProp(scenario, "id");
                    if (string.IsNullOrEmpty(scenarioId) || !tests.TryGetValue(scenarioId, out var proved) || proved.Count == 0)
                    {
                        missing = true;
                        break;
                    }
                }
            }

            if (missing)
            {
                lacks.Add((JsonNode)"scenarios not tested");
            }
        }
        else if (!tests.TryGetValue(id, out var own) || own.Count == 0)
        {
            lacks.Add((JsonNode)"not tested");
        }

        return lacks;
    }
}
